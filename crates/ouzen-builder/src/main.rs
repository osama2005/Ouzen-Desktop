//! Pure-Rust build, test, patch, jlink, staging, verification, and packaging
//! orchestrator for Ouzen Desktop v4.1.0 (replaces Build.ps1 and build/*).

use ouzen_core::json::{self, Json};
use sha2::{Digest, Sha256};
use std::collections::BTreeSet;
use std::env;
use std::fs::{self, File};
use std::io::{self, Read, Write};
use std::path::{Path, PathBuf};
use std::process::Command;
use zip::write::SimpleFileOptions;
use zip::{CompressionMethod, ZipWriter};

const APP_VERSION: &str = "4.1.0";
const SFX_MAGIC: &[u8; 8] = b"OUZSET40";

const PECOFENCE_REPO: &str = "https://github.com/osama2005/PecoFence.git";
const PECOFENCE_COMMIT: &str = "293686b71287668875d2af5270d228d862067ecf";
const PECOFENCE_PATCH_SHA256: &str =
    "E5C6A99CA2BACA897297B8007AD20F99F46A488E29EEEDAAEBD874BF23005530";

const SMOOTH_REPO: &str = "https://github.com/fursonek/smooth.git";
const SMOOTH_COMMIT: &str = "f8599a83c7216d11eca02cb884f4af203839281f";

const JLINK_MODULES: &str =
    "java.base,java.desktop,java.logging,java.net.http,jdk.crypto.ec,jdk.crypto.mscapi";
const FORBIDDEN_EXTS: &[&str] = &[
    "html", "htm", "css", "js", "mjs", "cjs", "py", "pyc", "ps1", "psm1", "nsi", "nsh", "bat",
    "cmd", "sh",
];

fn main() {
    if let Err(err) = run() {
        eprintln!("[ERROR] ouzen-builder failed: {err}");
        std::process::exit(1);
    }
}

