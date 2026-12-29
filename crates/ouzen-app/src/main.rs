#![cfg_attr(all(windows, not(debug_assertions)), windows_subsystem = "windows")]

mod capture;
mod desktop_widgets;
mod jni_host;
mod pecofence_host;
mod smooth_host;
mod telemetry;

#[cfg(not(windows))]
fn main() {
    eprintln!(
        "Ouzen Desktop v{} targets Windows x64 (Rust + Java 21).",
        ouzen_core::APP_VERSION
    );
}

#[cfg(windows)]
fn main() {
    win_app::run();
}

#[cfg(windows)]
mod win_app {
    use crate::capture;
    use crate::desktop_widgets::{DesktopWidgetsController, WidgetCommand, WidgetEvent};
    use crate::jni_host;
    use crate::pecofence_host::{self, PecoFenceHost, SlotBounds};
    use crate::smooth_host::SmoothHost;
    use crate::telemetry::{self, TelemetrySampler, TelemetrySnapshot};
    use ouzen_core::backup;
    use ouzen_core::diagnostics;
    use ouzen_core::json::{self, Json};
    use ouzen_core::state::{self, AppState, ALLOWED_TABS};
    use ouzen_core::theme::{self, Language, MotionMode, ThemeMode};
    use ouzen_core::update;
    use ouzen_core::widgets::{self, Rect, UndoStack, WidgetInstance, WidgetKind};
    use std::collections::VecDeque;
    use std::env;
    use std::ffi::c_void;
    use std::fs::{self, OpenOptions};
    use std::io::Write;
    use std::os::windows::process::CommandExt;
    use std::path::{Path, PathBuf};
    use std::process::Command;
    use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
    use std::sync::mpsc::Sender;
    use std::sync::{Arc, Mutex};
    use std::time::{Duration, Instant};
    use tray_icon::menu::{Menu, MenuEvent, MenuItem, PredefinedMenuItem};
    use tray_icon::{
        Icon as TrayIconImg, MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent,
    };
    use windows::core::{w, PCWSTR};
    use windows::Win32::Foundation::{
        CloseHandle, GetLastError, ERROR_ALREADY_EXISTS, HANDLE, HWND, RECT, WAIT_OBJECT_0,
    };
    use windows::Win32::System::Registry::{
        RegCloseKey, RegDeleteValueW, RegOpenKeyExW, RegSetValueExW, HKEY, HKEY_CURRENT_USER,
        KEY_SET_VALUE, REG_SZ,
    };
    use windows::Win32::System::Threading::{
        CreateEventW, CreateMutexW, OpenEventW, SetEvent, WaitForSingleObject, EVENT_MODIFY_STATE,
    };
    use windows::Win32::UI::Shell::ShellExecuteW;
    use windows::Win32::UI::WindowsAndMessaging::{
        DispatchMessageW, FindWindowW, MessageBoxW, PeekMessageW, SetForegroundWindow, ShowWindow,
        SystemParametersInfoW, TranslateMessage, MB_ICONERROR, MB_OK, MESSAGEBOX_STYLE, MSG,
        PM_REMOVE, SPI_GETWORKAREA, SW_RESTORE, SW_SHOWNORMAL, SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS,
    };

    const ASSET_LOGO: &[u8] = include_bytes!("../../../Assets/Ouzen.png");
    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    const WAKE_EVENT_NAME: PCWSTR = w!("Local\\OuzenDesktop.Rust.4.Wake");

    static NEXT_ID: AtomicU64 = AtomicU64::new(1);
    static IS_CHECK_UI: AtomicBool = AtomicBool::new(false);
    static LOG_PATH_GLOBAL: std::sync::OnceLock<PathBuf> = std::sync::OnceLock::new();

    struct AppCore {
        state: AppState,
        undo: UndoStack<Vec<WidgetInstance>>,
        telemetry: TelemetrySnapshot,
        sampler: TelemetrySampler,
        work_area: Rect,
        os_build: u32,
        peco_slot: SlotBounds,
        inline_attached: bool,
        modal_open: bool,
        minimized: bool,
        app_dir: PathBuf,
        data_dir: PathBuf,
        local_app_dir: PathBuf,
        state_path: PathBuf,
        check_ui: bool,
        check_out: Option<PathBuf>,
        widgets_tx: Sender<WidgetCommand>,
    }

    impl AppCore {
        fn save_if_live(&self) {
            if !self.check_ui {
                let _ = self.state.save_atomic(&self.state_path);
            }
        }

        fn sync_desktop(&self) {
            if self.check_ui {
                return;
            }
            let _ = self.widgets_tx.send(WidgetCommand::Sync {
                widgets: self.state.widgets.clone(),
                visible: self.state.widgets_visible,
                theme: self.state.theme,
                lang: self.state.language,
                telemetry: self.telemetry.clone(),
                work_area: self.work_area,
                snap_grid: self.state.snap_grid,
            });
        }

        fn hydrate_json(
            &self,
            peco_json: Json,
            smooth_json: Json,
            select_id: Option<&str>,
        ) -> Json {
            let ar = self.state.language.is_ar();
            let mut payload = Json::object();
            payload.set("appVersion", Json::String(ouzen_core::APP_VERSION.to_string()));
            payload.set("githubRepo", Json::String(ouzen_core::GITHUB_REPO.to_string()));
            payload.set("state", self.state.to_json());
            payload.set("catalog", widgets::catalog_json(ar));
            payload.set("peco", peco_json);
            payload.set("smooth", smooth_json);
            payload.set("telemetry", self.telemetry.to_json(ar));
            let mut wa = Json::object();
            wa.set("x", Json::Number(self.work_area.x as f64));
            wa.set("y", Json::Number(self.work_area.y as f64));
            wa.set("width", Json::Number(self.work_area.width as f64));
            wa.set("height", Json::Number(self.work_area.height as f64));
            payload.set("workArea", wa);
            let mut u = Json::object();
            u.set("canUndo", Json::Bool(self.undo.can_undo()));
            u.set("canRedo", Json::Bool(self.undo.can_redo()));
            payload.set("undo", u);
            payload.set("dataDir", Json::String(self.data_dir.to_string_lossy().to_string()));
            if let Some(id) = select_id {
                payload.set("selectId", Json::String(id.to_string()));
            }
            payload
        }
    }

