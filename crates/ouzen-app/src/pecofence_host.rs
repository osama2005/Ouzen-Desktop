//! Pure-Rust port of Ouzen.Desktop.Organizer (PecoOrganizer.hpp + OrganizerInlineHost.cs
//! + PecoOrganizerView.cs). Owns the embedded PecoFence engine process lifetime, CLI
//! commands, inline child HWND host, and WM_COPYDATA (0x4F555A53) Brex theme sync.

#[cfg(windows)]
mod imp {
    use ouzen_core::pecofence::{
        self, PecoFenceStatus, PECOFENCE_CONTROL_CLASS, PECOFENCE_INLINE_HOST_NAME,
        PECOFENCE_INLINE_SETTINGS_CLASS, PECOFENCE_INLINE_SMART_CLASS, PECOFENCE_SKIN_TAG,
    };
    use ouzen_core::theme::{self, Language, ThemeMode};
    use std::collections::HashMap;
    use std::ffi::c_void;
    use std::os::windows::process::CommandExt;
    use std::path::{Path, PathBuf};
    use std::process::{Child, Command, Stdio};
    use std::sync::atomic::{AtomicIsize, AtomicU32, Ordering};
    use std::time::{Duration, Instant};
    use windows::core::{w, PCWSTR};
    use windows::Win32::Foundation::{
        CloseHandle, GetLastError, COLORREF, ERROR_ACCESS_DENIED, HWND, LPARAM, LRESULT, RECT,
        WPARAM,
    };
    use windows::Win32::Graphics::Gdi::{
        BeginPaint, CreateSolidBrush, DeleteObject, EndPaint, FillRect, HDC, PAINTSTRUCT,
    };
    use windows::Win32::System::DataExchange::COPYDATASTRUCT;
    use windows::Win32::System::Threading::{
        OpenMutexW, SYNCHRONIZATION_ACCESS_RIGHTS,
    };
    use windows::Win32::UI::WindowsAndMessaging::{
        CallWindowProcW, CreateWindowExW, DefWindowProcW, DestroyWindow, FindWindowExW,
        FindWindowW, GetClientRect, GetWindowThreadProcessId, IsWindow, IsWindowVisible,
        PostMessageW, SendMessageTimeoutW, SetWindowLongPtrW, SetWindowPos, ShowWindowAsync,
        GWLP_WNDPROC, HWND_TOP, SEND_MESSAGE_TIMEOUT_FLAGS, SWP_ASYNCWINDOWPOS, SWP_NOACTIVATE,
        SWP_NOZORDER, SWP_SHOWWINDOW, SW_HIDE, WINDOW_EX_STYLE, WINDOW_STYLE, WM_CLOSE,
        WM_COPYDATA, WM_ERASEBKGND, WM_PAINT, WNDPROC, WS_CHILD, WS_CLIPCHILDREN, WS_CLIPSIBLINGS,
    };

    static ORIG_INLINE_HOST_PROC: AtomicIsize = AtomicIsize::new(0);
    static INLINE_HOST_BG_BGR: AtomicU32 = AtomicU32::new(0x0018_100B); // #0B1018

    unsafe extern "system" fn inline_host_proc(
        hwnd: HWND,
        msg: u32,
        wparam: WPARAM,
        lparam: LPARAM,
    ) -> LRESULT {
        match msg {
            WM_ERASEBKGND => {
                let hdc = HDC(wparam.0 as *mut c_void);
                let mut rc = RECT::default();
                if GetClientRect(hwnd, &mut rc).is_ok() {
                    let brush = CreateSolidBrush(COLORREF(INLINE_HOST_BG_BGR.load(Ordering::Relaxed)));
                    let _ = FillRect(hdc, &rc, brush);
                    let _ = DeleteObject(brush.into());
                }
                return LRESULT(1);
            }
            WM_PAINT => {
                let mut ps = PAINTSTRUCT::default();
                let hdc = BeginPaint(hwnd, &mut ps);
                if !hdc.0.is_null() {
                    let brush = CreateSolidBrush(COLORREF(INLINE_HOST_BG_BGR.load(Ordering::Relaxed)));
                    let _ = FillRect(hdc, &ps.rcPaint, brush);
                    let _ = DeleteObject(brush.into());
                }
                let _ = EndPaint(hwnd, &ps);
                return LRESULT(0);
            }
            _ => {}
        }
        let orig = ORIG_INLINE_HOST_PROC.load(Ordering::Relaxed);
        if orig != 0 {
            let proc_fn: WNDPROC = Some(std::mem::transmute::<
                isize,
                unsafe extern "system" fn(HWND, u32, WPARAM, LPARAM) -> LRESULT,
            >(orig));
            CallWindowProcW(proc_fn, hwnd, msg, wparam, lparam)
        } else {
            DefWindowProcW(hwnd, msg, wparam, lparam)
        }
    }

    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    const SYNCHRONIZE_RIGHT: u32 = 0x0010_0000;
    const SMTO_ABORTIFHUNG_NORMAL: u32 = 0x0003;