fn run() -> Result<(), String> {
    let args: Vec<String> = env::args().skip(1).collect();
    let skip_engines = args.iter().any(|a| a == "--skip-engines");
    let skip_tests = args.iter().any(|a| a == "--skip-tests");
    let root = find_repo_root()?;
    let out_dir = args
        .iter()
        .position(|a| a == "--out-dir")
        .and_then(|i| args.get(i + 1))
        .map(PathBuf::from)
        .unwrap_or_else(|| root.join("artifacts"));
    let work_dir = out_dir.join("work");
    let app_dir = out_dir.join("app");

    println!("=== Ouzen Desktop v{APP_VERSION} Pure-Rust Builder ===");
    println!("Repo root: {}", root.display());
    println!("Artifacts: {}", out_dir.display());

    fs::create_dir_all(&work_dir).map_err(|e| format!("create work_dir: {e}"))?;
    if app_dir.exists() {
        fs::remove_dir_all(&app_dir).map_err(|e| format!("clean app_dir: {e}"))?;
    }
    fs::create_dir_all(&app_dir).map_err(|e| format!("create app_dir: {e}"))?;

    // 1. Run Ouzen Rust unit tests
    if !skip_tests {
        println!("\n[1/7] Running ouzen-core & ouzen-setup tests...");
        run_cmd(
            Command::new("cargo")
                .current_dir(&root)
                .args(["test", "-p", "ouzen-core", "-p", "ouzen-setup"]),
            "cargo test ouzen-core ouzen-setup",
        )?;
    }

    // 2. Compile Java 21 UI, run OuzenUiTests, build OuzenUI.jar & jlink JavaRuntime/
    println!("\n[2/7] Building Java 21 UI (OuzenUI.jar + jlink JavaRuntime/)...");
    let java_classes = work_dir.join("java_classes");
    let test_classes = work_dir.join("java_test_classes");
    let jar_path = work_dir.join("OuzenUI.jar");
    let jrt_dir = work_dir.join("JavaRuntime");
    let _ = fs::remove_dir_all(&java_classes);
    let _ = fs::remove_dir_all(&test_classes);
    let _ = fs::remove_file(&jar_path);
    let _ = fs::remove_dir_all(&jrt_dir);
    fs::create_dir_all(&java_classes).map_err(|e| e.to_string())?;
    fs::create_dir_all(&test_classes).map_err(|e| e.to_string())?;

    let java_sources = collect_files_with_ext(&root.join("java").join("src"), "java")?;
    if java_sources.is_empty() {
        return Err("No Java sources found under java/src".into());
    }
    let mut javac = Command::new("javac");
    javac.args(["--release", "21", "-encoding", "UTF-8", "-d"]);
    javac.arg(&java_classes);
    for src in &java_sources {
        javac.arg(src);
    }
    run_cmd(&mut javac, "javac OuzenUI")?;

    // Bundle Assets (Ouzen.png + Harmattan fonts + OFL) inside OuzenUI.jar
    copy_dir_recursive(&root.join("Assets"), &java_classes)?;

    if !skip_tests {
        let test_src = root.join("java").join("tests").join("OuzenUiTests.java");
        run_cmd(
            Command::new("javac")
                .args(["--release", "21", "-encoding", "UTF-8", "-cp"])
                .arg(&java_classes)
                .arg("-d")
                .arg(&test_classes)
                .arg(&test_src),
            "javac OuzenUiTests",
        )?;
        let cp_sep = if cfg!(windows) { ";" } else { ":" };
        let cp = format!("{}{cp_sep}{}", java_classes.display(), test_classes.display());
        run_cmd(
            Command::new("java").args(["-cp", &cp, "OuzenUiTests"]),
            "run OuzenUiTests",
        )?;
    }

    run_cmd(
        Command::new("jar")
            .args(["--create", "--file"])
            .arg(&jar_path)
            .arg("-C")
            .arg(&java_classes)
            .arg("."),
        "jar OuzenUI.jar",
    )?;

    run_cmd(
        Command::new("jlink")
            .args([
                "--no-header-files",
                "--no-man-pages",
                "--compress=zip-6",
                "--strip-debug",
                "--add-modules",
                JLINK_MODULES,
                "--output",
            ])
            .arg(&jrt_dir),
        "jlink JavaRuntime",
    )?;

    // 3. Build release Rust host & installer stub
    println!("\n[3/7] Building ouzen-app & ouzen-setup (release)...");
    run_cmd(
        Command::new("cargo")
            .current_dir(&root)
            .args(["build", "--release", "-p", "ouzen-app", "-p", "ouzen-setup"]),
        "cargo build ouzen-app & ouzen-setup",
    )?;

    let exe_suffix = if cfg!(windows) { ".exe" } else { "" };
    let app_bin = root
        .join("target")
        .join("release")
        .join(format!("OuzenDesktop{exe_suffix}"));
    let setup_stub = root
        .join("target")
        .join("release")
        .join(format!("OuzenSetup{exe_suffix}"));
    if !app_bin.is_file() || !setup_stub.is_file() {
        return Err("Expected OuzenDesktop or OuzenSetup release binary is missing".into());
    }

    // 4. Build & stage PecoFence and Smooth engines
    if !skip_engines {
        println!("\n[4/7] Building & patching PecoFence...");
        build_pecofence(&root, &work_dir, &app_dir.join("OrganizerEngine"), skip_tests)?;

        println!("\n[5/7] Building unmodified Smooth v0.6.0...");
        build_smooth(&root, &work_dir, &app_dir.join("SmoothEngine"))?;
    } else {
        println!("\n[4-5/7] Skipping PecoFence & Smooth (--skip-engines).");
    }

    // 6. Stage OuzenDesktop app folder
    println!("\n[6/7] Staging app directory...");
    fs::copy(&app_bin, app_dir.join(format!("OuzenDesktop{exe_suffix}")))
        .map_err(|e| format!("copy OuzenDesktop: {e}"))?;
    fs::copy(&jar_path, app_dir.join("OuzenUI.jar")).map_err(|e| format!("copy OuzenUI.jar: {e}"))?;
    copy_dir_recursive(&jrt_dir, &app_dir.join("JavaRuntime"))?;
    copy_dir_recursive(&root.join("Assets"), &app_dir.join("Assets"))?;
    copy_dir_recursive(&root.join("Notices"), &app_dir.join("Notices"))?;

    verify_staged_app(&app_dir, skip_engines)?;

    // 7. Package Portable.zip, pure-Rust SFX Setup.exe, and SHA256SUMS.txt
    println!("\n[7/7] Packaging Portable.zip, Setup.exe & SHA256SUMS.txt...");
    let portable_name = format!("OuzenDesktop-{APP_VERSION}-x64-Portable.zip");
    let setup_name = format!("OuzenDesktop-{APP_VERSION}-x64-Setup.exe");
    let portable_path = out_dir.join(&portable_name);
    let setup_path = out_dir.join(&setup_name);

    create_zip_from_dir(&app_dir, &portable_path)?;
    create_sfx_setup(&setup_stub, &portable_path, &setup_path)?;

    let portable_sha = sha256_file(&portable_path)?;
    let setup_sha = sha256_file(&setup_path)?;
    let sums = format!("{setup_sha}  {setup_name}\n{portable_sha}  {portable_name}\n");
    fs::write(out_dir.join("SHA256SUMS.txt"), sums.as_bytes())
        .map_err(|e| format!("write SHA256SUMS.txt: {e}"))?;

    println!("\nBuild complete!");
    println!("  {setup_name}: {setup_sha}");
    println!("  {portable_name}: {portable_sha}");
    Ok(())
}