    pub fn run() {
        let args: Vec<String> = env::args().collect();
        let start_minimized = args.iter().any(|a| a == "--startup");
        let check_ui = env::var("OUZEN_CHECK_UI").as_deref() == Ok("1")
            && env::var("GITHUB_ACTIONS").as_deref() == Ok("true")
            && env::var("RUNNER_ENVIRONMENT").as_deref() == Ok("github-hosted");
        IS_CHECK_UI.store(check_ui, Ordering::Relaxed);
        let check_lang = env::var("OUZEN_CHECK_LANG").unwrap_or_else(|_| "ar".into());
        let check_out = env::var("OUZEN_CHECK_OUT").ok().map(PathBuf::from);
        let update_api_url = env::var("OUZEN_UPDATE_API_URL").unwrap_or_default();

        let app_dir = env::current_exe()
            .ok()
            .and_then(|p| p.parent().map(Path::to_path_buf))
            .unwrap_or_else(|| PathBuf::from("."));
        let local_app_dir = env::var_os("LOCALAPPDATA")
            .map(PathBuf::from)
            .unwrap_or_else(|| PathBuf::from("."));
        let live_data_dir = local_app_dir.join("OuzenDesktop");
        let data_dir = if check_ui {
            check_out
                .as_ref()
                .map(|d| d.join("test-data"))
                .unwrap_or_else(|| live_data_dir.join("check-data"))
        } else {
            live_data_dir
        };
        let launcher_log = data_dir.join("launcher.log");
        rotate_log_if_large(&launcher_log, 256 * 1024);
        let _ = LOG_PATH_GLOBAL.set(launcher_log.clone());
        install_panic_hook();

        let cwd_str = env::current_dir()
            .map(|p| p.to_string_lossy().to_string())
            .unwrap_or_default();
        log_stage(
            &launcher_log,
            &format!(
                "[start] OuzenDesktop v{} exe={} cwd={} check_ui={} args={:?}",
                ouzen_core::APP_VERSION,
                env::current_exe()
                    .map(|p| p.to_string_lossy().to_string())
                    .unwrap_or_default(),
                cwd_str,
                check_ui,
                args
            ),
        );

        // Single-instance guard with named wake event (reliable wake even when hidden in tray)
        let (instance_mutex, wake_event_raw) = if !check_ui {
            unsafe {
                let h = CreateMutexW(None, false, w!("Local\\OuzenDesktop.Rust.4")).ok();
                if GetLastError() == ERROR_ALREADY_EXISTS {
                    let mut signaled = false;
                    if let Ok(ev) = OpenEventW(EVENT_MODIFY_STATE, false, WAKE_EVENT_NAME) {
                        signaled = SetEvent(ev).is_ok();
                        let _ = CloseHandle(ev);
                    }
                    if !signaled {
                        if let Ok(existing) = FindWindowW(PCWSTR::null(), w!("Ouzen Desktop")) {
                            if !existing.0.is_null() {
                                let _ = ShowWindow(existing, SW_RESTORE);
                                let _ = SetForegroundWindow(existing);
                            }
                        }
                    }
                    log_stage(
                        &launcher_log,
                        &format!("[already_running] signaled_event={signaled} and exited"),
                    );
                    if let Some(handle) = h {
                        let _ = CloseHandle(handle);
                    }
                    return;
                }
                let wake = CreateEventW(None, false, false, WAKE_EVENT_NAME)
                    .ok()
                    .map(|ev| ev.0 as isize)
                    .unwrap_or(0);
                log_stage(&launcher_log, "[mutex_ok] primary instance acquired");
                (h, wake)
            }
        } else {
            (None, 0isize)
        };

        let state_path = data_dir.join("state.json");
        let mut state = if check_ui {
            let mut s = AppState::default();
            s.language = Language::from_str(&check_lang);
            s.theme = ThemeMode::Dark;
            s.active_tab = "widgets".into();
            s.widgets = widgets::default_widgets(s.language.is_ar());
            let _ = s.save_atomic(&state_path);
            s
        } else {
            AppState::load_or_default(&state_path)
        };
        log_stage(
            &launcher_log,
            &format!(
                "[state_loaded] lang={} theme={} widgets={}",
                state.language.as_str(),
                state.theme.as_str(),
                state.widgets.len()
            ),
        );

        let work_area = query_work_area();
        for w in &mut state.widgets {
            widgets::clamp_to_work_area(w, work_area);
        }

        let os_build = telemetry::os_build_number();
        let mut sampler = TelemetrySampler::new();
        let telemetry = sampler.sample("C:", &state.widgets);

        let widgets_ctrl = DesktopWidgetsController::start();
        let (widgets_tx, widgets_rx) = widgets_ctrl.split();
        let _ = widgets_tx.send(WidgetCommand::Sync {
            widgets: state.widgets.clone(),
            visible: state.widgets_visible && !check_ui,
            theme: state.theme,
            lang: state.language,
            telemetry: telemetry.clone(),
            work_area,
            snap_grid: state.snap_grid,
        });

        let mut peco_host = PecoFenceHost::new();
        if !check_ui && state.pecofence_startup && peco_host.available() && !peco_host.conflict() {
            let _ = peco_host.start(state.language);
        }

        let mut smooth_host = SmoothHost::new();
        if !check_ui && state.smooth_startup && smooth_host.available() && !smooth_host.running() {
            let _ = smooth_host.set_enabled(true, state.smooth_safe_mode, state.language.is_ar());
        }

        let events: Arc<Mutex<VecDeque<String>>> = Arc::new(Mutex::new(VecDeque::new()));
        let core = Arc::new(Mutex::new(AppCore {
            state,
            undo: UndoStack::new(40),
            telemetry,
            sampler,
            work_area,
            os_build,
            peco_slot: SlotBounds::default(),
            inline_attached: false,
            modal_open: false,
            minimized: start_minimized && !check_ui,
            app_dir: app_dir.clone(),
            data_dir: data_dir.clone(),
            local_app_dir,
            state_path,
            check_ui,
            check_out: check_out.clone(),
            widgets_tx: widgets_tx.clone(),
        }));
        let peco = Arc::new(Mutex::new(peco_host));
        let smooth = Arc::new(Mutex::new(smooth_host));
        let exit_flag = Arc::new(AtomicBool::new(false));

        // Background native Win32 worker thread (tray icon, wake event, message pump, telemetry, PecoFence, Smooth)
        let bg_core = Arc::clone(&core);
        let bg_peco = Arc::clone(&peco);
        let bg_smooth = Arc::clone(&smooth);
        let bg_events = Arc::clone(&events);
        let bg_exit = Arc::clone(&exit_flag);
        let bg_log = launcher_log.clone();
        let bg_handle = std::thread::spawn(move || {
            let bg_res = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
            let tray_menu = Menu::new();
            let item_open = MenuItem::new("Open Ouzen Desktop", true, None);
            let item_toggle_widgets = MenuItem::new("Show / Hide Widgets", true, None);
            let item_exit = MenuItem::new("Exit", true, None);
            let _ = tray_menu.append(&item_open);
            let _ = tray_menu.append(&item_toggle_widgets);
            let _ = tray_menu.append(&PredefinedMenuItem::separator());
            let _ = tray_menu.append(&item_exit);
            let id_open = item_open.id().clone();
            let id_toggle_widgets = item_toggle_widgets.id().clone();
            let id_exit = item_exit.id().clone();

            let (logo_rgba, logo_w, logo_h) = decode_png_rgba(ASSET_LOGO);
            let (tray_rgba, tray_w, tray_h) = downsample_rgba(&logo_rgba, logo_w, logo_h, 32, 32);
            let _tray = if !check_ui {
                TrayIconImg::from_rgba(tray_rgba, tray_w, tray_h)
                    .ok()
                    .and_then(|img| {
                        TrayIconBuilder::new()
                            .with_menu(Box::new(tray_menu))
                            .with_tooltip("Ouzen Desktop")
                            .with_icon(img)
                            .build()
                            .ok()
                    })
            } else {
                None
            };

            let mut last_telemetry = Instant::now();
            let mut last_peco_poll = Instant::now();
            let mut last_smooth_poll = Instant::now();
            let mut last_peco_json = String::new();
            let mut last_smooth_json = String::new();
            let mut clipped_hwnd: isize = 0;

            while !bg_exit.load(Ordering::Relaxed) {
                // Check named wake event from a second OuzenDesktop.exe launch
                if wake_event_raw != 0 {
                    unsafe {
                        let ev = HANDLE(wake_event_raw as *mut c_void);
                        if WaitForSingleObject(ev, 0) == WAIT_OBJECT_0 {
                            if let Ok(mut c) = bg_core.lock() {
                                c.minimized = false;
                            }
                            log_stage(&bg_log, "[wake_received] queued showWindow");
                            push_event(&bg_events, "showWindow", Json::Null);
                        }
                    }
                }

                // Pump Win32 messages every 25ms so tray clicks and owned HWNDs stay responsive.
                unsafe {
                    let mut msg = MSG::default();
                    while PeekMessageW(&mut msg, HWND::default(), 0, 0, PM_REMOVE).as_bool() {
                        let _ = TranslateMessage(&msg);
                        DispatchMessageW(&msg);
                    }
                }

                // Drain tray menu events
                while let Ok(menu_evt) = MenuEvent::receiver().try_recv() {
                    if menu_evt.id == id_open {
                        if let Ok(mut c) = bg_core.lock() {
                            c.minimized = false;
                        }
                        push_event(&bg_events, "showWindow", Json::Null);
                    } else if menu_evt.id == id_toggle_widgets {
                        let hydrate = {
                            if let Ok(mut c) = bg_core.lock() {
                                c.state.widgets_visible = !c.state.widgets_visible;
                                c.save_if_live();
                                c.sync_desktop();
                                Some(build_hydrate_snapshot(&c, &bg_peco, &bg_smooth, None))
                            } else {
                                None
                            }
                        };
                        if let Some(h) = hydrate {
                            push_event(&bg_events, "hydrate", h);
                        }
                    } else if menu_evt.id == id_exit {
                        push_event(&bg_events, "exit", Json::Null);
                    }
                }
                while let Ok(tray_evt) = TrayIconEvent::receiver().try_recv() {
                    if let TrayIconEvent::Click {
                        button: MouseButton::Left,
                        button_state: MouseButtonState::Up,
                        ..
                    } = tray_evt
                    {
                        if let Ok(mut c) = bg_core.lock() {
                            c.minimized = false;
                        }
                        push_event(&bg_events, "showWindow", Json::Null);
                    }
                }

                // Drain desktop widget events
                while let Ok(we) = widgets_rx.try_recv() {
                    match we {
                        WidgetEvent::Moved { id, x, y } => {
                            let h = bg_core.lock().ok().and_then(|mut c| {
                                if let Some(w) = c.state.widgets.iter_mut().find(|w| w.id == id) {
                                    w.x = x;
                                    w.y = y;
                                    c.save_if_live();
                                    return Some(build_hydrate_snapshot(
                                        &c, &bg_peco, &bg_smooth, None,
                                    ));
                                }
                                None
                            });
                            if let Some(data) = h {
                                push_event(&bg_events, "hydrate", data);
                            }
                        }
                        WidgetEvent::EditRequested { id } => {
                            let h = bg_core.lock().ok().map(|mut c| {
                                c.state.active_tab = "widgets".into();
                                c.minimized = false;
                                build_hydrate_snapshot(&c, &bg_peco, &bg_smooth, Some(&id))
                            });
                            push_event(&bg_events, "showWindow", Json::Null);
                            if let Some(data) = h {
                                push_event(&bg_events, "hydrate", data);
                            }
                        }
                        WidgetEvent::ToggleLock { id } => {
                            let h = bg_core.lock().ok().and_then(|mut c| {
                                if let Some(w) = c.state.widgets.iter_mut().find(|w| w.id == id) {
                                    w.locked = !w.locked;
                                    c.save_if_live();
                                    c.sync_desktop();
                                    return Some(build_hydrate_snapshot(
                                        &c, &bg_peco, &bg_smooth, None,
                                    ));
                                }
                                None
                            });
                            if let Some(data) = h {
                                push_event(&bg_events, "hydrate", data);
                            }
                        }
                        WidgetEvent::HideWidget { id } => {
                            let h = bg_core.lock().ok().and_then(|mut c| {
                                if let Some(w) = c.state.widgets.iter_mut().find(|w| w.id == id) {
                                    w.enabled = false;
                                    c.save_if_live();
                                    c.sync_desktop();
                                    return Some(build_hydrate_snapshot(
                                        &c, &bg_peco, &bg_smooth, None,
                                    ));
                                }
                                None
                            });
                            if let Some(data) = h {
                                push_event(&bg_events, "hydrate", data);
                            }
                        }
                    }
                }

                // 1s telemetry sampling
                if last_telemetry.elapsed() >= Duration::from_secs(1) {
                    last_telemetry = Instant::now();
                    let payload = bg_core.lock().ok().map(|mut c| {
                        let c = &mut *c;
                        let drive = c
                            .state
                            .widgets
                            .iter()
                            .find(|w| w.kind == WidgetKind::Storage)
                            .map(|w| w.config_str("drive", "C:"))
                            .unwrap_or("C:");
                        let snap = c.sampler.sample(drive, &c.state.widgets);
                        c.telemetry = snap.clone();
                        if !c.check_ui {
                            let _ = c.widgets_tx.send(WidgetCommand::Tick(snap.clone()));
                        }
                        snap.to_json(c.state.language.is_ar())
                    });
                    if let Some(p) = payload {
                        push_event(&bg_events, "telemetry", p);
                    }
                }

                // PecoFence lifecycle & inline child HWND layout over the Java JFrame
                let snap = bg_core.lock().ok().map(|c| {
                    (
                        c.peco_slot,
                        c.state.active_tab == "pecofence",
                        c.modal_open,
                        c.minimized,
                        c.state.theme,
                        c.state.language,
                        c.state.accent_color.clone(),
                        c.state.neon_intensity,
                        c.state.motion_mode.is_reduced(),
                    )
                });
                if let Some((
                    slot,
                    on_peco_tab,
                    modal_open,
                    minimized,
                    theme_mode,
                    lang,
                    accent,
                    glow,
                    reduce_motion,
                )) = snap
                {
                    let must_hide = !on_peco_tab || modal_open || minimized;
                    if must_hide || last_peco_poll.elapsed() >= Duration::from_millis(100) {
                        last_peco_poll = Instant::now();
                        let main_hwnd_opt = pecofence_host::find_own_main_hwnd();
                        if let Some(main_hwnd) = main_hwnd_opt {
                            let raw_h = main_hwnd.0 as isize;
                            if raw_h != clipped_hwnd {
                                pecofence_host::ensure_clip_children(main_hwnd);
                                clipped_hwnd = raw_h;
                            }
                        }

                        let peco_update = bg_peco.lock().ok().map(|mut p| {
                            let activated = p.maybe_activate_after_ready(lang.is_ar());
                            let attached = if let Some(main_hwnd) = main_hwnd_opt {
                                p.poll_and_layout(
                                    main_hwnd,
                                    slot,
                                    on_peco_tab,
                                    modal_open,
                                    minimized,
                                    theme_mode,
                                    lang,
                                    &accent,
                                    glow,
                                    reduce_motion,
                                )
                            } else {
                                p.hide_inline();
                                false
                            };
                            let pj = build_peco_json(&mut p, attached);
                            let s = pj.to_json_string();
                            (activated, attached, pj, s)
                        });
                        if let Some((activated, attached, pj, s)) = peco_update {
                            if let Ok(mut c) = bg_core.lock() {
                                c.inline_attached = attached;
                            }
                            if activated || s != last_peco_json {
                                last_peco_json = s;
                                push_event(&bg_events, "peco", pj);
                            }
                        }
                    }
                }

                // Smooth status polling (250ms)
                if last_smooth_poll.elapsed() >= Duration::from_millis(250) {
                    last_smooth_poll = Instant::now();
                    let smooth_update = bg_smooth.lock().ok().map(|s| {
                        let j = s.status(os_build).to_json();
                        let str_repr = j.to_json_string();
                        (j, str_repr)
                    });
                    if let Some((sj, str_repr)) = smooth_update {
                        if str_repr != last_smooth_json {
                            last_smooth_json = str_repr;
                            push_event(&bg_events, "smooth", sj);
                        }
                    }
                }

                std::thread::sleep(Duration::from_millis(25));
            }

            // Destroy inline_host & stop PecoFence cleanly on the exact thread that owns it.
            if let Ok(mut p) = bg_peco.lock() {
                p.stop_for_exit();
            }
            }));
            if let Err(panic_info) = bg_res {
                let detail = if let Some(s) = panic_info.downcast_ref::<&str>() {
                    (*s).to_string()
                } else if let Some(s) = panic_info.downcast_ref::<String>() {
                    s.clone()
                } else {
                    "unknown panic payload".to_string()
                };
                log_stage(&bg_log, &format!("[bg_thread_panic] {detail}"));
            }
        });

        let jvm_path = app_dir
            .join("JavaRuntime")
            .join("bin")
            .join("server")
            .join("jvm.dll");
        let jar_path = app_dir.join("OuzenUI.jar");

        let mut launch_obj = Json::object();
        launch_obj.set("appVersion", Json::String(ouzen_core::APP_VERSION.to_string()));
        launch_obj.set("githubRepo", Json::String(ouzen_core::GITHUB_REPO.to_string()));
        launch_obj.set("appDir", Json::String(app_dir.to_string_lossy().to_string()));
        launch_obj.set("dataDir", Json::String(data_dir.to_string_lossy().to_string()));
        launch_obj.set("checkUi", Json::Bool(check_ui));
        launch_obj.set("checkLang", Json::String(check_lang));
        launch_obj.set(
            "checkOut",
            Json::String(
                check_out
                    .as_ref()
                    .map(|p| p.to_string_lossy().to_string())
                    .unwrap_or_default(),
            ),
        );
        launch_obj.set("startMinimized", Json::Bool(start_minimized && !check_ui));
        launch_obj.set("updateApiUrl", Json::String(update_api_url));

        let inv_core = Arc::clone(&core);
        let inv_peco = Arc::clone(&peco);
        let inv_smooth = Arc::clone(&smooth);
        let inv_events = Arc::clone(&events);
        let poll_events_ref = Arc::clone(&events);

        log_stage(
            &launcher_log,
            &format!(
                "[jvm_launch] jvm={} (exists={}) jar={} (exists={})",
                jvm_path.display(),
                jvm_path.is_file(),
                jar_path.display(),
                jar_path.is_file()
            ),
        );

        let jni_res = jni_host::run_java_ui_ex(
            &jvm_path,
            &jar_path,
            "com/ouzen/ui/OuzenApp",
            &launch_obj.to_json_string(),
            Box::new(move |req| handle_invoke(req, &inv_core, &inv_peco, &inv_smooth, &inv_events)),
            Box::new(move || drain_events(&poll_events_ref)),
            false,
        );

        // Clean shutdown (bg_handle owns inline_host and stops PecoFence before exiting)
        exit_flag.store(true, Ordering::Relaxed);
        let _ = bg_handle.join();
        let _ = widgets_tx.send(WidgetCommand::Shutdown);
        if wake_event_raw != 0 {
            unsafe {
                let _ = CloseHandle(HANDLE(wake_event_raw as *mut c_void));
            }
        }
        if let Some(h) = instance_mutex {
            unsafe {
                let _ = CloseHandle(h);
            }
        }
        if let Err(err) = jni_res {
            log_stage(&launcher_log, &format!("[jvm_error] {err}"));
            if !check_ui {
                let msg = if !jvm_path.is_file() || !jar_path.is_file() {
                    format!(
                        "تعذّر تشغيل أوزن ديسكتوب لأن ملفات التشغيل المدمجة غير مكتملة (JavaRuntime أو OuzenUI.jar).\nإذا فتحت البرنامج من داخل ملف ZIP مباشرة، يرجى استخراج جميع الملفات أولاً أو استخدام المثبّت OuzenDesktop-{}-x64-Setup.exe.\n\nOuzen Desktop could not start because bundled runtime files are missing (JavaRuntime or OuzenUI.jar).\nIf launched inside an unextracted ZIP, please extract all files first or run OuzenDesktop-{}-x64-Setup.exe.\n\nLog: {}",
                        ouzen_core::APP_VERSION,
                        ouzen_core::APP_VERSION,
                        launcher_log.display()
                    )
                } else {
                    format!(
                        "حدث خطأ أثناء تشغيل أوزن ديسكتوب:\n{err}\n\nAn error occurred while starting Ouzen Desktop:\n{err}\n\nLog: {}",
                        launcher_log.display()
                    )
                };
                show_error_dialog("Ouzen Desktop — Startup Error", &msg);
            }
            std::process::exit(1);
        }
        log_stage(&launcher_log, "[jvm_exit] ok");
        // Exit immediately without waiting on JDK AWT/HttpClient non-daemon shutdown hooks.
        std::process::exit(0);
    }

    fn handle_invoke(
        raw: &str,
        core_arc: &Arc<Mutex<AppCore>>,
        peco_arc: &Arc<Mutex<PecoFenceHost>>,
        smooth_arc: &Arc<Mutex<SmoothHost>>,
        events_arc: &Arc<Mutex<VecDeque<String>>>,
    ) -> String {
        let Ok(msg) = json::parse(raw) else {
            return err_json("Invalid JSON request");
        };
        let msg_type = msg.get_str("type").unwrap_or("");

        match msg_type {
            "hydrate" => {
                let c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                ok_data(build_hydrate_snapshot(&c, peco_arc, smooth_arc, None))
            }
            "modalState" => {
                let open = msg.get_bool("open").unwrap_or(false);
                if let Ok(mut c) = core_arc.lock() {
                    c.modal_open = open;
                }
                ok_empty()
            }
            "windowMinimized" => {
                let m = msg.get_bool("minimized").unwrap_or(false);
                if let Ok(mut c) = core_arc.lock() {
                    c.minimized = m;
                }
                ok_empty()
            }
            "setTab" => {
                let tab = msg.get_str("tab").unwrap_or("");
                if !ALLOWED_TABS.contains(&tab) {
                    return err_json("Unknown tab");
                }
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    c.state.active_tab = tab.to_string();
                    c.save_if_live();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "toggleTheme" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    c.state.theme = if c.state.theme.is_light() {
                        ThemeMode::Dark
                    } else {
                        ThemeMode::Light
                    };
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "toggleLanguage" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    c.state.language = if c.state.language.is_ar() {
                        Language::En
                    } else {
                        Language::Ar
                    };
                    let ar = c.state.language.is_ar();
                    for w in &mut c.state.widgets {
                        w.title = w.kind.title(ar).to_string();
                    }
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "toggleStartup" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let target = !c.state.start_with_windows;
                    if c.check_ui || set_windows_startup(target).is_ok() {
                        c.state.start_with_windows = target;
                        c.save_if_live();
                    }
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "toggleWidgetsVisible" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    c.state.widgets_visible = !c.state.widgets_visible;
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "setAppearance" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    if let Some(acc) = msg.get_str("accentColor") {
                        if theme::valid_hex_color(acc) {
                            c.state.accent_color = acc.to_ascii_uppercase();
                        }
                    }
                    if let Some(n) = msg.get_u32("neonIntensity") {
                        c.state.neon_intensity = n.min(100);
                    }
                    if let Some(m) = msg.get_str("motionMode") {
                        c.state.motion_mode = MotionMode::from_str(m);
                    }
                    if let Some(t) = msg.get_str("theme") {
                        c.state.theme = ThemeMode::from_str(t);
                    }
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "setBehavior" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    if let Some(l) = msg.get_str("language") {
                        let new_lang = Language::from_str(l);
                        if new_lang != c.state.language {
                            c.state.language = new_lang;
                            let ar = new_lang.is_ar();
                            for w in &mut c.state.widgets {
                                w.title = w.kind.title(ar).to_string();
                            }
                        }
                    }
                    if let Some(sw) = msg.get_bool("startWithWindows") {
                        if c.check_ui || set_windows_startup(sw).is_ok() {
                            c.state.start_with_windows = sw;
                        }
                    }
                    if let Some(ct) = msg.get_bool("closeToTray") {
                        c.state.close_to_tray = ct;
                    }
                    if let Some(sg) = msg.get_i32("snapGrid") {
                        c.state.snap_grid = state::sanitize_snap_grid(sg);
                    }
                    if let Some(wv) = msg.get_bool("widgetsVisible") {
                        c.state.widgets_visible = wv;
                    }
                    if let Some(acu) = msg.get_bool("autoCheckUpdates") {
                        c.state.auto_check_updates = acu;
                    }
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "resetDefaults" => {
                let (h, toast) = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let lang = c.state.language;
                    let tab = c.state.active_tab.clone();
                    let prev = c.state.widgets.clone();
                    c.undo.push(prev);
                    let mut fresh = AppState::default();
                    fresh.language = lang;
                    fresh.active_tab = tab;
                    fresh.widgets = widgets::default_widgets(lang.is_ar());
                    let wa = c.work_area;
                    for w in &mut fresh.widgets {
                        widgets::clamp_to_work_area(w, wa);
                    }
                    c.state = fresh;
                    let ws = c.state.widgets.clone();
                    c.telemetry.update_prayer_from_widgets(&ws);
                    c.save_if_live();
                    c.sync_desktop();
                    let msg_t = if lang.is_ar() {
                        "تمت استعادة الإعدادات الافتراضية."
                    } else {
                        "Defaults restored."
                    };
                    (build_hydrate_snapshot(&c, peco_arc, smooth_arc, None), msg_t)
                };
                push_toast(events_arc, toast);
                ok_data(h)
            }
            "addWidget" => {
                let Some(code) = msg.get_str("kind").and_then(WidgetKind::from_code) else {
                    return err_json("Invalid widget kind");
                };
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let prev = c.state.widgets.clone();
                    c.undo.push(prev);
                    let (dw, dh) = code.default_size();
                    let (x, y) =
                        widgets::next_non_overlapping_pos(&c.state.widgets, dw, dh, c.work_area);
                    let id = format!(
                        "w-{}-{}",
                        code.code(),
                        NEXT_ID.fetch_add(1, Ordering::Relaxed)
                    );
                    let w = WidgetInstance::new(&id, code, x, y, c.state.language.is_ar());
                    c.state.widgets.push(w);
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, Some(&id))
                };
                ok_data(h)
            }
            "updateWidget" | "applyWidget" => {
                let Some(mut incoming) = msg.get("widget").and_then(WidgetInstance::from_json) else {
                    return err_json("Invalid widget payload");
                };
                let push_undo =
                    msg.get_bool("pushUndo").unwrap_or(false) || msg_type == "applyWidget";
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    widgets::clamp_to_work_area(&mut incoming, c.work_area);
                    if push_undo {
                        let prev = c.state.widgets.clone();
                        c.undo.push(prev);
                    }
                    let id = incoming.id.clone();
                    if let Some(slot) = c.state.widgets.iter_mut().find(|x| x.id == id) {
                        *slot = incoming;
                    }
                    let ws = c.state.widgets.clone();
                    c.telemetry.update_prayer_from_widgets(&ws);
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "centerWidget" => {
                let Some(id) = msg.get_str("id") else {
                    return err_json("Missing widget id");
                };
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let prev = c.state.widgets.clone();
                    c.undo.push(prev);
                    let wa = c.work_area;
                    if let Some(w) = c.state.widgets.iter_mut().find(|w| w.id == id) {
                        widgets::center_widget(w, wa);
                    }
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "deleteWidget" => {
                let Some(id) = msg.get_str("id") else {
                    return err_json("Missing widget id");
                };
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let prev = c.state.widgets.clone();
                    c.undo.push(prev);
                    c.state.widgets.retain(|w| w.id != id);
                    c.save_if_live();
                    c.sync_desktop();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "undo" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let cur = c.state.widgets.clone();
                    if let Some(prev) = c.undo.undo(cur) {
                        c.state.widgets = prev;
                        c.save_if_live();
                        c.sync_desktop();
                    }
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "redo" => {
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let cur = c.state.widgets.clone();
                    if let Some(next) = c.undo.redo(cur) {
                        c.state.widgets = next;
                        c.save_if_live();
                        c.sync_desktop();
                    }
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "setPecoStartup" => {
                let enabled = msg.get_bool("enabled").unwrap_or(false);
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    c.state.pecofence_startup = enabled;
                    c.save_if_live();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "pecoRefresh" => {
                let attached = core_arc.lock().map(|c| c.inline_attached).unwrap_or(false);
                let pj = peco_arc
                    .lock()
                    .map(|mut p| build_peco_json(&mut p, attached))
                    .unwrap_or_else(|_| Json::object());
                ok_data(pj)
            }
            "pecoStart" => {
                let (lang, attached) = core_arc
                    .lock()
                    .map(|c| (c.state.language, c.inline_attached))
                    .unwrap_or((Language::Ar, false));
                let res = peco_arc.lock().unwrap_or_else(|e| e.into_inner()).start(lang);
                let toast = match &res {
                    Ok(()) => {
                        if lang.is_ar() {
                            "جارٍ تشغيل محرك بيكو فنس...".to_string()
                        } else {
                            "Starting PecoFence engine...".to_string()
                        }
                    }
                    Err(e) => e.clone(),
                };
                push_toast(events_arc, &toast);
                let pj = build_peco_json(&mut peco_arc.lock().unwrap_or_else(|e| e.into_inner()), attached);
                match res {
                    Ok(()) => ok_data(pj),
                    Err(e) => err_json(&e),
                }
            }
            "pecoStop" => {
                let attached = core_arc.lock().map(|c| c.inline_attached).unwrap_or(false);
                let pj = {
                    let mut p = peco_arc.lock().unwrap_or_else(|e| e.into_inner());
                    p.request_stop();
                    build_peco_json(&mut p, attached)
                };
                ok_data(pj)
            }
            "pecoRestore" => {
                let (ar, attached) = core_arc
                    .lock()
                    .map(|c| (c.state.language.is_ar(), c.inline_attached))
                    .unwrap_or((true, false));
                let mut p = peco_arc.lock().unwrap_or_else(|e| e.into_inner());
                match p.restore_activation_layout(ar) {
                    Ok(m) | Err(m) => push_toast(events_arc, &m),
                }
                let pj = build_peco_json(&mut p, attached);
                ok_data(pj)
            }
            "pecoBounds" => {
                if let Ok(mut c) = core_arc.lock() {
                    c.peco_slot = SlotBounds {
                        visible: msg.get_bool("visible").unwrap_or(false),
                        x: msg.get_i32("x").unwrap_or(0),
                        y: msg.get_i32("y").unwrap_or(0),
                        width: msg.get_i32("width").unwrap_or(0),
                        height: msg.get_i32("height").unwrap_or(0),
                    };
                }
                ok_empty()
            }
            "smoothSetEnabled" => {
                let enable = msg.get_bool("enabled").unwrap_or(false);
                let (safe_mode, ar, os_build) = core_arc
                    .lock()
                    .map(|c| (c.state.smooth_safe_mode, c.state.language.is_ar(), c.os_build))
                    .unwrap_or((true, true, 0));
                let req_safe = msg.get_bool("safeMode").unwrap_or(safe_mode);
                let (res, sj) = {
                    let mut s = smooth_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let r = s.set_enabled(enable, req_safe, ar);
                    (r, s.status(os_build).to_json())
                };
                match &res {
                    Ok(m) | Err(m) => push_toast(events_arc, m),
                }
                push_event(events_arc, "smooth", sj.clone());
                match res {
                    Ok(_) => ok_data(sj),
                    Err(e) => err_json(&e),
                }
            }
            "smoothSetSafeMode" => {
                let safe = msg.get_bool("safeMode").unwrap_or(true);
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    c.state.smooth_safe_mode = safe;
                    c.save_if_live();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "smoothSetStartup" => {
                let enabled = msg.get_bool("enabled").unwrap_or(false);
                let h = {
                    let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    c.state.smooth_startup = enabled;
                    c.save_if_live();
                    build_hydrate_snapshot(&c, peco_arc, smooth_arc, None)
                };
                ok_data(h)
            }
            "smoothRefresh" => {
                let os_build = core_arc.lock().map(|c| c.os_build).unwrap_or(0);
                let s = smooth_arc.lock().unwrap_or_else(|e| e.into_inner());
                let mut out = Json::object();
                out.set("status", s.status(os_build).to_json());
                out.set("config", s.get_config());
                ok_data(out)
            }
            "smoothRestore" => {
                let (ar, os_build) = core_arc
                    .lock()
                    .map(|c| (c.state.language.is_ar(), c.os_build))
                    .unwrap_or((true, 0));
                let mut s = smooth_arc.lock().unwrap_or_else(|e| e.into_inner());
                match s.restore_taskbar(ar) {
                    Ok(m) | Err(m) => push_toast(events_arc, &m),
                }
                let sj = s.status(os_build).to_json();
                push_event(events_arc, "smooth", sj.clone());
                ok_data(sj)
            }
            "smoothGetConfig" => {
                let cfg = smooth_arc.lock().unwrap_or_else(|e| e.into_inner()).get_config();
                ok_data(cfg)
            }
            "smoothSaveConfig" => {
                let (ar, os_build) = core_arc
                    .lock()
                    .map(|c| (c.state.language.is_ar(), c.os_build))
                    .unwrap_or((true, 0));
                let cfg = msg.get("config").cloned().unwrap_or_else(Json::object);
                let (res, sj) = {
                    let mut s = smooth_arc.lock().unwrap_or_else(|e| e.into_inner());
                    let r = s.apply_config_and_reload(&cfg, ar);
                    (r, s.status(os_build).to_json())
                };
                push_event(events_arc, "smooth", sj);
                match res {
                    Ok(saved) => {
                        push_toast(
                            events_arc,
                            if ar {
                                "تم حفظ إعدادات Smooth وتطبيقها بنجاح."
                            } else {
                                "Smooth configuration saved and applied."
                            },
                        );
                        ok_data(saved)
                    }
                    Err(e) => {
                        push_toast(events_arc, &e);
                        err_json(&e)
                    }
                }
            }
            "diagnostics" => {
                let (app_dir, data_dir, local_app_dir) = {
                    let c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    (c.app_dir.clone(), c.data_dir.clone(), c.local_app_dir.clone())
                };
                ok_data(diagnostics::collect(&app_dir, &data_dir, &local_app_dir))
            }
            "backupCreate" => {
                let (data_dir, state_json, ar) = {
                    let c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    (c.data_dir.clone(), c.state.to_json(), c.state.language.is_ar())
                };
                match backup::create_backup(&data_dir, &state_json) {
                    Ok(meta) => {
                        let name = meta.get_str("name").unwrap_or("backup");
                        push_toast(
                            events_arc,
                            &if ar {
                                format!("تم إنشاء نسخة احتياطية: {name}")
                            } else {
                                format!("Backup created: {name}")
                            },
                        );
                        let mut out = Json::object();
                        out.set("created", meta);
                        out.set("backups", Json::Array(backup::list_backups(&data_dir)));
                        ok_data(out)
                    }
                    Err(e) => err_json(&e),
                }
            }
            "backupList" => {
                let data_dir = core_arc.lock().unwrap_or_else(|e| e.into_inner()).data_dir.clone();
                let mut out = Json::object();
                out.set("backups", Json::Array(backup::list_backups(&data_dir)));
                ok_data(out)
            }
            "backupRestore" => {
                let Some(name) = msg.get_str("name") else {
                    return err_json("Missing backup name");
                };
                let data_dir = core_arc.lock().unwrap_or_else(|e| e.into_inner()).data_dir.clone();
                match backup::restore_backup(&data_dir, name) {
                    Ok(st_json) => {
                        let (h, ar) = {
                            let mut c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                            let prev = c.state.widgets.clone();
                            c.undo.push(prev);
                            let mut restored = AppState::from_json(&st_json);
                            let wa = c.work_area;
                            for w in &mut restored.widgets {
                                widgets::clamp_to_work_area(w, wa);
                            }
                            restored.active_tab = "settings".into();
                            let ar = restored.language.is_ar();
                            c.state = restored;
                            let ws = c.state.widgets.clone();
                            c.telemetry.update_prayer_from_widgets(&ws);
                            c.save_if_live();
                            c.sync_desktop();
                            (build_hydrate_snapshot(&c, peco_arc, smooth_arc, None), ar)
                        };
                        push_toast(
                            events_arc,
                            if ar {
                                "تمت استعادة النسخة الاحتياطية بنجاح."
                            } else {
                                "Backup restored successfully."
                            },
                        );
                        ok_data(h)
                    }
                    Err(e) => err_json(&e),
                }
            }
            "parseUpdateRelease" => {
                let body = msg.get_str("body").unwrap_or("");
                let cur = msg
                    .get_str("currentVersion")
                    .unwrap_or(ouzen_core::APP_VERSION);
                match update::parse_github_release_json(cur, body) {
                    Ok(info) => ok_data(info.to_json()),
                    Err(e) => err_json(&e),
                }
            }
            "parseSha256Sums" => {
                let text = msg.get_str("text").unwrap_or("");
                let file = msg.get_str("filename").unwrap_or("");
                match update::parse_sha256sums(text, file) {
                    Some(hash) => {
                        let mut out = Json::object();
                        out.set("sha256", Json::String(hash));
                        ok_data(out)
                    }
                    None => err_json("Checksum entry not found"),
                }
            }
            "launchInstaller" => {
                let Some(path_str) = msg.get_str("path") else {
                    return err_json("Missing installer path");
                };
                let (updates_dir, app_dir) = {
                    let c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    (c.data_dir.join("updates"), c.app_dir.clone())
                };
                let candidate = PathBuf::from(path_str);
                let canon_updates = fs::canonicalize(&updates_dir).ok();
                let canon_file = fs::canonicalize(&candidate).ok();
                let allowed = match (canon_updates, canon_file) {
                    (Some(u), Some(f)) => {
                        f.starts_with(&u)
                            && f.is_file()
                            && f.extension()
                                .and_then(|e| e.to_str())
                                .map(|e| e.eq_ignore_ascii_case("exe"))
                                .unwrap_or(false)
                    }
                    _ => false,
                };
                if !allowed {
                    return err_json("Installer path must be an .exe inside Ouzen updates directory");
                }
                let dir_arg = format!("--dir={}", app_dir.to_string_lossy());
                match Command::new(&candidate)
                    .args(["--upgrade", "--silent", &dir_arg])
                    .creation_flags(CREATE_NO_WINDOW)
                    .spawn()
                {
                    Ok(_) => {
                        push_event(events_arc, "exit", Json::Null);
                        ok_empty()
                    }
                    Err(e) => err_json(&format!("Failed to launch installer: {e}")),
                }
            }
            "openDataFolder" => {
                let data_dir = core_arc.lock().unwrap_or_else(|e| e.into_inner()).data_dir.clone();
                open_folder(&data_dir);
                ok_empty()
            }
            "openPecoLogFolder" => {
                let log_dir = peco_arc.lock().unwrap_or_else(|e| e.into_inner()).log_dir();
                open_folder(&log_dir);
                ok_empty()
            }
            "openUrl" => {
                let url = msg.get_str("url").unwrap_or("");
                if url.starts_with("https://") || url.starts_with("http://") {
                    open_url(url);
                    ok_empty()
                } else {
                    err_json("Unsupported URL scheme")
                }
            }
            "pecoLogTail" => {
                let log_path = peco_arc.lock().unwrap_or_else(|e| e.into_inner()).log_dir().join("pecofence.log");
                let mut out = Json::object();
                out.set("tail", Json::String(tail_file(&log_path, 30)));
                ok_data(out)
            }
            "captureWindow" => {
                let (check_ui, check_out, data_dir) = {
                    let c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    (c.check_ui, c.check_out.clone(), c.data_dir.clone())
                };
                if !check_ui {
                    return err_json("captureWindow is only enabled during CI verification");
                }
                let name = msg.get_str("name").unwrap_or("");
                if name.is_empty()
                    || !name.ends_with(".png")
                    || name.contains("..")
                    || name.contains('/')
                    || name.contains('\\')
                {
                    return err_json("Invalid screenshot filename");
                }
                let out_dir = check_out.unwrap_or_else(|| data_dir.join("screens"));
                let screen_bitblt = msg.get_bool("screenBitBlt").unwrap_or(false);
                let Some(hwnd) = pecofence_host::find_own_main_hwnd() else {
                    return err_json("Main JFrame HWND not found");
                };
                match capture::capture_window_png_mode(hwnd, &out_dir.join(name), screen_bitblt) {
                    Ok((w, h, sd)) => {
                        let mut out = Json::object();
                        out.set("name", Json::String(name.to_string()));
                        out.set("width", Json::Number(w as f64));
                        out.set("height", Json::Number(h as f64));
                        out.set("stddev", Json::Number(sd));
                        ok_data(out)
                    }
                    Err(e) => err_json(&e),
                }
            }
            "writeUiLog" => {
                let text = msg.get_str("text").unwrap_or("");
                let (data_dir, check_out) = {
                    let c = core_arc.lock().unwrap_or_else(|e| e.into_inner());
                    (c.data_dir.clone(), c.check_out.clone())
                };
                write_log(&data_dir.join("ui.log"), text);
                if let Some(od) = check_out {
                    write_log(&od.join("ui.log"), text);
                }
                ok_empty()
            }
            "logJavaError" => {
                let text = msg.get_str("text").unwrap_or("");
                let data_dir = core_arc.lock().unwrap_or_else(|e| e.into_inner()).data_dir.clone();
                if !text.is_empty() {
                    log_stage(&data_dir.join("launcher.log"), text);
                }
                ok_empty()
            }
            "requestExit" => {
                push_event(events_arc, "exit", Json::Null);
                ok_empty()
            }
            _ => err_json(&format!("Unknown command: {msg_type}")),
        }
    }

    fn build_hydrate_snapshot(
        c: &AppCore,
        peco_arc: &Arc<Mutex<PecoFenceHost>>,
        smooth_arc: &Arc<Mutex<SmoothHost>>,
        select_id: Option<&str>,
    ) -> Json {
        let pj = peco_arc
            .lock()
            .map(|mut p| build_peco_json(&mut p, c.inline_attached))
            .unwrap_or_else(|_| Json::object());
        let sj = smooth_arc
            .lock()
            .map(|s| s.status(c.os_build).to_json())
            .unwrap_or_else(|_| Json::object());
        c.hydrate_json(pj, sj, select_id)
    }

    fn build_peco_json(peco: &mut PecoFenceHost, inline_attached: bool) -> Json {
        let mut obj = peco.status().to_json();
        obj.set("inlineAttached", Json::Bool(inline_attached));
        obj
    }

    fn push_event(events: &Arc<Mutex<VecDeque<String>>>, name: &str, data: Json) {
        let mut obj = Json::object();
        obj.set("event", Json::String(name.to_string()));
        obj.set("data", data);
        if let Ok(mut q) = events.lock() {
            if q.len() > 256 {
                let _ = q.pop_front();
            }
            q.push_back(obj.to_json_string());
        }
    }

    fn push_toast(events: &Arc<Mutex<VecDeque<String>>>, message: &str) {
        push_event(events, "toast", Json::String(message.to_string()));
    }

    fn drain_events(events: &Arc<Mutex<VecDeque<String>>>) -> String {
        let Ok(mut q) = events.lock() else {
            return "[]".into();
        };
        if q.is_empty() {
            return "[]".into();
        }
        let mut out = String::from("[");
        let mut first = true;
        while let Some(item) = q.pop_front() {
            if !first {
                out.push(',');
            }
            first = false;
            out.push_str(&item);
        }
        out.push(']');
        out
    }

    fn ok_empty() -> String {
        r#"{"ok":true}"#.into()
    }

    fn ok_data(data: Json) -> String {
        let mut obj = Json::object();
        obj.set("ok", Json::Bool(true));
        obj.set("data", data);
        obj.to_json_string()
    }

    fn err_json(msg: &str) -> String {
        let mut obj = Json::object();
        obj.set("ok", Json::Bool(false));
        obj.set("error", Json::String(msg.to_string()));
        obj.to_json_string()
    }

    fn open_folder(path: &Path) {
        let _ = fs::create_dir_all(path);
        let _ = Command::new("explorer.exe")
            .arg(path)
            .creation_flags(CREATE_NO_WINDOW)
            .spawn();
    }

    fn open_url(url: &str) {
        let wide_op: Vec<u16> = "open\0".encode_utf16().collect();
        let wide_url: Vec<u16> = url.encode_utf16().chain(std::iter::once(0)).collect();
        unsafe {
            let _ = ShellExecuteW(
                HWND::default(),
                PCWSTR(wide_op.as_ptr()),
                PCWSTR(wide_url.as_ptr()),
                PCWSTR::null(),
                PCWSTR::null(),
                SW_SHOWNORMAL,
            );
        }
    }

    fn tail_file(path: &Path, limit: usize) -> String {
        let Ok(raw) = fs::read_to_string(path) else {
            return String::new();
        };
        let lines: Vec<&str> = raw.lines().collect();
        let start = lines.len().saturating_sub(limit);
        lines[start..].join("\n")
    }

    fn query_work_area() -> Rect {
        unsafe {
            let mut rc = RECT::default();
            if SystemParametersInfoW(
                SPI_GETWORKAREA,
                0,
                Some(&mut rc as *mut RECT as *mut c_void),
                SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0),
            )
            .is_ok()
                && rc.right > rc.left
                && rc.bottom > rc.top
            {
                return Rect {
                    x: rc.left,
                    y: rc.top,
                    width: rc.right - rc.left,
                    height: rc.bottom - rc.top,
                };
            }
        }
        Rect::default()
    }

    fn set_windows_startup(enable: bool) -> Result<(), String> {
        let exe = env::current_exe().map_err(|e| e.to_string())?;
        let value = format!("\"{}\" --startup", exe.to_string_lossy());
        unsafe {
            let mut key = HKEY::default();
            let status = RegOpenKeyExW(
                HKEY_CURRENT_USER,
                w!("Software\\Microsoft\\Windows\\CurrentVersion\\Run"),
                0,
                KEY_SET_VALUE,
                &mut key,
            );
            if status.is_err() {
                return Err("Could not open Run registry key".into());
            }
            let res = if enable {
                let wide: Vec<u16> = value.encode_utf16().chain(std::iter::once(0)).collect();
                let bytes = std::slice::from_raw_parts(wide.as_ptr() as *const u8, wide.len() * 2);
                RegSetValueExW(key, w!("OuzenDesktop"), 0, REG_SZ, Some(bytes))
                    .ok()
                    .map_err(|e| e.to_string())
            } else {
                let _ = RegDeleteValueW(key, w!("OuzenDesktop"));
                Ok(())
            };
            let _ = RegCloseKey(key);
            res
        }
    }

    fn decode_png_rgba(bytes: &[u8]) -> (Vec<u8>, u32, u32) {
        let decoder = png::Decoder::new(bytes);
        if let Ok(mut reader) = decoder.read_info() {
            let mut buf = vec![0; reader.output_buffer_size()];
            if let Ok(info) = reader.next_frame(&mut buf) {
                let w = info.width;
                let h = info.height;
                let slice = &buf[..info.buffer_size()];
                let rgba = match info.color_type {
                    png::ColorType::Rgba => slice.to_vec(),
                    png::ColorType::Rgb => slice
                        .chunks_exact(3)
                        .flat_map(|c| [c[0], c[1], c[2], 255])
                        .collect(),
                    _ => vec![255; (w * h * 4) as usize],
                };
                return (rgba, w, h);
            }
        }
        (vec![255, 89, 0, 255], 1, 1)
    }

    fn write_log(path: &Path, text: &str) {
        if let Some(parent) = path.parent() {
            let _ = fs::create_dir_all(parent);
        }
        if let Ok(mut f) = OpenOptions::new().create(true).append(true).open(path) {
            let _ = f.write_all(text.as_bytes());
        }
    }

    fn rotate_log_if_large(path: &Path, max_bytes: u64) {
        if let Ok(meta) = fs::metadata(path) {
            if meta.len() > max_bytes {
                let backup = path.with_extension("log.old");
                let _ = fs::remove_file(&backup);
                let _ = fs::rename(path, &backup);
            }
        }
    }

    fn log_stage(path: &Path, msg: &str) {
        let secs = std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map(|d| d.as_secs())
            .unwrap_or(0);
        write_log(path, &format!("[{secs}] {msg}\n"));
    }

    fn show_error_dialog(title: &str, text: &str) {
        let title_w: Vec<u16> = title.encode_utf16().chain(std::iter::once(0)).collect();
        let text_w: Vec<u16> = text.encode_utf16().chain(std::iter::once(0)).collect();
        unsafe {
            let _ = MessageBoxW(
                HWND::default(),
                PCWSTR(text_w.as_ptr()),
                PCWSTR(title_w.as_ptr()),
                MESSAGEBOX_STYLE(MB_OK.0 | MB_ICONERROR.0),
            );
        }
    }

    fn install_panic_hook() {
        std::panic::set_hook(Box::new(|info| {
            let payload = if let Some(s) = info.payload().downcast_ref::<&str>() {
                (*s).to_string()
            } else if let Some(s) = info.payload().downcast_ref::<String>() {
                s.clone()
            } else {
                "unknown panic".to_string()
            };
            let loc = info
                .location()
                .map(|l| format!("{}:{}:{}", l.file(), l.line(), l.column()))
                .unwrap_or_else(|| "unknown location".to_string());
            let line = format!("[PANIC] {payload} @ {loc}");
            if let Some(p) = LOG_PATH_GLOBAL.get() {
                log_stage(p, &line);
            }
            if !IS_CHECK_UI.load(Ordering::Relaxed) {
                let log_hint = LOG_PATH_GLOBAL
                    .get()
                    .map(|p| p.display().to_string())
                    .unwrap_or_else(|| "%LOCALAPPDATA%\\OuzenDesktop\\launcher.log".to_string());
                show_error_dialog(
                    "Ouzen Desktop — Fatal Error",
                    &format!(
                        "حدث خطأ غير متوقع في أوزن ديسكتوب:\n{payload}\n({loc})\n\nUnexpected fatal error:\n{payload}\n({loc})\n\nLog: {log_hint}"
                    ),
                );
            }
        }));
    }

    fn downsample_rgba(src: &[u8], src_w: u32, src_h: u32, dst_w: u32, dst_h: u32) -> (Vec<u8>, u32, u32) {
        if src_w == 0 || src_h == 0 || dst_w == 0 || dst_h == 0 || src.len() < (src_w * src_h * 4) as usize {
            return (src.to_vec(), src_w.max(1), src_h.max(1));
        }
        let mut out = vec![0u8; (dst_w * dst_h * 4) as usize];
        for dy in 0..dst_h {
            let y0 = (dy * src_h) / dst_h;
            let y1 = (((dy + 1) * src_h) / dst_h).max(y0 + 1).min(src_h);
            for dx in 0..dst_w {
                let x0 = (dx * src_w) / dst_w;
                let x1 = (((dx + 1) * src_w) / dst_w).max(x0 + 1).min(src_w);
                let mut sr = 0u64;
                let mut sg = 0u64;
                let mut sb = 0u64;
                let mut sa = 0u64;
                let mut cnt = 0u64;
                for sy in y0..y1 {
                    for sx in x0..x1 {
                        let i = ((sy * src_w + sx) * 4) as usize;
                        sr += src[i] as u64;
                        sg += src[i + 1] as u64;
                        sb += src[i + 2] as u64;
                        sa += src[i + 3] as u64;
                        cnt += 1;
                    }
                }
                let oi = ((dy * dst_w + dx) * 4) as usize;
                let c = cnt.max(1);
                out[oi] = (sr / c) as u8;
                out[oi + 1] = (sg / c) as u8;
                out[oi + 2] = (sb / c) as u8;
                out[oi + 3] = (sa / c) as u8;
            }
        }
        (out, dst_w, dst_h)
    }
}
