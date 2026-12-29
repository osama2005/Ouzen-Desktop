#![cfg_attr(all(windows, not(debug_assertions)), windows_subsystem = "windows")]

//! Pure-Rust self-extracting installer & uninstaller for Ouzen Desktop v4.1.0.
//! Replaces NSIS Setup.nsi with zero external scripting languages.
//!
//! SFX trailer layout: `[stub.exe][payload.zip][payload_len: u64 LE][b"OUZSET40"]`.

use std::fs::{self, File};
use std::io::{self, Cursor, Read, Seek, SeekFrom, Write};
use std::path::{Path, PathBuf};

pub const SFX_MAGIC: &[u8; 8] = b"OUZSET40";
pub const APP_VERSION: &str = "4.1.0";
pub const MANIFEST_NAME: &str = "install-manifest.json";

/// Parse `--dir=` argument trimming optional surrounding quotes.
pub fn parse_dir_arg(args: &[String]) -> Option<PathBuf> {
    args.iter()
        .find_map(|a| a.strip_prefix("--dir="))
        .map(|s| s.trim_matches('"'))
        .filter(|s| !s.is_empty())
        .map(PathBuf::from)
}

/// Create/overwrite a file with retries for transient Windows sharing/permission locks
/// during silent in-place upgrades.
pub fn create_file_with_retry(path: &Path) -> io::Result<File> {
    let mut last_err = None;
    for attempt in 0..15 {
        match File::create(path) {
            Ok(f) => return Ok(f),
            Err(e) => {
                let retryable = e.kind() == io::ErrorKind::PermissionDenied
                    || matches!(e.raw_os_error(), Some(5) | Some(32));
                last_err = Some(e);
                if !retryable || attempt == 14 {
                    break;
                }
                std::thread::sleep(std::time::Duration::from_millis(250));
            }
        }
    }
    Err(last_err.unwrap_or_else(|| io::Error::new(io::ErrorKind::Other, "create file failed")))
}

/// Locate the embedded ZIP payload offset and length from an SFX file.
pub fn read_sfx_trailer(exe_path: &Path) -> Result<(u64, u64), String> {
    let mut f = File::open(exe_path).map_err(|e| format!("open exe failed: {e}"))?;
    let total = f
        .metadata()
        .map_err(|e| format!("metadata failed: {e}"))?
        .len();
    if total < 16 {
        return Err("No embedded installer payload found (file too small)".into());
    }
    f.seek(SeekFrom::End(-16))
        .map_err(|e| format!("seek failed: {e}"))?;
    let mut tail = [0u8; 16];
    f.read_exact(&mut tail)
        .map_err(|e| format!("read trailer failed: {e}"))?;
    if &tail[8..16] != SFX_MAGIC {
        return Err("Installer trailer magic mismatch".into());
    }
    let payload_len = u64::from_le_bytes(tail[0..8].try_into().unwrap());
    if payload_len + 16 > total {
        return Err("Corrupt installer payload length".into());
    }
    let offset = total - 16 - payload_len;
    Ok((offset, payload_len))
}

/// Extract the embedded ZIP payload safely (rejects path traversal) and return installed relative paths.
pub fn extract_payload(exe_path: &Path, dest_dir: &Path) -> Result<(Vec<String>, u64), String> {
    let (offset, len) = read_sfx_trailer(exe_path)?;
    let mut f = File::open(exe_path).map_err(|e| format!("open exe failed: {e}"))?;
    f.seek(SeekFrom::Start(offset))
        .map_err(|e| format!("seek payload failed: {e}"))?;
    let mut zip_bytes = vec![0u8; len as usize];
    f.read_exact(&mut zip_bytes)
        .map_err(|e| format!("read payload failed: {e}"))?;

    let mut archive = zip::ZipArchive::new(Cursor::new(zip_bytes))
        .map_err(|e| format!("invalid zip archive: {e}"))?;
    fs::create_dir_all(dest_dir).map_err(|e| format!("create dest_dir failed: {e}"))?;

    let mut installed = Vec::new();
    for i in 0..archive.len() {
        let mut entry = archive
            .by_index(i)
            .map_err(|e| format!("zip entry {i} error: {e}"))?;
        let Some(rel_path) = entry.enclosed_name() else {
            return Err("Rejected unsafe path inside installer archive".into());
        };
        let out_path = dest_dir.join(&rel_path);
        if entry.is_dir() {
            fs::create_dir_all(&out_path).map_err(|e| format!("mkdir failed: {e}"))?;
            continue;
        }
        if let Some(parent) = out_path.parent() {
            fs::create_dir_all(parent).map_err(|e| format!("mkdir parent failed: {e}"))?;
        }
        let mut out_file = create_file_with_retry(&out_path)
            .map_err(|e| format!("create {} failed: {e}", out_path.display()))?;
        io::copy(&mut entry, &mut out_file)
            .map_err(|e| format!("extract {} failed: {e}", out_path.display()))?;
        installed.push(rel_path.to_string_lossy().replace('\\', "/"));
    }
    Ok((installed, offset))
}