fn build_pecofence(
    root: &Path,
    work_dir: &Path,
    stage_dir: &Path,
    skip_tests: bool,
) -> Result<(), String> {
    let patch_path = root.join("ThirdParty").join("PecoFence").join("embedded.patch");
    let actual_hash = sha256_file(&patch_path)?;
    if !actual_hash.eq_ignore_ascii_case(PECOFENCE_PATCH_SHA256) {
        return Err(format!(
            "PecoFence embedded.patch SHA-256 mismatch!\n  expected: {PECOFENCE_PATCH_SHA256}\n  actual:   {actual_hash}"
        ));
    }

    let checkout = work_dir.join("pecofence");
    let target_dir = work_dir.join("pecofence-target");
    if checkout.exists() {
        fs::remove_dir_all(&checkout).map_err(|e| format!("clean pecofence checkout: {e}"))?;
    }
    fs::create_dir_all(&checkout).map_err(|e| e.to_string())?;

    run_cmd(Command::new("git").current_dir(&checkout).args(["init", "-q"]), "git init pecofence")?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["remote", "add", "origin", PECOFENCE_REPO]),
        "git remote add pecofence",
    )?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["fetch", "--depth", "1", "origin", PECOFENCE_COMMIT]),
        "git fetch pecofence",
    )?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["-c", "core.autocrlf=false", "checkout", "-q", "FETCH_HEAD"]),
        "git checkout pecofence",
    )?;
    verify_git_head(&checkout, PECOFENCE_COMMIT, "PecoFence")?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["apply", "--unidiff-zero", "--check"])
            .arg(&patch_path),
        "git apply --unidiff-zero --check embedded.patch",
    )?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["apply", "--unidiff-zero"])
            .arg(&patch_path),
        "git apply --unidiff-zero embedded.patch",
    )?;

    let engine_toolchain = "1.95.0-x86_64-pc-windows-msvc";
    if cfg!(windows) {
        ensure_rust_toolchain(engine_toolchain)?;
    }

    if !skip_tests {
        let mut tcmd = Command::new("cargo");
        tcmd.current_dir(&checkout)
            .env("CARGO_TARGET_DIR", &target_dir)
            .args(["test", "--locked", "--workspace"]);
        if cfg!(windows) {
            tcmd.env("RUSTUP_TOOLCHAIN", engine_toolchain);
        }
        run_cmd(&mut tcmd, "pecofence cargo test")?;
    }

    // Build GUI/watchdog/shell separately from CLI to keep schemars out of GUI exe
    let mut gcmd = Command::new("cargo");
    gcmd.current_dir(&checkout)
        .env("CARGO_TARGET_DIR", &target_dir)
        .args([
            "build",
            "--locked",
            "--release",
            "-p",
            "pecofence",
            "-p",
            "pecofence-watchdog",
            "-p",
            "pecofence-shell",
        ]);
    if cfg!(windows) {
        gcmd.env("RUSTUP_TOOLCHAIN", engine_toolchain);
    }
    run_cmd(&mut gcmd, "pecofence GUI build")?;

    let mut ccmd = Command::new("cargo");
    ccmd.current_dir(&checkout)
        .env("CARGO_TARGET_DIR", &target_dir)
        .args(["build", "--locked", "--release", "-p", "pecofence-cli"]);
    if cfg!(windows) {
        ccmd.env("RUSTUP_TOOLCHAIN", engine_toolchain);
    }
    run_cmd(&mut ccmd, "pecofence CLI build")?;

    fs::create_dir_all(stage_dir).map_err(|e| e.to_string())?;
    let rel = target_dir.join("release");
    for exe in [
        "pecofence.exe",
        "pecofence-watchdog.exe",
        "pecofence-shell.exe",
        "pecofence-cli.exe",
    ] {
        copy_required(&rel.join(exe), &stage_dir.join(exe))?;
    }
    copy_required(
        &checkout.join("third_party/webview2/WebView2Loader.x64.dll"),
        &stage_dir.join("WebView2Loader.dll"),
    )?;
    if cfg!(windows) {
        for pe in [
            "pecofence.exe",
            "pecofence-cli.exe",
            "pecofence-watchdog.exe",
            "pecofence-shell.exe",
            "WebView2Loader.dll",
        ] {
            verify_x64_pe(&stage_dir.join(pe))?;
        }
    }
    copy_optional(
        &checkout.join("third_party/webview2/LICENSE-WebView2Loader.txt"),
        &stage_dir.join("LICENSE-WebView2Loader.txt"),
    );
    copy_optional(&checkout.join("LICENSE"), &stage_dir.join("LICENSE"));
    copy_optional(&checkout.join("NOTICE"), &stage_dir.join("NOTICE"));
    copy_optional(
        &checkout.join("docs/UPGRADING.md"),
        &stage_dir.join("UPGRADING.md"),
    );
    copy_optional(
        &checkout.join("docs/PORTABLE.md"),
        &stage_dir.join("README.md"),
    );
    copy_optional(
        &checkout.join("skills/pecofence-cli/SKILL.md"),
        &stage_dir.join("SKILL.md"),
    );
    copy_optional(
        &root.join("ThirdParty/PecoFence/README.md"),
        &stage_dir.join("OUZEN-INTEGRATION.md"),
    );

    generate_cargo_licenses(&checkout, &stage_dir.join("THIRD-PARTY-LICENSES.txt"))?;
    write_dir_manifest(
        stage_dir,
        &stage_dir.join("ouzen-engine-manifest.json"),
        "pecofence",
        PECOFENCE_COMMIT,
    )?;
    Ok(())
}