    #[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
    pub struct SlotBounds {
        pub visible: bool,
        pub x: i32,
        pub y: i32,
        pub width: i32,
        pub height: i32,
    }

    pub struct PecoFenceHost {
        engine_dir: PathBuf,
        child: Option<Child>,
        pid: u32,
        stopping: bool,
        close_sent: bool,
        inline_host: HWND,
        inline_shown: bool,
        inline_bounds: SlotBounds,
        inline_requested: bool,
        inline_request_at: Option<Instant>,
        inline_request_attempts: u32,
        started_at: Option<Instant>,
        saw_ready: bool,
        last_lang_ar: bool,
        last_error: String,
        child_bounds: HashMap<isize, (i32, i32, i32, i32)>,
        applied_skins: HashMap<isize, String>,
        skin_retry: HashMap<isize, Instant>,
        activation_snapshot: String,
        activation_message: String,
        activation_success: bool,
        activation_done_for_pid: u32,
    }

    // SAFETY: PecoFenceHost is always accessed behind a Mutex; inline_host is created and
    // destroyed exclusively on the background Win32 thread, and hide_inline uses ShowWindowAsync.
    unsafe impl Send for PecoFenceHost {}

    impl PecoFenceHost {
        pub fn new() -> Self {
            let exe_dir = std::env::current_exe()
                .ok()
                .and_then(|p| p.parent().map(Path::to_path_buf))
                .unwrap_or_else(|| PathBuf::from("."));
            Self {
                engine_dir: exe_dir.join("OrganizerEngine"),
                child: None,
                pid: 0,
                stopping: false,
                close_sent: false,
                inline_host: HWND::default(),
                inline_shown: false,
                inline_bounds: SlotBounds::default(),
                inline_requested: false,
                inline_request_at: None,
                inline_request_attempts: 0,
                started_at: None,
                saw_ready: false,
                last_lang_ar: true,
                last_error: String::new(),
                child_bounds: HashMap::new(),
                applied_skins: HashMap::new(),
                skin_retry: HashMap::new(),
                activation_snapshot: String::new(),
                activation_message: String::new(),
                activation_success: false,
                activation_done_for_pid: 0,
            }
        }

        pub fn log_dir(&self) -> PathBuf {
            std::env::var_os("LOCALAPPDATA")
                .map(PathBuf::from)
                .unwrap_or_else(|| PathBuf::from("."))
                .join("OuzenOrganizer")
        }

        pub fn is_settings_attached(&self) -> bool {
            self.find_inline_child(PECOFENCE_INLINE_SETTINGS_CLASS).is_some()
                || self.find_inline_child(PECOFENCE_INLINE_SMART_CLASS).is_some()
        }

        #[allow(dead_code)]
        pub fn last_error(&self) -> &str {
            &self.last_error
        }

        pub fn available(&self) -> bool {
            [
                "pecofence.exe",
                "pecofence-cli.exe",
                "pecofence-watchdog.exe",
                "pecofence-shell.exe",
                "WebView2Loader.dll",
            ]
            .iter()
            .all(|name| self.engine_dir.join(name).is_file())
        }

