#![cfg_attr(all(windows, not(debug_assertions)), windows_subsystem = "windows")]

mod capture;
mod desktop_widgets;
mod pecofence_host;
mod python_bridge;
mod smooth_host;
mod telemetry;

#[cfg(not(windows))]
fn main() {
    eprintln!("Ouzen Desktop v{} targets Windows x64.", ouzen_core::APP_VERSION);
}

#[cfg(windows)]
fn main() {
    win_app::run();
}

#[cfg(windows)]
mod win_app {
    use crate::capture;
    use crate::desktop_widgets::{DesktopWidgetsController, WidgetCommand, WidgetEvent};
    use crate::pecofence_host::{PecoFenceHost, SlotBounds};
    use crate::python_bridge::PythonBridge;
    use crate::smooth_host::SmoothHost;
    use crate::telemetry::{self, TelemetrySampler, TelemetrySnapshot};
    use ouzen_core::json::{self, Json};
    use ouzen_core::state::{self, AppState, ALLOWED_TABS};
    use ouzen_core::theme::{self, Language, MotionMode, ThemeMode};
    use ouzen_core::widgets::{self, Rect, UndoStack, WidgetInstance, WidgetKind};
    use std::borrow::Cow;
    use std::env;
    use std::ffi::c_void;
    use std::fs::{self, OpenOptions};
    use std::io::Write;
    use std::os::windows::process::CommandExt;
    use std::path::{Path, PathBuf};
    use std::process::Command;
    use std::sync::atomic::{AtomicU64, Ordering};
    use std::time::{Duration, Instant};
    use tao::dpi::LogicalSize;
    use tao::event::{Event, StartCause, WindowEvent};
    use tao::event_loop::{ControlFlow, EventLoopBuilder};
    use tao::platform::windows::WindowExtWindows;
    use tao::window::{Icon as WindowIcon, WindowBuilder};
    use tray_icon::menu::{Menu, MenuEvent, MenuItem, PredefinedMenuItem};
    use tray_icon::{Icon as TrayIconImg, MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent};
    use windows::core::{w, PCWSTR};
    use windows::Win32::Foundation::{CloseHandle, GetLastError, ERROR_ALREADY_EXISTS, HWND, RECT};
    use windows::Win32::System::Registry::{
        RegCloseKey, RegDeleteValueW, RegOpenKeyExW, RegSetValueExW, HKEY, HKEY_CURRENT_USER,
        KEY_SET_VALUE, REG_SZ,
    };
    use windows::Win32::System::Threading::CreateMutexW;
    use windows::Win32::UI::WindowsAndMessaging::{
        FindWindowW, SetForegroundWindow, ShowWindow, SystemParametersInfoW, SPI_GETWORKAREA,
        SW_RESTORE, SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS,
    };
    use wry::http::{Response, StatusCode};
    use wry::WebViewBuilder;

    const UI_HTML: &[u8] = include_bytes!("../ui/index.html");
    const UI_CSS: &[u8] = include_bytes!("../ui/styles.css");
    const UI_JS: &[u8] = include_bytes!("../ui/app.js");
    const ASSET_LOGO: &[u8] = include_bytes!("../../../Assets/Ouzen.png");
    const FONT_REGULAR: &[u8] = include_bytes!("../../../Assets/Fonts/Harmattan-Regular.ttf");
    const FONT_BOLD: &[u8] = include_bytes!("../../../Assets/Fonts/Harmattan-Bold.ttf");
    const CREATE_NO_WINDOW: u32 = 0x0800_0000;

    static NEXT_ID: AtomicU64 = AtomicU64::new(1);

    enum UserEvent {
        Ipc(String),
        Tick,
    }