fn build_smooth(root: &Path, work_dir: &Path, stage_dir: &Path) -> Result<(), String> {
    let checkout = work_dir.join("smooth");
    let target_dir = work_dir.join("smooth-target");
    if checkout.exists() {
        fs::remove_dir_all(&checkout).map_err(|e| format!("clean smooth checkout: {e}"))?;
    }
    fs::create_dir_all(&checkout).map_err(|e| e.to_string())?;

    run_cmd(Command::new("git").current_dir(&checkout).args(["init", "-q"]), "git init smooth")?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["remote", "add", "origin", SMOOTH_REPO]),
        "git remote add smooth",
    )?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["fetch", "--depth", "1", "origin", SMOOTH_COMMIT]),
        "git fetch smooth",
    )?;
    run_cmd(
        Command::new("git")
            .current_dir(&checkout)
            .args(["-c", "core.autocrlf=false", "checkout", "-q", "FETCH_HEAD"]),
        "git checkout smooth",
    )?;
    verify_git_head(&checkout, SMOOTH_COMMIT, "Smooth")?;

    let engine_toolchain = "1.95.0-x86_64-pc-windows-msvc";
    let mut scmd = Command::new("cargo");
    scmd.current_dir(&checkout)
        .env("CARGO_TARGET_DIR", &target_dir)
        .args(["build", "--release", "--locked", "-p", "smooth-shell"]);
    if cfg!(windows) {
        ensure_rust_toolchain(engine_toolchain)?;
        scmd.env("RUSTUP_TOOLCHAIN", engine_toolchain);
    }
    run_cmd(&mut scmd, "smooth release build")?;

    fs::create_dir_all(stage_dir).map_err(|e| e.to_string())?;
    let rel_exe = target_dir.join("release").join("smooth.exe");
    copy_required(&rel_exe, &stage_dir.join("smooth.exe"))?;
    if cfg!(windows) {
        verify_x64_pe(&stage_dir.join("smooth.exe"))?;
    }
    copy_optional(&checkout.join("LICENSE"), &stage_dir.join("LICENSE"));
    copy_optional(&checkout.join("README.md"), &stage_dir.join("README.md"));
    copy_optional(
        &root.join("ThirdParty/Smooth/README.md"),
        &stage_dir.join("OUZEN-INTEGRATION.md"),
    );

    write_dir_manifest(
        stage_dir,
        &stage_dir.join("ouzen-smooth-manifest.json"),
        "smooth",
        SMOOTH_COMMIT,
    )?;
    Ok(())
}