        pub fn alive(&mut self) -> bool {
            let Some(child) = self.child.as_mut() else {
                return false;
            };
            match child.try_wait() {
                Ok(None) => true,
                Ok(Some(status)) => {
                    let early_exit = !self.stopping && !self.saw_ready && self.started_at.is_some();
                    let ar = self.last_lang_ar;
                    self.clear_process();
                    if early_exit {
                        let msg = if ar {
                            format!("توقف محرك بيكو فنس قبل الجاهزية ({status}). افتح سجل المحرك لمزيد من التفاصيل.")
                        } else {
                            format!("PecoFence exited before becoming ready ({status}). Open engine logs for details.")
                        };
                        self.last_error = msg.clone();
                        self.activation_message = msg;
                        self.activation_success = false;
                    }
                    false
                }
                Err(e) => {
                    let early_exit = !self.stopping && !self.saw_ready && self.started_at.is_some();
                    self.clear_process();
                    if early_exit {
                        self.last_error = format!("PecoFence wait error: {e}");
                        self.activation_message = self.last_error.clone();
                    }
                    false
                }
            }
        }

        fn clear_process(&mut self) {
            self.child = None;
            self.pid = 0;
            self.stopping = false;
            self.close_sent = false;
            self.inline_requested = false;
            self.inline_request_at = None;
            self.inline_request_attempts = 0;
            self.started_at = None;
            self.saw_ready = false;
            self.child_bounds.clear();
            self.applied_skins.clear();
            self.skin_retry.clear();
            self.activation_done_for_pid = 0;
            self.hide_inline();
        }

        pub fn conflict(&mut self) -> bool {
            if self.alive() {
                return false;
            }
            for name in [
                w!("Local\\PecoFence.SingleInstance"),
                w!("Local\\openFence.SingleInstance"),
            ] {
                unsafe {
                    match OpenMutexW(SYNCHRONIZATION_ACCESS_RIGHTS(SYNCHRONIZE_RIGHT), false, name) {
                        Ok(h) => {
                            let _ = CloseHandle(h);
                            return true;
                        }
                        Err(_) => {
                            if GetLastError() == ERROR_ACCESS_DENIED {
                                return true;
                            }
                        }
                    }
                }
            }
            false
        }

        fn control_hwnd(&mut self) -> Option<HWND> {
            if !self.alive() || self.pid == 0 {
                return None;
            }
            let cls = to_wide(PECOFENCE_CONTROL_CLASS);
            unsafe {
                let hwnd = FindWindowW(PCWSTR(cls.as_ptr()), PCWSTR::null()).ok()?;
                if hwnd.0.is_null() {
                    return None;
                }
                let mut other = 0u32;
                GetWindowThreadProcessId(hwnd, Some(&mut other as *mut u32));
                if other == self.pid {
                    Some(hwnd)
                } else {
                    None
                }
            }
        }

        pub fn status(&mut self) -> PecoFenceStatus {
            let active = self.alive();
            let ready = self.control_hwnd().is_some() && !self.stopping;
            if ready {
                self.saw_ready = true;
            } else if active && !self.stopping {
                if let Some(t) = self.started_at {
                    if t.elapsed() >= Duration::from_secs(12) && self.activation_message.is_empty() {
                        let msg = if self.last_lang_ar {
                            "استغرق تشغيل بيكو فنس وقتاً أطول من المعتاد. راجع سجل المحرك."
                        } else {
                            "PecoFence is taking longer than usual to initialize. Check engine logs."
                        }
                        .to_string();
                        self.last_error = msg.clone();
                        self.activation_message = msg;
                    }
                }
            }
            PecoFenceStatus {
                available: self.available(),
                active,
                ready,
                stopping: self.stopping,
                conflict: self.conflict(),
                pid: if active { self.pid } else { 0 },
                activation_snapshot: self.activation_snapshot.clone(),
                activation_message: self.activation_message.clone(),
                activation_success: self.activation_success,
            }
        }

