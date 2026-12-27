package com.ouzen.ui;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.awt.event.MouseAdapter;
import java.awt.event.MouseEvent;
import java.awt.geom.RoundRectangle2D;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.function.Consumer;

/**
 * Widgets studio view:
 *  - Gallery subview: 12 live widget cards with zero-rebuild repaint on telemetry ticks.
 *  - Editor subview: interactive snap-grid desktop canvas + inspector panel + Undo/Redo.
 */
public final class WidgetsView extends JPanel {
    private final Theme theme;
    private final Consumer<Map<String, Object>> onStateUpdate;
    private final Consumer<String> onToast;

    private String subview = "gallery"; // gallery | editor
    private String selectedId = null;
    private List<Map<String, Object>> catalog = new ArrayList<>();
    private List<Map<String, Object>> widgets = new ArrayList<>();
    private Map<String, Object> telemetry = MiniJson.obj();
    private Map<String, Object> workArea = MiniJson.obj("width", 1920, "height", 1040);
    private int snapGrid = 16;
    private boolean canUndo = false;
    private boolean canRedo = false;

    private final GlassComponents.SegmentedControl subSeg;
    private final GlassComponents.LiquidGlassButton undoBtn;
    private final GlassComponents.LiquidGlassButton redoBtn;
    private final JLabel titleLabel;
    private final JPanel bodyHost = new JPanel(new CardLayout());
    private final JPanel galleryGrid = new JPanel(new GridLayout(0, 3, 14, 14));
    private final List<JComponent> livePreviews = new ArrayList<>();
    private final EditorCanvas editorCanvas;
    private final JPanel inspectorPanel = new GlassComponents.ScrollablePanel(new GridBagLayout());
    private int inspRow = 0;

    public WidgetsView(Theme theme, Consumer<Map<String, Object>> onStateUpdate, Consumer<String> onToast) {
        this.theme = theme;
        this.onStateUpdate = onStateUpdate;
        this.onToast = onToast;
        setOpaque(false);
        setLayout(new BorderLayout(0, 12));
        setBorder(new EmptyBorder(6, 20, 16, 20));

        // Top toolbar
        JPanel toolbar = new JPanel(new BorderLayout(12, 0));
        toolbar.setOpaque(false);
        titleLabel = GlassComponents.label(theme, "", 20f, true, theme.textPrimary());

        subSeg = new GlassComponents.SegmentedControl(
                theme,
                new String[]{"gallery", "editor"},
                new String[]{"Gallery", "Editor"},
                id -> setSubview(id)
        );
        undoBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GLASS);
        undoBtn.addActionListener(e -> dispatchStateCall(MiniJson.obj("type", "undo")));
        redoBtn = new GlassComponents.LiquidGlassButton(theme, "", GlassComponents.LiquidGlassButton.Style.GLASS);
        redoBtn.addActionListener(e -> dispatchStateCall(MiniJson.obj("type", "redo")));

        JPanel rightControls = new JPanel(new FlowLayout(FlowLayout.TRAILING, 8, 0));
        rightControls.setOpaque(false);
        rightControls.add(undoBtn);
        rightControls.add(redoBtn);
        rightControls.add(subSeg);

        toolbar.add(titleLabel, BorderLayout.LINE_START);
        toolbar.add(rightControls, BorderLayout.LINE_END);
        add(toolbar, BorderLayout.NORTH);

        // Gallery subview
        galleryGrid.setOpaque(false);
        JPanel galleryWrap = new JPanel(new BorderLayout());
        galleryWrap.setOpaque(false);
        galleryWrap.setBorder(new EmptyBorder(2, 2, 12, 6));
        galleryWrap.add(galleryGrid, BorderLayout.NORTH);
        JScrollPane galleryScroll = GlassComponents.wrapScroll(theme, galleryWrap);
        bodyHost.setOpaque(false);
        bodyHost.add(galleryScroll, "gallery");

        // Editor subview
        JPanel editorPane = new JPanel(new BorderLayout(14, 0));
        editorPane.setOpaque(false);
        editorCanvas = new EditorCanvas();
        JScrollPane inspScroll = GlassComponents.wrapScroll(theme, inspectorPanel);
        GlassComponents.GlassCard inspCard = new GlassComponents.GlassCard(theme, 16);
        inspCard.setLayout(new BorderLayout());
        inspCard.setBorder(new EmptyBorder(12, 12, 12, 12));
        inspCard.setPreferredSize(new Dimension(288, 0));
        inspCard.add(inspScroll, BorderLayout.CENTER);