    pub fn run() {
        let args: Vec<String> = env::args().collect();
        let start_minimized = args.iter().any(|a| a == "--startup");
        let check_ui = env::var("OUZEN_CHECK_UI").as_deref() == Ok("1")
            && env::var("GITHUB_ACTIONS").as_deref() == Ok("true")
            && env::var("RUNNER_ENVIRONMENT").as_deref() == Ok("github-hosted");
        let check_lang = env::var("OUZEN_CHECK_LANG").unwrap_or_else(|_| "ar".into());
        let check_out = env::var("OUZEN_CHECK_OUT").ok().map(PathBuf::from);

        // Single-instance guard with wake-existing-window support
        let instance_mutex = if !check_ui {
            unsafe {
                let h = CreateMutexW(None, false, w!("Local\\OuzenDesktop.Rust.3")).ok();
                if GetLastError() == ERROR_ALREADY_EXISTS {
                    if let Ok(existing) = FindWindowW(PCWSTR::null(), w!("Ouzen Desktop")) {
                        if !existing.0.is_null() {
                            let _ = ShowWindow(existing, SW_RESTORE);
                            let _ = SetForegroundWindow(existing);
                        }
                    }
                    if let Some(handle) = h {
                        let _ = CloseHandle(handle);
                    }
                    return;
                }
                h
            }
        } else {
            None
        };

        let live_data_dir = local_data_dir();
        let data_dir = if check_ui {
            check_out
                .as_ref()
                .map(|d| d.join("test-data"))
                .unwrap_or_else(|| live_data_dir.join("check-data"))
        } else {
            live_data_dir
        };
        let state_path = data_dir.join("state.json");
        let mut state = if check_ui {
            let mut s = AppState::default();
            s.language = Language::from_str(&check_lang);
            s.theme = ThemeMode::Dark;
            s.active_tab = "widgets".into();
            s.widgets = widgets::default_widgets(s.language.is_ar());
            s
        } else {
            AppState::load_or_default(&state_path)
        };
        let mut undo: UndoStack<Vec<WidgetInstance>> = UndoStack::new(40);
        let work_area = query_work_area();
        for w in &mut state.widgets {
            widgets::clamp_to_work_area(w, work_area);
        }

        let os_build = telemetry::os_build_number();
        let mut sampler = TelemetrySampler::new();
        let mut telemetry = sampler.sample("C:", &state.widgets);

        let widgets_ctrl = DesktopWidgetsController::start();
        widgets_ctrl.send(WidgetCommand::Sync {
            widgets: state.widgets.clone(),
            visible: state.widgets_visible && !check_ui,
            theme: state.theme,
            lang: state.language,
            telemetry: telemetry.clone(),
            work_area,
            snap_grid: state.snap_grid,
        });

        let mut peco = PecoFenceHost::new();
        if !check_ui && state.pecofence_startup && peco.available() && !peco.conflict() {
            let _ = peco.start(state.language);
        }

        let mut smooth = SmoothHost::new();
        if !check_ui && state.smooth_startup && smooth.available() && !smooth.running() {
            let _ = smooth.start_full(state.language.is_ar());
        }

        let mut py = PythonBridge::new(data_dir.clone());
        let mut py_status = py.status_json();

        let (logo_rgba, logo_w, logo_h) = decode_png_rgba(ASSET_LOGO);
        let win_icon = WindowIcon::from_rgba(logo_rgba.clone(), logo_w, logo_h).ok();
        let tray_icon_img = TrayIconImg::from_rgba(logo_rgba, logo_w, logo_h).ok();

        let event_loop = EventLoopBuilder::<UserEvent>::with_user_event().build();
        let proxy = event_loop.create_proxy();

        let window = WindowBuilder::new()
            .with_title("Ouzen Desktop")
            .with_decorations(false)
            .with_resizable(true)
            .with_inner_size(LogicalSize::new(1360.0, 800.0))
            .with_min_inner_size(LogicalSize::new(980.0, 620.0))
            .with_visible(!start_minimized || check_ui)
            .with_window_icon(win_icon)
            .build(&event_loop)
            .expect("Failed to create Ouzen Desktop window");

        let main_hwnd = HWND(window.hwnd() as *mut c_void);

        let ipc_proxy = proxy.clone();
        let webview = WebViewBuilder::new()
            .with_custom_protocol("ouzen".into(), |_id, req| serve_asset(req.uri().path()))
            .with_url("http://ouzen.localhost/index.html")
            .with_background_color((0, 7, 16, 255))
            .with_ipc_handler(move |req| {
                let _ = ipc_proxy.send_event(UserEvent::Ipc(req.body().to_string()));
            })
            .build(&window)
            .expect("Failed to initialize WebView2");

        // System tray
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
        let _tray = if !check_ui {
            tray_icon_img.and_then(|img| {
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

        // Background ticker thread (drives 1s telemetry & engine polling)
        let tick_proxy = proxy.clone();
        std::thread::spawn(move || loop {
            std::thread::sleep(Duration::from_millis(250));
            if tick_proxy.send_event(UserEvent::Tick).is_err() {
                break;
            }
        });

        let mut ui_ready = false;
        let mut modal_open = false;
        let mut minimized = false;
        let mut peco_slot = SlotBounds::default();
        let mut inline_attached = false;
        let mut last_telemetry_at = Instant::now();
        let mut last_peco_json = String::new();
        let mut last_smooth_json = String::new();
        let mut check_stage: u32 = 0;
        let mut check_timer = Instant::now();
        let mut check_peco_started_at: Option<Instant> = None;
        let mut check_peco_notes: Vec<String> = Vec::new();
        let mut check_failures: Vec<String> = Vec::new();
        let mut captured_metrics: Vec<(String, u32, u32, f64)> = Vec::new();
        let mut initial_widget_count = state.widgets.len();

        let state_path_save = state_path.clone();
        let save_if_live = move |s: &AppState| {
            if !check_ui {
                let _ = s.save_atomic(&state_path_save);
            }
        };

        event_loop.run(move |event, _, control_flow| {
            *control_flow = ControlFlow::Wait;

            // Drain tray events
            while let Ok(menu_evt) = MenuEvent::receiver().try_recv() {
                if menu_evt.id == id_open {
                    window.set_visible(true);
                    window.set_minimized(false);
                    window.set_focus();
                    minimized = false;
                } else if menu_evt.id == id_toggle_widgets {
                    state.widgets_visible = !state.widgets_visible;
                    save_if_live(&state);
                    sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                    push_hydrate(
                        &webview,
                        &state,
                        &mut peco,
                        &smooth,
                        os_build,
                        &py_status,
                        &telemetry,
                        work_area,
                        &undo,
                        inline_attached,
                        None,
                    );
                } else if menu_evt.id == id_exit {
                    peco.stop_for_exit();
                    py.shutdown();
                    widgets_ctrl.send(WidgetCommand::Shutdown);
                    *control_flow = ControlFlow::Exit;
                }
            }
            while let Ok(tray_evt) = TrayIconEvent::receiver().try_recv() {
                if let TrayIconEvent::Click {
                    button: MouseButton::Left,
                    button_state: MouseButtonState::Up,
                    ..
                } = tray_evt
                {
                    window.set_visible(true);
                    window.set_minimized(false);
                    window.set_focus();
                    minimized = false;
                }
            }

            // Drain desktop widget events
            while let Ok(we) = widgets_ctrl.rx.try_recv() {
                match we {
                    WidgetEvent::Moved { id, x, y } => {
                        if let Some(w) = state.widgets.iter_mut().find(|w| w.id == id) {
                            w.x = x;
                            w.y = y;
                            save_if_live(&state);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                    }
                    WidgetEvent::EditRequested { id } => {
                        state.active_tab = "widgets".into();
                        window.set_visible(true);
                        window.set_minimized(false);
                        window.set_focus();
                        minimized = false;
                        push_hydrate(
                            &webview,
                            &state,
                            &mut peco,
                            &smooth,
                            os_build,
                            &py_status,
                            &telemetry,
                            work_area,
                            &undo,
                            inline_attached,
                            Some(&id),
                        );
                    }
                    WidgetEvent::ToggleLock { id } => {
                        if let Some(w) = state.widgets.iter_mut().find(|w| w.id == id) {
                            w.locked = !w.locked;
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                    }
                    WidgetEvent::HideWidget { id } => {
                        if let Some(w) = state.widgets.iter_mut().find(|w| w.id == id) {
                            w.enabled = false;
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                    }
                }
            }

            match event {
                Event::NewEvents(StartCause::Init) => {}
                Event::WindowEvent {
                    event: WindowEvent::CloseRequested,
                    ..
                } => {
                    if check_ui || !state.close_to_tray {
                        peco.stop_for_exit();
                        py.shutdown();
                        widgets_ctrl.send(WidgetCommand::Shutdown);
                        *control_flow = ControlFlow::Exit;
                    } else {
                        peco.hide_inline();
                        window.set_visible(false);
                    }
                }
                Event::WindowEvent {
                    event: WindowEvent::Resized(size),
                    ..
                } => {
                    minimized = size.width == 0 || size.height == 0;
                    if minimized {
                        peco.hide_inline();
                    }
                }
                Event::UserEvent(UserEvent::Ipc(raw)) => {
                    let Ok(msg) = json::parse(&raw) else { return; };
                    let msg_type = msg.get_str("type").unwrap_or("");
                    match msg_type {
                        "ready" => {
                            ui_ready = true;
                            check_timer = Instant::now();
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "dragWindow" => {
                            let _ = window.drag_window();
                        }
                        "minimize" => {
                            peco.hide_inline();
                            minimized = true;
                            window.set_minimized(true);
                        }
                        "toggleMaximize" => {
                            window.set_maximized(!window.is_maximized());
                        }
                        "closeToTray" => {
                            if check_ui || !state.close_to_tray {
                                peco.stop_for_exit();
                                py.shutdown();
                                widgets_ctrl.send(WidgetCommand::Shutdown);
                                *control_flow = ControlFlow::Exit;
                            } else {
                                peco.hide_inline();
                                window.set_visible(false);
                            }
                        }
                        "modalState" => {
                            modal_open = msg.get_bool("open").unwrap_or(false);
                            if modal_open {
                                peco.hide_inline();
                            }
                        }
                        "setTab" => {
                            if let Some(tab) = msg.get_str("tab") {
                                if ALLOWED_TABS.contains(&tab) {
                                    state.active_tab = tab.to_string();
                                    if tab != "pecofence" {
                                        peco.hide_inline();
                                    }
                                    if tab == "settings" {
                                        py_status = py.status_json();
                                    }
                                    save_if_live(&state);
                                    push_hydrate(
                                        &webview,
                                        &state,
                                        &mut peco,
                                        &smooth,
                                        os_build,
                                        &py_status,
                                        &telemetry,
                                        work_area,
                                        &undo,
                                        inline_attached,
                                        None,
                                    );
                                    if tab == "smooth" {
                                        push_smooth_config(&webview, &mut py);
                                    } else if tab == "settings" {
                                        push_diagnostics(&webview, &mut py, &mut py_status);
                                        push_backups(&webview, &mut py);
                                    }
                                }
                            }
                        }
                        "toggleTheme" => {
                            state.theme = if state.theme.is_light() {
                                ThemeMode::Dark
                            } else {
                                ThemeMode::Light
                            };
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "toggleLanguage" => {
                            state.language = if state.language.is_ar() {
                                Language::En
                            } else {
                                Language::Ar
                            };
                            let ar = state.language.is_ar();
                            for w in &mut state.widgets {
                                w.title = w.kind.title(ar).to_string();
                            }
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "toggleStartup" => {
                            let target = !state.start_with_windows;
                            if check_ui || set_windows_startup(target).is_ok() {
                                state.start_with_windows = target;
                                save_if_live(&state);
                            }
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "toggleWidgetsVisible" => {
                            state.widgets_visible = !state.widgets_visible;
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "setAppearance" => {
                            if let Some(acc) = msg.get_str("accentColor") {
                                if theme::valid_hex_color(acc) {
                                    state.accent_color = acc.to_ascii_uppercase();
                                }
                            }
                            if let Some(n) = msg.get_u32("neonIntensity") {
                                state.neon_intensity = n.min(100);
                            }
                            if let Some(m) = msg.get_str("motionMode") {
                                state.motion_mode = MotionMode::from_str(m);
                            }
                            if let Some(t) = msg.get_str("theme") {
                                state.theme = ThemeMode::from_str(t);
                            }
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "setBehavior" => {
                            if let Some(l) = msg.get_str("language") {
                                let new_lang = Language::from_str(l);
                                if new_lang != state.language {
                                    state.language = new_lang;
                                    let ar = state.language.is_ar();
                                    for w in &mut state.widgets {
                                        w.title = w.kind.title(ar).to_string();
                                    }
                                }
                            }
                            if let Some(sw) = msg.get_bool("startWithWindows") {
                                if check_ui || set_windows_startup(sw).is_ok() {
                                    state.start_with_windows = sw;
                                }
                            }
                            if let Some(ct) = msg.get_bool("closeToTray") {
                                state.close_to_tray = ct;
                            }
                            if let Some(sg) = msg.get_i32("snapGrid") {
                                state.snap_grid = state::sanitize_snap_grid(sg);
                            }
                            if let Some(wv) = msg.get_bool("widgetsVisible") {
                                state.widgets_visible = wv;
                            }
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "resetDefaults" => {
                            let lang = state.language;
                            let tab = state.active_tab.clone();
                            undo.push(state.widgets.clone());
                            let mut fresh = AppState::default();
                            fresh.language = lang;
                            fresh.active_tab = tab;
                            fresh.widgets = widgets::default_widgets(lang.is_ar());
                            for w in &mut fresh.widgets {
                                widgets::clamp_to_work_area(w, work_area);
                            }
                            state = fresh;
                            telemetry.update_prayer_from_widgets(&state.widgets);
                            save_if_live(&state);
                            sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                            send_toast(
                                &webview,
                                if state.language.is_ar() {
                                    "تمت استعادة الإعدادات الافتراضية."
                                } else {
                                    "Defaults restored."
                                },
                            );
                        }
                        "openDataFolder" => {
                            open_folder(&data_dir);
                        }
                        "openPecoLogFolder" => {
                            open_folder(&peco.log_dir());
                        }
                        "pythonDiagnostics" => {
                            push_diagnostics(&webview, &mut py, &mut py_status);
                        }
                        "backupCreate" => {
                            let mut params = Json::object();
                            params.set("state", state.to_json());
                            match py.call("backup_create", params) {
                                Ok(res) => {
                                    let name = res.get_str("name").unwrap_or("backup");
                                    send_toast(
                                        &webview,
                                        &if state.language.is_ar() {
                                            format!("تم إنشاء نسخة احتياطية: {name}")
                                        } else {
                                            format!("Backup created: {name}")
                                        },
                                    );
                                    push_backups(&webview, &mut py);
                                }
                                Err(err) => send_toast(&webview, &err),
                            }
                        }
                        "backupList" => {
                            push_backups(&webview, &mut py);
                        }
                        "backupRestore" => {
                            if let Some(name) = msg.get_str("name") {
                                let mut params = Json::object();
                                params.set("name", Json::String(name.to_string()));
                                match py.call("backup_restore", params) {
                                    Ok(res) => {
                                        if let Some(st_json) = res.get("state") {
                                            undo.push(state.widgets.clone());
                                            let mut restored = AppState::from_json(st_json);
                                            for w in &mut restored.widgets {
                                                widgets::clamp_to_work_area(w, work_area);
                                            }
                                            restored.active_tab = "settings".into();
                                            state = restored;
                                            telemetry.update_prayer_from_widgets(&state.widgets);
                                            save_if_live(&state);
                                            sync_desktop(
                                                &widgets_ctrl,
                                                &state,
                                                &telemetry,
                                                work_area,
                                                check_ui,
                                            );
                                            push_hydrate(
                                                &webview,
                                                &state,
                                                &mut peco,
                                                &smooth,
                                                os_build,
                                                &py_status,
                                                &telemetry,
                                                work_area,
                                                &undo,
                                                inline_attached,
                                                None,
                                            );
                                            send_toast(
                                                &webview,
                                                if state.language.is_ar() {
                                                    "تمت استعادة النسخة الاحتياطية بنجاح."
                                                } else {
                                                    "Backup restored successfully."
                                                },
                                            );
                                        }
                                    }
                                    Err(err) => send_toast(&webview, &err),
                                }
                            }
                        }
                        "addWidget" => {
                            if let Some(code) = msg.get_str("kind").and_then(WidgetKind::from_code) {
                                undo.push(state.widgets.clone());
                                let (dw, dh) = code.default_size();
                                let (x, y) = widgets::next_non_overlapping_pos(
                                    &state.widgets,
                                    dw,
                                    dh,
                                    work_area,
                                );
                                let id = format!(
                                    "w-{}-{}",
                                    code.code(),
                                    NEXT_ID.fetch_add(1, Ordering::Relaxed)
                                );
                                let w = WidgetInstance::new(&id, code, x, y, state.language.is_ar());
                                state.widgets.push(w);
                                save_if_live(&state);
                                sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                                push_hydrate(
                                    &webview,
                                    &state,
                                    &mut peco,
                                    &smooth,
                                    os_build,
                                    &py_status,
                                    &telemetry,
                                    work_area,
                                    &undo,
                                    inline_attached,
                                    Some(&id),
                                );
                            }
                        }
                        "updateWidget" | "applyWidget" => {
                            if let Some(w_json) = msg.get("widget") {
                                if let Some(mut incoming) = WidgetInstance::from_json(w_json) {
                                    widgets::clamp_to_work_area(&mut incoming, work_area);
                                    if msg.get_bool("pushUndo").unwrap_or(false)
                                        || msg_type == "applyWidget"
                                    {
                                        undo.push(state.widgets.clone());
                                    }
                                    let id = incoming.id.clone();
                                    if let Some(slot) = state.widgets.iter_mut().find(|x| x.id == id)
                                    {
                                        *slot = incoming;
                                    }
                                    telemetry.update_prayer_from_widgets(&state.widgets);
                                    save_if_live(&state);
                                    sync_desktop(
                                        &widgets_ctrl,
                                        &state,
                                        &telemetry,
                                        work_area,
                                        check_ui,
                                    );
                                    push_hydrate(
                                        &webview,
                                        &state,
                                        &mut peco,
                                        &smooth,
                                        os_build,
                                        &py_status,
                                        &telemetry,
                                        work_area,
                                        &undo,
                                        inline_attached,
                                        None,
                                    );
                                }
                            }
                        }
                        "centerWidget" => {
                            if let Some(id) = msg.get_str("id") {
                                undo.push(state.widgets.clone());
                                if let Some(w) = state.widgets.iter_mut().find(|w| w.id == id) {
                                    widgets::center_widget(w, work_area);
                                }
                                save_if_live(&state);
                                sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                                push_hydrate(
                                    &webview,
                                    &state,
                                    &mut peco,
                                    &smooth,
                                    os_build,
                                    &py_status,
                                    &telemetry,
                                    work_area,
                                    &undo,
                                    inline_attached,
                                    None,
                                );
                            }
                        }
                        "deleteWidget" => {
                            if let Some(id) = msg.get_str("id") {
                                undo.push(state.widgets.clone());
                                state.widgets.retain(|w| w.id != id);
                                save_if_live(&state);
                                sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                                push_hydrate(
                                    &webview,
                                    &state,
                                    &mut peco,
                                    &smooth,
                                    os_build,
                                    &py_status,
                                    &telemetry,
                                    work_area,
                                    &undo,
                                    inline_attached,
                                    None,
                                );
                            }
                        }
                        "undo" => {
                            if let Some(prev) = undo.undo(state.widgets.clone()) {
                                state.widgets = prev;
                                save_if_live(&state);
                                sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                                push_hydrate(
                                    &webview,
                                    &state,
                                    &mut peco,
                                    &smooth,
                                    os_build,
                                    &py_status,
                                    &telemetry,
                                    work_area,
                                    &undo,
                                    inline_attached,
                                    None,
                                );
                            }
                        }
                        "redo" => {
                            if let Some(next) = undo.redo(state.widgets.clone()) {
                                state.widgets = next;
                                save_if_live(&state);
                                sync_desktop(&widgets_ctrl, &state, &telemetry, work_area, check_ui);
                                push_hydrate(
                                    &webview,
                                    &state,
                                    &mut peco,
                                    &smooth,
                                    os_build,
                                    &py_status,
                                    &telemetry,
                                    work_area,
                                    &undo,
                                    inline_attached,
                                    None,
                                );
                            }
                        }
                        "setPecoStartup" => {
                            state.pecofence_startup = msg.get_bool("enabled").unwrap_or(false);
                            save_if_live(&state);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "pecoRefresh" => {
                            push_peco(&webview, &mut peco, inline_attached, &mut last_peco_json);
                        }
                        "pecoStart" => {
                            match peco.start(state.language) {
                                Ok(()) => send_toast(
                                    &webview,
                                    if state.language.is_ar() {
                                        "جارٍ تشغيل محرك بيكو فنس..."
                                    } else {
                                        "Starting PecoFence engine..."
                                    },
                                ),
                                Err(err) => send_toast(&webview, &err),
                            }
                            push_peco(&webview, &mut peco, inline_attached, &mut last_peco_json);
                        }
                        "pecoStop" => {
                            peco.request_stop();
                            push_peco(&webview, &mut peco, inline_attached, &mut last_peco_json);
                        }
                        "pecoRestore" => {
                            match peco.restore_activation_layout(state.language.is_ar()) {
                                Ok(m) | Err(m) => send_toast(&webview, &m),
                            }
                            push_peco(&webview, &mut peco, inline_attached, &mut last_peco_json);
                        }
                        "pecoBounds" => {
                            peco_slot = SlotBounds {
                                visible: msg.get_bool("visible").unwrap_or(false),
                                x: msg.get_i32("x").unwrap_or(0),
                                y: msg.get_i32("y").unwrap_or(0),
                                width: msg.get_i32("width").unwrap_or(0),
                                height: msg.get_i32("height").unwrap_or(0),
                            };
                        }
                        "setSmoothStartup" => {
                            state.smooth_startup = msg.get_bool("enabled").unwrap_or(false);
                            save_if_live(&state);
                            push_hydrate(
                                &webview,
                                &state,
                                &mut peco,
                                &smooth,
                                os_build,
                                &py_status,
                                &telemetry,
                                work_area,
                                &undo,
                                inline_attached,
                                None,
                            );
                        }
                        "smoothRefresh" => {
                            push_smooth(&webview, &smooth, os_build, &mut last_smooth_json);
                            push_smooth_config(&webview, &mut py);
                        }
                        "smoothStartTry" => {
                            match smooth.start_try(state.language.is_ar()) {
                                Ok(m) | Err(m) => send_toast(&webview, &m),
                            }
                            push_smooth(&webview, &smooth, os_build, &mut last_smooth_json);
                        }
                        "smoothStartFull" => {
                            match smooth.start_full(state.language.is_ar()) {
                                Ok(m) | Err(m) => send_toast(&webview, &m),
                            }
                            push_smooth(&webview, &smooth, os_build, &mut last_smooth_json);
                        }
                        "smoothStop" => {
                            match smooth.stop(state.language.is_ar()) {
                                Ok(m) | Err(m) => send_toast(&webview, &m),
                            }
                            push_smooth(&webview, &smooth, os_build, &mut last_smooth_json);
                        }
                        "smoothRestore" => {
                            match smooth.restore_taskbar(state.language.is_ar()) {
                                Ok(m) | Err(m) => send_toast(&webview, &m),
                            }
                            push_smooth(&webview, &smooth, os_build, &mut last_smooth_json);
                        }
                        "smoothOpenSettings" => {
                            match smooth.open_settings(state.language.is_ar()) {
                                Ok(m) | Err(m) => send_toast(&webview, &m),
                            }
                        }
                        "smoothGetConfig" => {
                            push_smooth_config(&webview, &mut py);
                        }
                        "smoothSaveConfig" => {
                            let cfg = msg.get("config").cloned().unwrap_or_else(Json::object);
                            match py.call("smooth_save_config", cfg) {
                                Ok(saved) => {
                                    let js = format!(
                                        "window.__OUZEN__.updateSmoothConfig({})",
                                        saved.to_json_string()
                                    );
                                    let _ = webview.evaluate_script(&js);
                                    send_toast(
                                        &webview,
                                        if state.language.is_ar() {
                                            "تم حفظ إعدادات Smooth بنجاح."
                                        } else {
                                            "Smooth configuration saved."
                                        },
                                    );
                                }
                                Err(err) => send_toast(&webview, &err),
                            }
                        }
                        _ => {}
                    }
                }
                Event::UserEvent(UserEvent::Tick) => {
                    // 1s telemetry update
                    if ui_ready && last_telemetry_at.elapsed() >= Duration::from_secs(1) {
                        last_telemetry_at = Instant::now();
                        let drive = state
                            .widgets
                            .iter()
                            .find(|w| w.kind == WidgetKind::Storage)
                            .map(|w| w.config_str("drive", "C:"))
                            .unwrap_or("C:");
                        telemetry = sampler.sample(drive, &state.widgets);
                        let js = format!(
                            "window.__OUZEN__.updateTelemetry({})",
                            telemetry.to_json(state.language.is_ar()).to_json_string()
                        );
                        let _ = webview.evaluate_script(&js);
                        if !check_ui {
                            widgets_ctrl.send(WidgetCommand::Tick(telemetry.clone()));
                        }
                    }

                    // PecoFence lifecycle & inline child host layout
                    let activated = peco.maybe_activate_after_ready(state.language.is_ar());
                    let now_attached = peco.poll_and_layout(
                        main_hwnd,
                        peco_slot,
                        state.active_tab == "pecofence",
                        modal_open,
                        minimized,
                        state.theme,
                        state.language,
                        &state.accent_color,
                        state.neon_intensity,
                        state.motion_mode.is_reduced(),
                    );
                    if activated || now_attached != inline_attached {
                        inline_attached = now_attached;
                        push_peco(&webview, &mut peco, inline_attached, &mut last_peco_json);
                    } else if ui_ready {
                        push_peco_if_changed(
                            &webview,
                            &mut peco,
                            inline_attached,
                            &mut last_peco_json,
                        );
                    }

                    if ui_ready {
                        push_smooth_if_changed(&webview, &smooth, os_build, &mut last_smooth_json);
                    }

                    // Hosted CI Automated UI verification & real screenshot capture
                    if check_ui && ui_ready {
                        let tag = if state.language.is_ar() { "AR" } else { "EN" };
                        let out_dir = check_out.clone().unwrap_or_else(|| data_dir.join("screens"));
                        let elapsed = check_timer.elapsed();
                        match check_stage {
                            0 if elapsed >= Duration::from_millis(1400) => {
                                // Validate Python 3.12 bridge end-to-end
                                match py.call("ping", Json::object()) {
                                    Ok(p) => {
                                        let ver = p.get_str("python").unwrap_or("?");
                                        check_peco_notes.push(format!("Python ping OK (python={ver})"));
                                    }
                                    Err(e) => check_failures.push(format!("Python ping failed: {e}")),
                                }
                                match py.call("diagnostics", Json::object()) {
                                    Ok(d) => {
                                        let bundled = d.get_bool("bundledPython").unwrap_or(false);
                                        check_peco_notes
                                            .push(format!("Python diagnostics OK (bundled={bundled})"));
                                    }
                                    Err(e) => {
                                        check_failures.push(format!("Python diagnostics failed: {e}"))
                                    }
                                }
                                let mut bp = Json::object();
                                bp.set("state", state.to_json());
                                match py.call("backup_create", bp) {
                                    Ok(b) => check_peco_notes.push(format!(
                                        "Python backup_create OK ({})",
                                        b.get_str("name").unwrap_or("?")
                                    )),
                                    Err(e) => {
                                        check_failures.push(format!("Python backup_create failed: {e}"))
                                    }
                                }
                                match py.call("backup_list", Json::object()) {
                                    Ok(bl) => {
                                        let cnt = bl
                                            .get("backups")
                                            .and_then(Json::as_array)
                                            .map(|a| a.len())
                                            .unwrap_or(0);
                                        check_peco_notes
                                            .push(format!("Python backup_list OK (count={cnt})"));
                                        if cnt == 0 {
                                            check_failures.push("backup_list returned 0".into());
                                        }
                                    }
                                    Err(e) => {
                                        check_failures.push(format!("Python backup_list failed: {e}"))
                                    }
                                }
                                let ss = smooth.status(os_build);
                                check_peco_notes.push(format!(
                                    "Smooth status: available={} osBuild={} win11Supported={}",
                                    ss.available, ss.os_build, ss.win11_supported
                                ));
                                let name = format!("Widgets-Dark-{tag}.png");
                                if let Ok((w, h, sd)) =
                                    capture::capture_window_png(main_hwnd, &out_dir.join(&name))
                                {
                                    captured_metrics.push((name, w, h, sd));
                                }
                                initial_widget_count = state.widgets.len();
                                let _ = webview
                                    .evaluate_script("window.__OUZEN__.checkApi.addSample();");
                                check_stage = 1;
                                check_timer = Instant::now();
                            }
                            1 if elapsed >= Duration::from_millis(700) => {
                                if state.widgets.len() <= initial_widget_count {
                                    check_failures.push("Add widget failed".into());
                                }
                                let _ = webview.evaluate_script(
                                    "window.__OUZEN__.checkApi.centerFirst(); window.__OUZEN__.checkApi.setSubview('editor');",
                                );
                                check_stage = 2;
                                check_timer = Instant::now();
                            }
                            2 if elapsed >= Duration::from_millis(900) => {
                                let name = format!("Editor-Dark-{tag}.png");
                                if let Ok((w, h, sd)) =
                                    capture::capture_window_png(main_hwnd, &out_dir.join(&name))
                                {
                                    captured_metrics.push((name, w, h, sd));
                                }
                                let _ = webview.evaluate_script(
                                    "window.__OUZEN__.checkApi.undo(); window.__OUZEN__.checkApi.redo(); window.__OUZEN__.checkApi.setTab('smooth');",
                                );
                                check_stage = 3;
                                check_timer = Instant::now();
                            }
                            3 if elapsed >= Duration::from_millis(1200) => {
                                if state.active_tab != "smooth" {
                                    check_failures.push("Tab switch to smooth failed".into());
                                }
                                let name = format!("Smooth-Dark-{tag}.png");
                                if let Ok((w, h, sd)) =
                                    capture::capture_window_png(main_hwnd, &out_dir.join(&name))
                                {
                                    captured_metrics.push((name, w, h, sd));
                                }
                                let _ = webview
                                    .evaluate_script("window.__OUZEN__.checkApi.setTab('pecofence');");
                                check_stage = 4;
                                check_timer = Instant::now();
                            }
                            4 if elapsed >= Duration::from_millis(1100) => {
                                if state.active_tab != "pecofence" {
                                    check_failures.push("Tab switch to pecofence failed".into());
                                }
                                let name = format!("PecoFence-Dark-{tag}.png");
                                if let Ok((w, h, sd)) =
                                    capture::capture_window_png(main_hwnd, &out_dir.join(&name))
                                {
                                    captured_metrics.push((name, w, h, sd));
                                }
                                // In AR pass, run real PecoFence startup + inline attachment smoke test!
                                if state.language.is_ar() {
                                    let ps = peco.status();
                                    if !ps.available {
                                        check_peco_notes
                                            .push("PecoFence smoke skipped: engine not available".into());
                                        check_stage = 7;
                                        let _ = webview.evaluate_script(
                                            "window.__OUZEN__.checkApi.setTab('settings');",
                                        );
                                    } else if ps.conflict {
                                        check_peco_notes
                                            .push("PecoFence smoke skipped: mutex conflict".into());
                                        check_stage = 7;
                                        let _ = webview.evaluate_script(
                                            "window.__OUZEN__.checkApi.setTab('settings');",
                                        );
                                    } else {
                                        match peco.start(Language::Ar) {
                                            Ok(()) => {
                                                let st = peco.status();
                                                check_peco_notes.push(format!(
                                                    "PecoFence spawned pid={}",
                                                    st.pid
                                                ));
                                                check_peco_started_at = Some(Instant::now());
                                                check_stage = 5;
                                            }
                                            Err(e) => {
                                                check_peco_notes
                                                    .push(format!("PecoFence start failed: {e}"));
                                                check_failures
                                                    .push(format!("PecoFence start failed: {e}"));
                                                check_stage = 7;
                                                let _ = webview.evaluate_script(
                                                    "window.__OUZEN__.checkApi.setTab('settings');",
                                                );
                                            }
                                        }
                                    }
                                } else {
                                    let _ = webview.evaluate_script(
                                        "window.__OUZEN__.checkApi.setTab('settings');",
                                    );
                                    check_stage = 7;
                                }
                                check_timer = Instant::now();
                            }
                            5 => {
                                // Wait up to 25s for PecoFence control window to become ready
                                let st = peco.status();
                                let waited = check_peco_started_at
                                    .map(|t| t.elapsed())
                                    .unwrap_or(elapsed);
                                if st.ready {
                                    check_peco_notes.push(format!(
                                        "PecoFence READY pid={} in {}ms",
                                        st.pid,
                                        waited.as_millis()
                                    ));
                                    check_stage = 6;
                                    check_timer = Instant::now();
                                } else if !st.active || waited >= Duration::from_secs(25) {
                                    check_peco_notes.push(format!(
                                        "PecoFence NOT READY active={} waited={}ms msg='{}'",
                                        st.active,
                                        waited.as_millis(),
                                        st.activation_message
                                    ));
                                    let tail = tail_file(&peco.log_dir().join("pecofence.log"), 15);
                                    if !tail.is_empty() {
                                        check_peco_notes
                                            .push(format!("pecofence.log tail:\n{tail}"));
                                    }
                                    peco.stop_for_exit();
                                    let _ = webview.evaluate_script(
                                        "window.__OUZEN__.checkApi.setTab('settings');",
                                    );
                                    check_stage = 7;
                                    check_timer = Instant::now();
                                }
                            }
                            6 => {
                                // Wait up to 15s for inline settings HWND attachment
                                let attached = peco.is_settings_attached();
                                if attached || elapsed >= Duration::from_secs(15) {
                                    let st = peco.status();
                                    check_peco_notes.push(format!(
                                        "PecoFence inline attach: attached={} pid={} waited={}ms actSuccess={} actMsg='{}'",
                                        attached,
                                        st.pid,
                                        elapsed.as_millis(),
                                        st.activation_success,
                                        st.activation_message
                                    ));
                                    let tail = tail_file(&peco.log_dir().join("pecofence.log"), 15);
                                    if !tail.is_empty() {
                                        check_peco_notes
                                            .push(format!("pecofence.log tail:\n{tail}"));
                                    }
                                    if attached {
                                        let name = format!("PecoFence-Active-{tag}.png");
                                        if let Ok((w, h, sd)) = capture::capture_window_png(
                                            main_hwnd,
                                            &out_dir.join(&name),
                                        ) {
                                            captured_metrics.push((name, w, h, sd));
                                        }
                                    }
                                    peco.stop_for_exit();
                                    let _ = webview.evaluate_script(
                                        "window.__OUZEN__.checkApi.setTab('settings');",
                                    );
                                    check_stage = 7;
                                    check_timer = Instant::now();
                                }
                            }
                            7 if elapsed >= Duration::from_millis(1200) => {
                                if state.active_tab != "settings" {
                                    check_failures.push("Tab switch to settings failed".into());
                                }
                                let name = format!("Settings-Dark-{tag}.png");
                                if let Ok((w, h, sd)) =
                                    capture::capture_window_png(main_hwnd, &out_dir.join(&name))
                                {
                                    captured_metrics.push((name, w, h, sd));
                                }
                                let _ = webview.evaluate_script(
                                    "window.__OUZEN__.checkApi.setTheme('light'); window.__OUZEN__.checkApi.setTab('widgets'); window.__OUZEN__.checkApi.setSubview('gallery');",
                                );
                                check_stage = 8;
                                check_timer = Instant::now();
                            }
                            8 if elapsed >= Duration::from_millis(1100) => {
                                let name = format!("Widgets-Light-{tag}.png");
                                if let Ok((w, h, sd)) =
                                    capture::capture_window_png(main_hwnd, &out_dir.join(&name))
                                {
                                    captured_metrics.push((name, w, h, sd));
                                }
                                let mut summary = format!(
                                    "Interaction checks {} ({})\n",
                                    if check_failures.is_empty() {
                                        "passed"
                                    } else {
                                        "FAILED"
                                    },
                                    state.language.as_str()
                                );
                                for note in &check_peco_notes {
                                    summary.push_str(&format!("  [INFO] {note}\n"));
                                }
                                for fail in &check_failures {
                                    summary.push_str(&format!("  [FAIL] {fail}\n"));
                                }
                                for (name, w, h, sd) in &captured_metrics {
                                    summary.push_str(&format!("  {name}: {w}x{h} stddev={sd:.2}\n"));
                                }
                                write_log(&data_dir.join("ui.log"), &summary);
                                if let Some(ref od) = check_out {
                                    write_log(&od.join("ui.log"), &summary);
                                }
                                peco.stop_for_exit();
                                py.shutdown();
                                widgets_ctrl.send(WidgetCommand::Shutdown);
                                if !check_failures.is_empty() {
                                    std::process::exit(1);
                                }
                                *control_flow = ControlFlow::Exit;
                            }
                            _ => {}
                        }
                    }
                }
                Event::LoopDestroyed => {
                    peco.stop_for_exit();
                    py.shutdown();
                    widgets_ctrl.send(WidgetCommand::Shutdown);
                    if let Some(h) = instance_mutex {
                        unsafe {
                            let _ = CloseHandle(h);
                        }
                    }
                }
                _ => {}
            }
        });
    }

    fn serve_asset(raw_path: &str) -> Response<Cow<'static, [u8]>> {
        let (bytes, mime): (&'static [u8], &'static str) = match raw_path {
            "/" | "/index.html" => (UI_HTML, "text/html; charset=utf-8"),
            "/styles.css" => (UI_CSS, "text/css; charset=utf-8"),
            "/app.js" => (UI_JS, "application/javascript; charset=utf-8"),
            "/Ouzen.png" => (ASSET_LOGO, "image/png"),
            "/Fonts/Harmattan-Regular.ttf" => (FONT_REGULAR, "font/ttf"),
            "/Fonts/Harmattan-Bold.ttf" => (FONT_BOLD, "font/ttf"),
            _ => {
                return Response::builder()
                    .status(StatusCode::NOT_FOUND)
                    .header("Content-Type", "text/plain")
                    .body(Cow::Borrowed(&b"Not Found"[..]))
                    .unwrap();
            }
        };
        Response::builder()
            .status(StatusCode::OK)
            .header("Content-Type", mime)
            .header("Cache-Control", "no-store")
            .body(Cow::Borrowed(bytes))
            .unwrap()
    }

    fn send_toast(webview: &wry::WebView, message: &str) {
        let js = format!(
            "window.__OUZEN__.toast({})",
            Json::String(message.to_string()).to_json_string()
        );
        let _ = webview.evaluate_script(&js);
    }

    fn sync_desktop(
        ctrl: &DesktopWidgetsController,
        state: &AppState,
        telemetry: &TelemetrySnapshot,
        work_area: Rect,
        check_ui: bool,
    ) {
        if check_ui {
            return;
        }
        ctrl.send(WidgetCommand::Sync {
            widgets: state.widgets.clone(),
            visible: state.widgets_visible,
            theme: state.theme,
            lang: state.language,
            telemetry: telemetry.clone(),
            work_area,
            snap_grid: state.snap_grid,
        });
    }

    fn build_peco_json(peco: &mut PecoFenceHost, inline_attached: bool) -> Json {
        let mut obj = peco.status().to_json();
        obj.set("inlineAttached", Json::Bool(inline_attached));
        obj
    }

    fn push_peco(
        webview: &wry::WebView,
        peco: &mut PecoFenceHost,
        inline_attached: bool,
        last: &mut String,
    ) {
        let s = build_peco_json(peco, inline_attached).to_json_string();
        *last = s.clone();
        let _ = webview.evaluate_script(&format!("window.__OUZEN__.updatePeco({s})"));
    }

    fn push_peco_if_changed(
        webview: &wry::WebView,
        peco: &mut PecoFenceHost,
        inline_attached: bool,
        last: &mut String,
    ) {
        let s = build_peco_json(peco, inline_attached).to_json_string();
        if s != *last {
            *last = s.clone();
            let _ = webview.evaluate_script(&format!("window.__OUZEN__.updatePeco({s})"));
        }
    }

    fn push_smooth(webview: &wry::WebView, smooth: &SmoothHost, os_build: u32, last: &mut String) {
        let s = smooth.status(os_build).to_json().to_json_string();
        *last = s.clone();
        let _ = webview.evaluate_script(&format!("window.__OUZEN__.updateSmooth({s})"));
    }

    fn push_smooth_if_changed(
        webview: &wry::WebView,
        smooth: &SmoothHost,
        os_build: u32,
        last: &mut String,
    ) {
        let s = smooth.status(os_build).to_json().to_json_string();
        if s != *last {
            *last = s.clone();
            let _ = webview.evaluate_script(&format!("window.__OUZEN__.updateSmooth({s})"));
        }
    }

    fn push_smooth_config(webview: &wry::WebView, py: &mut PythonBridge) {
        if let Ok(cfg) = py.call("smooth_get_config", Json::object()) {
            let js = format!(
                "window.__OUZEN__.updateSmoothConfig({})",
                cfg.to_json_string()
            );
            let _ = webview.evaluate_script(&js);
        }
    }

    fn push_diagnostics(webview: &wry::WebView, py: &mut PythonBridge, py_status: &mut Json) {
        *py_status = py.status_json();
        let mut payload = Json::object();
        payload.set("python", py_status.clone());
        match py.call("diagnostics", Json::object()) {
            Ok(d) => payload.set("diagnostics", d),
            Err(e) => payload.set("error", Json::String(e)),
        }
        let js = format!(
            "window.__OUZEN__.updateDiagnostics({})",
            payload.to_json_string()
        );
        let _ = webview.evaluate_script(&js);
    }

    fn push_backups(webview: &wry::WebView, py: &mut PythonBridge) {
        match py.call("backup_list", Json::object()) {
            Ok(res) => {
                let js = format!("window.__OUZEN__.updateBackups({})", res.to_json_string());
                let _ = webview.evaluate_script(&js);
            }
            Err(e) => {
                let mut err = Json::object();
                err.set("backups", Json::Array(Vec::new()));
                err.set("error", Json::String(e));
                let js = format!("window.__OUZEN__.updateBackups({})", err.to_json_string());
                let _ = webview.evaluate_script(&js);
            }
        }
    }

    #[allow(clippy::too_many_arguments)]
    fn push_hydrate(
        webview: &wry::WebView,
        state: &AppState,
        peco: &mut PecoFenceHost,
        smooth: &SmoothHost,
        os_build: u32,
        py_status: &Json,
        telemetry: &TelemetrySnapshot,
        work_area: Rect,
        undo: &UndoStack<Vec<WidgetInstance>>,
        inline_attached: bool,
        select_id: Option<&str>,
    ) {
        let ar = state.language.is_ar();
        let mut payload = Json::object();
        payload.set("appVersion", Json::String(ouzen_core::APP_VERSION.to_string()));
        payload.set("state", state.to_json());
        payload.set("catalog", widgets::catalog_json(ar));
        payload.set("peco", build_peco_json(peco, inline_attached));
        payload.set("smooth", smooth.status(os_build).to_json());
        payload.set("python", py_status.clone());
        payload.set("telemetry", telemetry.to_json(ar));
        let mut wa = Json::object();
        wa.set("x", Json::Number(work_area.x as f64));
        wa.set("y", Json::Number(work_area.y as f64));
        wa.set("width", Json::Number(work_area.width as f64));
        wa.set("height", Json::Number(work_area.height as f64));
        payload.set("workArea", wa);
        let mut u = Json::object();
        u.set("canUndo", Json::Bool(undo.can_undo()));
        u.set("canRedo", Json::Bool(undo.can_redo()));
        payload.set("undo", u);
        if let Some(id) = select_id {
            payload.set("selectId", Json::String(id.to_string()));
        }
        let js = format!("window.__OUZEN__.hydrate({})", payload.to_json_string());
        let _ = webview.evaluate_script(&js);
    }

    fn open_folder(path: &Path) {
        let _ = fs::create_dir_all(path);
        let _ = Command::new("explorer.exe")
            .arg(path)
            .creation_flags(CREATE_NO_WINDOW)
            .spawn();
    }

    fn tail_file(path: &Path, limit: usize) -> String {
        let Ok(raw) = fs::read_to_string(path) else {
            return String::new();
        };
        let lines: Vec<&str> = raw.lines().collect();
        let start = lines.len().saturating_sub(limit);
        lines[start..].join("\n")
    }

    fn local_data_dir() -> PathBuf {
        env::var_os("LOCALAPPDATA")
            .map(PathBuf::from)
            .unwrap_or_else(|| PathBuf::from("."))
            .join("OuzenDesktop")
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

    fn write_log(path: &PathBuf, text: &str) {
        if let Some(parent) = path.parent() {
            let _ = fs::create_dir_all(parent);
        }
        if let Ok(mut f) = OpenOptions::new().create(true).append(true).open(path) {
            let _ = f.write_all(text.as_bytes());
        }
    }
}