        pub fn start(&mut self, lang: Language) -> Result<(), String> {
            self.last_lang_ar = lang.is_ar();
            if self.alive() {
                return Err(if lang.is_ar() {
                    "بيكو فنس يعمل بالفعل."
                } else {
                    "PecoFence is already active."
                }
                .into());
            }
            if !self.available() {
                return Err(if lang.is_ar() {
                    "ملفات محرك تنظيم سطح المكتب غير مكتملة."
                } else {
                    "Organizer engine package is incomplete."
                }
                .into());
            }
            if self.conflict() {
                return Err(if lang.is_ar() {
                    "أغلق PecoFence المستقل قبل تشغيل منظم أوزن."
                } else {
                    "Exit standalone PecoFence before opening Ouzen organization."
                }
                .into());
            }
            self.activation_snapshot.clear();
            self.activation_message.clear();
            self.activation_success = false;
            self.last_error.clear();
            let exe = self.engine_dir.join("pecofence.exe");
            let child = Command::new(&exe)
                .current_dir(&self.engine_dir)
                .arg("--ouzen-owner")
                .arg(std::process::id().to_string())
                .arg("--ouzen-language")
                .arg(lang.as_str())
                .creation_flags(CREATE_NO_WINDOW)
                .stdin(Stdio::null())
                .stdout(Stdio::null())
                .stderr(Stdio::null())
                .spawn()
                .map_err(|e| {
                    let msg = format!("Failed to start PecoFence: {e}");
                    self.last_error = msg.clone();
                    self.activation_message = msg.clone();
                    msg
                })?;
            self.pid = child.id();
            self.child = Some(child);
            self.stopping = false;
            self.close_sent = false;
            self.inline_requested = false;
            self.inline_request_at = None;
            self.inline_request_attempts = 0;
            self.started_at = Some(Instant::now());
            self.saw_ready = false;
            Ok(())
        }

        pub fn request_stop(&mut self) {
            if !self.alive() {
                return;
            }
            self.hide_inline();
            self.stopping = true;
            if !self.close_sent {
                if let Some(ctrl) = self.control_hwnd() {
                    unsafe {
                        self.close_sent = PostMessageW(ctrl, WM_CLOSE, WPARAM(0), LPARAM(0)).is_ok();
                    }
                }
            }
        }

        /// Graceful shutdown on app exit (never TerminateProcess).
        pub fn stop_for_exit(&mut self) {
            self.request_stop();
            let deadline = Instant::now() + Duration::from_secs(6);
            while self.alive() && Instant::now() < deadline {
                if !self.close_sent {
                    if let Some(ctrl) = self.control_hwnd() {
                        unsafe {
                            self.close_sent =
                                PostMessageW(ctrl, WM_CLOSE, WPARAM(0), LPARAM(0)).is_ok();
                        }
                    }
                }
                std::thread::sleep(Duration::from_millis(180));
            }
            self.destroy_inline();
        }

        pub fn run_cli(&self, args: &[&str]) -> Result<String, String> {
            let exe = self.engine_dir.join("pecofence-cli.exe");
            let mut cmd = Command::new(&exe);
            cmd.current_dir(&self.engine_dir)
                .env_remove("PECOFENCE_INSTANCE")
                .env_remove("OPENFENCE_INSTANCE")
                .arg("--compact")
                .arg("--timeout")
                .arg("12000")
                .args(args)
                .creation_flags(CREATE_NO_WINDOW)
                .stdout(Stdio::piped())
                .stderr(Stdio::piped());
            let mut child = cmd
                .spawn()
                .map_err(|e| format!("pecofence-cli start failed: {e}"))?;
            let deadline = Instant::now() + Duration::from_secs(16);
            loop {
                match child.try_wait() {
                    Ok(Some(status)) => {
                        let out = child
                            .wait_with_output()
                            .map_err(|e| format!("pecofence-cli output error: {e}"))?;
                        if !status.success() {
                            let err = String::from_utf8_lossy(&out.stderr).trim().to_string();
                            return Err(if err.is_empty() {
                                format!("pecofence-cli exited with {status}")
                            } else {
                                err
                            });
                        }
                        return Ok(String::from_utf8_lossy(&out.stdout).to_string());
                    }
                    Ok(None) => {
                        if Instant::now() >= deadline {
                            return Err("PecoFence CLI timed out".into());
                        }
                        std::thread::sleep(Duration::from_millis(50));
                    }
                    Err(e) => return Err(format!("pecofence-cli wait error: {e}")),
                }
            }
        }

