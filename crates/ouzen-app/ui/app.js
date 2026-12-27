/* Ouzen Desktop v2.0.0 — Pure Rust WebView2 UI Controller */
(() => {
  "use strict";

  const I18N = {
    ar: {
      nav_widgets: "الويدجت",
      nav_pecofence: "بيكو فنس",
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
      canvas_sub: "اسحب العناصر بحرية لتوزيعها على الشاشة (التقاط شبكي 16px)",
      peco_stopped: "بيكو فنس متوقف",
      peco_starting: "جارٍ تشغيل بيكو فنس…",
      peco_active: "بيكو فنس نشط ويعمل",
      peco_conflict: "يوجد PecoFence مستقل يعمل حاليًا",
      peco_missing: "ملفات محرك بيكو فنس غير مكتملة",
      peco_startup: "التشغيل مع النظام",
      peco_restore: "استعادة التخطيط",
      peco_stop: "إيقاف",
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
    },
    en: {
      nav_widgets: "Widgets",
      nav_pecofence: "PecoFence",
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
      canvas_sub: "Drag widgets freely to place them (16px snap grid)",
      peco_stopped: "PecoFence Stopped",
      peco_starting: "Starting PecoFence…",
      peco_active: "PecoFence Active",
      peco_conflict: "Standalone PecoFence is already running",
      peco_missing: "PecoFence engine files are incomplete",
      peco_startup: "Start with Windows",
      peco_restore: "Restore Layout",
      peco_stop: "Stop",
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
    },
  };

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

  let appState = null;
  let catalog = [];
  let pecoStatus = { available: true, active: false, ready: false, stopping: false, conflict: false };
  let telemetry = { cpu: 24, ram: 42, battery: 88, ac: true, diskUsedPct: 46, time: "13:45", sec: "28", dateAr: "الخميس، 24 أكتوبر", dateEn: "Thu, Oct 24", nextPrayer: "العصر", nextPrayerIn: "01:24:10" };
  let workArea = { x: 0, y: 0, width: 1920, height: 1040 };
  let subview = "gallery";
  let activeCategory = "all";
  let selectedId = null;
  let undoState = { canUndo: false, canRedo: false };
  let modalCallback = null;
  let toastTimer = null;
  let dragging = null;

  const $ = (id) => document.getElementById(id);

  function t(key) {
    const lang = appState?.language === "en" ? "en" : "ar";
    return I18N[lang][key] || key;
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
    toastTimer = setTimeout(() => el.classList.add("hidden"), 2400);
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

  function applyLocaleAndTheme() {
    if (!appState) return;
    const isEn = appState.language === "en";
    const isLight = appState.theme === "light";
    document.documentElement.lang = isEn ? "en" : "ar";
    document.documentElement.dir = isEn ? "ltr" : "rtl";
    document.documentElement.dataset.theme = isLight ? "light" : "dark";
    $("lang-label").textContent = isEn ? "AR" : "EN";
    $("theme-icon-moon").classList.toggle("hidden", isLight);
    $("theme-icon-sun").classList.toggle("hidden", !isLight);
    $("btn-startup").classList.toggle("on", !!appState.startWithWindows);

    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (key) el.textContent = t(key);
    });

    updateWidgetsHeader();
    updateNavTabs();
    renderGallery();
    renderEditor();
    renderPecoFence();
    reportPecoBounds();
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
    const tab = appState.activeTab === "pecofence" ? "pecofence" : "widgets";
    $("tab-widgets").classList.toggle("active", tab === "widgets");
    $("tab-pecofence").classList.toggle("active", tab === "pecofence");
    $("view-widgets").classList.toggle("active", tab === "widgets");
    $("view-pecofence").classList.toggle("active", tab === "pecofence");
  }

  function previewHtmlFor(kind, cfg = {}) {
    const isEn = appState?.language === "en";
    const ar = !isEn;
    switch (kind) {
      case "digital_clock":
        return `
          <div class="prev-time">${telemetry.time}<small>:${telemetry.sec}</small></div>
          <div class="prev-sub">${isEn ? telemetry.dateEn : telemetry.dateAr}</div>
        `;
      case "prayer_times": {
        const names = t("prayers");
        const pts = names.map((n, i) => `<div class="prev-pt ${i === 2 ? "active" : ""}"><i></i><span>${n}</span></div>`).join("");
        return `
          <div class="prev-sub" style="text-align:center">${t("next_prayer_prefix")} <strong style="color:var(--text)">${telemetry.nextPrayer}</strong></div>
          <div class="prev-time" style="font-size:22px;text-align:center">${telemetry.nextPrayerIn}</div>
          <div class="prev-timeline">${pts}</div>
        `;
      }
      case "system_monitor":
        return `
          <div class="prev-sys">
            <div class="prev-ring" style="background:conic-gradient(var(--accent) 0deg ${Math.round(telemetry.cpu * 3.6)}deg, var(--elevated) 0deg)">
              <span>${telemetry.cpu}%</span>
            </div>
            <div class="prev-bars">
              <div class="prev-bar-row"><div><span>CPU</span><strong>${telemetry.cpu}%</strong></div><div class="prev-bar"><span style="width:${telemetry.cpu}%"></span></div></div>
              <div class="prev-bar-row"><div><span>RAM</span><strong>${telemetry.ram}%</strong></div><div class="prev-bar"><span style="width:${telemetry.ram}%"></span></div></div>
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
              <div class="prev-time" style="font-size:30px">${cfg.tempC || "22"}°</div>
              <div class="prev-sub">${t("weather_partly")} · ${cfg.city || (ar ? "القدس" : "Jerusalem")}</div>
            </div>
            <svg viewBox="0 0 48 48" width="46" height="46" fill="none">
              <circle cx="29" cy="18" r="8" fill="#FF6A18" opacity="0.9"/>
              <path d="M12 34h20a7 7 0 0 0 1-13.9A9 9 0 0 0 15.8 22 6 6 0 0 0 12 34z" fill="currentColor" opacity="0.22" stroke="currentColor" stroke-width="1.6"/>
            </svg>
          </div>
        `;
      case "quick_notes": {
        const lines = (cfg.lines || (ar ? "مراجعة المهام اليومية\nتنظيم سطح المكتب\nمتابعة المشروع" : "Review daily tasks\nOrganize desktop\nShip v2.0"))
          .split("\n").slice(0, 3);
        return `<div class="prev-notes">${lines.map((l) => `<div class="prev-note-line">${escapeHtml(l)}</div>`).join("")}</div>`;
      }
      case "focus_timer":
        return `
          <div style="display:grid;place-items:center">
            <div class="prev-ring" style="width:74px;height:74px;background:conic-gradient(var(--accent) 0deg 270deg, var(--elevated) 0deg)">
              <span style="width:58px;height:58px;font-size:15px">${String(cfg.minutes || 25).padStart(2, "0")}:00</span>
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
            <div class="prev-sub" style="color:var(--text);font-weight:700">${cfg.track || t("music_track")}</div>
            <div style="display:flex;justify-content:center;gap:14px;margin-top:4px;color:var(--muted);font-size:12px">
              <span>⏮</span><span style="color:var(--accent)">▶</span><span>⏭</span>
            </div>
          </div>
        `;
      case "world_clock":
        return `
          <div class="prev-time" style="font-size:28px">${telemetry.time}</div>
          <div class="prev-sub">${cfg.city || "Riyadh"} · UTC+${Math.round((Number(cfg.utcOffset || 180)) / 60)}</div>
        `;
      case "battery":
        return `
          <div class="prev-bar-row">
            <div><span>${telemetry.ac ? (ar ? "متصل بالشاحن" : "Plugged in") : (ar ? "بطارية" : "Battery")}</span><strong>${telemetry.battery}%</strong></div>
            <div class="prev-bar" style="height:10px"><span style="width:${telemetry.battery}%"></span></div>
          </div>
        `;
      case "storage":
        return `
          <div class="prev-bar-row">
            <div><span>${cfg.drive || "C:"}</span><strong>${telemetry.diskUsedPct}%</strong></div>
            <div class="prev-bar" style="height:10px"><span style="width:${telemetry.diskUsedPct}%"></span></div>
          </div>
        `;
      case "todo_list":
        return `
          <div class="prev-notes">
            <div class="prev-note-line">${ar ? "إنهاء تصميم الواجهة" : "Finish Brex UI"}</div>
            <div class="prev-note-line" style="opacity:0.55;text-decoration:line-through">${ar ? "تفعيل بيكو فنس" : "Integrate PecoFence"}</div>
            <div class="prev-note-line">${ar ? "تحديث المشروع" : "Publish v2.0.0"}</div>
          </div>
        `;
      default:
        return `<div class="prev-sub">—</div>`;
    }
  }

  function escapeHtml(s) {
    return String(s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  }

  function renderGallery() {
    const grid = $("widget-gallery-grid");
    if (!grid || !catalog.length) return;
    const isEn = appState?.language === "en";
    const items = activeCategory === "all" ? catalog : catalog.filter((c) => c.category === activeCategory);
    grid.innerHTML = items.map((item) => `
      <article class="w-card">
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
      html = `<label class="cfg-field"><span>${t("cfg_drive")}</span><input id="cfg-drive" maxlength="3" value="${escapeHtml(cfg.drive || "C:")}" /></label>`;
    } else if (w.kind === "digital_clock") {
      html = `<label class="switch-row"><span>${t("cfg_format24")}</span><input id="cfg-f24" type="checkbox" class="toggle-input" ${cfg.format24 !== "false" ? "checked" : ""}/><span class="toggle-track"></span></label>`;
    }
    box.innerHTML = html;

    const syncCfg = (fn) => {
      fn();
      post("updateWidget", { widget: w, pushUndo: true });
      renderStage();
    };
    const cityEl = $("cfg-city");
    if (cityEl) cityEl.addEventListener("change", () => syncCfg(() => {
      const c = CITIES.find((x) => x.id === cityEl.value) || CITIES[0];
      w.config.city = c.id;
      w.config.lat = String(c.lat);
      w.config.lon = String(c.lon);
      w.config.utcOffset = String(c.off);
    }));
    const methodEl = $("cfg-method");
    if (methodEl) methodEl.addEventListener("change", () => syncCfg(() => { w.config.method = methodEl.value; }));
    const asrEl = $("cfg-asr");
    if (asrEl) asrEl.addEventListener("change", () => syncCfg(() => { w.config.asr = asrEl.value; }));
    const linesEl = $("cfg-lines");
    if (linesEl) linesEl.addEventListener("change", () => syncCfg(() => { w.config.lines = linesEl.value; }));
    const wcityEl = $("cfg-wcity");
    if (wcityEl) wcityEl.addEventListener("change", () => syncCfg(() => { w.config.city = wcityEl.value; }));
    const tempEl = $("cfg-temp");
    if (tempEl) tempEl.addEventListener("change", () => syncCfg(() => { w.config.tempC = tempEl.value; }));
    const minEl = $("cfg-minutes");
    if (minEl) minEl.addEventListener("change", () => syncCfg(() => {
      w.config.minutes = minEl.value;
      w.config.remainingSec = String(Math.max(60, Number(minEl.value) * 60));
    }));
    const driveEl = $("cfg-drive");
    if (driveEl) driveEl.addEventListener("change", () => syncCfg(() => { w.config.drive = driveEl.value.toUpperCase(); }));
    const f24El = $("cfg-f24");
    if (f24El) f24El.addEventListener("change", () => syncCfg(() => { w.config.format24 = String(f24El.checked); }));
  }

  function renderStage() {
    const stage = $("placement-stage");
    const container = $("stage-items");
    if (!stage || !container || !appState) return;
    const rect = stage.getBoundingClientRect();
    const sw = rect.width || 760;
    const sh = rect.height || 440;
    const sx = sw / Math.max(1, workArea.width);
    const sy = sh / Math.max(1, workArea.height);
    const scale = Math.min(sx, sy);

    container.innerHTML = appState.widgets.map((w) => {
      const wScaled = w.width * (w.scale / 100) * scale;
      const hScaled = w.height * (w.scale / 100) * scale;
      const left = (w.x - workArea.x) * scale;
      const top = (w.y - workArea.y) * scale;
      const glowAlpha = (w.neonIntensity / 100) * 0.48;
      const sel = w.id === selectedId;
      return `
        <div class="stage-widget ${sel ? "selected" : ""} ${w.enabled ? "" : "disabled-item"}"
             data-stage-id="${escapeHtml(w.id)}"
             style="left:${left}px;top:${top}px;width:${Math.max(120, wScaled)}px;height:${Math.max(76, hScaled)}px;opacity:${Math.max(0.32, w.opacity / 100)};box-shadow:0 0 ${Math.round(w.neonIntensity * 0.45)}px rgba(255,89,0,${glowAlpha.toFixed(2)}),0 8px 22px rgba(0,0,0,0.34);border-color:${sel ? w.accent : "rgba(66,87,138,0.52)"}">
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
      el.addEventListener("pointerdown", (ev) => {
        const id = el.dataset.stageId;
        selectedId = id;
        const w = appState.widgets.find((item) => item.id === id);
        if (!w) return;
        renderEditor();
        if (w.locked) return;
        const target = container.querySelector(`[data-stage-id="${CSS.escape(id)}"]`);
        if (!target) return;
        dragging = {
          id,
          startX: ev.clientX,
          startY: ev.clientY,
          origX: w.x,
          origY: w.y,
          scale,
          moved: false,
        };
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
    w.x = Math.max(workArea.x, Math.min(workArea.x + workArea.width - 120, Math.round(rawX / 16) * 16));
    w.y = Math.max(workArea.y, Math.min(workArea.y + workArea.height - 80, Math.round(rawY / 16) * 16));
    $("selected-coords").textContent = `x: ${w.x} · y: ${w.y}`;
    renderStage();
  });

  window.addEventListener("pointerup", () => {
    if (!dragging || !appState) return;
    const w = appState.widgets.find((item) => item.id === dragging.id);
    const didMove = dragging.moved;
    dragging = null;
    if (didMove && w) {
      post("updateWidget", { widget: w, pushUndo: true });
    }
  });

  function renderPecoFence() {
    if (!appState) return;
    const s = pecoStatus;
    $("ctrl-peco-startup").checked = !!appState.pecofenceStartup;

    let label = t("peco_stopped");
    let ledCls = "status-led";
    let hint = "";
    if (!s.available) {
      label = t("peco_missing");
      ledCls = "status-led warn";
      hint = t("peco_missing");
    } else if (s.conflict) {
      label = t("peco_conflict");
      ledCls = "status-led warn";
      hint = t("peco_conflict");
    } else if (s.ready) {
      label = t("peco_active");
      ledCls = "status-led on";
    } else if (s.active) {
      label = t("peco_starting");
      ledCls = "status-led warn";
    }
    $("peco-status-text").textContent = label;
    $("peco-led").className = ledCls;
    $("peco-hint").textContent = hint;

    const noteEl = $("peco-activation-msg");
    if (s.activationMessage) {
      noteEl.textContent = s.activationMessage;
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

  // Wire UI Events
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
    btn.addEventListener("click", () => {
      post("setTab", { tab: btn.dataset.tab });
    });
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
      renderStage();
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
    if (!w) return;
    post("centerWidget", { id: w.id });
  });
  $("btn-delete-widget").addEventListener("click", () => {
    const w = getSelectedWidget();
    if (!w) return;
    post("deleteWidget", { id: w.id });
    showToast(t("toast_deleted"));
  });
  $("btn-undo").addEventListener("click", () => post("undo"));
  $("btn-redo").addEventListener("click", () => post("redo"));

  $("ctrl-peco-startup").addEventListener("change", () => {
    post("setPecoStartup", { enabled: $("ctrl-peco-startup").checked });
  });
  $("btn-peco-refresh").addEventListener("click", () => post("pecoRefresh"));
  $("btn-peco-enable").addEventListener("click", () => {
    openModal(t("peco_confirm_title"), t("peco_confirm_body"), () => post("pecoStart"));
  });
  $("btn-peco-stop").addEventListener("click", () => {
    openModal(t("peco_stop_title"), t("peco_stop_body"), () => post("pecoStop"));
  });
  $("btn-peco-restore").addEventListener("click", () => {
    openModal(t("peco_restore_title"), t("peco_restore_body"), () => post("pecoRestore"));
  });

  $("modal-cancel").addEventListener("click", closeModal);
  $("modal-confirm").addEventListener("click", () => {
    const fn = modalCallback;
    closeModal();
    if (fn) fn();
  });

  window.addEventListener("resize", () => {
    if (subview === "editor") renderStage();
    reportPecoBounds();
  });

  if (typeof ResizeObserver !== "undefined") {
    const ro = new ResizeObserver(() => reportPecoBounds());
    ro.observe($("peco-surface"));
  }

  // Host -> JS Bridge API
  window.__OUZEN__ = {
    hydrate(payload) {
      appState = payload.state;
      if (payload.catalog) catalog = payload.catalog;
      if (payload.peco) pecoStatus = payload.peco;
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
      if (appState?.activeTab === "widgets") {
        if (subview === "gallery") renderGallery();
        else renderStage();
      }
    },
    updatePeco(data) {
      pecoStatus = data;
      renderPecoFence();
      reportPecoBounds();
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
        widgets: appState?.widgets?.length || 0,
        theme: document.documentElement.dataset.theme,
        lang: document.documentElement.lang,
        pecoCardVisible: !$("peco-locked-view").classList.contains("hidden"),
      }),
    },
  };

  post("ready");
})();
