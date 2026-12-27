//! Native lifecycle and config controller for bundled fursonek/smooth v0.6.0
//! (GPL-3.0, separate executable under SmoothEngine\smooth.exe).
//!
//! All Smooth settings are managed inside Ouzen's native UI via
//! `ouzen_core::smooth_config`, always forcing `general.welcomed = true` and
//! silently reloading Smooth when configuration changes are saved.

#[cfg(windows)]
mod imp {
    use ouzen_core::json::Json;
    use ouzen_core::smooth::{smooth_mutex_name, SmoothStatus, SMOOTH_MIN_WIN11_BUILD};
    use ouzen_core::smooth_config;
    use std::env;
    use std::os::windows::process::CommandExt;
    use std::path::{Path, PathBuf};
    use std::process::{Command, Stdio};
    use std::time::{Duration, Instant};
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

        pub fn get_config(&self) -> Json {
            smooth_config::read_config(None)
        }

        pub fn set_enabled(
            &mut self,
            enable: bool,
            safe_mode: bool,
            ar: bool,
        ) -> Result<String, String> {
            if !enable {
                return self.stop(ar);
            }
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
            // Enforce general.welcomed = true before starting so Smooth never opens its own wizard.
            let _ = smooth_config::ensure_welcomed(None);
            let args: &[&str] = if safe_mode { &["--try"] } else { &[] };
            self.spawn_smooth(args, safe_mode, ar)
        }

        /// Smooth reads config.toml only at startup and saves on exit, so we stop
        /// it cleanly, write the updated TOML atomically (with welcomed=true),
        /// and silently restart it in the same mode if it was running.
        pub fn apply_config_and_reload(
            &mut self,
            updates: &Json,
            ar: bool,
        ) -> Result<Json, String> {
            let was_running = self.running();
            let was_trial = self.trial_mode;
            if was_running && self.available() {
                let _ = self.stop_and_wait(Duration::from_secs(6));
            }
            let saved = smooth_config::save_config(updates, None)?;
            if was_running && self.available() {
                std::thread::sleep(Duration::from_millis(150));
                let args: &[&str] = if was_trial { &["--try"] } else { &[] };
                let _ = self.spawn_smooth(args, was_trial, ar);
                self.last_message = if ar {
                    "تم حفظ إعدادات Smooth وإعادة تشغيله بصمت."
                } else {
                    "Saved Smooth settings and reloaded silently."
                }
                .to_string();
            } else {
                self.last_message = if ar {
                    "تم حفظ إعدادات Smooth بنجاح."
                } else {
                    "Smooth configuration saved."
                }
                .to_string();
            }
            Ok(saved)
        }

        fn spawn_smooth(&mut self, args: &[&str], trial: bool, ar: bool) -> Result<String, String> {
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
                    "تم تشغيل Smooth بالوضع التجريبي الآمن."
                } else {
                    "Started Smooth in safe side-by-side mode."
                }
            } else if ar {
                "تم تفعيل Smooth."
            } else {
                "Smooth enabled."
            }
            .to_string();
            self.last_message = msg.clone();
            Ok(msg)
        }

        fn stop_and_wait(&mut self, timeout: Duration) -> bool {
            let _ = Command::new(&self.exe_path)
                .arg("--quit")
                .creation_flags(CREATE_NO_WINDOW)
                .stdin(Stdio::null())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .status();
            let deadline = Instant::now() + timeout;
            while self.running() && Instant::now() < deadline {
                std::thread::sleep(Duration::from_millis(120));
            }
            !self.running()
        }

        pub fn stop(&mut self, ar: bool) -> Result<String, String> {
            if !self.available() {
                return Err("Smooth executable missing".into());
            }
            let stopped = self.stop_and_wait(Duration::from_secs(5));
            self.trial_mode = false;
            let msg = if stopped {
                if ar {
                    "تم إيقاف Smooth."
                } else {
                    "Smooth stopped."
                }
            } else if ar {
                "تم إرسال أمر إيقاف Smooth."
            } else {
                "Sent Smooth stop command."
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