        pub fn maybe_activate_after_ready(&mut self, ar: bool) -> bool {
            if !self.alive() || self.stopping || self.control_hwnd().is_none() {
                return false;
            }
            if self.activation_done_for_pid == self.pid {
                return false;
            }
            self.activation_done_for_pid = self.pid;
            match self.run_cli(&["rule", "activate"]) {
                Ok(stdout) => {
                    let outcome = pecofence::parse_activate_reply(&stdout, ar);
                    self.activation_success = outcome.success;
                    self.activation_snapshot = outcome.snapshot_id;
                    self.activation_message = outcome.message;
                }
                Err(_) => {
                    self.activation_success = false;
                    self.activation_snapshot.clear();
                    self.activation_message = if ar {
                        "تعذّر تأكيد الترتيب التلقائي. راجع المنظّم ونسخه الاحتياطية."
                    } else {
                        "Automatic arrangement could not be confirmed. Review the organizer and backups."
                    }
                    .into();
                }
            }
            true
        }

        pub fn restore_activation_layout(&mut self, ar: bool) -> Result<String, String> {
            let snap = self.activation_snapshot.clone();
            if !pecofence::is_valid_uuid(&snap) {
                return Err(if ar {
                    "لا توجد لقطة محفوظة للاستعادة."
                } else {
                    "No saved activation snapshot."
                }
                .into());
            }
            let stdout = self.run_cli(&["snapshot", "restore", &snap])?;
            let msg = pecofence::parse_restore_reply(&stdout, &snap, ar)?;
            self.activation_snapshot.clear();
            self.activation_success = true;
            self.activation_message = msg.clone();
            Ok(msg)
        }

        pub fn hide_inline(&mut self) {
            if self.inline_shown && !self.inline_host.0.is_null() {
                unsafe {
                    if IsWindow(self.inline_host).as_bool() {
                        let _ = ShowWindowAsync(self.inline_host, SW_HIDE);
                    }
                }
            }
            self.inline_shown = false;
        }

        pub fn destroy_inline(&mut self) {
            self.hide_inline();
            if !self.inline_host.0.is_null() {
                unsafe {
                    if IsWindow(self.inline_host).as_bool() {
                        let _ = DestroyWindow(self.inline_host);
                    }
                }
            }
            self.inline_host = HWND::default();
            self.child_bounds.clear();
            self.applied_skins.clear();
            self.skin_retry.clear();
        }

