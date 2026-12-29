//! Native layered desktop widget renderer on Windows (WS_EX_LAYERED | WS_EX_TOOLWINDOW
//! | WS_EX_NOACTIVATE pinned to HWND_BOTTOM). Uses a crisp pure-Rust SDF glass + subtle
//! neon glow rasterizer combined with GDI Harmattan Arabic RTL luminance-alpha text so
//! per-pixel translucency and Arabic shaping work flawlessly on every GPU/VM.

#[cfg(windows)]
mod imp {
    use crate::telemetry::TelemetrySnapshot;
    use ouzen_core::prayer::{self, AsrSchool, Date, Method};
    use ouzen_core::theme::{self, Language, ThemeMode};
    use ouzen_core::widgets::{snap_coord, Rect, WidgetInstance, WidgetKind};
    use std::cell::RefCell;
    use std::collections::HashMap;
    use std::ffi::c_void;
    use std::path::PathBuf;
    use std::sync::mpsc::{self, Receiver, Sender};
    use std::thread;
    use windows::core::{w, PCWSTR};
    use windows::Win32::Foundation::{COLORREF, HINSTANCE, HWND, LPARAM, LRESULT, POINT, RECT, SIZE, WPARAM};
    use windows::Win32::Graphics::Gdi::{
        AddFontResourceExW, CreateCompatibleDC, CreateDIBSection, CreateFontW, DeleteDC,
        DeleteObject, DrawTextW, GetDC, ReleaseDC, RemoveFontResourceExW, SelectObject,
        SetBkMode, SetTextColor, AC_SRC_ALPHA, AC_SRC_OVER, BITMAPINFO, BITMAPINFOHEADER, BI_RGB,
        BLENDFUNCTION, DIB_RGB_COLORS, DRAW_TEXT_FORMAT, DT_CENTER, DT_LEFT, DT_NOPREFIX, DT_RIGHT,
        DT_RTLREADING, DT_SINGLELINE, DT_VCENTER, DT_WORDBREAK, FR_PRIVATE, HFONT, HGDIOBJ,
        TRANSPARENT,
    };
    use windows::Win32::System::LibraryLoader::GetModuleHandleW;
    use windows::Win32::UI::Input::KeyboardAndMouse::{
        keybd_event, ReleaseCapture, SetCapture, KEYBD_EVENT_FLAGS, VK_MEDIA_NEXT_TRACK,
        VK_MEDIA_PLAY_PAUSE, VK_MEDIA_PREV_TRACK,
    };
    use windows::Win32::UI::WindowsAndMessaging::{
        AppendMenuW, CreatePopupMenu, CreateWindowExW, DefWindowProcW, DestroyMenu, DestroyWindow,
        DispatchMessageW, GetCursorPos, GetWindowLongPtrW, GetWindowRect, LoadCursorW, PeekMessageW,
        RegisterClassExW, SetWindowLongPtrW, SetWindowPos, ShowWindow, TrackPopupMenu,
        TranslateMessage, UpdateLayeredWindow, GWLP_USERDATA, HWND_BOTTOM, IDC_ARROW, MF_STRING,
        MSG, PM_REMOVE, SWP_NOACTIVATE, SWP_NOMOVE, SWP_NOSIZE, SW_HIDE, SW_SHOWNOACTIVATE,
        TPM_NONOTIFY, TPM_RETURNCMD, ULW_ALPHA, WINDOWPOS, WM_LBUTTONDOWN, WM_LBUTTONUP,
        WM_MOUSEMOVE, WM_RBUTTONUP, WM_WINDOWPOSCHANGING, WNDCLASSEXW, WS_EX_LAYERED,
        WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW, WS_POPUP,
    };

    const GLOW_PAD: i32 = 22;
    const WIDGET_CLASS: PCWSTR = w!("OuzenDesktop.Widget.v2");

    pub enum WidgetCommand {
        Sync {
            widgets: Vec<WidgetInstance>,
            visible: bool,
            theme: ThemeMode,
            lang: Language,
            telemetry: TelemetrySnapshot,
            work_area: Rect,
            snap_grid: i32,
        },
        Tick(TelemetrySnapshot),
        Shutdown,
    }

    pub enum WidgetEvent {
        Moved { id: String, x: i32, y: i32 },
        EditRequested { id: String },
        ToggleLock { id: String },
        HideWidget { id: String },
    }

    pub struct DesktopWidgetsController {
        tx: Sender<WidgetCommand>,
        pub rx: Receiver<WidgetEvent>,
    }