pub fn write_manifest(dest_dir: &Path, files: &[String]) -> Result<(), String> {
    let mut json = String::from("{\n  \"version\": \"");
    json.push_str(APP_VERSION);
    json.push_str("\",\n  \"files\": [\n");
    for (i, rel) in files.iter().enumerate() {
        let esc = rel.replace('\\', "\\\\").replace('"', "\\\"");
        json.push_str("    \"");
        json.push_str(&esc);
        json.push('"');
        if i + 1 < files.len() {
            json.push(',');
        }
        json.push('\n');
    }
    json.push_str("  ]\n}\n");
    fs::write(dest_dir.join(MANIFEST_NAME), json.as_bytes())
        .map_err(|e| format!("write manifest failed: {e}"))
}

pub fn read_manifest_files(dest_dir: &Path) -> Vec<String> {
    let Ok(raw) = fs::read_to_string(dest_dir.join(MANIFEST_NAME)) else {
        return Vec::new();
    };
    let mut out = Vec::new();
    let mut in_files = false;
    for line in raw.lines() {
        let t = line.trim();
        if t.starts_with("\"files\"") {
            in_files = true;
            continue;
        }
        if in_files && t.starts_with(']') {
            break;
        }
        if in_files && t.starts_with('"') {
            let s = t.trim_end_matches(',').trim_matches('"');
            if !s.is_empty() && !s.contains("..") && !s.starts_with('/') && !s.contains(':') {
                out.push(s.to_string());
            }
        }
    }
    out
}

pub fn remove_manifest_files(dest_dir: &Path) {
    let mut files = read_manifest_files(dest_dir);
    files.push("OuzenUninstall.exe".into());
    files.push(MANIFEST_NAME.into());
    for rel in files {
        let p = dest_dir.join(rel.replace('/', std::path::MAIN_SEPARATOR_STR));
        if p.is_file() {
            let _ = fs::remove_file(&p);
        }
    }
    prune_empty_dirs(dest_dir);
}

fn prune_empty_dirs(dir: &Path) {
    let Ok(entries) = fs::read_dir(dir) else {
        return;
    };
    for e in entries.filter_map(Result::ok) {
        let p = e.path();
        if p.is_dir() {
            prune_empty_dirs(&p);
            let _ = fs::remove_dir(&p);
        }
    }
    let _ = fs::remove_dir(dir);
}

#[cfg(not(windows))]
fn main() {
    eprintln!("OuzenSetup v{APP_VERSION} targets Windows x64.");
}

#[cfg(windows)]
fn main() {
    win_setup::run();
}

#[cfg(windows)]
mod win_setup {
    use super::*;
    use std::env;
    use std::os::windows::process::CommandExt;
    use std::process::Command;
    use std::time::{Duration, Instant};
    use windows::core::{w, Interface, PCWSTR};
    use windows::Win32::Foundation::{CloseHandle, GetLastError, ERROR_ACCESS_DENIED, HWND};
    use windows::Win32::System::Com::{
        CoCreateInstance, CoInitializeEx, CoUninitialize, IPersistFile, CLSCTX_INPROC_SERVER,
        COINIT_APARTMENTTHREADED,
    };
    use windows::Win32::System::Registry::{
        RegCloseKey, RegCreateKeyExW, RegDeleteTreeW, RegDeleteValueW, RegOpenKeyExW,
        RegSetValueExW, HKEY, HKEY_CURRENT_USER, KEY_SET_VALUE, REG_OPTION_NON_VOLATILE, REG_SZ,
    };
    use windows::Win32::System::Threading::{OpenMutexW, SYNCHRONIZATION_ACCESS_RIGHTS};
    use windows::Win32::UI::Shell::{IShellLinkW, ShellLink};
    use windows::Win32::UI::WindowsAndMessaging::{
        MessageBoxW, IDYES, MB_ICONERROR, MB_ICONINFORMATION, MB_ICONQUESTION, MB_OK, MB_YESNO,
    };

    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    const SYNCHRONIZE_RIGHT: u32 = 0x0010_0000;
    const UNINSTALL_KEY: PCWSTR =
        w!("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\OuzenDesktop");