        #[allow(clippy::too_many_arguments)]
        pub fn poll_and_layout(
            &mut self,
            parent_hwnd: HWND,
            slot: SlotBounds,
            on_peco_tab: bool,
            modal_open: bool,
            minimized: bool,
            theme_mode: ThemeMode,
            lang: Language,
            accent: &str,
            glow_intensity: u32,
            reduce_motion: bool,
        ) -> bool {
            let alive = self.alive();
            let ready = alive && !self.stopping && self.control_hwnd().is_some();

            if alive && self.stopping && !self.close_sent {
                if let Some(ctrl) = self.control_hwnd() {
                    unsafe {
                        self.close_sent =
                            PostMessageW(ctrl, WM_CLOSE, WPARAM(0), LPARAM(0)).is_ok();
                    }
                }
            }

            if !ready || !on_peco_tab || modal_open || minimized || !slot.visible {
                self.hide_inline();
                return false;
            }

            let mut cr = RECT::default();
            unsafe {
                if GetClientRect(parent_hwnd, &mut cr).is_err() {
                    self.hide_inline();
                    return false;
                }
            }
            let x = slot.x.max(cr.left);
            let y = slot.y.max(cr.top);
            let right = (slot.x + slot.width).min(cr.right);
            let bottom = (slot.y + slot.height).min(cr.bottom);
            let w = right - x;
            let h = bottom - y;
            if w < 60 || h < 40 {
                self.hide_inline();
                return false;
            }

            INLINE_HOST_BG_BGR.store(
                if theme_mode.is_light() {
                    0x00FB_F9F9 // #F9F9FB BGR
                } else {
                    0x0018_100B // #0B1018 BGR
                },
                Ordering::Relaxed,
            );

            unsafe {
                if self.inline_host.0.is_null() || !IsWindow(self.inline_host).as_bool() {
                    let cls = w!("Static");
                    let title = to_wide(PECOFENCE_INLINE_HOST_NAME);
                    let style = WINDOW_STYLE(WS_CHILD.0 | WS_CLIPCHILDREN.0 | WS_CLIPSIBLINGS.0);
                    let created = CreateWindowExW(
                        WINDOW_EX_STYLE(0),
                        cls,
                        PCWSTR(title.as_ptr()),
                        style,
                        x,
                        y,
                        w,
                        h,
                        parent_hwnd,
                        None,
                        None,
                        None,
                    );
                    if let Ok(hwnd) = created {
                        let prev = SetWindowLongPtrW(hwnd, GWLP_WNDPROC, inline_host_proc as isize);
                        if prev != 0 && prev != inline_host_proc as isize {
                            ORIG_INLINE_HOST_PROC.store(prev, Ordering::Relaxed);
                        }
                        self.inline_host = hwnd;
                        self.inline_bounds = SlotBounds::default();
                        self.child_bounds.clear();
                        self.applied_skins.clear();
                        self.skin_retry.clear();
                    } else {
                        return false;
                    }
                }

                let target_bounds = SlotBounds {
                    visible: true,
                    x,
                    y,
                    width: w,
                    height: h,
                };
                if !self.inline_shown || self.inline_bounds != target_bounds {
                    let _ = SetWindowPos(
                        self.inline_host,
                        HWND_TOP,
                        x,
                        y,
                        w,
                        h,
                        SWP_NOACTIVATE | SWP_SHOWWINDOW,
                    );
                    self.inline_bounds = target_bounds;
                    self.inline_shown = true;
                }

                let skin = theme::pecofence_skin_json(
                    theme_mode,
                    lang,
                    accent,
                    glow_intensity,
                    reduce_motion,
                );
                let mut attached = false;
                for class_name in [PECOFENCE_INLINE_SETTINGS_CLASS, PECOFENCE_INLINE_SMART_CLASS] {
                    if let Some(child_hwnd) = self.find_inline_child(class_name) {
                        attached = true;
                        let key = child_hwnd.0 as isize;
                        let cb = (0, 0, w, h);
                        if self.child_bounds.get(&key) != Some(&cb) {
                            if SetWindowPos(
                                child_hwnd,
                                HWND::default(),
                                0,
                                0,
                                w,
                                h,
                                SWP_NOACTIVATE | SWP_NOZORDER | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW,
                            )
                            .is_ok()
                            {
                                self.child_bounds.insert(key, cb);
                            }
                        }
                        self.apply_skin(child_hwnd, &skin);
                    }
                }

                let should_retry_open = !attached
                    && self.inline_shown
                    && self.inline_request_attempts < 3
                    && self
                        .inline_request_at
                        .map(|t| t.elapsed() >= Duration::from_secs(4))
                        .unwrap_or(true);
                if (!self.inline_requested && self.inline_shown) || should_retry_open {
                    self.inline_requested = true;
                    self.inline_request_at = Some(Instant::now());
                    self.inline_request_attempts += 1;
                    let engine_dir = self.engine_dir.clone();
                    std::thread::spawn(move || {
                        let _ = Command::new(engine_dir.join("pecofence-cli.exe"))
                            .current_dir(&engine_dir)
                            .env_remove("PECOFENCE_INSTANCE")
                            .env_remove("OPENFENCE_INSTANCE")
                            .args(["--compact", "--timeout", "12000", "settings", "open-ui"])
                            .creation_flags(CREATE_NO_WINDOW)
                            .stdin(Stdio::null())
                            .stdout(Stdio::null())
                            .stderr(Stdio::null())
                            .spawn();
                    });
                }

                attached
            }
        }