    impl DesktopWidgetsController {
        pub fn start() -> Self {
            let (cmd_tx, cmd_rx) = mpsc::channel();
            let (evt_tx, evt_rx) = mpsc::channel();
            thread::spawn(move || {
                let _ = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
                    run_widget_thread(cmd_rx, evt_tx);
                }));
            });
            Self { tx: cmd_tx, rx: evt_rx }
        }

        pub fn send(&self, cmd: WidgetCommand) {
            let _ = self.tx.send(cmd);
        }

        pub fn split(self) -> (Sender<WidgetCommand>, Receiver<WidgetEvent>) {
            (self.tx, self.rx)
        }
    }

    struct WidgetWin {
        hwnd: HWND,
        widget: WidgetInstance,
    }

    struct ThreadState {
        widgets: HashMap<String, WidgetWin>,
        visible: bool,
        theme: ThemeMode,
        lang: Language,
        telemetry: TelemetrySnapshot,
        work_area: Rect,
        snap_grid: i32,
        evt_tx: Sender<WidgetEvent>,
        drag_id: Option<String>,
        drag_start_cursor: (i32, i32),
        drag_start_win: (i32, i32),
        drag_moved: bool,
        loaded_fonts: Vec<PathBuf>,
        hinst: HINSTANCE,
        font_cache: HashMap<(i32, bool, bool), HFONT>,
    }

    thread_local! {
        static TLS_STATE: RefCell<Option<*mut ThreadState>> = const { RefCell::new(None) };
    }

    fn run_widget_thread(cmd_rx: Receiver<WidgetCommand>, evt_tx: Sender<WidgetEvent>) {
        unsafe {
            let hinst = GetModuleHandleW(None).unwrap_or_default();
            let wc = WNDCLASSEXW {
                cbSize: std::mem::size_of::<WNDCLASSEXW>() as u32,
                lpfnWndProc: Some(widget_wnd_proc),
                hInstance: hinst.into(),
                hCursor: LoadCursorW(None, IDC_ARROW).unwrap_or_default(),
                lpszClassName: WIDGET_CLASS,
                ..Default::default()
            };
            let _ = RegisterClassExW(&wc);

            let mut loaded_fonts = Vec::new();
            if let Some(exe_dir) = std::env::current_exe()
                .ok()
                .and_then(|p| p.parent().map(|d| d.to_path_buf()))
            {
                for file in ["Harmattan-Regular.ttf", "Harmattan-Bold.ttf"] {
                    let fp = exe_dir.join("Assets").join("Fonts").join(file);
                    if fp.is_file() {
                        let wpath: Vec<u16> =
                            fp.to_string_lossy().encode_utf16().chain(std::iter::once(0)).collect();
                        if AddFontResourceExW(PCWSTR(wpath.as_ptr()), FR_PRIVATE, None) > 0 {
                            loaded_fonts.push(fp);
                        }
                    }
                }
            }

            let mut state = Box::new(ThreadState {
                widgets: HashMap::new(),
                visible: true,
                theme: ThemeMode::Dark,
                lang: Language::Ar,
                telemetry: TelemetrySnapshot::default(),
                work_area: Rect::default(),
                snap_grid: 16,
                evt_tx,
                drag_id: None,
                drag_start_cursor: (0, 0),
                drag_start_win: (0, 0),
                drag_moved: false,
                loaded_fonts,
                hinst: hinst.into(),
                font_cache: HashMap::new(),
            });

            let state_ptr: *mut ThreadState = &mut *state;
            TLS_STATE.with(|c| *c.borrow_mut() = Some(state_ptr));

            let mut running = true;
            while running {
                let mut msg = MSG::default();
                while PeekMessageW(&mut msg, HWND::default(), 0, 0, PM_REMOVE).as_bool() {
                    let _ = TranslateMessage(&msg);
                    DispatchMessageW(&msg);
                }

                while let Ok(cmd) = cmd_rx.try_recv() {
                    match cmd {
                        WidgetCommand::Sync {
                            widgets,
                            visible,
                            theme,
                            lang,
                            telemetry,
                            work_area,
                            snap_grid,
                        } => {
                            state.visible = visible;
                            state.theme = theme;
                            state.lang = lang;
                            state.telemetry = telemetry;
                            state.work_area = work_area;
                            state.snap_grid = snap_grid;
                            sync_widgets(&mut state, widgets);
                        }
                        WidgetCommand::Tick(telemetry) => {
                            state.telemetry = telemetry;
                            if state.visible {
                                let ids: Vec<String> = state.widgets.keys().cloned().collect();
                                for id in ids {
                                    render_widget_by_id(&mut state, &id);
                                }
                            }
                        }
                        WidgetCommand::Shutdown => {
                            running = false;
                            break;
                        }
                    }
                }

                if running {
                    thread::sleep(std::time::Duration::from_millis(25));
                }
            }

            for (_, w) in state.widgets.drain() {
                if !w.hwnd.0.is_null() {
                    let _ = DestroyWindow(w.hwnd);
                }
            }
            for (_, hf) in state.font_cache.drain() {
                let _ = DeleteObject(HGDIOBJ(hf.0));
            }
            for fp in state.loaded_fonts.drain(..) {
                let wpath: Vec<u16> =
                    fp.to_string_lossy().encode_utf16().chain(std::iter::once(0)).collect();
                let _ = RemoveFontResourceExW(PCWSTR(wpath.as_ptr()), FR_PRIVATE.0, None);
            }
            TLS_STATE.with(|c| *c.borrow_mut() = None);
        }
    }

    fn sync_widgets(state: &mut ThreadState, incoming: Vec<WidgetInstance>) {
        let keep_ids: HashMap<String, WidgetInstance> = incoming
            .into_iter()
            .filter(|w| w.enabled)
            .map(|w| (w.id.clone(), w))
            .collect();

        let to_remove: Vec<String> = state
            .widgets
            .keys()
            .filter(|id| !keep_ids.contains_key(*id))
            .cloned()
            .collect();
        for id in to_remove {
            if let Some(removed) = state.widgets.remove(&id) {
                unsafe {
                    let _ = DestroyWindow(removed.hwnd);
                }
            }
        }

        for (id, w) in keep_ids {
            if let Some(existing) = state.widgets.get_mut(&id) {
                existing.widget = w;
            } else {
                unsafe {
                    let ex_style = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                    if let Ok(hwnd) = CreateWindowExW(
                        ex_style,
                        WIDGET_CLASS,
                        w!("OuzenWidget"),
                        WS_POPUP,
                        w.x - GLOW_PAD,
                        w.y - GLOW_PAD,
                        w.scaled_size().0 + GLOW_PAD * 2,
                        w.scaled_size().1 + GLOW_PAD * 2,
                        HWND::default(),
                        None,
                        state.hinst,
                        None,
                    ) {
                        let id_box = Box::into_raw(Box::new(id.clone()));
                        SetWindowLongPtrW(hwnd, GWLP_USERDATA, id_box as isize);
                        state.widgets.insert(id.clone(), WidgetWin { hwnd, widget: w });
                    }
                }
            }
            render_widget_by_id(state, &id);
        }
    }

    fn get_font(font_cache: &mut HashMap<(i32, bool, bool), HFONT>, px: i32, bold: bool, ar: bool) -> HFONT {
        let key = (px, bold, ar);
        if let Some(&f) = font_cache.get(&key) {
            return f;
        }
        let face = if ar { w!("Harmattan") } else { w!("Segoe UI") };
        let weight = if bold { 700 } else { 400 };
        let hf = unsafe {
            CreateFontW(
                -px,
                0,
                0,
                0,
                weight,
                0,
                0,
                0,
                1, // DEFAULT_CHARSET
                4, // OUT_TT_PRECIS
                0, // CLIP_DEFAULT_PRECIS
                4, // ANTIALIASED_QUALITY
                0,
                face,
            )
        };
        font_cache.insert(key, hf);
        hf
    }

    fn render_widget_by_id(state: &mut ThreadState, id: &str) {
        let Some(ww) = state.widgets.get(id) else {
            return;
        };
        let hwnd = ww.hwnd;
        let w = ww.widget.clone();
        unsafe {
            if !state.visible || !w.enabled {
                let _ = ShowWindow(hwnd, SW_HIDE);
                return;
            }
        }

        let (cw, ch) = w.scaled_size();
        let tw = cw + GLOW_PAD * 2;
        let th = ch + GLOW_PAD * 2;
        if cw <= 0 || ch <= 0 || tw <= 0 || th <= 0 {
            return;
        }
        let mut buf = vec![0u8; (tw * th * 4) as usize]; // premultiplied BGRA

        let dark = !state.theme.is_light();
        let (acc_r, acc_g, acc_b) = theme::parse_hex_rgb(&w.accent);
        let bg_rgb = if dark { (11u8, 16u8, 24u8) } else { (252u8, 252u8, 253u8) };
        let border_rgb = if dark { (66u8, 87u8, 138u8) } else { (203u8, 213u8, 225u8) };
        let card_alpha = (w.opacity.clamp(25, 100) as f32 / 100.0) * if dark { 0.90 } else { 0.94 };
        let glow_strength = (w.neon_intensity.min(100) as f32 / 100.0) * if dark { 0.42 } else { 0.24 };

        // Draw anti-aliased SDF rounded glass card + neon outer glow + top specular rim
        let cx = tw as f32 / 2.0;
        let cy = th as f32 / 2.0;
        let hw = cw as f32 / 2.0;
        let hh = ch as f32 / 2.0;
        let radius = 16.0f32;
        let glow_spread = 14.0f32;

        for y in 0..th {
            let dy = (y as f32 + 0.5 - cy).abs() - (hh - radius);
            for x in 0..tw {
                let dx = (x as f32 + 0.5 - cx).abs() - (hw - radius);
                let ox = dx.max(0.0);
                let oy = dy.max(0.0);
                let dist = (ox * ox + oy * oy).sqrt() + dx.max(dy).min(0.0) - radius;

                if dist > glow_spread + 1.0 {
                    continue;
                }

                let idx = ((y * tw + x) * 4) as usize;
                let mut r = 0.0f32;
                let mut g = 0.0f32;
                let mut b = 0.0f32;
                let mut a = 0.0f32;

                // Outer neon halo
                if dist > -0.5 && glow_strength > 0.005 {
                    let t = (1.0 - (dist.max(0.0) / glow_spread)).clamp(0.0, 1.0);
                    let ga = t * t * glow_strength;
                    blend_premul(&mut r, &mut g, &mut b, &mut a, acc_r, acc_g, acc_b, ga);
                }

                // Card body
                if dist < 0.7 {
                    let cov = (0.7 - dist).clamp(0.0, 1.0);
                    let fa = cov * card_alpha;
                    blend_premul(&mut r, &mut g, &mut b, &mut a, bg_rgb.0, bg_rgb.1, bg_rgb.2, fa);

                    // Top subtle specular sheen inside card
                    let local_y = y as f32 - GLOW_PAD as f32;
                    if local_y >= 0.0 && local_y < ch as f32 * 0.42 {
                        let sheen = (1.0 - local_y / (ch as f32 * 0.42)) * if dark { 0.08 } else { 0.35 };
                        blend_premul(&mut r, &mut g, &mut b, &mut a, 255, 255, 255, sheen * cov);
                    }

                    // Crisp 1px border (tinted with accent near top)
                    if dist > -1.35 {
                        let bcov = (1.35 + dist).clamp(0.0, 1.0) * (0.7 - dist).clamp(0.0, 1.0);
                        let mix_acc = (1.0 - (local_y / ch as f32).clamp(0.0, 1.0)) * 0.35;
                        let br = (border_rgb.0 as f32 * (1.0 - mix_acc) + acc_r as f32 * mix_acc) as u8;
                        let bgc = (border_rgb.1 as f32 * (1.0 - mix_acc) + acc_g as f32 * mix_acc) as u8;
                        let bb = (border_rgb.2 as f32 * (1.0 - mix_acc) + acc_b as f32 * mix_acc) as u8;
                        blend_premul(&mut r, &mut g, &mut b, &mut a, br, bgc, bb, bcov * 0.72);
                    }
                }

                buf[idx] = (b.clamp(0.0, 1.0) * 255.0) as u8;
                buf[idx + 1] = (g.clamp(0.0, 1.0) * 255.0) as u8;
                buf[idx + 2] = (r.clamp(0.0, 1.0) * 255.0) as u8;
                buf[idx + 3] = (a.clamp(0.0, 1.0) * 255.0) as u8;
            }
        }

        // Accent dot in corner
        let ar = state.lang.is_ar();
        let dot_x = if ar { tw - GLOW_PAD - 18 } else { GLOW_PAD + 18 };
        let dot_y = GLOW_PAD + 20;
        fill_circle(&mut buf, tw, th, dot_x as f32, dot_y as f32, 4.0, (acc_r, acc_g, acc_b), 0.95);

        let text_primary = if dark { (252, 252, 253) } else { (21, 25, 30) };
        let text_muted = if dark { (139, 141, 152) } else { (96, 100, 108) };
        let track_rgb = if dark { (30, 38, 52) } else { (226, 232, 240) };
        let s = cw as f32 / (w.width.max(1) as f32);
        let pad_x = GLOW_PAD + 16;
        let inner_w = cw - 32;

        // Draw widget-specific vector bars/rings
        match w.kind {
            WidgetKind::SystemMonitor => {
                let ring_cx = (GLOW_PAD + (48.0 * s) as i32) as f32;
                let ring_cy = (GLOW_PAD + ch / 2 + 6) as f32;
                let rad = 28.0 * s;
                draw_arc_ring(
                    &mut buf,
                    tw,
                    th,
                    ring_cx,
                    ring_cy,
                    rad,
                    6.0 * s,
                    state.telemetry.cpu_pct as f32 / 100.0,
                    track_rgb,
                    (acc_r, acc_g, acc_b),
                );
                let bx = GLOW_PAD + (94.0 * s) as i32;
                let bw = (cw - (112.0 * s) as i32).max(40);
                fill_bar(&mut buf, tw, th, bx, GLOW_PAD + (66.0 * s) as i32, bw, 6, state.telemetry.cpu_pct as f32 / 100.0, track_rgb, (acc_r, acc_g, acc_b));
                fill_bar(&mut buf, tw, th, bx, GLOW_PAD + (108.0 * s) as i32, bw, 6, state.telemetry.ram_pct as f32 / 100.0, track_rgb, (acc_r, acc_g, acc_b));
            }
            WidgetKind::Battery => {
                fill_bar(&mut buf, tw, th, pad_x, GLOW_PAD + ch - 34, inner_w, 10, state.telemetry.battery_pct as f32 / 100.0, track_rgb, (acc_r, acc_g, acc_b));
            }
            WidgetKind::Storage => {
                fill_bar(&mut buf, tw, th, pad_x, GLOW_PAD + ch - 34, inner_w, 10, state.telemetry.disk_used_pct as f32 / 100.0, track_rgb, (acc_r, acc_g, acc_b));
            }
            WidgetKind::FocusTimer => {
                let mins = w.config_i32("minutes", 25).max(1) as f32;
                let rem = w.config_i32("remainingSec", (mins as i32) * 60).max(0) as f32;
                let frac = (rem / (mins * 60.0)).clamp(0.0, 1.0);
                draw_arc_ring(
                    &mut buf,
                    tw,
                    th,
                    (tw / 2) as f32,
                    (GLOW_PAD + ch / 2 + 6) as f32,
                    38.0 * s,
                    6.0 * s,
                    frac,
                    track_rgb,
                    (acc_r, acc_g, acc_b),
                );
            }
            WidgetKind::PrayerTimes => {
                let line_y = GLOW_PAD + ch - 46;
                for x in (pad_x + 16)..(GLOW_PAD + cw - 32) {
                    blend_px(&mut buf, tw, th, x, line_y, border_rgb, 0.55);
                }
                for i in 0..5 {
                    let px = pad_x + 20 + ((inner_w - 40) * i) / 4;
                    let col = if i as usize == state.telemetry.next_prayer_index { (acc_r, acc_g, acc_b) } else { border_rgb };
                    fill_circle(&mut buf, tw, th, px as f32, line_y as f32, 4.5, col, 0.95);
                }
            }
            _ => {}
        }

        // Render text onto scratch DC and luminance-alpha composite onto `buf`
        unsafe {
            let screen_dc = GetDC(HWND::default());
            if screen_dc.0.is_null() {
                return;
            }
            let text_dc = CreateCompatibleDC(screen_dc);
            let bmi = BITMAPINFO {
                bmiHeader: BITMAPINFOHEADER {
                    biSize: std::mem::size_of::<BITMAPINFOHEADER>() as u32,
                    biWidth: tw,
                    biHeight: -th,
                    biPlanes: 1,
                    biBitCount: 32,
                    biCompression: BI_RGB.0,
                    ..Default::default()
                },
                ..Default::default()
            };
            let mut text_bits: *mut c_void = std::ptr::null_mut();
            if let Ok(text_bmp) = CreateDIBSection(screen_dc, &bmi, DIB_RGB_COLORS, &mut text_bits, None, 0) {
                if !text_bits.is_null() {
                let old_bmp = SelectObject(text_dc, HGDIOBJ(text_bmp.0));
                let _ = SetBkMode(text_dc, TRANSPARENT);
                let _ = SetTextColor(text_dc, COLORREF(0x00FF_FFFF));

                let mut draw_str = |text: &str, left: i32, top: i32, right: i32, bottom: i32, px: i32, bold: bool, use_ar_font: bool, fmt: DRAW_TEXT_FORMAT, rgb: (u8, u8, u8), alpha: f32| {
                    let bytes = std::slice::from_raw_parts_mut(text_bits as *mut u8, (tw * th * 4) as usize);
                    bytes.fill(0);
                    let hf = get_font(&mut state.font_cache, px.max(11), bold, use_ar_font);
                    let old_f = SelectObject(text_dc, HGDIOBJ(hf.0));
                    let wide: Vec<u16> = text.encode_utf16().collect();
                    let mut rc = RECT { left, top, right, bottom };
                    let _ = DrawTextW(text_dc, &mut wide.clone(), &mut rc, fmt | DT_NOPREFIX);
                    SelectObject(text_dc, old_f);

                    for y in top.max(0)..bottom.min(th) {
                        for x in left.max(0)..right.min(tw) {
                            let idx = ((y * tw + x) * 4) as usize;
                            let cov = bytes[idx].max(bytes[idx + 1]).max(bytes[idx + 2]);
                            if cov > 0 {
                                let ta = (cov as f32 / 255.0) * alpha;
                                let mut r = buf[idx + 2] as f32 / 255.0;
                                let mut g = buf[idx + 1] as f32 / 255.0;
                                let mut b = buf[idx] as f32 / 255.0;
                                let mut a = buf[idx + 3] as f32 / 255.0;
                                blend_premul(&mut r, &mut g, &mut b, &mut a, rgb.0, rgb.1, rgb.2, ta);
                                buf[idx] = (b.clamp(0.0, 1.0) * 255.0) as u8;
                                buf[idx + 1] = (g.clamp(0.0, 1.0) * 255.0) as u8;
                                buf[idx + 2] = (r.clamp(0.0, 1.0) * 255.0) as u8;
                                buf[idx + 3] = (a.clamp(0.0, 1.0) * 255.0) as u8;
                            }
                        }
                    }
                };

                // Header title
                let title_fmt = if ar { DT_RIGHT | DT_RTLREADING | DT_SINGLELINE | DT_VCENTER } else { DT_LEFT | DT_SINGLELINE | DT_VCENTER };
                let title_l = if ar { pad_x } else { pad_x + 14 };
                let title_r = if ar { GLOW_PAD + cw - 30 } else { GLOW_PAD + cw - 16 };
                draw_str(&w.title, title_l, GLOW_PAD + 8, title_r, GLOW_PAD + 34, (16.0 * s) as i32, true, ar, title_fmt, text_muted, 0.95);

                match w.kind {
                    WidgetKind::DigitalClock => {
                        let f24 = w.config_bool("format24", true);
                        let time = if w.config_bool("showSeconds", true) {
                            format!("{}:{:02}", state.telemetry.time_hhmm(f24), state.telemetry.second)
                        } else {
                            state.telemetry.time_hhmm(f24)
                        };
                        draw_str(&time, pad_x, GLOW_PAD + 34, GLOW_PAD + cw - 16, GLOW_PAD + ch - 36, (44.0 * s) as i32, true, false, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_primary, 1.0);
                        let date_txt = if ar { state.telemetry.date_ar() } else { state.telemetry.date_en() };
                        draw_str(&date_txt, pad_x, GLOW_PAD + ch - 40, GLOW_PAD + cw - 16, GLOW_PAD + ch - 12, (16.0 * s) as i32, false, ar, DT_CENTER | DT_SINGLELINE | DT_VCENTER | if ar { DT_RTLREADING } else { DT_LEFT }, text_muted, 0.95);
                    }
                    WidgetKind::PrayerTimes => {
                        let lat = w.config_f64("lat", 31.7683);
                        let lon = w.config_f64("lon", 35.2137);
                        let off = w.config_i32("utcOffset", 120);
                        let method = Method::from_code(w.config_str("method", "mwl"));
                        let school = AsrSchool::from_code(w.config_str("asr", "standard"));
                        let date = Date { year: state.telemetry.year, month: state.telemetry.month as i32, day: state.telemetry.day as i32 };
                        let times = prayer::calculate(date, lat, lon, off, method, school);
                        let next_lbl = if ar {
                            format!("{} · {}", state.telemetry.next_prayer_ar, state.telemetry.next_prayer_in)
                        } else {
                            format!("{} · {}", state.telemetry.next_prayer_en, state.telemetry.next_prayer_in)
                        };
                        draw_str(&next_lbl, pad_x, GLOW_PAD + 38, GLOW_PAD + cw - 16, GLOW_PAD + 84, (28.0 * s) as i32, true, ar, DT_CENTER | DT_SINGLELINE | DT_VCENTER | if ar { DT_RTLREADING } else { DT_LEFT }, text_primary, 1.0);
                        let slots = [
                            (if ar { "الفجر" } else { "Fajr" }, times.fajr),
                            (if ar { "الظهر" } else { "Dhuhr" }, times.dhuhr),
                            (if ar { "العصر" } else { "Asr" }, times.asr),
                            (if ar { "المغرب" } else { "Maghrib" }, times.maghrib),
                            (if ar { "العشاء" } else { "Isha" }, times.isha),
                        ];
                        for (i, (label, min_opt)) in slots.iter().enumerate() {
                            let sx = pad_x + ((inner_w * i as i32) / 5);
                            let sr = pad_x + ((inner_w * (i + 1) as i32) / 5);
                            let val = min_opt.map(prayer::format_minute_hhmm).unwrap_or_else(|| "--:--".into());
                            draw_str(label, sx, GLOW_PAD + ch - 38, sr, GLOW_PAD + ch - 20, (12.0 * s) as i32, false, ar, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_muted, 0.9);
                            draw_str(&val, sx, GLOW_PAD + ch - 22, sr, GLOW_PAD + ch - 6, (11.0 * s) as i32, true, false, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_primary, 0.92);
                        }
                    }
                    WidgetKind::SystemMonitor => {
                        let cpu_txt = format!("{}%", state.telemetry.cpu_pct);
                        draw_str(&cpu_txt, GLOW_PAD + (16.0 * s) as i32, GLOW_PAD + ch / 2 - 14, GLOW_PAD + (80.0 * s) as i32, GLOW_PAD + ch / 2 + 26, (16.0 * s) as i32, true, false, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_primary, 1.0);
                        let bx = GLOW_PAD + (94.0 * s) as i32;
                        draw_str(&format!("CPU  {}%", state.telemetry.cpu_pct), bx, GLOW_PAD + (42.0 * s) as i32, GLOW_PAD + cw - 16, GLOW_PAD + (64.0 * s) as i32, (13.0 * s) as i32, true, false, DT_LEFT | DT_SINGLELINE | DT_VCENTER, text_primary, 0.95);
                        draw_str(&format!("RAM  {}% ({:.1}/{:.0} GB)", state.telemetry.ram_pct, state.telemetry.ram_used_gb, state.telemetry.ram_total_gb), bx, GLOW_PAD + (84.0 * s) as i32, GLOW_PAD + cw - 16, GLOW_PAD + (106.0 * s) as i32, (12.0 * s) as i32, false, false, DT_LEFT | DT_SINGLELINE | DT_VCENTER, text_muted, 0.95);
                    }
                    WidgetKind::Battery => {
                        let lbl = if state.telemetry.ac_power {
                            if ar { "متصل بالشاحن" } else { "Plugged in" }
                        } else if ar { "بطارية" } else { "On battery" };
                        draw_str(&format!("{}%", state.telemetry.battery_pct), pad_x, GLOW_PAD + 38, GLOW_PAD + cw - 16, GLOW_PAD + 76, (30.0 * s) as i32, true, false, DT_LEFT | DT_SINGLELINE | DT_VCENTER, text_primary, 1.0);
                        draw_str(lbl, pad_x, GLOW_PAD + 44, GLOW_PAD + cw - 16, GLOW_PAD + 74, (14.0 * s) as i32, false, ar, DT_RIGHT | DT_SINGLELINE | DT_VCENTER, text_muted, 0.92);
                    }
                    WidgetKind::Storage => {
                        let drv = w.config_str("drive", "C:");
                        draw_str(&format!("{drv}  {}%", state.telemetry.disk_used_pct), pad_x, GLOW_PAD + 38, GLOW_PAD + cw - 16, GLOW_PAD + 76, (26.0 * s) as i32, true, false, DT_LEFT | DT_SINGLELINE | DT_VCENTER, text_primary, 1.0);
                        let sub = format!("{} / {} GB", state.telemetry.disk_free_gb, state.telemetry.disk_total_gb);
                        draw_str(&sub, pad_x, GLOW_PAD + 46, GLOW_PAD + cw - 16, GLOW_PAD + 74, (13.0 * s) as i32, false, false, DT_RIGHT | DT_SINGLELINE | DT_VCENTER, text_muted, 0.92);
                    }
                    WidgetKind::Weather => {
                        let temp = format!("{}°", w.config_str("tempC", "22"));
                        let city = w.config_str("city", if ar { "القدس" } else { "Jerusalem" });
                        draw_str(&temp, pad_x, GLOW_PAD + 38, GLOW_PAD + cw - 16, GLOW_PAD + 94, (40.0 * s) as i32, true, false, DT_LEFT | DT_SINGLELINE | DT_VCENTER, text_primary, 1.0);
                        draw_str(city, pad_x, GLOW_PAD + 96, GLOW_PAD + cw - 16, GLOW_PAD + ch - 14, (17.0 * s) as i32, false, ar, title_fmt, text_muted, 0.95);
                    }
                    WidgetKind::QuickNotes => {
                        let lines = w.config_str("lines", "");
                        draw_str(lines, pad_x, GLOW_PAD + 40, GLOW_PAD + cw - 16, GLOW_PAD + ch - 14, (15.0 * s) as i32, false, ar, (if ar { DT_RIGHT | DT_RTLREADING } else { DT_LEFT }) | DT_WORDBREAK, text_primary, 0.95);
                    }
                    WidgetKind::FocusTimer => {
                        let rem = w.config_i32("remainingSec", 1500).max(0);
                        let txt = format!("{:02}:{:02}", rem / 60, rem % 60);
                        draw_str(&txt, pad_x, GLOW_PAD + ch / 2 - 14, GLOW_PAD + cw - 16, GLOW_PAD + ch / 2 + 26, (22.0 * s) as i32, true, false, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_primary, 1.0);
                        let hint = if ar { "انقر للبدء / الإيقاف" } else { "Click to toggle" };
                        draw_str(hint, pad_x, GLOW_PAD + ch - 30, GLOW_PAD + cw - 16, GLOW_PAD + ch - 10, (12.0 * s) as i32, false, ar, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_muted, 0.88);
                    }
                    WidgetKind::MediaPlayer => {
                        let track = w.config_str("track", "Ouzen Ambient");
                        draw_str(track, pad_x, GLOW_PAD + 40, GLOW_PAD + cw - 16, GLOW_PAD + 76, (18.0 * s) as i32, true, ar, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_primary, 0.98);
                        draw_str("⏮    ⏯    ⏭", pad_x, GLOW_PAD + 84, GLOW_PAD + cw - 16, GLOW_PAD + ch - 16, (20.0 * s) as i32, false, false, DT_CENTER | DT_SINGLELINE | DT_VCENTER, (acc_r, acc_g, acc_b), 0.95);
                    }
                    WidgetKind::WeeklyCalendar => {
                        let labels_ar = ["ح", "ن", "ث", "ر", "خ", "ج", "س"];
                        let labels_en = ["S", "M", "T", "W", "T", "F", "S"];
                        let labels = if ar { &labels_ar } else { &labels_en };
                        for (i, d) in labels.iter().enumerate() {
                            let sx = pad_x + (inner_w * i as i32) / 7;
                            let sr = pad_x + (inner_w * (i + 1) as i32) / 7;
                            let col = if i as u32 == state.telemetry.weekday { (acc_r, acc_g, acc_b) } else { text_primary };
                            draw_str(d, sx, GLOW_PAD + 50, sr, GLOW_PAD + ch - 26, (20.0 * s) as i32, i as u32 == state.telemetry.weekday, ar, DT_CENTER | DT_SINGLELINE | DT_VCENTER, col, 0.96);
                        }
                    }
                    WidgetKind::WorldClock => {
                        let off_min = w.config_i32("utcOffset", 180);
                        let city = w.config_str("city", "Riyadh");
                        draw_str(&state.telemetry.time_hhmm(true), pad_x, GLOW_PAD + 38, GLOW_PAD + cw - 16, GLOW_PAD + 88, (34.0 * s) as i32, true, false, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_primary, 1.0);
                        draw_str(&format!("{city} · UTC{:+}", off_min / 60), pad_x, GLOW_PAD + 90, GLOW_PAD + cw - 16, GLOW_PAD + ch - 12, (13.0 * s) as i32, false, false, DT_CENTER | DT_SINGLELINE | DT_VCENTER, text_muted, 0.92);
                    }
                    WidgetKind::TodoList => {
                        let raw = w.config_str("items", "");
                        let formatted: Vec<String> = raw
                            .split('|')
                            .filter(|s| !s.is_empty())
                            .take(4)
                            .map(|item| {
                                if let Some(rest) = item.strip_prefix("1:") {
                                    format!("✓  {rest}")
                                } else if let Some(rest) = item.strip_prefix("0:") {
                                    format!("○  {rest}")
                                } else {
                                    format!("○  {item}")
                                }
                            })
                            .collect();
                        draw_str(&formatted.join("\n"), pad_x, GLOW_PAD + 40, GLOW_PAD + cw - 16, GLOW_PAD + ch - 12, (15.0 * s) as i32, false, ar, (if ar { DT_RIGHT | DT_RTLREADING } else { DT_LEFT }) | DT_WORDBREAK, text_primary, 0.95);
                    }
                }

                SelectObject(text_dc, old_bmp);
                }
                let _ = DeleteObject(HGDIOBJ(text_bmp.0));
            }

            // Copy final premultiplied BGRA into layered DIB & UpdateLayeredWindow
            let out_dc = CreateCompatibleDC(screen_dc);
            let mut out_bits: *mut c_void = std::ptr::null_mut();
            if let Ok(out_bmp) = CreateDIBSection(screen_dc, &bmi, DIB_RGB_COLORS, &mut out_bits, None, 0) {
                if !out_bits.is_null() {
                let dst = std::slice::from_raw_parts_mut(out_bits as *mut u8, buf.len());
                dst.copy_from_slice(&buf);
                let old_out = SelectObject(out_dc, HGDIOBJ(out_bmp.0));
                let pt_dst = POINT { x: w.x - GLOW_PAD, y: w.y - GLOW_PAD };
                let size = SIZE { cx: tw, cy: th };
                let pt_src = POINT { x: 0, y: 0 };
                let blend = BLENDFUNCTION {
                    BlendOp: AC_SRC_OVER as u8,
                    BlendFlags: 0,
                    SourceConstantAlpha: 255,
                    AlphaFormat: AC_SRC_ALPHA as u8,
                };
                let _ = UpdateLayeredWindow(
                    hwnd,
                    screen_dc,
                    Some(&pt_dst as *const POINT),
                    Some(&size as *const SIZE),
                    out_dc,
                    Some(&pt_src as *const POINT),
                    COLORREF(0),
                    Some(&blend as *const BLENDFUNCTION),
                    ULW_ALPHA,
                );
                let _ = ShowWindow(hwnd, SW_SHOWNOACTIVATE);
                let _ = SetWindowPos(
                    hwnd,
                    HWND_BOTTOM,
                    0,
                    0,
                    0,
                    0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE,
                );
                SelectObject(out_dc, old_out);
                }
                let _ = DeleteObject(HGDIOBJ(out_bmp.0));
            }
            let _ = DeleteDC(text_dc);
            let _ = DeleteDC(out_dc);
            let _ = ReleaseDC(HWND::default(), screen_dc);
        }
    }

    fn blend_premul(r: &mut f32, g: &mut f32, b: &mut f32, a: &mut f32, sr: u8, sg: u8, sb: u8, sa: f32) {
        let sa = sa.clamp(0.0, 1.0);
        let inv = 1.0 - sa;
        *r = (sr as f32 / 255.0) * sa + *r * inv;
        *g = (sg as f32 / 255.0) * sa + *g * inv;
        *b = (sb as f32 / 255.0) * sa + *b * inv;
        *a = sa + *a * inv;
    }

    fn blend_px(buf: &mut [u8], w: i32, h: i32, x: i32, y: i32, rgb: (u8, u8, u8), alpha: f32) {
        if x < 0 || y < 0 || x >= w || y >= h {
            return;
        }
        let idx = ((y * w + x) * 4) as usize;
        let mut r = buf[idx + 2] as f32 / 255.0;
        let mut g = buf[idx + 1] as f32 / 255.0;
        let mut b = buf[idx] as f32 / 255.0;
        let mut a = buf[idx + 3] as f32 / 255.0;
        blend_premul(&mut r, &mut g, &mut b, &mut a, rgb.0, rgb.1, rgb.2, alpha);
        buf[idx] = (b.clamp(0.0, 1.0) * 255.0) as u8;
        buf[idx + 1] = (g.clamp(0.0, 1.0) * 255.0) as u8;
        buf[idx + 2] = (r.clamp(0.0, 1.0) * 255.0) as u8;
        buf[idx + 3] = (a.clamp(0.0, 1.0) * 255.0) as u8;
    }

    fn fill_circle(buf: &mut [u8], w: i32, h: i32, cx: f32, cy: f32, radius: f32, rgb: (u8, u8, u8), alpha: f32) {
        let x0 = (cx - radius - 1.5).floor() as i32;
        let x1 = (cx + radius + 1.5).ceil() as i32;
        let y0 = (cy - radius - 1.5).floor() as i32;
        let y1 = (cy + radius + 1.5).ceil() as i32;
        for y in y0..=y1 {
            for x in x0..=x1 {
                let d = ((x as f32 + 0.5 - cx).powi(2) + (y as f32 + 0.5 - cy).powi(2)).sqrt() - radius;
                if d < 0.8 {
                    let cov = (0.8 - d).clamp(0.0, 1.0);
                    blend_px(buf, w, h, x, y, rgb, alpha * cov);
                }
            }
        }
    }

    fn fill_bar(buf: &mut [u8], w: i32, h: i32, x0: i32, y0: i32, bw: i32, bh: i32, frac: f32, track: (u8, u8, u8), fill: (u8, u8, u8)) {
        let filled = ((bw as f32) * frac.clamp(0.0, 1.0)).round() as i32;
        for y in y0..(y0 + bh) {
            for x in x0..(x0 + bw) {
                let col = if x - x0 <= filled { fill } else { track };
                blend_px(buf, w, h, x, y, col, 0.92);
            }
        }
    }

    fn draw_arc_ring(buf: &mut [u8], w: i32, h: i32, cx: f32, cy: f32, rad: f32, thick: f32, frac: f32, track: (u8, u8, u8), fill: (u8, u8, u8)) {
        let half = thick / 2.0;
        let span = frac.clamp(0.0, 1.0) * std::f32::consts::TAU;
        let x0 = (cx - rad - half - 2.0).floor() as i32;
        let x1 = (cx + rad + half + 2.0).ceil() as i32;
        let y0 = (cy - rad - half - 2.0).floor() as i32;
        let y1 = (cy + rad + half + 2.0).ceil() as i32;
        for y in y0..=y1 {
            for x in x0..=x1 {
                let dx = x as f32 + 0.5 - cx;
                let dy = y as f32 + 0.5 - cy;
                let dist = ((dx * dx + dy * dy).sqrt() - rad).abs() - half;
                if dist < 0.8 {
                    let cov = (0.8 - dist).clamp(0.0, 1.0);
                    let mut ang = dy.atan2(dx) + std::f32::consts::FRAC_PI_2;
                    if ang < 0.0 {
                        ang += std::f32::consts::TAU;
                    }
                    let col = if ang <= span { fill } else { track };
                    blend_px(buf, w, h, x, y, col, 0.95 * cov);
                }
            }
        }
    }

    unsafe extern "system" fn widget_wnd_proc(
        hwnd: HWND,
        msg: u32,
        wparam: WPARAM,
        lparam: LPARAM,
    ) -> LRESULT {
        if msg == windows::Win32::UI::WindowsAndMessaging::WM_NCDESTROY {
            let old = SetWindowLongPtrW(hwnd, GWLP_USERDATA, 0) as *mut String;
            if !old.is_null() {
                drop(Box::from_raw(old));
            }
            return DefWindowProcW(hwnd, msg, wparam, lparam);
        }

        if msg == WM_WINDOWPOSCHANGING && lparam.0 != 0 {
            let wp = &mut *(lparam.0 as *mut WINDOWPOS);
            wp.hwndInsertAfter = HWND_BOTTOM;
            return LRESULT(0);
        }

        let ptr = GetWindowLongPtrW(hwnd, GWLP_USERDATA) as *const String;
        let id = if !ptr.is_null() { (*ptr).clone() } else { String::new() };

        TLS_STATE.with(|cell| {
            let Some(state_ptr) = *cell.borrow() else {
                return DefWindowProcW(hwnd, msg, wparam, lparam);
            };
            let state = &mut *state_ptr;
            match msg {
                WM_LBUTTONDOWN if !id.is_empty() => {
                    if let Some(ww) = state.widgets.get(&id) {
                        if !ww.widget.locked {
                            let mut pt = POINT::default();
                            let _ = GetCursorPos(&mut pt);
                            let mut rc = RECT::default();
                            let _ = GetWindowRect(hwnd, &mut rc);
                            state.drag_id = Some(id.clone());
                            state.drag_start_cursor = (pt.x, pt.y);
                            state.drag_start_win = (rc.left, rc.top);
                            state.drag_moved = false;
                            SetCapture(hwnd);
                        }
                    }
                    LRESULT(0)
                }
                WM_MOUSEMOVE => {
                    if let Some(ref did) = state.drag_id {
                        let mut pt = POINT::default();
                        let _ = GetCursorPos(&mut pt);
                        let dx = pt.x - state.drag_start_cursor.0;
                        let dy = pt.y - state.drag_start_cursor.1;
                        if dx.abs() > 3 || dy.abs() > 3 {
                            state.drag_moved = true;
                        }
                        if let Some(ww) = state.widgets.get(did) {
                            let nx = state.drag_start_win.0 + dx;
                            let ny = state.drag_start_win.1 + dy;
                            let _ = SetWindowPos(ww.hwnd, HWND_BOTTOM, nx, ny, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
                        }
                    }
                    LRESULT(0)
                }
                WM_LBUTTONUP => {
                    if let Some(did) = state.drag_id.take() {
                        let _ = ReleaseCapture();
                        if state.drag_moved {
                            let mut rc = RECT::default();
                            let _ = GetWindowRect(hwnd, &mut rc);
                            let raw_x = rc.left + GLOW_PAD;
                            let raw_y = rc.top + GLOW_PAD;
                            let (snapped_x, snapped_y) = if state.snap_grid > 0 {
                                (snap_coord(raw_x, state.snap_grid), snap_coord(raw_y, state.snap_grid))
                            } else {
                                (raw_x, raw_y)
                            };
                            if let Some(ww) = state.widgets.get_mut(&did) {
                                ww.widget.x = snapped_x;
                                ww.widget.y = snapped_y;
                                ouzen_core::widgets::clamp_to_work_area(&mut ww.widget, state.work_area);
                                let _ = state.evt_tx.send(WidgetEvent::Moved {
                                    id: did.clone(),
                                    x: ww.widget.x,
                                    y: ww.widget.y,
                                });
                            }
                            render_widget_by_id(state, &did);
                        } else if let Some(ww) = state.widgets.get(&did) {
                            if ww.widget.kind == WidgetKind::MediaPlayer {
                                let x_local = (lparam.0 & 0xFFFF) as i16 as i32 - GLOW_PAD;
                                let cw = ww.widget.scaled_size().0;
                                let vk = if x_local < cw / 3 {
                                    VK_MEDIA_PREV_TRACK
                                } else if x_local > (cw * 2) / 3 {
                                    VK_MEDIA_NEXT_TRACK
                                } else {
                                    VK_MEDIA_PLAY_PAUSE
                                };
                                keybd_event(vk.0 as u8, 0, KEYBD_EVENT_FLAGS(0), 0);
                                keybd_event(vk.0 as u8, 0, KEYBD_EVENT_FLAGS(2), 0);
                            }
                        }
                    }
                    LRESULT(0)
                }
                WM_RBUTTONUP if !id.is_empty() => {
                    let locked = state.widgets.get(&id).map(|w| w.widget.locked).unwrap_or(false);
                    let ar = state.lang.is_ar();
                    if let Ok(menu) = CreatePopupMenu() {
                        let _ = AppendMenuW(menu, MF_STRING, 1, if ar { w!("تعديل في أوزن") } else { w!("Edit in Ouzen") });
                        let lock_lbl = if locked {
                            if ar { w!("إلغاء قفل الموقع") } else { w!("Unlock position") }
                        } else if ar {
                            w!("قفل الموقع")
                        } else {
                            w!("Lock position")
                        };
                        let _ = AppendMenuW(menu, MF_STRING, 2, lock_lbl);
                        let _ = AppendMenuW(menu, MF_STRING, 3, if ar { w!("إخفاء الويدجت") } else { w!("Hide widget") });
                        let mut pt = POINT::default();
                        let _ = GetCursorPos(&mut pt);
                        let cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_NONOTIFY, pt.x, pt.y, 0, hwnd, None).0;
                        let _ = DestroyMenu(menu);
                        match cmd {
                            1 => { let _ = state.evt_tx.send(WidgetEvent::EditRequested { id }); }
                            2 => { let _ = state.evt_tx.send(WidgetEvent::ToggleLock { id }); }
                            3 => { let _ = state.evt_tx.send(WidgetEvent::HideWidget { id }); }
                            _ => {}
                        }
                    }
                    LRESULT(0)
                }
                _ => DefWindowProcW(hwnd, msg, wparam, lparam),
            }
        })
    }
}

#[cfg(windows)]
pub use imp::{DesktopWidgetsController, WidgetCommand, WidgetEvent};