fn ensure_rust_toolchain(toolchain: &str) -> Result<(), String> {
    run_cmd(
        Command::new("rustup").args(["toolchain", "install", toolchain, "--profile", "minimal"]),
        &format!("rustup install {toolchain}"),
    )
}

fn verify_git_head(repo: &Path, expected: &str, name: &str) -> Result<(), String> {
    let out = Command::new("git")
        .current_dir(repo)
        .args(["rev-parse", "HEAD"])
        .output()
        .map_err(|e| format!("git rev-parse {name}: {e}"))?;
    if !out.status.success() {
        return Err(format!("git rev-parse {name} failed"));
    }
    let actual = String::from_utf8_lossy(&out.stdout).trim().to_string();
    if !actual.eq_ignore_ascii_case(expected) {
        return Err(format!("{name} commit mismatch: expected {expected}, got {actual}"));
    }
    Ok(())
}

fn verify_x64_pe(path: &Path) -> Result<(), String> {
    let bytes = fs::read(path).map_err(|e| format!("read PE {}: {e}", path.display()))?;
    if bytes.len() < 128 || bytes[0] != 0x4D || bytes[1] != 0x5A {
        return Err(format!("Not a PE binary: {}", path.display()));
    }
    let offset = i32::from_le_bytes(bytes[0x3C..0x40].try_into().unwrap()) as isize;
    if offset < 0 || (offset as usize) + 6 > bytes.len() {
        return Err(format!("Invalid PE header offset: {}", path.display()));
    }
    let off = offset as usize;
    let sig = u32::from_le_bytes(bytes[off..off + 4].try_into().unwrap());
    let machine = u16::from_le_bytes(bytes[off + 4..off + 6].try_into().unwrap());
    if sig != 0x0000_4550 || machine != 0x8664 {
        return Err(format!("Not a Windows x64 PE binary: {}", path.display()));
    }
    Ok(())
}

fn generate_cargo_licenses(repo: &Path, out_path: &Path) -> Result<(), String> {
    let out = Command::new("cargo")
        .current_dir(repo)
        .args(["metadata", "--locked", "--format-version", "1"])
        .output()
        .map_err(|e| format!("cargo metadata failed: {e}"))?;
    if !out.status.success() {
        return Err("cargo metadata returned non-zero status".into());
    }
    let text = String::from_utf8_lossy(&out.stdout);
    let parsed = json::parse(&text).map_err(|e| format!("parse metadata json: {e}"))?;
    let mut lines = BTreeSet::new();
    if let Some(pkgs) = parsed.get("packages").and_then(Json::as_array) {
        for p in pkgs {
            let name = p.get_str("name").unwrap_or("");
            let ver = p.get_str("version").unwrap_or("");
            let lic = p.get_str("license").unwrap_or("See upstream repository");
            let repo_url = p.get_str("repository").unwrap_or("");
            if !name.is_empty() {
                lines.insert(format!("- {name} {ver} ({lic}) {repo_url}"));
            }
        }
    }
    let mut body = String::from("THIRD-PARTY RUST CRATE LICENSES (PecoFence Engine)\n");
    body.push_str("=================================================\n\n");
    for line in lines {
        body.push_str(&line);
        body.push('\n');
    }
    fs::write(out_path, body.as_bytes()).map_err(|e| format!("write licenses: {e}"))
}