        fn find_inline_child(&self, class_name: &str) -> Option<HWND> {
            if self.pid == 0 || self.inline_host.0.is_null() {
                return None;
            }
            let cls = to_wide(class_name);
            unsafe {
                let child =
                    FindWindowExW(self.inline_host, HWND::default(), PCWSTR(cls.as_ptr()), PCWSTR::null())
                        .ok()?;
                if child.0.is_null() {
                    return None;
                }
                let mut actual = 0u32;
                GetWindowThreadProcessId(child, Some(&mut actual as *mut u32));
                if actual == self.pid {
                    Some(child)
                } else {
                    None
                }
            }
        }

        fn apply_skin(&mut self, child: HWND, skin: &str) {
            let key = child.0 as isize;
            if self.applied_skins.get(&key).map(String::as_str) == Some(skin) {
                return;
            }
            unsafe {
                if !IsWindowVisible(child).as_bool() {
                    return;
                }
            }
            if let Some(next_try) = self.skin_retry.get(&key) {
                if Instant::now() < *next_try {
                    return;
                }
            }
            self.skin_retry
                .insert(key, Instant::now() + Duration::from_secs(1));

            let bytes = skin.as_bytes();
            if bytes.is_empty() || bytes.len() > 2048 {
                return;
            }
            let cds = COPYDATASTRUCT {
                dwData: PECOFENCE_SKIN_TAG,
                cbData: bytes.len() as u32,
                lpData: bytes.as_ptr() as *mut c_void,
            };
            let mut result: usize = 0;
            unsafe {
                let sent = SendMessageTimeoutW(
                    child,
                    WM_COPYDATA,
                    WPARAM(self.inline_host.0 as usize),
                    LPARAM(&cds as *const COPYDATASTRUCT as isize),
                    SEND_MESSAGE_TIMEOUT_FLAGS(SMTO_ABORTIFHUNG_NORMAL),
                    100,
                    Some(&mut result as *mut usize),
                );
                if sent.0 != 0 && result == 1 {
                    self.applied_skins.insert(key, skin.to_string());
                    self.skin_retry.remove(&key);
                }
            }
        }
    }

    fn to_wide(s: &str) -> Vec<u16> {
        s.encode_utf16().chain(std::iter::once(0)).collect()
    }

    pub fn ensure_clip_children(parent_hwnd: HWND) {
        use windows::Win32::UI::WindowsAndMessaging::{GetWindowLongW, SetWindowLongW, GWL_STYLE};
        if parent_hwnd.0.is_null() {
            return;
        }
        unsafe {
            let style = GetWindowLongW(parent_hwnd, GWL_STYLE);
            let desired = style | (WS_CLIPCHILDREN.0 as i32);
            if style != desired {
                let _ = SetWindowLongW(parent_hwnd, GWL_STYLE, desired);
            }
        }
    }

    pub fn find_own_main_hwnd() -> Option<HWND> {
        use windows::Win32::Foundation::BOOL;
        use windows::Win32::UI::WindowsAndMessaging::{EnumWindows, GetWindowTextW};

        struct SearchCtx {
            pid: u32,
            found: HWND,
        }

        unsafe extern "system" fn enum_proc(hwnd: HWND, lparam: LPARAM) -> BOOL {
            let ctx = &mut *(lparam.0 as *mut SearchCtx);
            let mut win_pid = 0u32;
            GetWindowThreadProcessId(hwnd, Some(&mut win_pid as *mut u32));
            if win_pid == ctx.pid {
                let mut buf = [0u16; 128];
                let len = GetWindowTextW(hwnd, &mut buf);
                if len > 0 {
                    let title = String::from_utf16_lossy(&buf[..len as usize]);
                    if title == "Ouzen Desktop" {
                        ctx.found = hwnd;
                        return BOOL(0);
                    }
                }
            }
            BOOL(1)
        }

        let mut ctx = SearchCtx {
            pid: std::process::id(),
            found: HWND::default(),
        };
        unsafe {
            let _ = EnumWindows(Some(enum_proc), LPARAM(&mut ctx as *mut SearchCtx as isize));
        }
        if ctx.found.0.is_null() {
            None
        } else {
            Some(ctx.found)
        }
    }
}

#[cfg(windows)]
pub use imp::{ensure_clip_children, find_own_main_hwnd, PecoFenceHost, SlotBounds};