        editorPane.add(editorCanvas, BorderLayout.CENTER);
        editorPane.add(inspCard, BorderLayout.LINE_END);
        bodyHost.add(editorPane, "editor");

        add(bodyHost, BorderLayout.CENTER);
        rebuildHeader();
    }

    public void hydrate(Map<String, Object> data) {
        Map<String, Object> st = MiniJson.getObj(data, "state");
        if (st != null) {
            snapGrid = MiniJson.intVal(st, "snapGrid", 16);
            List<Object> ws = MiniJson.getList(st, "widgets");
            widgets = new ArrayList<>();
            if (ws != null) {
                for (Object o : ws) {
                    Map<String, Object> m = MiniJson.asObj(o);
                    if (m != null) widgets.add(m);
                }
            }
        }
        List<Object> cat = MiniJson.getList(data, "catalog");
        if (cat != null) {
            catalog = new ArrayList<>();
            for (Object o : cat) {
                Map<String, Object> m = MiniJson.asObj(o);
                if (m != null) catalog.add(m);
            }
        }
        Map<String, Object> tel = MiniJson.getObj(data, "telemetry");
        if (tel != null) telemetry = tel;
        Map<String, Object> wa = MiniJson.getObj(data, "workArea");
        if (wa != null) workArea = wa;
        Map<String, Object> u = MiniJson.getObj(data, "undo");
        if (u != null) {
            canUndo = MiniJson.bool(u, "canUndo", false);
            canRedo = MiniJson.bool(u, "canRedo", false);
        }
        String sel = MiniJson.str(data, "selectId", null);
        if (sel != null && !sel.isEmpty()) selectedId = sel;
        if (selectedId == null && !widgets.isEmpty()) {
            selectedId = MiniJson.str(widgets.get(0), "id", null);
        } else if (selectedId != null && findWidget(selectedId) == null) {
            selectedId = widgets.isEmpty() ? null : MiniJson.str(widgets.get(0), "id", null);
        }
        rebuildAll();
    }

    /** Zero-rebuild repaint on 1s telemetry updates. */
    public void updateTelemetry(Map<String, Object> tel) {
        if (tel == null) return;
        this.telemetry = tel;
        for (JComponent c : livePreviews) c.repaint();
        editorCanvas.repaint();
    }

    public void setSubview(String next) {
        if (!"editor".equals(next)) next = "gallery";
        this.subview = next;
        subSeg.setSelectedId(next);
        ((CardLayout) bodyHost.getLayout()).show(bodyHost, next);
        if ("editor".equals(next)) {
            rebuildInspector();
            editorCanvas.repaint();
        }
    }

    public void refreshTheme() {
        rebuildAll();
    }

    private void rebuildAll() {
        rebuildHeader();
        rebuildGallery();
        rebuildInspector();
        applyComponentOrientation(theme.arabic ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
        editorCanvas.repaint();
    }

    private void rebuildHeader() {
        boolean ar = theme.arabic;
        titleLabel.setText(I18n.t(ar, "استوديو الودجت الذكي", "Desktop Widgets Studio"));
        titleLabel.setFont(theme.bold(20f));
        titleLabel.setForeground(theme.textPrimary());
        subSeg.setOptions(
                new String[]{"gallery", "editor"},
                new String[]{I18n.subGallery(ar), I18n.subEditor(ar)},
                subview
        );
        undoBtn.setText(I18n.t(ar, "تراجع", "Undo"));
        undoBtn.setIcon(GlassComponents.icon("undo", 14, theme.textPrimary()));
        undoBtn.setEnabled(canUndo);
        undoBtn.refreshTheme();
        redoBtn.setText(I18n.t(ar, "إعادة", "Redo"));
        redoBtn.setIcon(GlassComponents.icon("redo", 14, theme.textPrimary()));
        redoBtn.setEnabled(canRedo);
        redoBtn.refreshTheme();
    }

    private void rebuildGallery() {
        galleryGrid.removeAll();
        livePreviews.clear();
        boolean ar = theme.arabic;

        List<Map<String, Object>> source = catalog.isEmpty() ? defaultCatalogFallback(ar) : catalog;
        for (Map<String, Object> item : source) {
            String code = MiniJson.str(item, "kind", MiniJson.str(item, "code", "digital_clock"));
            String title = MiniJson.str(item, "title", code);
            String desc = MiniJson.str(item, "description", "");
            int activeCount = countByKind(code);

            GlassComponents.GlassCard card = new GlassComponents.GlassCard(theme, 16)
                    .hoverable(true)
                    .highlighted(activeCount > 0);
            card.setLayout(new BorderLayout(0, 8));
            card.setBorder(new EmptyBorder(12, 12, 12, 12));

            JComponent preview = new JComponent() {
                @Override public Dimension getPreferredSize() { return new Dimension(240, 108); }
                @Override protected void paintComponent(Graphics g) {
                    Graphics2D g2 = (Graphics2D) g.create();
                    GlassComponents.WidgetPreviewPainter.paint(
                            g2, new Rectangle(0, 0, getWidth(), getHeight()),
                            code, title, theme, telemetry, theme.accentHex, true
                    );
                    g2.dispose();
                }
            };
            livePreviews.add(preview);
            card.add(preview, BorderLayout.NORTH);

            JPanel info = new JPanel(new BorderLayout(4, 2));
            info.setOpaque(false);
            JLabel tLbl = GlassComponents.label(theme, title, 14f, true, theme.textPrimary());
            JLabel dLbl = GlassComponents.label(theme, desc.isEmpty() ? widgetHint(code, ar) : desc, 11.5f, false, theme.textSecondary());
            info.add(tLbl, BorderLayout.NORTH);
            info.add(dLbl, BorderLayout.CENTER);
            card.add(info, BorderLayout.CENTER);

            JPanel actions = new JPanel(new BorderLayout(6, 0));
            actions.setOpaque(false);
            if (activeCount > 0) {
                actions.add(GlassComponents.badge(theme, I18n.t(ar, "نشط ×" + activeCount, "Active ×" + activeCount), theme.success()), BorderLayout.LINE_START);
            } else {
                actions.add(GlassComponents.badge(theme, I18n.t(ar, "جاهز", "Ready"), theme.textMuted()), BorderLayout.LINE_START);
            }

            JPanel btns = new JPanel(new FlowLayout(FlowLayout.TRAILING, 6, 0));
            btns.setOpaque(false);
            if (activeCount > 0) {
                GlassComponents.LiquidGlassButton editBtn = new GlassComponents.LiquidGlassButton(
                        theme, I18n.t(ar, "تعديل", "Edit"), GlassComponents.LiquidGlassButton.Style.GLASS);
                editBtn.addActionListener(e -> {
                    Map<String, Object> first = findFirstByKind(code);
                    if (first != null) selectedId = MiniJson.str(first, "id", null);
                    setSubview("editor");
                });
                btns.add(editBtn);
            }
            GlassComponents.LiquidGlassButton addBtn = new GlassComponents.LiquidGlassButton(
                    theme, I18n.t(ar, "إضافة", "Add"), GlassComponents.LiquidGlassButton.Style.PRIMARY);
            addBtn.setIcon(GlassComponents.icon("plus", 12, Color.WHITE));
            addBtn.addActionListener(e -> {
                dispatchStateCall(MiniJson.obj("type", "addWidget", "kind", code));
                onToast.accept(I18n.t(ar, "تمت إضافة الودجت: " + title, "Added widget: " + title));
            });
            btns.add(addBtn);
            actions.add(btns, BorderLayout.LINE_END);
            card.add(actions, BorderLayout.SOUTH);

            galleryGrid.add(card);
        }
        galleryGrid.revalidate();
        galleryGrid.repaint();
    }

    private void rebuildInspector() {
        inspectorPanel.removeAll();
        inspRow = 0;
        boolean ar = theme.arabic;
        Map<String, Object> w = findWidget(selectedId);
        if (w == null) {
            addInspRow(GlassComponents.label(
                    theme,
                    I18n.t(ar, "اختر ودجت من اللوحة أو أضف واحداً من المعرض.", "Select a widget on the canvas or add one from the Gallery."),
                    13f, false, theme.textSecondary()), 8);
            addInspGlue();
            inspectorPanel.applyComponentOrientation(
                    ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
            inspectorPanel.revalidate();
            inspectorPanel.repaint();
            return;
        }

        String id = MiniJson.str(w, "id", "");
        String kind = MiniJson.str(w, "kind", "");
        String wTitle = MiniJson.str(w, "title", kind);
        boolean enabled = MiniJson.bool(w, "enabled", true);
        boolean locked = MiniJson.bool(w, "locked", false);
        int opacity = MiniJson.intVal(w, "opacity", 92);
        int scale = MiniJson.intVal(w, "scale", 100);
        String accentHex = MiniJson.str(w, "accent", theme.accentHex);

        addInspRow(GlassComponents.label(theme, I18n.t(ar, "خصائص الودجت", "Widget Inspector"),
                16f, true, theme.textPrimary()), 6);

        JPanel badgeWrap = new JPanel(new FlowLayout(FlowLayout.LEADING, 0, 0));
        badgeWrap.setOpaque(false);
        badgeWrap.add(GlassComponents.badge(theme, I18n.bidi(kind), theme.accent));
        addInspRow(badgeWrap, 10);

        // Title field
        addInspRow(inspFieldLabel(I18n.t(ar, "العنوان", "Title")), 2);
        JTextField titleTf = GlassComponents.createTextField(theme, wTitle, 12);
        titleTf.setPreferredSize(new Dimension(0, 34));
        addInspRow(titleTf, 10);

        // Enabled & Locked switches
        addInspRow(toggleRow(I18n.t(ar, "مرئي على سطح المكتب", "Visible on Desktop"), enabled, v -> {
            w.put("enabled", v);
            saveWidget(w, true);
        }), 6);
        addInspRow(toggleRow(I18n.t(ar, "قفل الموضع", "Lock Position"), locked, v -> {
            w.put("locked", v);
            saveWidget(w, true);
        }), 10);

        // Opacity slider
        JLabel opLbl = inspFieldLabel(I18n.t(ar, "الشفافية: ", "Opacity: ") + opacity + "%");
        addInspRow(opLbl, 2);
        GlassComponents.NeonSlider opSlider = new GlassComponents.NeonSlider(theme, 35, 100, opacity,
                val -> opLbl.setText(I18n.t(ar, "الشفافية: ", "Opacity: ") + val + "%"),
                val -> {
                    w.put("opacity", val);
                    saveWidget(w, true);
                });
        addInspRow(opSlider, 8);

        // Scale slider
        JLabel scLbl = inspFieldLabel(I18n.t(ar, "الحجم: ", "Scale: ") + scale + "%");
        addInspRow(scLbl, 2);
        GlassComponents.NeonSlider scSlider = new GlassComponents.NeonSlider(theme, 75, 135, scale,
                val -> scLbl.setText(I18n.t(ar, "الحجم: ", "Scale: ") + val + "%"),
                val -> {
                    w.put("scale", val);
                    saveWidget(w, true);
                });
        addInspRow(scSlider, 10);

        // Accent color
        addInspRow(inspFieldLabel(I18n.t(ar, "لون الإضاءة", "Widget Neon Accent")), 2);
        GlassComponents.ColorSwatchRow swatches = new GlassComponents.ColorSwatchRow(theme, Theme.ACCENT_PRESETS, accentHex, hex -> {
            w.put("accent", hex);
            saveWidget(w, true);
        });
        addInspRow(swatches, 10);

        // Coordinates badge
        int wx = MiniJson.intVal(w, "x", 0);
        int wy = MiniJson.intVal(w, "y", 0);
        int ww = MiniJson.intVal(w, "width", 260);
        int wh = MiniJson.intVal(w, "height", 140);
        addInspRow(inspFieldLabel(I18n.t(ar, "الإحداثيات والأبعاد", "Position & Size")), 2);
        JLabel coordLbl = GlassComponents.label(
                theme, I18n.bidi(wx + ", " + wy + "  (" + ww + "×" + wh + ")"),
                12f, false, theme.textSecondary());
        coordLbl.setFont(theme.mono(12f));
        addInspRow(coordLbl, 14);

        // Buttons: full-width primary on row 1, Center + Delete side-by-side on row 2
        GlassComponents.LiquidGlassButton applyTitleBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "حفظ التعديلات", "Apply Changes"), GlassComponents.LiquidGlassButton.Style.PRIMARY);
        applyTitleBtn.addActionListener(e -> {
            w.put("title", titleTf.getText().trim().isEmpty() ? kind : titleTf.getText().trim());
            saveWidget(w, true);
            onToast.accept(I18n.t(ar, "تم تحديث خصائص الودجت.", "Widget updated."));
        });

        GlassComponents.LiquidGlassButton centerBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "توسيط", "Center"), GlassComponents.LiquidGlassButton.Style.GLASS);
        centerBtn.addActionListener(e -> dispatchStateCall(MiniJson.obj("type", "centerWidget", "id", id)));

        GlassComponents.LiquidGlassButton deleteBtn = new GlassComponents.LiquidGlassButton(
                theme, I18n.t(ar, "حذف", "Delete"), GlassComponents.LiquidGlassButton.Style.DANGER);
        deleteBtn.addActionListener(e -> {
            selectedId = null;
            dispatchStateCall(MiniJson.obj("type", "deleteWidget", "id", id));
        });

        addInspRow(applyTitleBtn, 8);
        JPanel secondaryBtns = new JPanel(new GridLayout(1, 2, 8, 0));
        secondaryBtns.setOpaque(false);
        secondaryBtns.add(centerBtn);
        secondaryBtns.add(deleteBtn);
        addInspRow(secondaryBtns, 4);

        addInspGlue();
        inspectorPanel.applyComponentOrientation(
                ar ? ComponentOrientation.RIGHT_TO_LEFT : ComponentOrientation.LEFT_TO_RIGHT);
        inspectorPanel.revalidate();
        inspectorPanel.repaint();
    }

    private void addInspRow(JComponent c, int bottomGap) {
        GridBagConstraints gc = new GridBagConstraints();
        gc.gridx = 0;
        gc.gridy = inspRow++;
        gc.weightx = 1.0;
        gc.fill = GridBagConstraints.HORIZONTAL;
        gc.anchor = GridBagConstraints.PAGE_START;
        gc.insets = new Insets(0, 0, bottomGap, 0);
        inspectorPanel.add(c, gc);
    }

    private void addInspGlue() {
        GridBagConstraints gc = new GridBagConstraints();
        gc.gridx = 0;
        gc.gridy = inspRow++;
        gc.weightx = 1.0;
        gc.weighty = 1.0;
        gc.fill = GridBagConstraints.BOTH;
        inspectorPanel.add(Box.createGlue(), gc);
    }

    private JLabel inspFieldLabel(String text) {
        JLabel l = GlassComponents.label(theme, text, 12f, true, theme.textSecondary());
        l.setBorder(new EmptyBorder(0, 0, 2, 0));
        return l;
    }

    private JPanel toggleRow(String text, boolean val, Consumer<Boolean> cb) {
        JPanel p = new JPanel(new BorderLayout(8, 0));
        p.setOpaque(false);
        p.add(GlassComponents.label(theme, text, 12.5f, false, theme.textPrimary()), BorderLayout.CENTER);
        p.add(new GlassComponents.NeonToggleSwitch(theme, val, cb), BorderLayout.LINE_END);
        return p;
    }

    private void saveWidget(Map<String, Object> w, boolean pushUndo) {
        dispatchStateCall(MiniJson.obj("type", "updateWidget", "widget", w, "pushUndo", pushUndo));
    }

    private void dispatchStateCall(Map<String, Object> req) {
        Map<String, Object> res = NativeBridge.call(req);
        if (MiniJson.bool(res, "ok", false)) {
            Map<String, Object> d = MiniJson.getObj(res, "data");
            if (d != null) onStateUpdate.accept(d);
        } else {
            onToast.accept(MiniJson.str(res, "error", "Operation failed"));
        }
    }

    private Map<String, Object> findWidget(String id) {
        if (id == null) return null;
        for (Map<String, Object> w : widgets) {
            if (id.equals(MiniJson.str(w, "id", ""))) return w;
        }
        return null;
    }

    private Map<String, Object> findFirstByKind(String code) {
        for (Map<String, Object> w : widgets) {
            if (code.equals(MiniJson.str(w, "kind", ""))) return w;
        }
        return null;
    }

    private int countByKind(String code) {
        int n = 0;
        for (Map<String, Object> w : widgets) {
            if (code.equals(MiniJson.str(w, "kind", ""))) n++;
        }
        return n;
    }

    private static String widgetHint(String code, boolean ar) {
        return switch (code) {
            case "digital_clock" -> ar ? "ساعة رقمية زجاجية مع التاريخ" : "Glass digital clock & date";
            case "prayer_times" -> ar ? "مواقيت الصلاة حسب المدينة" : "Live prayer schedule";
            case "weekly_calendar" -> ar ? "أيام الأسبوع والتقويم السريع" : "Compact week overview";
            case "world_clock" -> ar ? "أكثر من منطقة زمنية" : "Multiple time zones";
            case "system_monitor" -> ar ? "مراقبة المعالج والذاكرة" : "CPU & RAM telemetry";
            case "battery" -> ar ? "حالة البطارية والشاحن" : "Power & battery gauge";
            case "storage" -> ar ? "مساحة الأقراص المستخدمة" : "Disk usage indicator";
            case "weather" -> ar ? "حالة الطقس المحلية" : "Local weather card";
            case "quick_notes" -> ar ? "ملاحظات فورية على سطح المكتب" : "Sticky desktop notes";
            case "focus_timer" -> ar ? "مؤقت بومودورو للتركيز" : "Pomodoro focus timer";
            case "media_player" -> ar ? "تحكم سريع بالوسائط" : "Compact media controls";
            default -> ar ? "قائمة مهام يومية سريعة" : "Daily quick task list";
        };
    }

    private static List<Map<String, Object>> defaultCatalogFallback(boolean ar) {
        String[][] items = {
                {"digital_clock", ar ? "الساعة الرقمية" : "Digital Clock"},
                {"prayer_times", ar ? "مواقيت الصلاة" : "Prayer Times"},
                {"weekly_calendar", ar ? "التقويم الأسبوعي" : "Weekly Calendar"},
                {"world_clock", ar ? "الساعة العالمية" : "World Clock"},
                {"system_monitor", ar ? "مراقب النظام" : "System Monitor"},
                {"battery", ar ? "البطارية" : "Battery"},
                {"storage", ar ? "التخزين" : "Storage"},
                {"weather", ar ? "الطقس" : "Weather"},
                {"quick_notes", ar ? "ملاحظات سريعة" : "Quick Notes"},
                {"focus_timer", ar ? "مؤقت التركيز" : "Focus Timer"},
                {"media_player", ar ? "مشغل الوسائط" : "Media Player"},
                {"todo_list", ar ? "قائمة المهام" : "To-Do List"},
        };
        List<Map<String, Object>> out = new ArrayList<>();
        for (String[] row : items) {
            out.add(MiniJson.obj("kind", row[0], "title", row[1], "description", widgetHint(row[0], ar)));
        }
        return out;
    }

    /** Interactive snap-grid miniature desktop canvas supporting click & drag repositioning. */
    private final class EditorCanvas extends GlassComponents.GlassCard {
        private String dragId = null;
        private int dragOffX = 0;
        private int dragOffY = 0;

        EditorCanvas() {
            super(WidgetsView.this.theme, 16);
            setPreferredSize(new Dimension(700, 480));
            MouseAdapter ma = new MouseAdapter() {
                @Override public void mousePressed(MouseEvent e) {
                    Map<String, Object> hit = hitTest(e.getX(), e.getY());
                    if (hit != null) {
                        selectedId = MiniJson.str(hit, "id", null);
                        if (!MiniJson.bool(hit, "locked", false)) {
                            Rectangle r = toCanvasRect(hit);
                            dragId = selectedId;
                            dragOffX = e.getX() - r.x;
                            dragOffY = e.getY() - r.y;
                        }
                        rebuildInspector();
                        repaint();
                    }
                }
                @Override public void mouseDragged(MouseEvent e) {
                    if (dragId == null) return;
                    Map<String, Object> w = findWidget(dragId);
                    if (w == null) return;
                    double[] xf = canvasTransform();
                    int desktopX = (int) Math.round((e.getX() - dragOffX - xf[1]) / xf[0]);
                    int desktopY = (int) Math.round((e.getY() - dragOffY - xf[2]) / xf[0]);
                    if (snapGrid > 0) {
                        desktopX = Math.round(desktopX / (float) snapGrid) * snapGrid;
                        desktopY = Math.round(desktopY / (float) snapGrid) * snapGrid;
                    }
                    int ww = MiniJson.intVal(w, "width", 260);
                    int wh = MiniJson.intVal(w, "height", 140);
                    int maxW = MiniJson.intVal(workArea, "width", 1920);
                    int maxH = MiniJson.intVal(workArea, "height", 1040);
                    w.put("x", Math.max(0, Math.min(maxW - ww, desktopX)));
                    w.put("y", Math.max(0, Math.min(maxH - wh, desktopY)));
                    repaint();
                }
                @Override public void mouseReleased(MouseEvent e) {
                    if (dragId != null) {
                        Map<String, Object> w = findWidget(dragId);
                        dragId = null;
                        if (w != null) saveWidget(w, true);
                    }
                }
            };
            addMouseListener(ma);
            addMouseMotionListener(ma);
        }

        private double[] canvasTransform() {
            int pad = 20;
            int waW = Math.max(640, MiniJson.intVal(workArea, "width", 1920));
            int waH = Math.max(480, MiniJson.intVal(workArea, "height", 1040));
            double scale = Math.min((getWidth() - pad * 2) / (double) waW, (getHeight() - pad * 2) / (double) waH);
            double drawW = waW * scale;
            double drawH = waH * scale;
            double ox = (getWidth() - drawW) / 2.0;
            double oy = (getHeight() - drawH) / 2.0;
            return new double[]{scale, ox, oy, drawW, drawH};
        }

        private Rectangle toCanvasRect(Map<String, Object> w) {
            double[] xf = canvasTransform();
            int x = (int) Math.round(xf[1] + MiniJson.intVal(w, "x", 0) * xf[0]);
            int y = (int) Math.round(xf[2] + MiniJson.intVal(w, "y", 0) * xf[0]);
            int cw = Math.max(54, (int) Math.round(MiniJson.intVal(w, "width", 260) * xf[0]));
            int ch = Math.max(40, (int) Math.round(MiniJson.intVal(w, "height", 140) * xf[0]));
            return new Rectangle(x, y, cw, ch);
        }

        private Map<String, Object> hitTest(int mx, int my) {
            for (int i = widgets.size() - 1; i >= 0; i--) {
                Map<String, Object> w = widgets.get(i);
                if (toCanvasRect(w).contains(mx, my)) return w;
            }
            return null;
        }

        @Override
        protected void paintComponent(Graphics g) {
            super.paintComponent(g);
            Graphics2D g2 = (Graphics2D) g.create();
            Theme.enableQuality(g2);
            double[] xf = canvasTransform();
            int ox = (int) Math.round(xf[1]);
            int oy = (int) Math.round(xf[2]);
            int dw = (int) Math.round(xf[3]);
            int dh = (int) Math.round(xf[4]);

            // Miniature desktop frame
            RoundRectangle2D desk = new RoundRectangle2D.Float(ox, oy, dw, dh, 12, 12);
            g2.setColor(theme.dark ? new Color(2, 8, 18, 220) : new Color(226, 232, 240, 210));
            g2.fill(desk);

            // Subtle snap grid dots
            if (snapGrid > 0) {
                g2.setColor(theme.dark ? new Color(255, 255, 255, 18) : new Color(15, 23, 42, 22));
                int step = Math.max(18, (int) Math.round(Math.max(48, snapGrid * 4) * xf[0]));
                for (int gx = ox + step; gx < ox + dw; gx += step) {
                    for (int gy = oy + step; gy < oy + dh; gy += step) {
                        g2.fillRect(gx, gy, 2, 2);
                    }
                }
            }
            g2.setColor(theme.borderStrong());
            g2.draw(desk);

            for (Map<String, Object> w : widgets) {
                Rectangle r = toCanvasRect(w);
                String id = MiniJson.str(w, "id", "");
                boolean sel = id.equals(selectedId);
                boolean en = MiniJson.bool(w, "enabled", true);
                if (!en) g2.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 0.35f));
                GlassComponents.WidgetPreviewPainter.paint(
                        g2, r,
                        MiniJson.str(w, "kind", "digital_clock"),
                        MiniJson.str(w, "title", "Widget"),
                        theme, telemetry,
                        MiniJson.str(w, "accent", theme.accentHex),
                        true
                );
                g2.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 1f));
                if (sel) {
                    g2.setColor(theme.accent);
                    g2.setStroke(new BasicStroke(2f));
                    g2.drawRoundRect(r.x - 1, r.y - 1, r.width + 2, r.height + 2, 15, 15);
                }
            }
            g2.dispose();
        }
    }
}