fn write_dir_manifest(
    dir: &Path,
    out_path: &Path,
    source: &str,
    commit: &str,
) -> Result<(), String> {
    let mut files = Vec::new();
    collect_relative_files(dir, dir, &mut files)?;
    files.sort();
    let mut obj = Json::object();
    obj.set("source", Json::String(source.to_string()));
    obj.set("commit", Json::String(commit.to_string()));
    let mut arr = Vec::new();
    for rel in files {
        if out_path.file_name().and_then(|n| n.to_str()) == Some(rel.as_str()) {
            continue;
        }
        let abs = dir.join(rel.replace('/', std::path::MAIN_SEPARATOR_STR));
        let mut entry = Json::object();
        entry.set("path", Json::String(rel));
        entry.set("sha256", Json::String(sha256_file(&abs)?));
        arr.push(entry);
    }
    obj.set("files", Json::Array(arr));
    fs::write(out_path, obj.to_json_pretty().as_bytes())
        .map_err(|e| format!("write manifest {}: {e}", out_path.display()))
}

fn verify_staged_app(app_dir: &Path, skip_engines: bool) -> Result<(), String> {
    let exe_suffix = if cfg!(windows) { ".exe" } else { "" };
    let jvm_rel = if cfg!(windows) {
        "JavaRuntime/bin/server/jvm.dll"
    } else {
        "JavaRuntime/lib/server/libjvm.so"
    };
    let mut required = vec![format!("OuzenDesktop{exe_suffix}"), "OuzenUI.jar".into(), jvm_rel.into()];
    if !skip_engines {
        required.push("OrganizerEngine/pecofence.exe".into());
        required.push("OrganizerEngine/WebView2Loader.dll".into());
        required.push("SmoothEngine/smooth.exe".into());
    }
    for rel in required {
        if !app_dir.join(&rel).is_file() {
            return Err(format!("Missing required staged file: {rel}"));
        }
    }
    if cfg!(windows) {
        verify_x64_pe(&app_dir.join(format!("OuzenDesktop{exe_suffix}")))?;
    }

    let mut files = Vec::new();
    collect_relative_files(app_dir, app_dir, &mut files)?;
    for rel in files {
        if let Some(ext) = Path::new(&rel).extension().and_then(|e| e.to_str()) {
            let lower = ext.to_ascii_lowercase();
            if FORBIDDEN_EXTS.contains(&lower.as_str()) {
                return Err(format!("Forbidden non-Rust/non-Java file in app bundle: {rel}"));
            }
        }
    }
    println!("  Verified staged bundle (zero forbidden extensions).");
    Ok(())
}

fn create_zip_from_dir(src_dir: &Path, zip_path: &Path) -> Result<(), String> {
    let file = File::create(zip_path).map_err(|e| format!("create zip: {e}"))?;
    let mut zw = ZipWriter::new(file);
    let opts = SimpleFileOptions::default().compression_method(CompressionMethod::Deflated);
    let mut files = Vec::new();
    collect_relative_files(src_dir, src_dir, &mut files)?;
    files.sort();
    for rel in files {
        let abs = src_dir.join(rel.replace('/', std::path::MAIN_SEPARATOR_STR));
        zw.start_file(&rel, opts)
            .map_err(|e| format!("zip start_file {rel}: {e}"))?;
        let mut f = File::open(&abs).map_err(|e| format!("open {rel}: {e}"))?;
        io::copy(&mut f, &mut zw).map_err(|e| format!("zip write {rel}: {e}"))?;
    }
    zw.finish().map_err(|e| format!("zip finish: {e}"))?;
    Ok(())
}

