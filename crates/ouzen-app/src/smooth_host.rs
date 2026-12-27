//! Native lifecycle controller for bundled fursonek/smooth v0.6.0 (GPL-3.0, separate
//! executable under SmoothEngine\\smooth.exe). Never modifies Windows system files.

#[cfg(windows)]
mod imp {
    use ouzen_core::smooth::{smooth_mutex_name, SmoothStatus, SMOOTH_MIN_WIN11_BUILD};
    use std::env;
    use std::os::windows::process::CommandExt;
    use std::path::{Path, PathBuf};
    use std::process::{Command, Stdio};
    use windows::core::PCWSTR;
    use windows::Win32::Foundation::{CloseHandle, GetLastError, ERROR_ACCESS_DENIED};
    use windows::Win32::System::Threading::{OpenMutexW, SYNCHRONIZATION_ACCESS_RIGHTS};

    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    const SYNCHRONIZE_RIGHT: u32 = 0x0010_0000;

    pub struct SmoothHost {
        exe_path: PathBuf,
        data_dir: PathBuf,
        trial_mode: bool,
        last_message: String,
    }

    impl SmoothHost {
        pub fn new() -> Self {
            let app_dir = env::current_exe()
                .ok()
                .and_then(|p| p.parent().map(Path::to_path_buf))
                .unwrap_or_else(|| PathBuf::from("."));
            let data_dir = env::var_os("LOCALAPPDATA")
                .map(PathBuf::from)
                .unwrap_or_else(|| PathBuf::from("."))
                .join("Smooth");
            Self {
                exe_path: app_dir.join("SmoothEngine").join("smooth.exe"),
                data_dir,
                trial_mode: false,
                last_message: String::new(),
            }
        }

        pub fn available(&self) -> bool {
            self.exe_path.is_file()
        }

        pub fn running(&self) -> bool {
            let mutex = smooth_mutex_name(&self.data_dir.to_string_lossy().to_lowercase());
            let wide: Vec<u16> = mutex.encode_utf16().chain(std::iter::once(0)).collect();
            unsafe {
                match OpenMutexW(
                    SYNCHRONIZATION_ACCESS_RIGHTS(SYNCHRONIZE_RIGHT),
                    false,
                    PCWSTR(wide.as_ptr()),
                ) {
                    Ok(h) => {
                        let _ = CloseHandle(h);
                        true
                    }
                    Err(_) => GetLastError() == ERROR_ACCESS_DENIED,
                }
            }
        }

        pub fn status(&self, os_build: u32) -> SmoothStatus {
            let running = self.running();
            SmoothStatus {
                available: self.available(),
                running,
                trial_mode: running && self.trial_mode,
                win11_supported: os_build >= SMOOTH_MIN_WIN11_BUILD,
                os_build,
                exe_path: self.exe_path.to_string_lossy().to_string(),
                config_path: self.data_dir.join("config.toml").to_string_lossy().to_string(),
                last_message: self.last_message.clone(),
            }
        }

        pub fn start_try(&mut self, ar: bool) -> Result<String, String> {
            self.spawn_smooth(&["--try"], true, ar)
        }

        pub fn start_full(&mut self, ar: bool) -> Result<String, String> {
            self.spawn_smooth(&[], false, ar)
        }

        pub fn open_settings(&mut self, ar: bool) -> Result<String, String> {
            if !self.available() {
                return Err(if ar {
                    "ملف SmoothEngine\\smooth.exe غير موجود."
                } else {
                    "SmoothEngine\\smooth.exe is missing."
                }
                .into());
            }
            Command::new(&self.exe_path)
                .creation_flags(CREATE_NO_WINDOW)
                .stdin(Stdio::null())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .spawn()
                .map_err(|e| format!("Failed to open Smooth settings: {e}"))?;
            Ok(if ar {
                "تم إرسال أمر فتح إعدادات Smooth."
            } else {
                "Opened Smooth settings."
            }
            .into())
        }

        fn spawn_smooth(&mut self, args: &[&str], trial: bool, ar: bool) -> Result<String, String> {
            if !self.available() {
                return Err(if ar {
                    "ملفات محرك Smooth غير مكتملة."
                } else {
                    "Smooth engine files are incomplete."
                }
                .into());
            }
            if self.running() {
                return Ok(if ar {
                    "Smooth يعمل بالفعل."
                } else {
                    "Smooth is already running."
                }
                .into());
            }
            Command::new(&self.exe_path)
                .args(args)
                .creation_flags(CREATE_NO_WINDOW)
                .stdin(Stdio::null())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .spawn()
                .map_err(|e| format!("Failed to start Smooth: {e}"))?;
            self.trial_mode = trial;
            let msg = if trial {
                if ar {
                    "تم تشغيل Smooth في الوضع التجريبي الآمن."
                } else {
                    "Started Smooth in safe side-by-side Try mode."
                }
            } else if ar {
                "تم تشغيل Smooth بالكامل."
            } else {
                "Started Smooth."
            }
            .to_string();
            self.last_message = msg.clone();
            Ok(msg)
        }

        pub fn stop(&mut self, ar: bool) -> Result<String, String> {
            if !self.available() {
                return Err("Smooth executable missing".into());
            }
            let _ = Command::new(&self.exe_path)
                .arg("--quit")
                .creation_flags(CREATE_NO_WINDOW)
                .stdin(Stdio::null())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .status();
            self.trial_mode = false;
            let msg = if ar {
                "تم إيقاف Smooth."
            } else {
                "Smooth stopped."
            }
            .to_string();
            self.last_message = msg.clone();
            Ok(msg)
        }

        pub fn restore_taskbar(&mut self, ar: bool) -> Result<String, String> {
            if !self.available() {
                return Err("Smooth executable missing".into());
            }
            let _ = Command::new(&self.exe_path)
                .arg("--restore")
                .creation_flags(CREATE_NO_WINDOW)
                .stdin(Stdio::null())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .status();
            let msg = if ar {
                "تم إرسال أمر استعادة شريط مهام ويندوز."
            } else {
                "Sent Windows taskbar restore command."
            }
            .to_string();
            self.last_message = msg.clone();
            Ok(msg)
        }
    }
}

#[cfg(windows)]
pub use imp::SmoothHost;