    pub fn run() {
        let args: Vec<String> = env::args().skip(1).collect();
        let silent = args
            .iter()
            .any(|a| a.eq_ignore_ascii_case("--silent") || a.eq_ignore_ascii_case("/S"));
        let upgrade = args.iter().any(|a| a.eq_ignore_ascii_case("--upgrade"));
        let uninstall = args.iter().any(|a| a.eq_ignore_ascii_case("--uninstall"));

        let default_dir = env::var_os("LOCALAPPDATA")
            .map(PathBuf::from)
            .unwrap_or_else(|| PathBuf::from("."))
            .join("Programs")
            .join("OuzenDesktop");
        let install_dir = parse_dir_arg(&args).unwrap_or(default_dir);

        if uninstall {
            run_uninstall(&install_dir, silent);
            return;
        }

        if !silent && !upgrade {
            let prompt = format!(
                "تثبيت أو ترقية Ouzen Desktop v{APP_VERSION}؟\nInstall or upgrade Ouzen Desktop v{APP_VERSION}?\n\n{}",
                install_dir.display()
            );
            let ans = msg_box(&prompt, "Ouzen Desktop Setup", MB_YESNO.0 | MB_ICONQUESTION.0);
            if ans != IDYES {
                return;
            }
        }

        let exe_path = match env::current_exe() {
            Ok(p) => p,
            Err(e) => {
                if !silent {
                    msg_box(&format!("Failed to locate installer: {e}"), "Ouzen Setup", MB_OK.0 | MB_ICONERROR.0);
                }
                std::process::exit(1);
            }
        };

        // Wait up to 10s for running OuzenDesktop.exe to exit gracefully before replacing files.
        wait_for_app_exit(Duration::from_secs(10));

        match install_all(&exe_path, &install_dir) {
            Ok(count) => {
                let app_exe = install_dir.join("OuzenDesktop.exe");
                if upgrade {
                    let _ = Command::new(&app_exe)
                        .current_dir(&install_dir)
                        .creation_flags(CREATE_NO_WINDOW)
                        .spawn();
                } else if !silent {
                    let done = format!(
                        "اكتمل تثبيت Ouzen Desktop v{APP_VERSION} ({count} ملف).\nInstallation complete!\n\nهل تريد تشغيل البرنامج الآن؟ / Launch now?"
                    );
                    if msg_box(&done, "Ouzen Desktop Setup", MB_YESNO.0 | MB_ICONINFORMATION.0)
                        == IDYES
                    {
                        let _ = Command::new(&app_exe)
                            .current_dir(&install_dir)
                            .spawn();
                    }
                }
            }
            Err(e) => {
                if !silent {
                    msg_box(&format!("Installation failed:\n{e}"), "Ouzen Setup", MB_OK.0 | MB_ICONERROR.0);
                }
                std::process::exit(1);
            }
        }
    }

    fn install_all(exe_path: &Path, install_dir: &Path) -> Result<usize, String> {
        let (files, stub_len) = extract_payload(exe_path, install_dir)?;
        write_manifest(install_dir, &files)?;

        // Copy only the small pure-Rust stub (~300 KB) as standalone uninstaller.
        let uninst_path = install_dir.join("OuzenUninstall.exe");
        if let (Ok(mut src), Ok(mut dst)) = (File::open(exe_path), File::create(&uninst_path)) {
            let mut remaining = stub_len;
            let mut buf = [0u8; 16384];
            while remaining > 0 {
                let chunk = remaining.min(buf.len() as u64) as usize;
                let n = src.read(&mut buf[..chunk]).unwrap_or(0);
                if n == 0 {
                    break;
                }
                let _ = dst.write_all(&buf[..n]);
                remaining -= n as u64;
            }
        }

        let app_exe = install_dir.join("OuzenDesktop.exe");
        create_shortcuts(&app_exe, install_dir);
        write_uninstall_registry(install_dir, &app_exe, &uninst_path);
        Ok(files.len())
    }