fn create_sfx_setup(stub_path: &Path, zip_path: &Path, out_path: &Path) -> Result<(), String> {
    let mut out = File::create(out_path).map_err(|e| format!("create setup: {e}"))?;
    let mut stub = File::open(stub_path).map_err(|e| format!("open stub: {e}"))?;
    io::copy(&mut stub, &mut out).map_err(|e| format!("write stub: {e}"))?;
    let mut zipf = File::open(zip_path).map_err(|e| format!("open zip: {e}"))?;
    let payload_len = io::copy(&mut zipf, &mut out).map_err(|e| format!("write payload: {e}"))?;
    out.write_all(&payload_len.to_le_bytes())
        .map_err(|e| format!("write len: {e}"))?;
    out.write_all(SFX_MAGIC)
        .map_err(|e| format!("write magic: {e}"))?;
    Ok(())
}

fn sha256_file(path: &Path) -> Result<String, String> {
    let mut f = File::open(path).map_err(|e| format!("hash open {}: {e}", path.display()))?;
    let mut hasher = Sha256::new();
    let mut buf = [0u8; 32768];
    loop {
        let n = f.read(&mut buf).map_err(|e| format!("hash read: {e}"))?;
        if n == 0 {
            break;
        }
        hasher.update(&buf[..n]);
    }
    let digest = hasher.finalize();
    let mut s = String::with_capacity(64);
    for b in digest {
        use std::fmt::Write;
        let _ = write!(&mut s, "{b:02X}");
    }
    Ok(s)
}

fn find_repo_root() -> Result<PathBuf, String> {
    let mut cur = env::current_dir().map_err(|e| e.to_string())?;
    loop {
        if cur.join("Cargo.toml").is_file() && cur.join("java").is_dir() {
            return Ok(cur);
        }
        if !cur.pop() {
            return Err("Could not locate Ouzen-Desktop repository root".into());
        }
    }
}

fn collect_files_with_ext(dir: &Path, ext: &str) -> Result<Vec<PathBuf>, String> {
    let mut out = Vec::new();
    let Ok(rd) = fs::read_dir(dir) else {
        return Ok(out);
    };
    for e in rd.filter_map(Result::ok) {
        let p = e.path();
        if p.is_dir() {
            out.extend(collect_files_with_ext(&p, ext)?);
        } else if p.extension().and_then(|x| x.to_str()) == Some(ext) {
            out.push(p);
        }
    }
    out.sort();
    Ok(out)
}

fn collect_relative_files(root: &Path, dir: &Path, out: &mut Vec<String>) -> Result<(), String> {
    let rd = fs::read_dir(dir).map_err(|e| format!("read_dir {}: {e}", dir.display()))?;
    for e in rd.filter_map(Result::ok) {
        let p = e.path();
        if p.is_dir() {
            collect_relative_files(root, &p, out)?;
        } else if p.is_file() {
            let rel = p
                .strip_prefix(root)
                .map_err(|e| e.to_string())?
                .to_string_lossy()
                .replace('\\', "/");
            out.push(rel);
        }
    }
    Ok(())
}

fn copy_dir_recursive(src: &Path, dst: &Path) -> Result<(), String> {
    fs::create_dir_all(dst).map_err(|e| format!("mkdir {}: {e}", dst.display()))?;
    for e in fs::read_dir(src).map_err(|e| format!("read_dir {}: {e}", src.display()))? {
        let e = e.map_err(|e| e.to_string())?;
        let sp = e.path();
        let dp = dst.join(e.file_name());
        if sp.is_dir() {
            copy_dir_recursive(&sp, &dp)?;
        } else {
            fs::copy(&sp, &dp)
                .map_err(|e| format!("copy {} -> {}: {e}", sp.display(), dp.display()))?;
        }
    }
    Ok(())
}

fn copy_required(src: &Path, dst: &Path) -> Result<(), String> {
    if !src.is_file() {
        return Err(format!("Required file missing: {}", src.display()));
    }
    fs::copy(src, dst)
        .map(|_| ())
        .map_err(|e| format!("copy {} -> {}: {e}", src.display(), dst.display()))
}

fn copy_optional(src: &Path, dst: &Path) {
    if src.is_file() {
        let _ = fs::copy(src, dst);
    }
}

fn run_cmd(cmd: &mut Command, label: &str) -> Result<(), String> {
    let status = cmd
        .status()
        .map_err(|e| format!("{label} failed to spawn: {e}"))?;
    if !status.success() {
        return Err(format!("{label} exited with {status}"));
    }
    Ok(())
}
