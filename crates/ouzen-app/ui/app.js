/* Ouzen Desktop v3.0.0 — Rust + Python WebView2 UI Controller */
(() => {
  "use strict";

  const TAB_ORDER = ["widgets", "smooth", "pecofence", "settings"];
  const SWATCHES = ["#FF5900", "#FF7A2F", "#42578A", "#3B82F6", "#10B981", "#FCFCFD"];
  const CITIES = [
    { id: "jerusalem", ar: "القدس", en: "Jerusalem", lat: 31.7683, lon: 35.2137, off: 120 },
    { id: "makkah", ar: "مكة المكرمة", en: "Makkah", lat: 21.4225, lon: 39.8262, off: 180 },
    { id: "riyadh", ar: "الرياض", en: "Riyadh", lat: 24.7136, lon: 46.6753, off: 180 },
    { id: "cairo", ar: "القاهرة", en: "Cairo", lat: 30.0444, lon: 31.2357, off: 120 },
    { id: "amman", ar: "عمّان", en: "Amman", lat: 31.9539, lon: 35.9106, off: 180 },
    { id: "dubai", ar: "دبي", en: "Dubai", lat: 25.2048, lon: 55.2708, off: 240 },
    { id: "istanbul", ar: "إسطنبول", en: "Istanbul", lat: 41.0082, lon: 28.9784, off: 180 },
    { id: "london", ar: "لندن", en: "London", lat: 51.5074, lon: -0.1278, off: 0 },
  ];

  const I18N = {
    ar: {
      nav_widgets: "الويدجت",
      nav_smooth: "سموث",
      nav_pecofence: "بيكو فنس",
      nav_settings: "الإعدادات",
      gallery_title: "معرض الويدجت",
      gallery_sub: "أضف ويدجت تفاعلية شفافة لسطح المكتب بنقرة واحدة",
      editor_heading: "محرر الويدجت",
      editor_heading_sub: "اسحب العناصر على المعاينة أو خصص الألوان والإضاءة",
      sub_gallery: "المعرض",
      sub_editor: "محرر سطح المكتب",
      widgets_shown: "ظاهرة على السطح",
      widgets_hidden: "مخفية مؤقتًا",
      cat_all: "الكل",
      cat_clock: "الساعة",
      cat_system: "النظام",
      cat_prod: "الإنتاجية",
      add_btn: "+ إضافة",
      editor_title: "محرر الويدجت",
      editor_sub: "تخصيص وإعدادات العنصر المحدد",
      lbl_size: "الحجم",
      lbl_opacity: "الشفافية",
      lbl_blur: "التغبيش",
      lbl_neon: "شدة النيون",
      lbl_enabled: "إظهار الويدجت",
      lbl_locked: "قفل الموقع",
      editor_empty: "أضف ويدجت من المعرض للبدء بتخصيصها.",
      btn_apply: "تطبيق على سطح المكتب",
      btn_center: "توسيط",
      btn_delete: "حذف",
      btn_undo: "تراجع",
      btn_redo: "إعادة",
      btn_cancel: "إلغاء",
      btn_confirm: "تأكيد",
      canvas_title: "معاينة سطح المكتب الحية",
      canvas_sub_grid: "اسحب العناصر بحرية لتوزيعها على الشاشة (التقاط شبكي {g}px)",
      canvas_sub_free: "اسحب العناصر بحرية لتوزيعها على الشاشة (حركة حرة)",
      peco_stopped: "بيكو فنس متوقف",
      peco_starting: "جارٍ تشغيل بيكو فنس…",
      peco_active: "بيكو فنس نشط ويعمل",
      peco_conflict: "يوجد PecoFence مستقل يعمل حاليًا",
      peco_missing: "ملفات محرك بيكو فنس غير مكتملة",
      peco_startup: "التشغيل مع النظام",
      peco_restore: "استعادة التخطيط",
      peco_stop: "إيقاف",
      peco_logs: "السجلات",
      peco_refresh: "تحديث",
      peco_card_title: "إعدادات بيكو فنس الأصلية",
      peco_card_desc: "قم بتنشيط بيكو فنس لتنظيم سطح المكتب وترتيب أيقوناتك تلقائيًا وبكل سهولة، وستظهر إعداداته الأصلية هنا مباشرةً.",
      peco_enable: "تفعيل بيكو فنس",
      peco_loading: "جارٍ تجهيز إعدادات بيكو فنس المدمجة…",
      peco_confirm_title: "تفعيل بيكو فنس",
      peco_confirm_body: "تفعيل بيكو فنس وترتيب الأيقونات المؤهلة غير المصنفة تلقائيًا مرة واحدة؟ تبقى العناصر المقفلة أو المرتبة يدويًا في مكانها، ويُحفظ التخطيط السابق قبل الفرز.",
      peco_stop_title: "إيقاف بيكو فنس",
      peco_stop_body: "إيقاف محرك بيكو فنس المدمج وإرجاع أيقونات سطح المكتب إلى حالتها الطبيعية؟",
      peco_restore_title: "استعادة التخطيط",
      peco_restore_body: "استعادة تخطيط المنظّم الكامل المحفوظ قبل التفعيل؟ لن تُنقل الملفات نفسها.",
      toast_added: "أُضيفت الويدجت إلى سطح المكتب",
      toast_applied: "تم التطبيق على سطح المكتب",
      toast_deleted: "تم حذف الويدجت",
      toast_accent_synced: "تمت مزامنة لون التمييز مع أوزن — اضغط حفظ الإعدادات للتطبيق",
      mock_general: "عام",
      mock_fences: "اللوحات (الفنسز)",
      mock_appearance: "المظهر",
      mock_rules: "قواعد الفرز",
      mock_search: "المعاينة والبحث",
      mock_opt1: "إخفاء أيقونات سطح المكتب تلقائيًا",
      mock_opt1_desc: "عرض الأيقونات فقط داخل لوحات بيكو فنس المنظمة",
      mock_opt2: "شفافية خلفية اللوحات",
      mock_opt2_desc: "مزامنة مظهر اللوحات مع ألوان Ouzen Brex",
      mock_opt3: "الفرز التلقائي للملفات الجديدة",
      mock_opt3_desc: "توزيع المستندات والصور والاختصارات في مجموعات ذكية",
      mock_rule1: "إدارة اللوحات والمناطق الذكية",
      mock_rule2: "النسخ الاحتياطي واستعادة التخطيط",
      days: ["ح", "ن", "ث", "ر", "خ", "ج", "س"],
      prayers: ["الفجر", "الظهر", "العصر", "المغرب", "العشاء"],
      cfg_city: "المدينة",
      cfg_notes: "النص",
      cfg_format24: "نظام 24 ساعة",
      cfg_temp: "درجة الحرارة °C",
      cfg_minutes: "مدة التركيز (دقائق)",
      cfg_drive: "حرف القرص",
      cfg_method: "طريقة الحساب",
      cfg_asr: "مذهب العصر",
      weather_partly: "مشمس جزئيًا",
      music_track: "ألحان هادئة",
      next_prayer_prefix: "متبقي على",
      plugged_in: "متصل بالشاحن",
      on_battery: "بطارية",
      todo_1: "إنهاء واجهة v3.0",
      todo_2: "إصلاح بيكو فنس",
      todo_3: "دمج Smooth + Python",
      // Smooth view
      smooth_stopped: "سموث متوقف",
      smooth_trial: "يعمل في الوضع التجريبي الآمن",
      smooth_running: "سموث نشط ويعمل",
      smooth_missing: "ملف SmoothEngine غير موجود",
      smooth_startup: "التشغيل مع النظام",
      smooth_open_ui: "إعدادات Smooth",
      smooth_restore: "استعادة شريط المهام",
      smooth_home: "الرئيسية",
      smooth_title: "محرك Smooth لسطح مكتب Windows 11",
      smooth_desc: "شريط مهام عصري ولوحة رئيسية ومبدل نوافذ مكتوب بلغة Rust. جرّبه بأمان بجانب شريط ويندوز أولاً عبر الوضع التجريبي أو خصّص ملف config.toml مباشرةً عبر Python.",
      smooth_try: "تجربة آمنة (--try)",
      smooth_full: "تشغيل كامل",
      smooth_sync_accent: "مزامنة لون أوزن",
      smooth_save: "حفظ الإعدادات",
      smooth_cfg_path: "ملف الإعدادات:",
      smooth_full_title: "تشغيل Smooth بالكامل",
      smooth_full_body: "سيبدأ Smooth في الوضع الكامل وقد يُخفي شريط مهام Windows 11 وفق إعداداتك. يمكنك دائمًا استعادة شريط ويندوز فورًا عبر زر «استعادة شريط المهام».",
      sm_sec_general: "عام والاختصارات",
      sm_sec_look: "المظهر والزجاج",
      sm_sec_bar: "تخطيط الشريط",
      sm_sec_home: "اللوحة الرئيسية (Home)",
      sm_lang: "لغة الواجهة",
      sm_size: "حجم الشريط",
      sm_clock: "تنسيق الساعة",
      sm_replace_taskbar: "استبدال شريط مهام ويندوز",
      sm_win_key: "ربط مفتاح Windows بقائمة Smooth",
      sm_alt_tab: "مبدل النوافذ Alt+Tab",
      sm_clips_key: "اختصار الحافظة",
      sm_theme: "النمط",
      sm_glass: "تأثير الزجاج",
      sm_tint: "كثافة التظليل",
      sm_style: "طابع الحركة",
      sm_speed: "سرعة الحركة",
      sm_accent: "لون التمييز",
      sm_edge: "مكان الشريط",
      sm_hide: "الإخفاء التلقائي",
      sm_all_screens: "إظهار على جميع الشاشات",
      sm_floating: "لوحات عائمة",
      sm_magnify: "تكبير الأيقونات عند التمرير",
      sm_labels: "إظهار العناوين",
      sm_reserve: "حجز مساحة الشاشة",
      sm_show_desktop: "زر إظهار سطح المكتب",
      sm_media: "مشغل الوسائط",
      sm_timer: "مؤقت التركيز",
      sm_todo: "قائمة المهام",
      sm_notifications: "الإشعارات",
      sm_calendar: "التقويم",
      sm_focus_min: "مدة جلسة التركيز",
      // Settings view
      settings_title: "إعدادات البرنامج",
      settings_sub: "المظهر، الحركة، تشخيص المحركات والنسخ الاحتياطية عبر Python",
      diag_refresh: "تحديث التشخيص",
      open_data_dir: "مجلد البيانات",
      set_appearance: "المظهر والنيون",
      set_theme_mode: "وضع الألوان",
      theme_dark: "داكن (Obsidian)",
      theme_light: "فاتح (Light)",
      set_global_accent: "اللون المميز وإضاءة النيون",
      set_neon_level: "شدة توهج النيون",
      set_motion: "سلاسة الانتقالات",
      motion_smooth: "سلس",
      motion_snappy: "سريع",
      motion_reduced: "منخفض",
      set_behavior: "النظام والسلوك",
      set_language: "اللغة",
      set_start_win: "تشغيل Ouzen عند بدء Windows",
      set_close_tray: "إخفاء إلى شريط النظام عند الإغلاق",
      set_widgets_vis: "إظهار الويدجت على سطح المكتب",
      set_snap_grid: "الشبكة المغناطيسية للمحرر",
      snap_off: "إيقاف",
      set_diagnostics: "تشخيص المحركات المدمجة",
      diag_state_label: "ملف الحالة والنسخ",
      open_peco_logs: "فتح سجلات بيكو فنس",
      set_backups: "النسخ الاحتياطية وحول البرنامج",
      backup_create: "إنشاء نسخة احتياطية",
      reset_defaults: "استعادة الافتراضي",
      reset_title: "استعادة الإعدادات الافتراضية",
      reset_body: "سيؤدي هذا إلى إعادة ضبط الألوان، الحركة، السلوك، والويدجت إلى إعداداتها الافتراضية مع الاحتفاظ بنسخة التراجع للويدجت.",
      backup_empty: "لا توجد نسخ احتياطية بعد.",
      backup_restore: "استعادة",
      about_stack: "مبني بـ Rust + Python 3.12 · متكامل مع PecoFence و Smooth (GPL-3.0)",
    },
    en: {
      nav_widgets: "Widgets",
      nav_smooth: "Smooth",
      nav_pecofence: "PecoFence",
      nav_settings: "Settings",
      gallery_title: "Widgets Gallery",
      gallery_sub: "Add crisp translucent desktop widgets in one click",
      editor_heading: "Widget Editor",
      editor_heading_sub: "Drag items on the live canvas or fine-tune opacity & neon glow",
      sub_gallery: "Gallery",
      sub_editor: "Desktop Editor",
      widgets_shown: "Shown on Desktop",
      widgets_hidden: "Hidden",
      cat_all: "All",
      cat_clock: "Clock",
      cat_system: "System",
      cat_prod: "Productivity",
      add_btn: "+ Add",
      editor_title: "Widget Editor",
      editor_sub: "Customize the selected widget",
      lbl_size: "Size",
      lbl_opacity: "Opacity",
      lbl_blur: "Blur",
      lbl_neon: "Neon Glow",
      lbl_enabled: "Show Widget",
      lbl_locked: "Lock Position",
      editor_empty: "Add a widget from the Gallery to customize it.",
      btn_apply: "Apply to Desktop",
      btn_center: "Center",
      btn_delete: "Delete",
      btn_undo: "Undo",
      btn_redo: "Redo",
      btn_cancel: "Cancel",
      btn_confirm: "Confirm",
      canvas_title: "Live Desktop Preview",
      canvas_sub_grid: "Drag widgets freely to place them ({g}px snap grid)",
      canvas_sub_free: "Drag widgets freely to place them (free placement)",
      peco_stopped: "PecoFence Stopped",
      peco_starting: "Starting PecoFence…",
      peco_active: "PecoFence Active",
      peco_conflict: "Standalone PecoFence is already running",
      peco_missing: "PecoFence engine files are incomplete",
      peco_startup: "Start with Windows",
      peco_restore: "Restore Layout",
      peco_stop: "Stop",
      peco_logs: "Logs",
      peco_refresh: "Refresh",
      peco_card_title: "Original PecoFence Settings",
      peco_card_desc: "Enable PecoFence to organize desktop icons automatically. Its authentic settings interface will load directly inside this space.",
      peco_enable: "Enable PecoFence",
      peco_loading: "Preparing integrated PecoFence settings…",
      peco_confirm_title: "Enable PecoFence",
      peco_confirm_body: "Enable PecoFence and sort eligible unassigned icons once? Locked or manually placed items stay untouched, and your previous layout is saved first.",
      peco_stop_title: "Stop PecoFence",
      peco_stop_body: "Stop the embedded PecoFence engine and restore normal desktop icon visibility?",
      peco_restore_title: "Restore Layout",
      peco_restore_body: "Restore the full layout saved before activation? Files themselves are not moved.",
      toast_added: "Widget added to desktop",
      toast_applied: "Applied to desktop",
      toast_deleted: "Widget removed",
      toast_accent_synced: "Synced Ouzen accent — click Save Config to write config.toml",
      mock_general: "General",
      mock_fences: "Fences",
      mock_appearance: "Appearance",
      mock_rules: "Sorting Rules",
      mock_search: "Preview & Search",
      mock_opt1: "Auto-hide desktop icons",
      mock_opt1_desc: "Keep icons neatly organized inside PecoFence panels",
      mock_opt2: "Panel background translucency",
      mock_opt2_desc: "Sync fence surfaces with the Ouzen Brex theme",
      mock_opt3: "Auto-sort incoming files",
      mock_opt3_desc: "Group documents, images, and shortcuts automatically",
      mock_rule1: "Manage smart fences & zones",
      mock_rule2: "Backup & layout snapshots",
      days: ["S", "M", "T", "W", "T", "F", "S"],
      prayers: ["Fajr", "Dhuhr", "Asr", "Maghrib", "Isha"],
      cfg_city: "City",
      cfg_notes: "Notes",
      cfg_format24: "24-Hour Format",
      cfg_temp: "Temperature °C",
      cfg_minutes: "Focus Minutes",
      cfg_drive: "Drive Letter",
      cfg_method: "Calculation Method",
      cfg_asr: "Asr School",
      weather_partly: "Partly Cloudy",
      music_track: "Calm Ambient",
      next_prayer_prefix: "Next:",
      plugged_in: "Plugged in",
      on_battery: "Battery",
      todo_1: "Ship v3.0 UI",
      todo_2: "Fix PecoFence owner",
      todo_3: "Integrate Smooth + Python",
      // Smooth view
      smooth_stopped: "Smooth Stopped",
      smooth_trial: "Running in Safe Try Mode",
      smooth_running: "Smooth Active",
      smooth_missing: "SmoothEngine executable missing",
      smooth_startup: "Start with Windows",
      smooth_open_ui: "Smooth Settings",
      smooth_restore: "Restore Taskbar",
      smooth_home: "Home",
      smooth_title: "Smooth Shell Engine for Windows 11",
      smooth_desc: "A modern bar, home panel, Start menu, and window switcher written in Rust. Try it safely alongside the Windows taskbar or edit config.toml directly via Python.",
      smooth_try: "Safe Try (--try)",
      smooth_full: "Start Full",
      smooth_sync_accent: "Sync Ouzen Accent",
      smooth_save: "Save Config",
      smooth_cfg_path: "Config file:",
      smooth_full_title: "Start Smooth Full Mode",
      smooth_full_body: "Smooth will start in full mode and may replace or hide the Windows 11 taskbar based on your config. You can restore the Explorer taskbar anytime via Restore Taskbar.",
      sm_sec_general: "General & Shortcuts",
      sm_sec_look: "Look & Glass",
      sm_sec_bar: "Bar Layout",
      sm_sec_home: "Home Panel",
      sm_lang: "UI Language",
      sm_size: "Bar Size",
      sm_clock: "Clock Format",
      sm_replace_taskbar: "Replace Windows taskbar",
      sm_win_key: "Bind Windows key to Smooth",
      sm_alt_tab: "Smooth Alt+Tab switcher",
      sm_clips_key: "Clipboard shortcut",
      sm_theme: "Theme",
      sm_glass: "Glass Style",
      sm_tint: "Tint Opacity",
      sm_style: "Motion Style",
      sm_speed: "Animation Speed",
      sm_accent: "Accent Color",
      sm_edge: "Bar Edge",
      sm_hide: "Auto-Hide",
      sm_all_screens: "Show on all monitors",
      sm_floating: "Floating panels",
      sm_magnify: "Magnify icons on hover",
      sm_labels: "Show labels",
      sm_reserve: "Reserve screen work area",
      sm_show_desktop: "Show Desktop button",
      sm_media: "Media Player",
      sm_timer: "Focus Timer",
      sm_todo: "Todo List",
      sm_notifications: "Notifications",
      sm_calendar: "Calendar",
      sm_focus_min: "Focus session minutes",
      // Settings view
      settings_title: "Application Settings",
      settings_sub: "Appearance, motion profiles, engine diagnostics, and Python backups",
      diag_refresh: "Refresh Diagnostics",
      open_data_dir: "Data Folder",
      set_appearance: "Appearance & Neon",
      set_theme_mode: "Color Mode",
      theme_dark: "Dark (Obsidian)",
      theme_light: "Light",
      set_global_accent: "Accent Color & Neon Glow",
      set_neon_level: "Neon Glow Intensity",
      set_motion: "Transition Smoothness",
      motion_smooth: "Smooth",
      motion_snappy: "Snappy",
      motion_reduced: "Reduced",
      set_behavior: "System & Behavior",
      set_language: "Language",
      set_start_win: "Launch Ouzen at Windows startup",
      set_close_tray: "Minimize to system tray on close",
      set_widgets_vis: "Show desktop widgets",
      set_snap_grid: "Editor snap grid",
      snap_off: "Off",
      set_diagnostics: "Integrated Engines Diagnostics",
      diag_state_label: "State & Backups",
      open_peco_logs: "Open PecoFence Logs",
      set_backups: "Backups & About",
      backup_create: "Create Backup",
      reset_defaults: "Reset Defaults",
      reset_title: "Reset to Defaults",
      reset_body: "This resets appearance, motion, behavior, and desktop widgets back to their v3.0 defaults (undo snapshot preserved for widgets).",
      backup_empty: "No backups created yet.",
      backup_restore: "Restore",
      about_stack: "Built with Rust + Python 3.12 · Integrates PecoFence & Smooth (GPL-3.0)",
    },
  };

  let appState = null;
  let appVersion = "3.0.0";
  let catalog = [];
  let pecoStatus = { available: true, active: false, ready: false, stopping: false, conflict: false };
  let smoothStatus = { available: false, running: false, trialMode: false, win11Supported: true, osBuild: 0, configPath: "" };
  let smoothConfig = null;
  let pyStatus = { available: false, bundled: false, pythonVersion: "", latencyMs: 0 };
  let telemetry = { cpu: 18, ram: 38, battery: 100, ac: true, diskUsedPct: 44, time: "13:45", sec: "00", dateAr: "السبت، 24 أكتوبر", dateEn: "Sat, Oct 24", nextPrayer: "العصر", nextPrayerIn: "01:24:10", nextPrayerIndex: 2 };
  let workArea = { x: 0, y: 0, width: 1920, height: 1040 };
  let subview = "gallery";
  let activeCategory = "all";
  let selectedId = null;
  let undoState = { canUndo: false, canRedo: false };
  let modalCallback = null;
  let toastTimer = null;
  let dragging = null;
  let lastActiveTab = null;
  let lastGalleryKey = "";

  const $ = (id) => document.getElementById(id);

  function t(key) {
    const lang = appState?.language === "en" ? "en" : "ar";
    return I18N[lang][key] || key;
  }

  function escapeHtml(s) {
    return String(s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  }

  function hexToRgb(hex) {
    const clean = String(hex || "").replace("#", "");
    if (/^[0-9a-fA-F]{6}$/.test(clean)) {
      return [
        parseInt(clean.slice(0, 2), 16),
        parseInt(clean.slice(2, 4), 16),
        parseInt(clean.slice(4, 6), 16),
      ];
    }
    return [255, 89, 0];
  }

  function post(type, payload = {}) {
    if (window.ipc && typeof window.ipc.postMessage === "function") {
      window.ipc.postMessage(JSON.stringify({ type, ...payload }));
    }
  }

  function showToast(msg) {
    const el = $("toast");
    el.textContent = msg;
    el.classList.remove("hidden");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.add("hidden"), 2500);
  }

  function openModal(title, body, onConfirm) {
    $("modal-title").textContent = title;
    $("modal-body").textContent = body;
    modalCallback = onConfirm;
    $("modal-backdrop").classList.remove("hidden");
    post("modalState", { open: true });
  }

  function closeModal() {
    $("modal-backdrop").classList.add("hidden");
    modalCallback = null;
    post("modalState", { open: false });
  }

  function applyGlobalTokens() {
    if (!appState) return;
    const accent = appState.accentColor || "#FF5900";
    const [r, g, b] = hexToRgb(accent);
    const hr = Math.min(255, r + 18);
    const hg = Math.min(255, g + 18);
    const hb = Math.min(255, b + 18);
    const onAcc = accent.toUpperCase() === "#FCFCFD" ? "#0B1018" : "#FFFFFF";
    const neon = Math.max(0, Math.min(100, Number(appState.neonIntensity ?? 55))) / 100;
    const root = document.documentElement.style;
    root.setProperty("--accent", accent);
    root.setProperty("--accent-hover", `rgb(${hr}, ${hg}, ${hb})`);
    root.setProperty("--accent-rgb", `${r}, ${g}, ${b}`);
    root.setProperty("--on-accent", onAcc);
    root.setProperty("--neon-scale", neon.toFixed(2));
    document.documentElement.dataset.motion = appState.motionMode || "smooth";
  }

  function positionTubelight(instant = false) {
    const nav = $("tubelight-nav");
    const lamp = $("nav-tubelight");
    const active = nav?.querySelector(".nav-tab.active");
    if (!nav || !lamp || !active) return;
    const navRect = nav.getBoundingClientRect();
    const btnRect = active.getBoundingClientRect();
    if (btnRect.width <= 0) return;
    const left = btnRect.left - navRect.left;
    if (instant) {
      lamp.style.transition = "none";
      lamp.style.width = `${btnRect.width}px`;
      lamp.style.transform = `translate3d(${left}px, 0, 0)`;
      void lamp.offsetWidth;
      lamp.style.transition = "";
    } else {
      lamp.style.width = `${btnRect.width}px`;
      lamp.style.transform = `translate3d(${left}px, 0, 0)`;
    }
  }

  function applyLocaleAndTheme() {
    if (!appState) return;
    const isEn = appState.language === "en";
    const isLight = appState.theme === "light";
    document.documentElement.lang = isEn ? "en" : "ar";
    document.documentElement.dir = isEn ? "ltr" : "rtl";
    document.documentElement.dataset.theme = isLight ? "light" : "dark";
    applyGlobalTokens();

    $("brand-ver").textContent = `v${appVersion}`;
    $("lang-label").textContent = isEn ? "AR" : "EN";
    $("theme-icon-moon").classList.toggle("hidden", isLight);
    $("theme-icon-sun").classList.toggle("hidden", !isLight);
    $("btn-startup").classList.toggle("on", !!appState.startWithWindows);

    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (key) el.textContent = t(key);
    });

    const g = Number(appState.snapGrid ?? 16);
    $("canvas-subtitle").textContent = g > 0
      ? t("canvas_sub_grid").replace("{g}", String(g))
      : t("canvas_sub_free");

    updateNavTabs();
    updateWidgetsHeader();
    const galleryKey = `${appState.language}|${activeCategory}|${catalog.length}`;
    if (galleryKey !== lastGalleryKey) {
      renderGallery();
      lastGalleryKey = galleryKey;
    } else {
      updateLiveTelemetryDOM();
    }
    if (subview === "editor" || appState.activeTab === "widgets") renderEditor();
    renderPecoFence();
    renderSmoothStatus();
    renderSettingsPanel();
    reportPecoBounds();
    requestAnimationFrame(() => positionTubelight(false));
  }

  function updateWidgetsHeader() {
    if (!appState) return;
    if (subview === "gallery") {
      $("widgets-heading").textContent = t("gallery_title");
      $("widgets-subtitle").textContent = t("gallery_sub");
    } else {
      $("widgets-heading").textContent = t("editor_heading");
      $("widgets-subtitle").textContent = t("editor_heading_sub");
    }
    $("subtab-gallery").classList.toggle("active", subview === "gallery");
    $("subtab-editor").classList.toggle("active", subview === "editor");
    $("subview-gallery").classList.toggle("active", subview === "gallery");
    $("subview-editor").classList.toggle("active", subview === "editor");
    $("active-count").textContent = String(appState.widgets.length);
    const vis = !!appState.widgetsVisible;
    $("widgets-vis-led").className = "status-led " + (vis ? "on" : "");
    $("widgets-vis-label").textContent = vis ? t("widgets_shown") : t("widgets_hidden");
  }

  function updateNavTabs() {
    if (!appState) return;
    const tab = TAB_ORDER.includes(appState.activeTab) ? appState.activeTab : "widgets";
    const changed = lastActiveTab !== null && lastActiveTab !== tab;
    const prevIdx = TAB_ORDER.indexOf(lastActiveTab || tab);
    const nextIdx = TAB_ORDER.indexOf(tab);
    const dirMul = document.documentElement.dir === "rtl" ? -1 : 1;
    const enterCls = (nextIdx >= prevIdx ? 1 : -1) * dirMul >= 0 ? "enter-from-next" : "enter-from-prev";

    document.querySelectorAll(".nav-tab").forEach((btn) => {
      const isActive = btn.dataset.tab === tab;
      btn.classList.toggle("active", isActive);
      if (isActive) btn.setAttribute("aria-current", "page");
      else btn.removeAttribute("aria-current");
    });

    TAB_ORDER.forEach((name) => {
      const view = $(`view-${name}`);
      if (!view) return;
      const isActive = name === tab;
      view.classList.remove("enter-from-next", "enter-from-prev");
      view.classList.toggle("active", isActive);
      if (isActive && changed) {
        void view.offsetWidth;
        view.classList.add(enterCls);
        if (name === "widgets" && subview === "gallery") staggerCards("#widget-gallery-grid .w-card");
        if (name === "settings") staggerCards("#view-settings .settings-card");
        if (name === "smooth") staggerCards("#view-smooth .settings-card");
      }
    });

    lastActiveTab = tab;
    requestAnimationFrame(() => positionTubelight(!changed && prevIdx === nextIdx));
  }

  function staggerCards(selector) {
    document.querySelectorAll(selector).forEach((el, idx) => {
      el.style.setProperty("--i", String(Math.min(idx, 8)));
      el.classList.remove("animate-stagger");
      void el.offsetWidth;
      el.classList.add("animate-stagger");
    });
  }

  function previewHtmlFor(kind, cfg = {}) {
    const isEn = appState?.language === "en";
    const ar = !isEn;
    switch (kind) {
      case "digital_clock":
        return `
          <div class="prev-time" dir="ltr"><span data-live="time">${telemetry.time}</span><small>:<span data-live="sec">${telemetry.sec}</span></small></div>
          <div class="prev-sub" data-live="date">${isEn ? telemetry.dateEn : telemetry.dateAr}</div>
        `;
      case "prayer_times": {
        const names = t("prayers");
        const activeIdx = Number.isInteger(telemetry.nextPrayerIndex) ? telemetry.nextPrayerIndex : 2;
        const pts = names.map((n, i) => `<div class="prev-pt ${i === activeIdx ? "active" : ""}" data-prayer-idx="${i}"><i></i><span>${n}</span></div>`).join("");
        return `
          <div class="prev-sub" style="text-align:center">${t("next_prayer_prefix")} <strong style="color:var(--text)" data-live="nextPrayer">${escapeHtml(telemetry.nextPrayer)}</strong></div>
          <div class="prev-time" dir="ltr" style="font-size:22px;text-align:center" data-live="nextPrayerIn">${telemetry.nextPrayerIn}</div>
          <div class="prev-timeline" data-live="prayerDots">${pts}</div>
        `;
      }
      case "system_monitor":
        return `
          <div class="prev-sys">
            <div class="prev-ring" data-live="cpuRing" style="background:conic-gradient(var(--accent) 0deg ${Math.round(telemetry.cpu * 3.6)}deg, var(--elevated) 0deg)">
              <span data-live="cpu" dir="ltr">${telemetry.cpu}%</span>
            </div>
            <div class="prev-bars">
              <div class="prev-bar-row"><div><span>CPU</span><strong data-live="cpu" dir="ltr">${telemetry.cpu}%</strong></div><div class="prev-bar"><span data-live="cpuBar" style="width:${telemetry.cpu}%"></span></div></div>
              <div class="prev-bar-row"><div><span>RAM</span><strong data-live="ram" dir="ltr">${telemetry.ram}%</strong></div><div class="prev-bar"><span data-live="ramBar" style="width:${telemetry.ram}%"></span></div></div>
            </div>
          </div>
        `;
      case "weekly_calendar": {
        const days = t("days");
        const dow = new Date().getDay();
        const cols = days.map((d, i) => `<div class="prev-day ${i === dow ? "today" : ""}">${d}</div>`).join("");
        return `<div class="prev-week">${cols}</div>`;
      }
      case "weather":
        return `
          <div style="display:flex;align-items:center;justify-content:space-between">
            <div>
              <div class="prev-time" dir="ltr" style="font-size:30px">${escapeHtml(cfg.tempC || "22")}°</div>
              <div class="prev-sub">${t("weather_partly")} · ${escapeHtml(cfg.city || (ar ? "القدس" : "Jerusalem"))}</div>
            </div>
            <svg viewBox="0 0 48 48" width="46" height="46" fill="none">
              <circle cx="29" cy="18" r="8" fill="var(--accent)" opacity="0.9"/>
              <path d="M12 34h20a7 7 0 0 0 1-13.9A9 9 0 0 0 15.8 22 6 6 0 0 0 12 34z" fill="currentColor" opacity="0.22" stroke="currentColor" stroke-width="1.6"/>
            </svg>
          </div>
        `;
      case "quick_notes": {
        const lines = (cfg.lines || (ar ? "مراجعة المهام اليومية\nتنظيم سطح المكتب\nمتابعة المشروع" : "Review daily tasks\nOrganize desktop\nShip v3.0"))
          .split("\n").slice(0, 3);
        return `<div class="prev-notes">${lines.map((l) => `<div class="prev-note-line">${escapeHtml(l)}</div>`).join("")}</div>`;
      }
      case "focus_timer":
        return `
          <div style="display:grid;place-items:center">
            <div class="prev-ring" style="width:74px;height:74px;background:conic-gradient(var(--accent) 0deg 270deg, var(--elevated) 0deg)">
              <span dir="ltr" style="width:58px;height:58px;font-size:15px">${String(cfg.minutes || 25).padStart(2, "0")}:00</span>
            </div>
          </div>
        `;
      case "media_player":
        return `
          <div style="text-align:center">
            <div class="prev-wave">
              <i style="height:8px"></i><i style="height:16px"></i><i style="height:12px"></i><i style="height:20px"></i>
              <i style="height:14px"></i><i style="height:9px"></i><i style="height:18px"></i><i style="height:11px"></i>
            </div>
            <div class="prev-sub" style="color:var(--text);font-weight:700">${escapeHtml(cfg.track || t("music_track"))}</div>
            <div style="display:flex;justify-content:center;gap:14px;margin-top:4px;color:var(--muted);font-size:12px" dir="ltr">
              <span>⏮</span><span style="color:var(--accent)">▶</span><span>⏭</span>
            </div>
          </div>
        `;
      case "world_clock":
        return `
          <div class="prev-time" dir="ltr" style="font-size:28px" data-live="time">${telemetry.time}</div>
          <div class="prev-sub">${escapeHtml(cfg.city || "Riyadh")} · <span dir="ltr" style="unicode-bidi:isolate">UTC+${Math.round((Number(cfg.utcOffset || 180)) / 60)}</span></div>
        `;
      case "battery":
        return `
          <div class="prev-bar-row">
            <div><span data-live="batteryLabel">${telemetry.ac ? t("plugged_in") : t("on_battery")}</span><strong data-live="battery" dir="ltr">${telemetry.battery}%</strong></div>
            <div class="prev-bar" style="height:10px"><span data-live="batteryBar" style="width:${telemetry.battery}%"></span></div>
          </div>
        `;
      case "storage":
        return `
          <div class="prev-bar-row">
            <div><span dir="ltr" style="unicode-bidi:isolate">${escapeHtml(cfg.drive || "C:")}</span><strong data-live="disk" dir="ltr">${telemetry.diskUsedPct}%</strong></div>
            <div class="prev-bar" style="height:10px"><span data-live="diskBar" style="width:${telemetry.diskUsedPct}%"></span></div>
          </div>
        `;
      case "todo_list":
        return `
          <div class="prev-notes">
            <div class="prev-note-line">${t("todo_1")}</div>
            <div class="prev-note-line" style="opacity:0.55;text-decoration:line-through">${t("todo_2")}</div>
            <div class="prev-note-line">${t("todo_3")}</div>
          </div>
        `;
      default:
        return `<div class="prev-sub">—</div>`;
    }
  }

  // Zero-thrash in-place DOM telemetry update (no innerHTML rebuilds!)
  function updateLiveTelemetryDOM() {
    const isEn = appState?.language === "en";
    const cpu = Number(telemetry.cpu ?? 0);
    const ram = Number(telemetry.ram ?? 0);
    const bat = Number(telemetry.battery ?? 0);
    const disk = Number(telemetry.diskUsedPct ?? 0);
    const nextIdx = Number.isInteger(telemetry.nextPrayerIndex) ? telemetry.nextPrayerIndex : 2;

    document.querySelectorAll('[data-live="time"], [data-live="smoothClock"]').forEach((el) => { el.textContent = telemetry.time; });
    document.querySelectorAll('[data-live="sec"]').forEach((el) => { el.textContent = telemetry.sec; });
    document.querySelectorAll('[data-live="date"]').forEach((el) => { el.textContent = isEn ? telemetry.dateEn : telemetry.dateAr; });
    document.querySelectorAll('[data-live="nextPrayer"]').forEach((el) => { el.textContent = telemetry.nextPrayer; });
    document.querySelectorAll('[data-live="nextPrayerIn"]').forEach((el) => { el.textContent = telemetry.nextPrayerIn; });
    document.querySelectorAll('[data-live="prayerDots"] .prev-pt').forEach((pt) => {
      pt.classList.toggle("active", Number(pt.dataset.prayerIdx) === nextIdx);
    });
    document.querySelectorAll('[data-live="cpu"]').forEach((el) => { el.textContent = `${cpu}%`; });
    document.querySelectorAll('[data-live="cpuBar"]').forEach((el) => { el.style.width = `${cpu}%`; });
    document.querySelectorAll('[data-live="cpuRing"]').forEach((el) => {
      el.style.background = `conic-gradient(var(--accent) 0deg ${Math.round(cpu * 3.6)}deg, var(--elevated) 0deg)`;
    });
    document.querySelectorAll('[data-live="ram"]').forEach((el) => { el.textContent = `${ram}%`; });
    document.querySelectorAll('[data-live="ramBar"]').forEach((el) => { el.style.width = `${ram}%`; });
    document.querySelectorAll('[data-live="battery"]').forEach((el) => { el.textContent = `${bat}%`; });
    document.querySelectorAll('[data-live="batteryBar"]').forEach((el) => { el.style.width = `${bat}%`; });
    document.querySelectorAll('[data-live="batteryLabel"]').forEach((el) => { el.textContent = telemetry.ac ? t("plugged_in") : t("on_battery"); });
    document.querySelectorAll('[data-live="disk"]').forEach((el) => { el.textContent = `${disk}%`; });
    document.querySelectorAll('[data-live="diskBar"]').forEach((el) => { el.style.width = `${disk}%`; });
  }

  function renderGallery() {
    const grid = $("widget-gallery-grid");
    if (!grid || !catalog.length) return;
    const isEn = appState?.language === "en";
    const items = activeCategory === "all" ? catalog : catalog.filter((c) => c.category === activeCategory);
    grid.innerHTML = items.map((item, idx) => `
      <article class="w-card animate-stagger" style="--i:${Math.min(idx, 8)}">
        <div class="w-card-head">
          <div class="w-card-title">
            <span class="w-card-dot"></span>
            <span>${escapeHtml(isEn ? item.titleEn : item.titleAr)}</span>
          </div>
          <span class="w-cat-tag">${t(item.category === "clock" ? "cat_clock" : item.category === "system" ? "cat_system" : "cat_prod")}</span>
        </div>
        <div class="w-preview">${previewHtmlFor(item.kind)}</div>
        <div class="w-card-foot">
          <button type="button" class="lg-btn sm" data-add-kind="${item.kind}">${t("add_btn")}</button>
        </div>
      </article>
    `).join("");

    grid.querySelectorAll("[data-add-kind]").forEach((btn) => {
      btn.addEventListener("click", () => {
        post("addWidget", { kind: btn.dataset.addKind });
        showToast(t("toast_added"));
      });
    });
  }

  function getSelectedWidget() {
    if (!appState?.widgets.length) return null;
    let found = appState.widgets.find((w) => w.id === selectedId);
    if (!found) {
      found = appState.widgets[0];
      selectedId = found.id;
    }
    return found;
  }

  function renderEditor() {
    if (!appState) return;
    $("btn-undo").disabled = !undoState.canUndo;
    $("btn-redo").disabled = !undoState.canRedo;

    const chips = $("editor-widget-chips");
    chips.innerHTML = appState.widgets.map((w) => `
      <button type="button" class="w-chip ${w.id === selectedId ? "active" : ""}" data-select-id="${escapeHtml(w.id)}">
        ${escapeHtml(w.title)}
      </button>
    `).join("");
    chips.querySelectorAll("[data-select-id]").forEach((btn) => {
      btn.addEventListener("click", () => {
        selectedId = btn.dataset.selectId;
        renderEditor();
      });
    });

    const w = getSelectedWidget();
    const has = !!w;
    $("editor-controls").classList.toggle("hidden", !has);
    $("editor-empty-msg").classList.toggle("hidden", has);
    $("btn-center-widget").disabled = !has;
    $("btn-delete-widget").disabled = !has;
    $("btn-apply-desktop").disabled = !has;

    if (w) {
      $("ctrl-scale").value = w.scale;
      $("val-scale").textContent = `${w.scale}%`;
      $("ctrl-opacity").value = w.opacity;
      $("val-opacity").textContent = `${w.opacity}%`;
      $("ctrl-blur").value = w.blur;
      $("val-blur").textContent = `${w.blur}%`;
      $("ctrl-neon").value = w.neonIntensity;
      $("val-neon").textContent = `${w.neonIntensity}%`;
      $("ctrl-enabled").checked = !!w.enabled;
      $("ctrl-locked").checked = !!w.locked;
      $("selected-coords").textContent = `x: ${w.x} · y: ${w.y}`;

      const sw = $("accent-swatches");
      sw.innerHTML = SWATCHES.map((c) => `
        <button type="button" class="swatch ${w.accent.toUpperCase() === c.toUpperCase() ? "active" : ""}"
                style="background:${c}" data-accent="${c}" aria-label="${c}"></button>
      `).join("");
      sw.querySelectorAll("[data-accent]").forEach((b) => {
        b.addEventListener("click", () => {
          w.accent = b.dataset.accent;
          post("updateWidget", { widget: w, pushUndo: true });
          renderEditor();
        });
      });

      renderSpecificConfig(w);
    }

    renderStage();
  }

  function renderSpecificConfig(w) {
    const box = $("specific-config");
    const cfg = w.config || {};
    const isEn = appState.language === "en";
    let html = "";
    if (w.kind === "prayer_times") {
      const opts = CITIES.map((c) => `<option value="${c.id}" ${cfg.city === c.id ? "selected" : ""}>${isEn ? c.en : c.ar}</option>`).join("");
      html = `
        <label class="cfg-field"><span>${t("cfg_city")}</span><select id="cfg-city">${opts}</select></label>
        <label class="cfg-field"><span>${t("cfg_method")}</span>
          <select id="cfg-method">
            <option value="mwl" ${cfg.method === "mwl" ? "selected" : ""}>MWL</option>
            <option value="egyptian" ${cfg.method === "egyptian" ? "selected" : ""}>Egyptian</option>
            <option value="isna" ${cfg.method === "isna" ? "selected" : ""}>ISNA</option>
            <option value="karachi" ${cfg.method === "karachi" ? "selected" : ""}>Karachi</option>
          </select>
        </label>
        <label class="cfg-field"><span>${t("cfg_asr")}</span>
          <select id="cfg-asr">
            <option value="standard" ${cfg.asr !== "hanafi" ? "selected" : ""}>Standard</option>
            <option value="hanafi" ${cfg.asr === "hanafi" ? "selected" : ""}>Hanafi</option>
          </select>
        </label>
      `;
    } else if (w.kind === "quick_notes") {
      html = `<label class="cfg-field"><span>${t("cfg_notes")}</span><textarea id="cfg-lines">${escapeHtml(cfg.lines || "")}</textarea></label>`;
    } else if (w.kind === "weather") {
      html = `
        <label class="cfg-field"><span>${t("cfg_city")}</span><input id="cfg-wcity" value="${escapeHtml(cfg.city || "")}" /></label>
        <label class="cfg-field"><span>${t("cfg_temp")}</span><input id="cfg-temp" type="number" min="-30" max="55" value="${escapeHtml(cfg.tempC || "22")}" /></label>
      `;
    } else if (w.kind === "focus_timer") {
      html = `<label class="cfg-field"><span>${t("cfg_minutes")}</span><input id="cfg-minutes" type="number" min="5" max="120" value="${escapeHtml(cfg.minutes || "25")}" /></label>`;
    } else if (w.kind === "storage") {
      html = `<label class="cfg-field"><span>${t("cfg_drive")}</span><input id="cfg-drive" maxlength="3" dir="ltr" value="${escapeHtml(cfg.drive || "C:")}" /></label>`;
    } else if (w.kind === "digital_clock") {
      html = `<label class="switch-row"><span>${t("cfg_format24")}</span><input id="cfg-f24" type="checkbox" class="toggle-input" ${cfg.format24 !== "false" ? "checked" : ""}/><span class="toggle-track"></span></label>`;
    }
    box.innerHTML = html;

    const syncCfg = (fn) => {
      fn();
      post("updateWidget", { widget: w, pushUndo: true });
      renderStage();
    };
    const bind = (id, fn) => {
      const el = $(id);
      if (el) el.addEventListener("change", () => syncCfg(() => fn(el)));
    };
    bind("cfg-city", (el) => {
      const c = CITIES.find((x) => x.id === el.value) || CITIES[0];
      w.config.city = c.id; w.config.lat = String(c.lat); w.config.lon = String(c.lon); w.config.utcOffset = String(c.off);
    });
    bind("cfg-method", (el) => { w.config.method = el.value; });
    bind("cfg-asr", (el) => { w.config.asr = el.value; });
    bind("cfg-lines", (el) => { w.config.lines = el.value; });
    bind("cfg-wcity", (el) => { w.config.city = el.value; });
    bind("cfg-temp", (el) => { w.config.tempC = el.value; });
    bind("cfg-minutes", (el) => { w.config.minutes = el.value; w.config.remainingSec = String(Math.max(60, Number(el.value) * 60)); });
    bind("cfg-drive", (el) => { w.config.drive = el.value.toUpperCase(); });
    bind("cfg-f24", (el) => { w.config.format24 = String(el.checked); });
  }

  function applyStageWidgetInline(el, w, scale) {
    const wScaled = w.width * (w.scale / 100) * scale;
    const hScaled = w.height * (w.scale / 100) * scale;
    const left = (w.x - workArea.x) * scale;
    const top = (w.y - workArea.y) * scale;
    const [ar, ag, ab] = hexToRgb(w.accent);
    const glowAlpha = (w.neonIntensity / 100) * 0.48;
    const sel = w.id === selectedId;
    el.style.left = `${left}px`;
    el.style.top = `${top}px`;
    el.style.width = `${Math.max(120, wScaled)}px`;
    el.style.height = `${Math.max(76, hScaled)}px`;
    el.style.opacity = `${Math.max(0.32, w.opacity / 100)}`;
    el.style.boxShadow = `0 0 ${Math.round(w.neonIntensity * 0.45)}px rgba(${ar},${ag},${ab},${glowAlpha.toFixed(2)}),0 8px 22px rgba(0,0,0,0.34)`;
    el.style.borderColor = sel ? w.accent : "rgba(66,87,138,0.52)";
  }

  function renderStage() {
    const stage = $("placement-stage");
    const container = $("stage-items");
    if (!stage || !container || !appState) return;
    const rect = stage.getBoundingClientRect();
    const sw = rect.width || 760;
    const sh = rect.height || 440;
    const scale = Math.min(sw / Math.max(1, workArea.width), sh / Math.max(1, workArea.height));

    container.innerHTML = appState.widgets.map((w) => {
      const sel = w.id === selectedId;
      return `
        <div class="stage-widget ${sel ? "selected" : ""} ${w.enabled ? "" : "disabled-item"}" data-stage-id="${escapeHtml(w.id)}">
          <span class="stage-handle tl"></span>
          <span class="stage-handle tr"></span>
          <span class="stage-handle bl"></span>
          <span class="stage-handle br"></span>
          <div style="font-size:11px;color:var(--muted);margin-bottom:3px;display:flex;justify-content:space-between">
            <span>${escapeHtml(w.title)}</span>
            ${w.locked ? "<span>🔒</span>" : ""}
          </div>
          <div style="transform:scale(${Math.min(1, Math.max(0.7, scale * 1.15)).toFixed(2)});transform-origin:center">
            ${previewHtmlFor(w.kind, w.config)}
          </div>
        </div>
      `;
    }).join("");

    container.querySelectorAll("[data-stage-id]").forEach((el) => {
      const w = appState.widgets.find((item) => item.id === el.dataset.stageId);
      if (w) applyStageWidgetInline(el, w, scale);
      el.addEventListener("pointerdown", (ev) => {
        const id = el.dataset.stageId;
        selectedId = id;
        const ww = appState.widgets.find((item) => item.id === id);
        if (!ww) return;
        renderEditor();
        if (ww.locked) return;
        dragging = { id, startX: ev.clientX, startY: ev.clientY, origX: ww.x, origY: ww.y, scale, moved: false };
        ev.preventDefault();
      });
    });
  }

  window.addEventListener("pointermove", (ev) => {
    if (!dragging || !appState) return;
    const w = appState.widgets.find((item) => item.id === dragging.id);
    if (!w) return;
    const dx = (ev.clientX - dragging.startX) / Math.max(0.05, dragging.scale);
    const dy = (ev.clientY - dragging.startY) / Math.max(0.05, dragging.scale);
    if (Math.abs(dx) > 2 || Math.abs(dy) > 2) dragging.moved = true;
    const rawX = dragging.origX + dx;
    const rawY = dragging.origY + dy;
    const grid = Number(appState.snapGrid ?? 16);
    const snap = (v) => (grid > 0 ? Math.round(v / grid) * grid : Math.round(v));
    w.x = Math.max(workArea.x, Math.min(workArea.x + workArea.width - 120, snap(rawX)));
    w.y = Math.max(workArea.y, Math.min(workArea.y + workArea.height - 80, snap(rawY)));
    $("selected-coords").textContent = `x: ${w.x} · y: ${w.y}`;
    const el = $("stage-items")?.querySelector(`[data-stage-id="${CSS.escape(w.id)}"]`);
    if (el) applyStageWidgetInline(el, w, dragging.scale);
  });

  window.addEventListener("pointerup", () => {
    if (!dragging || !appState) return;
    const w = appState.widgets.find((item) => item.id === dragging.id);
    const didMove = dragging.moved;
    dragging = null;
    if (didMove && w) post("updateWidget", { widget: w, pushUndo: true });
  });

  // ==================== PECOFENCE ====================
  function renderPecoFence() {
    if (!appState) return;
    const s = pecoStatus;
    $("ctrl-peco-startup").checked = !!appState.pecofenceStartup;

    let label = t("peco_stopped");
    let ledCls = "status-led";
    let hint = "";
    if (!s.available) {
      label = t("peco_missing"); ledCls = "status-led warn"; hint = t("peco_missing");
    } else if (s.conflict) {
      label = t("peco_conflict"); ledCls = "status-led warn"; hint = t("peco_conflict");
    } else if (s.ready) {
      label = t("peco_active"); ledCls = "status-led on";
    } else if (s.active) {
      label = t("peco_starting"); ledCls = "status-led warn";
    }
    $("peco-status-text").textContent = label;
    $("peco-led").className = ledCls;
    $("peco-hint").textContent = hint;

    const noteEl = $("peco-activation-msg");
    if (s.activationMessage) {
      noteEl.textContent = s.activationMessage;
      noteEl.title = s.activationMessage;
      noteEl.classList.remove("hidden");
    } else {
      noteEl.classList.add("hidden");
    }

    $("btn-peco-stop").classList.toggle("hidden", !s.active);
    $("btn-peco-restore").classList.toggle("hidden", !s.activationSnapshot);
    $("btn-peco-enable").disabled = !s.available || s.conflict || s.active;

    const showSlot = s.ready && !s.stopping;
    $("peco-locked-view").classList.toggle("hidden", showSlot);
    $("peco-inline-slot").classList.toggle("hidden", !showSlot);
    $("peco-loading").classList.toggle("hidden", !showSlot || !!s.inlineAttached);
  }

  function reportPecoBounds() {
    if (!appState) return;
    const onPeco = appState.activeTab === "pecofence";
    const slot = $("peco-inline-slot");
    if (!onPeco || !pecoStatus.ready || slot.classList.contains("hidden")) {
      post("pecoBounds", { visible: false, x: 0, y: 0, width: 0, height: 0 });
      return;
    }
    const r = slot.getBoundingClientRect();
    const dpr = window.devicePixelRatio || 1;
    post("pecoBounds", {
      visible: r.width >= 60 && r.height >= 40,
      x: Math.round(r.left * dpr),
      y: Math.round(r.top * dpr),
      width: Math.round(r.width * dpr),
      height: Math.round(r.height * dpr),
    });
  }

  // ==================== SMOOTH ====================
  function renderSmoothStatus() {
    if (!appState) return;
    const s = smoothStatus;
    $("ctrl-smooth-startup").checked = !!appState.smoothStartup;

    let label = t("smooth_stopped");
    let ledCls = "status-led";
    if (!s.available) {
      label = t("smooth_missing"); ledCls = "status-led warn";
    } else if (s.running && s.trialMode) {
      label = t("smooth_trial"); ledCls = "status-led warn";
    } else if (s.running) {
      label = t("smooth_running"); ledCls = "status-led on";
    }
    $("smooth-status-text").textContent = label;
    $("smooth-led").className = ledCls;

    const badge = $("smooth-build-badge");
    badge.textContent = s.osBuild ? `Build ${s.osBuild}` : "Win11";
    badge.className = "engine-badge mono-val " + (s.win11Supported ? "ok" : "warn");

    const noteEl = $("smooth-last-msg");
    if (s.lastMessage) {
      noteEl.textContent = s.lastMessage;
      noteEl.classList.remove("hidden");
    } else {
      noteEl.classList.add("hidden");
    }

    if (s.configPath) $("smooth-config-path").textContent = s.configPath;
    $("btn-smooth-try").disabled = !s.available || s.running;
    $("btn-smooth-full").disabled = !s.available || s.running;
    $("btn-smooth-stop").classList.toggle("hidden", !s.running);
    $("btn-smooth-settings").disabled = !s.available;
    $("btn-smooth-restore").disabled = !s.available;
  }

  function applySmoothPreviewFromForm() {
    const stage = $("smooth-preview-stage");
    const mock = $("smooth-bar-mock");
    if (!stage || !mock) return;
    stage.dataset.edge = $("sm-bar-edge")?.value || "bottom";
    stage.dataset.glass = $("sm-look-glass")?.value || "live";
    const themeVal = $("sm-look-theme")?.value || "dark";
    stage.dataset.smoothTheme = themeVal === "auto" ? (appState?.theme || "dark") : themeVal;
    const tint = Number($("sm-look-tint")?.value || 0.72);
    mock.style.setProperty("--sm-tint", tint.toFixed(2));
    const acc = smoothConfig?.look?.accent || appState?.accentColor || "#FF5900";
    const [r, g, b] = hexToRgb(acc);
    mock.style.setProperty("--sm-accent", acc);
    mock.style.setProperty("--sm-accent-rgb", `${r}, ${g}, ${b}`);
  }

  function populateSmoothConfig(cfg) {
    if (!cfg) return;
    smoothConfig = cfg;
    if (cfg.path) $("smooth-config-path").textContent = cfg.path;
    const setVal = (id, v) => { const el = $(id); if (el && v !== undefined) el.value = String(v); };
    const setChk = (id, v) => { const el = $(id); if (el) el.checked = !!v; };

    const g = cfg.general || {};
    setVal("sm-general-language", g.language);
    setVal("sm-general-size", g.size);
    setVal("sm-general-clock", g.clock);
    setChk("sm-general-replace_taskbar", g.replace_taskbar);
    setChk("sm-general-win_key", g.win_key);
    setChk("sm-general-alt_tab", g.alt_tab);
    setChk("sm-general-clips_key", g.clips_key);

    const l = cfg.look || {};
    setVal("sm-look-theme", l.theme);
    setVal("sm-look-glass", l.glass);
    setVal("sm-look-tint", l.tint ?? 0.72);
    $("sm-val-tint").textContent = Number(l.tint ?? 0.72).toFixed(2);
    setVal("sm-look-style", l.style);
    setVal("sm-look-speed", l.speed);
    renderSmoothAccentSwatches(l.accent || "#FF5900");

    const b = cfg.bar || {};
    setVal("sm-bar-edge", b.edge);
    setVal("sm-bar-hide", b.hide);
    setChk("sm-bar-all_screens", b.all_screens);
    setChk("sm-bar-floating_panels", b.floating_panels);
    setChk("sm-bar-magnify", b.magnify);
    setChk("sm-bar-labels", b.labels);
    setChk("sm-bar-reserve_space", b.reserve_space);
    setChk("sm-bar-show_desktop", b.show_desktop);

    const h = cfg.home || {};
    setChk("sm-home-media", h.media);
    setChk("sm-home-timer", h.timer);
    setChk("sm-home-todo", h.todo);
    setChk("sm-home-notifications", h.notifications);
    setChk("sm-home-calendar", h.calendar);
    setVal("sm-home-focus_minutes", h.focus_minutes ?? 25);
    $("sm-val-focus").textContent = `${h.focus_minutes ?? 25}m`;

    applySmoothPreviewFromForm();
  }

  function renderSmoothAccentSwatches(activeHex) {
    const sw = $("sm-accent-swatches");
    if (!sw) return;
    sw.innerHTML = SWATCHES.map((c) => `
      <button type="button" class="swatch ${String(activeHex).toUpperCase() === c.toUpperCase() ? "active" : ""}"
              style="background:${c}" data-sm-accent="${c}" aria-label="${c}"></button>
    `).join("");
    sw.querySelectorAll("[data-sm-accent]").forEach((b) => {
      b.addEventListener("click", () => {
        if (!smoothConfig) smoothConfig = { general: {}, look: {}, bar: {}, home: {} };
        smoothConfig.look.accent = b.dataset.smAccent;
        renderSmoothAccentSwatches(b.dataset.smAccent);
        applySmoothPreviewFromForm();
      });
    });
  }

  function collectSmoothConfig() {
    return {
      general: {
        language: $("sm-general-language").value,
        size: $("sm-general-size").value,
        clock: $("sm-general-clock").value,
        replace_taskbar: $("sm-general-replace_taskbar").checked,
        win_key: $("sm-general-win_key").checked,
        alt_tab: $("sm-general-alt_tab").checked,
        clips_key: $("sm-general-clips_key").checked,
      },
      look: {
        theme: $("sm-look-theme").value,
        glass: $("sm-look-glass").value,
        tint: Number($("sm-look-tint").value),
        accent: smoothConfig?.look?.accent || appState?.accentColor || "#FF5900",
        style: $("sm-look-style").value,
        speed: $("sm-look-speed").value,
      },
      bar: {
        edge: $("sm-bar-edge").value,
        hide: $("sm-bar-hide").value,
        all_screens: $("sm-bar-all_screens").checked,
        floating_panels: $("sm-bar-floating_panels").checked,
        magnify: $("sm-bar-magnify").checked,
        labels: $("sm-bar-labels").checked,
        reserve_space: $("sm-bar-reserve_space").checked,
        show_desktop: $("sm-bar-show_desktop").checked,
      },
      home: {
        media: $("sm-home-media").checked,
        timer: $("sm-home-timer").checked,
        todo: $("sm-home-todo").checked,
        notifications: $("sm-home-notifications").checked,
        calendar: $("sm-home-calendar").checked,
        focus_minutes: Number($("sm-home-focus_minutes").value),
      },
    };
  }

  // ==================== SETTINGS ====================
  function renderSettingsPanel() {
    if (!appState) return;
    document.querySelectorAll("[data-set-theme]").forEach((b) => {
      b.classList.toggle("active", b.dataset.setTheme === appState.theme);
    });
    document.querySelectorAll("[data-set-motion]").forEach((b) => {
      b.classList.toggle("active", b.dataset.setMotion === (appState.motionMode || "smooth"));
    });
    document.querySelectorAll("[data-set-lang]").forEach((b) => {
      b.classList.toggle("active", b.dataset.setLang === appState.language);
    });
    document.querySelectorAll("[data-set-snap]").forEach((b) => {
      b.classList.toggle("active", Number(b.dataset.setSnap) === Number(appState.snapGrid ?? 16));
    });

    const sw = $("global-accent-swatches");
    const activeAcc = (appState.accentColor || "#FF5900").toUpperCase();
    sw.innerHTML = SWATCHES.map((c) => `
      <button type="button" class="swatch ${activeAcc === c.toUpperCase() ? "active" : ""}"
              style="background:${c}" data-global-accent="${c}" aria-label="${c}"></button>
    `).join("");
    sw.querySelectorAll("[data-global-accent]").forEach((b) => {
      b.addEventListener("click", () => {
        appState.accentColor = b.dataset.globalAccent;
        applyGlobalTokens();
        post("setAppearance", { accentColor: b.dataset.globalAccent });
      });
    });

    const neon = Number(appState.neonIntensity ?? 55);
    $("set-neon-intensity").value = neon;
    $("set-val-neon").textContent = `${neon}%`;
    $("set-start-win").checked = !!appState.startWithWindows;
    $("set-close-tray").checked = appState.closeToTray !== false;
    $("set-widgets-vis").checked = !!appState.widgetsVisible;

    updateDiagnosticsSummary(null);
  }

  function updateDiagnosticsSummary(diagPayload) {
    const py = diagPayload?.python || pyStatus || {};
    const d = diagPayload?.diagnostics || null;

    $("diag-peco-led").className = "status-led " + (pecoStatus.available ? (pecoStatus.ready ? "on" : "warn") : "");
    $("diag-peco-meta").textContent = d?.pecofence
      ? `${d.pecofence.exePresent ? "OK" : "MISSING"} · ${d.pecofence.manifest?.fileCount ?? 0} files`
      : (pecoStatus.available ? (pecoStatus.ready ? "Ready" : "Installed") : "Missing");

    $("diag-smooth-led").className = "status-led " + (smoothStatus.available ? (smoothStatus.running ? "on" : "warn") : "");
    $("diag-smooth-meta").textContent = d?.smooth
      ? `${d.smooth.exePresent ? "OK" : "MISSING"} · Build ${smoothStatus.osBuild || "?"}`
      : (smoothStatus.available ? `v0.6.0 · Build ${smoothStatus.osBuild || "?"}` : "Missing");

    $("diag-py-led").className = "status-led " + (py.available ? "on" : "warn");
    $("diag-py-meta").textContent = py.available
      ? `v${py.pythonVersion || "3.12"} · ${py.bundled ? "bundled" : "system"} · ${py.latencyMs ?? 0}ms`
      : "Unavailable";

    $("diag-state-meta").textContent = d?.state
      ? `v${d.state.version} · ${d.state.widgetCount} widgets · ${d.state.backupCount} backups`
      : `${appState?.widgets?.length ?? 0} widgets`;
  }

  function renderBackupsList(backups = []) {
    const list = $("backup-list");
    if (!list) return;
    if (!backups.length) {
      list.innerHTML = `<div class="backup-empty">${t("backup_empty")}</div>`;
      return;
    }
    list.innerHTML = backups.map((b) => `
      <div class="backup-item">
        <div class="backup-item-info">
          <span class="backup-item-name" dir="ltr">${escapeHtml(b.name)}</span>
          <span class="backup-item-meta" dir="ltr">v${b.version ?? 3} · ${b.widgetCount ?? 0} widgets · ${Math.max(1, Math.round((b.size || 0) / 1024))} KB</span>
        </div>
        <button type="button" class="lg-btn xs" data-restore-backup="${escapeHtml(b.name)}">${t("backup_restore")}</button>
      </div>
    `).join("");
    list.querySelectorAll("[data-restore-backup]").forEach((btn) => {
      btn.addEventListener("click", () => {
        post("backupRestore", { name: btn.dataset.restoreBackup });
      });
    });
  }

  // ==================== WIRE EVENTS ====================
  $("topbar").addEventListener("mousedown", (e) => {
    if (e.button !== 0) return;
    if (e.target.closest("button, input, label, select, .nav-capsule")) return;
    post("dragWindow");
  });
  $("topbar").addEventListener("dblclick", (e) => {
    if (e.target.closest("button, input, label, select, .nav-capsule")) return;
    post("toggleMaximize");
  });

  $("btn-min").addEventListener("click", () => post("minimize"));
  $("btn-max").addEventListener("click", () => post("toggleMaximize"));
  $("btn-close").addEventListener("click", () => post("closeToTray"));
  $("btn-theme").addEventListener("click", () => post("toggleTheme"));
  $("btn-lang").addEventListener("click", () => post("toggleLanguage"));
  $("btn-startup").addEventListener("click", () => post("toggleStartup"));

  document.querySelectorAll(".nav-tab").forEach((btn) => {
    btn.addEventListener("click", () => post("setTab", { tab: btn.dataset.tab }));
  });

  document.querySelectorAll("[data-subview]").forEach((btn) => {
    btn.addEventListener("click", () => {
      subview = btn.dataset.subview;
      updateWidgetsHeader();
      if (subview === "editor") renderEditor();
    });
  });

  document.querySelectorAll(".filter-pill").forEach((btn) => {
    btn.addEventListener("click", () => {
      activeCategory = btn.dataset.cat;
      document.querySelectorAll(".filter-pill").forEach((p) => p.classList.toggle("active", p === btn));
      lastGalleryKey = "";
      renderGallery();
    });
  });

  $("btn-toggle-desktop-widgets").addEventListener("click", () => post("toggleWidgetsVisible"));

  const bindRange = (id, valId, field) => {
    const el = $(id);
    el.addEventListener("input", () => {
      const w = getSelectedWidget();
      if (!w) return;
      w[field] = Number(el.value);
      $(valId).textContent = `${w[field]}%`;
      const stageEl = $("stage-items")?.querySelector(`[data-stage-id="${CSS.escape(w.id)}"]`);
      const stageRect = $("placement-stage")?.getBoundingClientRect();
      if (stageEl && stageRect) {
        const scale = Math.min(stageRect.width / Math.max(1, workArea.width), stageRect.height / Math.max(1, workArea.height));
        applyStageWidgetInline(stageEl, w, scale);
      }
    });
    el.addEventListener("change", () => {
      const w = getSelectedWidget();
      if (!w) return;
      post("updateWidget", { widget: w, pushUndo: true });
    });
  };
  bindRange("ctrl-scale", "val-scale", "scale");
  bindRange("ctrl-opacity", "val-opacity", "opacity");
  bindRange("ctrl-blur", "val-blur", "blur");
  bindRange("ctrl-neon", "val-neon", "neonIntensity");

  $("ctrl-enabled").addEventListener("change", () => {
    const w = getSelectedWidget();
    if (!w) return;
    w.enabled = $("ctrl-enabled").checked;
    post("updateWidget", { widget: w, pushUndo: true });
    renderStage();
  });
  $("ctrl-locked").addEventListener("change", () => {
    const w = getSelectedWidget();
    if (!w) return;
    w.locked = $("ctrl-locked").checked;
    post("updateWidget", { widget: w, pushUndo: true });
    renderStage();
  });
  $("btn-apply-desktop").addEventListener("click", () => {
    const w = getSelectedWidget();
    if (!w) return;
    post("applyWidget", { widget: w });
    showToast(t("toast_applied"));
  });
  $("btn-center-widget").addEventListener("click", () => {
    const w = getSelectedWidget();
    if (w) post("centerWidget", { id: w.id });
  });
  $("btn-delete-widget").addEventListener("click", () => {
    const w = getSelectedWidget();
    if (!w) return;
    post("deleteWidget", { id: w.id });
    showToast(t("toast_deleted"));
  });
  $("btn-undo").addEventListener("click", () => post("undo"));
  $("btn-redo").addEventListener("click", () => post("redo"));

  // PecoFence controls
  $("ctrl-peco-startup").addEventListener("change", () => post("setPecoStartup", { enabled: $("ctrl-peco-startup").checked }));
  $("btn-peco-refresh").addEventListener("click", () => post("pecoRefresh"));
  $("btn-peco-logs").addEventListener("click", () => post("openPecoLogFolder"));
  $("btn-peco-enable").addEventListener("click", () => openModal(t("peco_confirm_title"), t("peco_confirm_body"), () => post("pecoStart")));
  $("btn-peco-stop").addEventListener("click", () => openModal(t("peco_stop_title"), t("peco_stop_body"), () => post("pecoStop")));
  $("btn-peco-restore").addEventListener("click", () => openModal(t("peco_restore_title"), t("peco_restore_body"), () => post("pecoRestore")));

  // Smooth controls
  $("ctrl-smooth-startup").addEventListener("change", () => post("setSmoothStartup", { enabled: $("ctrl-smooth-startup").checked }));
  $("btn-smooth-refresh").addEventListener("click", () => post("smoothRefresh"));
  $("btn-smooth-settings").addEventListener("click", () => post("smoothOpenSettings"));
  $("btn-smooth-restore").addEventListener("click", () => post("smoothRestore"));
  $("btn-smooth-try").addEventListener("click", () => post("smoothStartTry"));
  $("btn-smooth-full").addEventListener("click", () => openModal(t("smooth_full_title"), t("smooth_full_body"), () => post("smoothStartFull")));
  $("btn-smooth-stop").addEventListener("click", () => post("smoothStop"));
  $("btn-smooth-save").addEventListener("click", () => post("smoothSaveConfig", { config: collectSmoothConfig() }));
  $("btn-smooth-sync-accent").addEventListener("click", () => {
    if (!smoothConfig) smoothConfig = { general: {}, look: {}, bar: {}, home: {} };
    smoothConfig.look.accent = appState?.accentColor || "#FF5900";
    renderSmoothAccentSwatches(smoothConfig.look.accent);
    applySmoothPreviewFromForm();
    showToast(t("toast_accent_synced"));
  });
  ["sm-bar-edge", "sm-look-glass", "sm-look-theme"].forEach((id) => {
    $(id).addEventListener("change", applySmoothPreviewFromForm);
  });
  $("sm-look-tint").addEventListener("input", () => {
    $("sm-val-tint").textContent = Number($("sm-look-tint").value).toFixed(2);
    applySmoothPreviewFromForm();
  });
  $("sm-home-focus_minutes").addEventListener("input", () => {
    $("sm-val-focus").textContent = `${$("sm-home-focus_minutes").value}m`;
  });

  // Settings controls
  document.querySelectorAll("[data-set-theme]").forEach((b) => {
    b.addEventListener("click", () => post("setAppearance", { theme: b.dataset.setTheme }));
  });
  document.querySelectorAll("[data-set-motion]").forEach((b) => {
    b.addEventListener("click", () => post("setAppearance", { motionMode: b.dataset.setMotion }));
  });
  $("set-neon-intensity").addEventListener("input", () => {
    const val = Number($("set-neon-intensity").value);
    $("set-val-neon").textContent = `${val}%`;
    if (appState) {
      appState.neonIntensity = val;
      applyGlobalTokens();
    }
  });
  $("set-neon-intensity").addEventListener("change", () => {
    post("setAppearance", { neonIntensity: Number($("set-neon-intensity").value) });
  });
  document.querySelectorAll("[data-set-lang]").forEach((b) => {
    b.addEventListener("click", () => post("setBehavior", { language: b.dataset.setLang }));
  });
  document.querySelectorAll("[data-set-snap]").forEach((b) => {
    b.addEventListener("click", () => post("setBehavior", { snapGrid: Number(b.dataset.setSnap) }));
  });
  $("set-start-win").addEventListener("change", () => post("setBehavior", { startWithWindows: $("set-start-win").checked }));
  $("set-close-tray").addEventListener("change", () => post("setBehavior", { closeToTray: $("set-close-tray").checked }));
  $("set-widgets-vis").addEventListener("change", () => post("setBehavior", { widgetsVisible: $("set-widgets-vis").checked }));
  $("btn-diag-refresh").addEventListener("click", () => post("pythonDiagnostics"));
  $("btn-open-data-dir").addEventListener("click", () => post("openDataFolder"));
  $("btn-open-peco-logs").addEventListener("click", () => post("openPecoLogFolder"));
  $("btn-settings-restore-taskbar").addEventListener("click", () => post("smoothRestore"));
  $("btn-backup-create").addEventListener("click", () => post("backupCreate"));
  $("btn-reset-defaults").addEventListener("click", () => openModal(t("reset_title"), t("reset_body"), () => post("resetDefaults")));

  $("modal-cancel").addEventListener("click", closeModal);
  $("modal-confirm").addEventListener("click", () => {
    const fn = modalCallback;
    closeModal();
    if (fn) fn();
  });

  window.addEventListener("resize", () => {
    if (subview === "editor") renderStage();
    positionTubelight(true);
    reportPecoBounds();
  });

  if (document.fonts && document.fonts.ready) {
    document.fonts.ready.then(() => positionTubelight(true));
  }

  if (typeof ResizeObserver !== "undefined") {
    const ro = new ResizeObserver(() => reportPecoBounds());
    ro.observe($("peco-surface"));
  }

  // Host -> JS Bridge API
  window.__OUZEN__ = {
    hydrate(payload) {
      if (payload.appVersion) appVersion = payload.appVersion;
      appState = payload.state;
      if (payload.catalog) catalog = payload.catalog;
      if (payload.peco) pecoStatus = payload.peco;
      if (payload.smooth) smoothStatus = payload.smooth;
      if (payload.python) pyStatus = payload.python;
      if (payload.telemetry) telemetry = { ...telemetry, ...payload.telemetry };
      if (payload.workArea) workArea = payload.workArea;
      if (payload.undo) undoState = payload.undo;
      if (payload.selectId) {
        selectedId = payload.selectId;
        subview = "editor";
      }
      applyLocaleAndTheme();
    },
    updateTelemetry(data) {
      telemetry = { ...telemetry, ...data };
      updateLiveTelemetryDOM();
    },
    updatePeco(data) {
      pecoStatus = data;
      renderPecoFence();
      reportPecoBounds();
      if (appState?.activeTab === "settings") updateDiagnosticsSummary(null);
    },
    updateSmooth(data) {
      smoothStatus = data;
      renderSmoothStatus();
      if (appState?.activeTab === "settings") updateDiagnosticsSummary(null);
    },
    updateSmoothConfig(cfg) {
      populateSmoothConfig(cfg);
    },
    updateDiagnostics(payload) {
      if (payload.python) pyStatus = payload.python;
      updateDiagnosticsSummary(payload);
    },
    updateBackups(payload) {
      renderBackupsList(payload.backups || []);
    },
    toast(msg) {
      showToast(msg);
    },
    // Used by OUZEN_CHECK_UI=1 hosted Windows CI verification
    checkApi: {
      tabCount: () => document.querySelectorAll(".nav-tab").length,
      setSubview: (sv) => {
        subview = sv;
        updateWidgetsHeader();
        if (sv === "editor") renderEditor();
      },
      setTab: (tab) => post("setTab", { tab }),
      setTheme: (mode) => {
        if (appState && appState.theme !== mode) post("toggleTheme");
      },
      addSample: () => post("addWidget", { kind: "focus_timer" }),
      centerFirst: () => {
        const w = getSelectedWidget();
        if (w) post("centerWidget", { id: w.id });
      },
      undo: () => post("undo"),
      redo: () => post("redo"),
      snapshot: () => ({
        tabs: document.querySelectorAll(".nav-tab").length,
        activeTab: appState?.activeTab || "",
        widgets: appState?.widgets?.length || 0,
        theme: document.documentElement.dataset.theme,
        lang: document.documentElement.lang,
        pecoCardVisible: !$("peco-locked-view").classList.contains("hidden"),
      }),
    },
  };

  post("ready");
})();