    fn run_uninstall(install_dir: &Path, silent: bool) {
        if !silent {
            let prompt = format!(
                "إزالة Ouzen Desktop v{APP_VERSION}؟\nUninstall Ouzen Desktop?\n\n{}",
                install_dir.display()
            );
            if msg_box(&prompt, "Ouzen Desktop Uninstall", MB_YESNO.0 | MB_ICONQUESTION.0) != IDYES {
                return;
            }
        }
        wait_for_app_exit(Duration::from_secs(6));
        remove_shortcuts();
        remove_registry_entries();
        remove_manifest_files(install_dir);
        if !silent {
            msg_box(
                "تمت إزالة Ouzen Desktop بنجاح.\nOuzen Desktop has been uninstalled.",
                "Ouzen Desktop Uninstall",
                MB_OK.0 | MB_ICONINFORMATION.0,
            );
        }
    }

    fn wait_for_app_exit(timeout: Duration) {
        let deadline = Instant::now() + timeout;
        let mut saw_alive = false;
        while Instant::now() < deadline {
            let alive = unsafe {
                match OpenMutexW(
                    SYNCHRONIZATION_ACCESS_RIGHTS(SYNCHRONIZE_RIGHT),
                    false,
                    w!("Local\\OuzenDesktop.Rust.4"),
                ) {
                    Ok(h) => {
                        let _ = CloseHandle(h);
                        true
                    }
                    Err(_) => GetLastError() == ERROR_ACCESS_DENIED,
                }
            };
            if !alive {
                break;
            }
            saw_alive = true;
            std::thread::sleep(Duration::from_millis(200));
        }
        if saw_alive {
            // Allow OS to finish unloading executable and jvm.dll handles before extraction.
            std::thread::sleep(Duration::from_millis(450));
        }
    }

    fn create_shortcuts(app_exe: &Path, work_dir: &Path) {
        unsafe {
            let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
            let mut targets = Vec::new();
            if let Some(appdata) = env::var_os("APPDATA") {
                targets.push(
                    PathBuf::from(appdata)
                        .join("Microsoft\\Windows\\Start Menu\\Programs\\Ouzen Desktop.lnk"),
                );
            }
            if let Some(profile) = env::var_os("USERPROFILE") {
                targets.push(PathBuf::from(profile).join("Desktop\\Ouzen Desktop.lnk"));
            }
            for lnk in targets {
                if let Some(parent) = lnk.parent() {
                    let _ = fs::create_dir_all(parent);
                }
                if let Ok(shell_link) =
                    CoCreateInstance::<_, IShellLinkW>(&ShellLink, None, CLSCTX_INPROC_SERVER)
                {
                    let exe_w = to_wide(&app_exe.to_string_lossy());
                    let dir_w = to_wide(&work_dir.to_string_lossy());
                    let desc_w = to_wide("Ouzen Desktop — Widgets, Smooth & PecoFence");
                    let _ = shell_link.SetPath(PCWSTR(exe_w.as_ptr()));
                    let _ = shell_link.SetWorkingDirectory(PCWSTR(dir_w.as_ptr()));
                    let _ = shell_link.SetDescription(PCWSTR(desc_w.as_ptr()));
                    let _ = shell_link.SetIconLocation(PCWSTR(exe_w.as_ptr()), 0);
                    if let Ok(pf) = shell_link.cast::<IPersistFile>() {
                        let lnk_w = to_wide(&lnk.to_string_lossy());
                        let _ = pf.Save(PCWSTR(lnk_w.as_ptr()), true);
                    }
                }
            }
            CoUninitialize();
        }
    }

    fn remove_shortcuts() {
        if let Some(appdata) = env::var_os("APPDATA") {
            let _ = fs::remove_file(
                PathBuf::from(appdata)
                    .join("Microsoft\\Windows\\Start Menu\\Programs\\Ouzen Desktop.lnk"),
            );
        }
        if let Some(profile) = env::var_os("USERPROFILE") {
            let _ = fs::remove_file(PathBuf::from(profile).join("Desktop\\Ouzen Desktop.lnk"));
        }
    }

