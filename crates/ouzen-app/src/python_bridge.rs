//! Persistent Python 3.12 JSON-RPC stdio worker bridge (bundled PythonEngine\\python.exe
//! with graceful fallback to system Python).

#[cfg(windows)]
mod imp {
    use ouzen_core::json::{self, Json};
    use std::io::{BufRead, BufReader, Write};
    use std::os::windows::process::CommandExt;
    use std::path::{Path, PathBuf};
    use std::process::{Child, ChildStdin, ChildStdout, Command, Stdio};
    use std::sync::atomic::{AtomicU64, Ordering};
    use std::time::Instant;

    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    static NEXT_REQ: AtomicU64 = AtomicU64::new(1);

    pub struct PythonBridge {
        app_dir: PathBuf,
        data_dir: PathBuf,
        python_exe: Option<PathBuf>,
        bundled: bool,
        child: Option<Child>,
        stdin: Option<ChildStdin>,
        stdout: Option<BufReader<ChildStdout>>,
        last_version: String,
        last_latency_ms: u64,
        last_error: String,
    }

    impl PythonBridge {
        pub fn new(data_dir: PathBuf) -> Self {
            let app_dir = std::env::current_exe()
                .ok()
                .and_then(|p| p.parent().map(Path::to_path_buf))
                .unwrap_or_else(|| PathBuf::from("."));
            let bundled_exe = app_dir.join("PythonEngine").join("python.exe");
            let (python_exe, bundled) = if bundled_exe.is_file() {
                (Some(bundled_exe), true)
            } else {
                (Some(PathBuf::from("python")), false)
            };
            let mut bridge = Self {
                app_dir,
                data_dir,
                python_exe,
                bundled,
                child: None,
                stdin: None,
                stdout: None,
                last_version: String::new(),
                last_latency_ms: 0,
                last_error: String::new(),
            };
            let _ = bridge.ensure_started();
            bridge
        }

        fn ensure_started(&mut self) -> Result<(), String> {
            if let Some(child) = self.child.as_mut() {
                if matches!(child.try_wait(), Ok(None)) {
                    return Ok(());
                }
                self.child = None;
                self.stdin = None;
                self.stdout = None;
            }
            let Some(ref exe) = self.python_exe else {
                return Err("Python runtime unavailable".into());
            };
            let py_pkg_dir = self.app_dir.join("python");
            let mut cmd = Command::new(exe);
            cmd.args(["-u", "-m", "ouzen_py.service"])
                .env("PYTHONUTF8", "1")
                .env("PYTHONIOENCODING", "utf-8")
                .env("PYTHONDONTWRITEBYTECODE", "1")
                .env("OUZEN_APP_DIR", &self.app_dir)
                .env("OUZEN_DATA_DIR", &self.data_dir)
                .creation_flags(CREATE_NO_WINDOW)
                .stdin(Stdio::piped())
                .stdout(Stdio::piped())
                .stderr(Stdio::null());
            if py_pkg_dir.is_dir() {
                cmd.current_dir(&py_pkg_dir);
                cmd.env("PYTHONPATH", &py_pkg_dir);
            }
            let mut child = cmd
                .spawn()
                .map_err(|e| format!("Failed to start Python worker: {e}"))?;
            let stdin = child.stdin.take().ok_or("Missing Python stdin pipe")?;
            let stdout = child.stdout.take().ok_or("Missing Python stdout pipe")?;
            self.child = Some(child);
            self.stdin = Some(stdin);
            self.stdout = Some(BufReader::new(stdout));
            self.last_error.clear();
            Ok(())
        }

        pub fn call(&mut self, cmd: &str, params: Json) -> Result<Json, String> {
            let started = Instant::now();
            match self.call_once(cmd, &params) {
                Ok(val) => {
                    self.last_latency_ms = started.elapsed().as_millis() as u64;
                    Ok(val)
                }
                Err(first_err) => {
                    // Single respawn retry in case the worker exited unexpectedly.
                    self.kill_quietly();
                    if self.ensure_started().is_ok() {
                        match self.call_once(cmd, &params) {
                            Ok(val) => {
                                self.last_latency_ms = started.elapsed().as_millis() as u64;
                                return Ok(val);
                            }
                            Err(e) => {
                                self.last_error = e.clone();
                                return Err(e);
                            }
                        }
                    }
                    self.last_error = first_err.clone();
                    Err(first_err)
                }
            }
        }

        fn call_once(&mut self, cmd: &str, params: &Json) -> Result<Json, String> {
            self.ensure_started()?;
            let req_id = NEXT_REQ.fetch_add(1, Ordering::Relaxed);
            let mut req = Json::object();
            req.set("id", Json::Number(req_id as f64));
            req.set("cmd", Json::String(cmd.to_string()));
            req.set("params", params.clone());
            let mut line = req.to_json_string();
            line.push('\n');

            let stdin = self.stdin.as_mut().ok_or("Python stdin unavailable")?;
            stdin
                .write_all(line.as_bytes())
                .and_then(|_| stdin.flush())
                .map_err(|e| format!("Python write failed: {e}"))?;

            let stdout = self.stdout.as_mut().ok_or("Python stdout unavailable")?;
            let mut reply_line = String::new();
            let n = stdout
                .read_line(&mut reply_line)
                .map_err(|e| format!("Python read failed: {e}"))?;
            if n == 0 {
                return Err("Python worker closed pipe".into());
            }
            let parsed = json::parse(&reply_line)
                .map_err(|e| format!("Invalid Python reply JSON: {e}"))?;
            if parsed.get_bool("ok") == Some(true) {
                if cmd == "ping" {
                    if let Some(v) = parsed
                        .get("result")
                        .and_then(|r| r.get_str("version"))
                    {
                        self.last_version = v.to_string();
                    }
                }
                Ok(parsed.get("result").cloned().unwrap_or(Json::Null))
            } else {
                Err(parsed
                    .get_str("error")
                    .unwrap_or("Python request failed")
                    .to_string())
            }
        }

        pub fn status_json(&mut self) -> Json {
            let ping_ok = self.call("ping", Json::object()).ok();
            let py_ver = ping_ok
                .as_ref()
                .and_then(|v| v.get_str("python"))
                .unwrap_or("")
                .to_string();
            let mut obj = Json::object();
            obj.set("available", Json::Bool(ping_ok.is_some()));
            obj.set("bundled", Json::Bool(self.bundled));
            obj.set("pythonVersion", Json::String(py_ver));
            obj.set(
                "pythonPath",
                Json::String(
                    self.python_exe
                        .as_ref()
                        .map(|p| p.to_string_lossy().to_string())
                        .unwrap_or_default(),
                ),
            );
            obj.set("latencyMs", Json::Number(self.last_latency_ms as f64));
            obj.set("lastError", Json::String(self.last_error.clone()));
            obj
        }

        fn kill_quietly(&mut self) {
            self.stdin = None;
            self.stdout = None;
            if let Some(mut c) = self.child.take() {
                let _ = c.kill();
                let _ = c.wait();
            }
        }

        pub fn shutdown(&mut self) {
            let _ = self.call_once("shutdown", &Json::object());
            self.stdin = None;
            self.stdout = None;
            if let Some(mut c) = self.child.take() {
                let _ = c.wait();
            }
        }
    }

    impl Drop for PythonBridge {
        fn drop(&mut self) {
            self.shutdown();
        }
    }
}

#[cfg(windows)]
pub use imp::PythonBridge;