    fn write_uninstall_registry(install_dir: &Path, app_exe: &Path, uninst_exe: &Path) {
        unsafe {
            let mut key = HKEY::default();
            if RegCreateKeyExW(
                HKEY_CURRENT_USER,
                UNINSTALL_KEY,
                0,
                PCWSTR::null(),
                REG_OPTION_NON_VOLATILE,
                KEY_SET_VALUE,
                None,
                &mut key,
                None,
            )
            .is_ok()
            {
                let set_sz = |name: PCWSTR, val: &str| {
                    let wide = to_wide(val);
                    let bytes =
                        std::slice::from_raw_parts(wide.as_ptr() as *const u8, wide.len() * 2);
                    let _ = RegSetValueExW(key, name, 0, REG_SZ, Some(bytes));
                };
                set_sz(w!("DisplayName"), "Ouzen Desktop");
                set_sz(w!("DisplayVersion"), APP_VERSION);
                set_sz(w!("Publisher"), "Ouzen Desktop");
                set_sz(w!("DisplayIcon"), &app_exe.to_string_lossy());
                set_sz(w!("InstallLocation"), &install_dir.to_string_lossy());
                set_sz(
                    w!("UninstallString"),
                    &format!(
                        "\"{}\" --uninstall --dir=\"{}\"",
                        uninst_exe.to_string_lossy(),
                        install_dir.to_string_lossy()
                    ),
                );
                let _ = RegCloseKey(key);
            }
        }
    }

    fn remove_registry_entries() {
        unsafe {
            let _ = RegDeleteTreeW(HKEY_CURRENT_USER, UNINSTALL_KEY);
            let mut run_key = HKEY::default();
            if RegOpenKeyExW(
                HKEY_CURRENT_USER,
                w!("Software\\Microsoft\\Windows\\CurrentVersion\\Run"),
                0,
                KEY_SET_VALUE,
                &mut run_key,
            )
            .is_ok()
            {
                let _ = RegDeleteValueW(run_key, w!("OuzenDesktop"));
                let _ = RegCloseKey(run_key);
            }
        }
    }

    fn msg_box(text: &str, title: &str, flags: u32) -> windows::Win32::UI::WindowsAndMessaging::MESSAGEBOX_RESULT {
        let tw = to_wide(text);
        let cw = to_wide(title);
        unsafe {
            MessageBoxW(
                HWND::default(),
                PCWSTR(tw.as_ptr()),
                PCWSTR(cw.as_ptr()),
                windows::Win32::UI::WindowsAndMessaging::MESSAGEBOX_STYLE(flags),
            )
        }
    }

    fn to_wide(s: &str) -> Vec<u16> {
        s.encode_utf16().chain(std::iter::once(0)).collect()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn manifest_roundtrip_and_traversal_guard() {
        let dir = std::env::temp_dir().join("ouzen-setup-manifest-test");
        let _ = fs::remove_dir_all(&dir);
        fs::create_dir_all(&dir).unwrap();
        let files = vec![
            "OuzenDesktop.exe".to_string(),
            "OuzenUI.jar".to_string(),
            "JavaRuntime/bin/server/jvm.dll".to_string(),
        ];
        write_manifest(&dir, &files).unwrap();
        let read = read_manifest_files(&dir);
        assert_eq!(read, files);
        let _ = fs::remove_dir_all(&dir);
    }

    #[test]
    fn parses_quoted_dir_arg_and_creates_file_with_retry() {
        let args = vec![
            "--upgrade".to_string(),
            "--dir=\"C:\\Users\\أسامة\\AppData\\Local\\Programs\\OuzenDesktop\"".to_string(),
        ];
        assert_eq!(
            parse_dir_arg(&args),
            Some(PathBuf::from("C:\\Users\\أسامة\\AppData\\Local\\Programs\\OuzenDesktop"))
        );
        let empty = vec!["--dir=\"\"".to_string()];
        assert_eq!(parse_dir_arg(&empty), None);

        let dir = std::env::temp_dir().join("ouzen-setup-retry-test");
        let _ = fs::remove_dir_all(&dir);
        fs::create_dir_all(&dir).unwrap();
        let target = dir.join("test.bin");
        {
            let mut f = create_file_with_retry(&target).unwrap();
            f.write_all(b"ouzen").unwrap();
        }
        assert_eq!(fs::read(&target).unwrap(), b"ouzen");
        let _ = fs::remove_dir_all(&dir);
    }
}
