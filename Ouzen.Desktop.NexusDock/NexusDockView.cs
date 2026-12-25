using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Shapes;
using Path = System.IO.Path;

namespace Ouzen;

internal sealed partial class MainWindow
{
    Obj? nexusDraft;
    int nexusDraftRevision = -1;
    string nexusTab = "content";
    bool nexusDirty;

    Obj NexusDraft()
    {
        if (nexusDraft == null || nexusDraftRevision != vm.Revision)
        {
            var copy = S.Copy();
            var nx = NexusDockLogic.EnsureNexus(copy);
            nexusDraft = nx.Copy();
            nexusDraftRevision = vm.Revision;
            nexusDirty = false;
        }
        return nexusDraft;
    }

    Obj ActiveNexusDock(Obj nx)
    {
        var docks = nx.A("docks");
        if (docks.Count == 0)
            docks.Add(NexusDockLogic.DefaultDock());
        string activeId = nx.S("activeDockId");
        var found = docks.OfType<Obj>().FirstOrDefault(d => d.S("id") == activeId) ?? docks[0]!.AsObject();
        nx["activeDockId"] = found.S("id", "nexus-main");
        return found;
    }

    void MarkNexusDirty(bool redraw = false)
    {
        nexusDirty = true;
        if (redraw) Draw();
    }

    async Task SaveNexusDraft()
    {
        var nx = NexusDraft();
        NexusDockLogic.ValidateNexus(nx);
        var copy = S.Copy();
        copy["nexus"] = nx.DeepClone();
        await Save(copy, false);
        nexusDirty = false;
        nexusDraft = NexusDockLogic.EnsureNexus(S.Copy()).Copy();
        nexusDraftRevision = vm.Revision;
        Draw();
        Warn(L("Nexus Dock settings saved and applied.", "تم حفظ إعدادات نيكسوس دوك وتطبيقها."), true);
    }

    async Task AddNexusDroppedItems(IEnumerable<string> paths)
    {
        var nx = NexusDraft();
        var dock = ActiveNexusDock(nx);
        var list = dock.A("items");
        int added = 0;
        foreach (var raw in paths)
        {
            if (list.Count >= NexusDockLogic.MaxItems) break;
            if (!NexusDockLogic.IsSafeLocalPath(raw)) continue;
            bool isDir = Directory.Exists(raw);
            if (!isDir && !File.Exists(raw)) continue;
            string label = Path.GetFileNameWithoutExtension(raw);
            if (string.IsNullOrWhiteSpace(label)) label = Path.GetFileName(raw);
            if (string.IsNullOrWhiteSpace(label)) label = raw;
            if (label.Length > 120) label = label[..120];
            list.Add(NexusDockLogic.NewItem(isDir ? "gridstack" : "app", label, raw));
            added++;
        }
        if (added > 0)
        {
            MarkNexusDirty();
            await SaveNexusDraft();
        }
        else
        {
            Warn(L("No supported local files or folders were dropped.", "لم يتم إفلات ملفات أو مجلدات محلية صالحة."));
        }
    }

    string NexusItemGlyph(Obj item)
    {
        string kind = item.S("kind");
        string target = item.S("target");
        return kind switch
        {
            "command" => NexusDockLogic.CommandById(target)?.Glyph ?? "\uE90F",
            "module" => NexusDockLogic.ModuleById(target)?.Glyph ?? "\uE9D9",
            "url" => "\uE774",
            "gridstack" => "\uE8B7",
            "subdock" => "\uE8F1",
            "launchpad" => "\uE80A",
            "separator" => "\uE76F",
            _ => "\uE71D"
        };
    }

    string NexusItemSubtitle(Obj item)
    {
        string kind = item.S("kind");
        string target = item.S("target");
        return kind switch
        {
            "command" => L("Command", "أمر داخلي") + " · " + (NexusDockLogic.CommandById(target) is { } cmd ? L(cmd.NameEn, cmd.NameAr) : target),
            "module" => L("Module", "وحدة حيّة") + " · " + (NexusDockLogic.ModuleById(target) is { } mod ? L(mod.NameEn, mod.NameAr) : target),
            "url" => L("Website", "موقع ويب") + " · " + target,
            "gridstack" => L("Grid Stack", "مكدّس مجلد") + " · " + target,
            "subdock" => L("Sub-Dock", "شريط فرعي") + $" · {item.A("children").Count} " + L("items", "عنصر"),
            "launchpad" => L("Launch Pad", "منصة إطلاق") + $" · {item.A("children").Count} " + L("items", "عنصر"),
            "separator" => L("Visual Separator", "فاصل مرئي"),
            _ => L("App / File", "تطبيق / ملف") + " · " + target
        };
    }

    string NexusItemDisplayLabel(Obj item)
    {
        string label = item.S("label");
        if (!string.IsNullOrWhiteSpace(label)) return label;
        string kind = item.S("kind");
        string target = item.S("target");
        if (kind == "command" && NexusDockLogic.CommandById(target) is { } cmd) return L(cmd.NameEn, cmd.NameAr);
        if (kind == "module" && NexusDockLogic.ModuleById(target) is { } mod) return L(mod.NameEn, mod.NameAr);
        if (kind == "separator") return L("Separator", "فاصل");
        return kind;
    }

    FrameworkElement BuildNexusIconBadge(Obj item, Obj dock, double size)
    {
        string kind = item.S("kind");
        string target = item.S("target");
        string accentHex = dock.S("accentColor", "#E8FF39");
        string textHex = dock.S("textColor", "#F5F6F1");
        if (!ValidColor(accentHex)) accentHex = "#E8FF39";
        if (!ValidColor(textHex)) textHex = "#F5F6F1";

        if (kind == "module")
        {
            var face = new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size * 0.28),
                Background = Brush(Tint("#0E1319", accentHex, 0.18)),
                BorderBrush = Brush(accentHex, 150),
                BorderThickness = new Thickness(1.2)
            };
            var inner = Stack(1);
            inner.HorizontalAlignment = HorizontalAlignment.Center;
            inner.VerticalAlignment = VerticalAlignment.Center;
            switch (target)
            {
                case "clock":
                    inner.Children.Add(CenterLabel(DateTime.Now.ToString("HH:mm"), Math.Max(9, size * 0.21), true, textHex));
                    inner.Children.Add(CenterLabel(DateTime.Now.ToString("ddd"), Math.Max(7, size * 0.13), false, accentHex));
                    break;
                case "calendar":
                    inner.Children.Add(CenterLabel(DateTime.Now.ToString("MMM").ToUpperInvariant(), Math.Max(7, size * 0.13), true, accentHex));
                    inner.Children.Add(CenterLabel(DateTime.Now.Day.ToString(), Math.Max(11, size * 0.28), true, textHex));
                    break;
                case "cpu":
                case "ram":
                case "disk":
                    inner.Children.Add(Symbol(NexusItemGlyph(item), size * 0.34, accentHex));
                    inner.Children.Add(CenterLabel(target.ToUpperInvariant(), Math.Max(7, size * 0.13), true, textHex));
                    break;
                case "net":
                    var bars = Row(2);
                    bars.HorizontalAlignment = HorizontalAlignment.Center;
                    bars.VerticalAlignment = VerticalAlignment.Bottom;
                    foreach (var bh in new[] { 0.22, 0.38, 0.30, 0.48 })
                        bars.Children.Add(new Border { Width = Math.Max(3, size * 0.08), Height = size * bh, CornerRadius = new(2), Background = Brush(accentHex), VerticalAlignment = VerticalAlignment.Bottom });
                    inner.Children.Add(bars);
                    break;
                case "recycleBin":
                    inner.Children.Add(Symbol("\uE74D", size * 0.38, textHex));
                    inner.Children.Add(CenterLabel("BIN", Math.Max(7, size * 0.12), true, accentHex));
                    break;
                case "battery":
                    inner.Children.Add(Symbol("\uE83F", size * 0.40, accentHex));
                    inner.Children.Add(CenterLabel("PWR", Math.Max(7, size * 0.12), true, textHex));
                    break;
                default:
                    inner.Children.Add(Symbol("\uE753", size * 0.38, accentHex));
                    inner.Children.Add(CenterLabel("22°", Math.Max(8, size * 0.15), true, textHex));
                    break;
            }
            face.Child = inner;
            return face;
        }

        string tileTone = kind switch
        {
            "command" => Tint("#1B2430", accentHex, 0.14),
            "url" => "#1B3455",
            "gridstack" => "#3B2E14",
            "subdock" => "#271E3E",
            "launchpad" => "#173432",
            _ => "#222A35"
        };
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size * 0.28),
            Background = Brush(tileTone),
            BorderBrush = Brush(kind is "command" or "subdock" ? accentHex : textHex, 95),
            BorderThickness = new Thickness(1),
            Child = Symbol(NexusItemGlyph(item), size * 0.44, kind == "command" ? accentHex : textHex)
        };
    }

    FrameworkElement BuildNexusPreviewStage(Obj dock)
    {
        string bgHex = dock.S("backgroundColor", "#151819");
        string acHex = dock.S("accentColor", "#E8FF39");
        string txHex = dock.S("textColor", "#F5F6F1");
        if (!ValidColor(bgHex)) bgHex = "#151819";
        if (!ValidColor(acHex)) acHex = "#E8FF39";
        if (!ValidColor(txHex)) txHex = "#F5F6F1";

        string bgStyle = dock.S("backgroundStyle", "neonEdge");
        int opacity = Math.Clamp(dock.I("opacity", 88), 20, 100);
        int radius = Math.Clamp(dock.I("cornerRadius", 20), 0, 36);
        double iconSize = Math.Clamp(dock.I("iconSize", 52), 32, 68);
        double spacing = Math.Clamp(dock.I("iconSpacing", 10), 2, 24);
        bool reflections = dock.B("reflections", true);
        double reflOpacity = Math.Clamp(dock.I("reflectionOpacity", 38), 10, 80) / 100.0;
        double reflHeight = Math.Clamp(dock.I("reflectionHeight", 42), 20, 70) / 100.0;
        string labelMode = dock.S("labelMode", "hover");
        string labelPos = dock.S("labelPosition", "above");
        string indicatorStyle = dock.S("runningIndicatorStyle", "neonBar");
        int magScalePct = Math.Clamp(dock.I("magnifyScale", 155), 110, 220);
        int magRange = Math.Clamp(dock.I("magnifyRange", 3), 1, 5);
        string hoverEffect = dock.S("hoverEffect", "magnify");

        var stage = new Grid
        {
            Height = reflections ? 228 : 188,
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(1),
            BorderBrush = Brush(border),
            FlowDirection = FlowDirection.LeftToRight
        };

        // Backdrop: user's wallpaper if available, otherwise a rich horizon gradient.
        string wall = DesktopImage();
        if (wall.Length > 0 && File.Exists(wall))
        {
            stage.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(18),
                Child = new Image { Source = new BitmapImage(new Uri(Path.GetFullPath(wall))) { DecodePixelWidth = 1000 }, Stretch = Stretch.UniformToFill, Opacity = 0.85 }
            });
            stage.Children.Add(new Border { CornerRadius = new CornerRadius(18), Background = Brush("#070A0F", 95) });
        }
        else
        {
            var sky = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
            sky.GradientStops.Add(new() { Offset = 0, Color = Colour("#0C1220") });
            sky.GradientStops.Add(new() { Offset = 0.52, Color = Colour(Tint("#111B2E", acHex, 0.14)) });
            sky.GradientStops.Add(new() { Offset = 1, Color = Colour("#0A0D12") });
            stage.Background = sky;
        }

        // Top subtle stage label
        var badgeRow = Row(8);
        badgeRow.Margin = new Thickness(16, 12, 16, 0);
        badgeRow.VerticalAlignment = VerticalAlignment.Top;
        badgeRow.HorizontalAlignment = Ar ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        badgeRow.FlowDirection = Reading;
        badgeRow.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = Brush("#0D1219", 185),
            BorderBrush = Brush(acHex, 120),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 4, 10, 4),
            Child = Txt(L("Live Interactive Preview · Move pointer over icons", "معاينة تفاعلية حيّة · مرّر المؤشر فوق الأيقونات"), 12, true, "#F4F6FA")
        });
        stage.Children.Add(badgeRow);

        // Hover floating caption pill
        var hoverPillText = Txt("", 12, true, txHex);
        var hoverPill = new Border
        {
            Visibility = Visibility.Collapsed,
            CornerRadius = new CornerRadius(10),
            Background = Brush(bgHex, 230),
            BorderBrush = Brush(acHex, 190),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 4, 12, 4),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = labelPos == "below" ? VerticalAlignment.Bottom : VerticalAlignment.Top,
            Margin = labelPos == "below" ? new Thickness(0, 0, 0, 8) : new Thickness(0, 50, 0, 0),
            IsHitTestVisible = false,
            Child = hoverPillText
        };
        stage.Children.Add(hoverPill);

        // Dock shelf visual container
        byte shelfAlpha = bgStyle == "transparent" ? (byte)Math.Round(255 * Math.Min(opacity, 35) / 100.0) : (byte)Math.Round(255 * opacity / 100.0);
        Brush shelfFill = bgStyle switch
        {
            "glass3d" => WorkspaceVeil(Tint(bgHex, "#FFFFFF", 0.14), bgHex),
            "shelf" => WorkspaceVeil(Tint(bgHex, "#3B4252", 0.25), Tint(bgHex, "#000000", 0.35)),
            _ => Brush(bgHex, shelfAlpha)
        };
        if (shelfFill is LinearGradientBrush lgb) lgb.Opacity = shelfAlpha / 255.0;

        var shelfBorder = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(16, 0, 16, 16),
            Padding = new Thickness(16, 10, 16, reflections ? 8 : 10),
            CornerRadius = new CornerRadius(bgStyle == "pill" ? 32 : radius),
            Background = shelfFill,
            BorderThickness = new Thickness(bgStyle == "transparent" ? 0 : bgStyle == "neonEdge" ? 1.6 : 1),
            BorderBrush = Brush(bgStyle == "neonEdge" ? acHex : txHex, bgStyle == "neonEdge" ? (byte)205 : (byte)65)
        };

        var itemsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = spacing,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var slots = new List<(FrameworkElement Visual, CompositeTransform Transform, Obj Item, double CenterSlot)>();
        var dockItems = dock.A("items").OfType<Obj>().ToList();
        double slotCursor = 0;

        foreach (var item in dockItems)
        {
            string kind = item.S("kind");
            if (kind == "separator")
            {
                itemsRow.Children.Add(new Border
                {
                    Width = 2,
                    Height = iconSize * 0.72,
                    CornerRadius = new CornerRadius(1),
                    Background = Brush(txHex, 85),
                    Margin = new Thickness(4, 0, 4, reflections ? iconSize * reflHeight * 0.35 + 8 : 8),
                    VerticalAlignment = VerticalAlignment.Bottom
                });
                continue;
            }

            var transform = new CompositeTransform { CenterX = iconSize / 2.0, CenterY = iconSize };
            var col = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };

            if (labelMode == "always" && labelPos == "above")
                col.Children.Add(CenterLabel(NexusItemDisplayLabel(item), 10, false, txHex));

            var iconVisual = BuildNexusIconBadge(item, dock, iconSize);
            iconVisual.RenderTransform = transform;
            col.Children.Add(iconVisual);

            // Live vertically flipped reflection clipped cleanly to box with fade mask
            if (reflections)
            {
                double reflBoxH = Math.Max(8, iconSize * reflHeight);
                var reflVisual = BuildNexusIconBadge(item, dock, iconSize);
                reflVisual.Opacity = reflOpacity * 0.72;
                reflVisual.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
                reflVisual.RenderTransform = new ScaleTransform { ScaleY = -1 };
                reflVisual.VerticalAlignment = VerticalAlignment.Top;
                var fadeOverlay = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
                fadeOverlay.GradientStops.Add(new() { Offset = 0, Color = Colour(bgHex, 40) });
                fadeOverlay.GradientStops.Add(new() { Offset = 1, Color = Colour(bgHex, 240) });
                var reflHost = new Grid
                {
                    Width = iconSize,
                    Height = reflBoxH,
                    IsHitTestVisible = false,
                    Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, iconSize, reflBoxH) }
                };
                reflHost.Children.Add(reflVisual);
                reflHost.Children.Add(new Border { Background = fadeOverlay, IsHitTestVisible = false });
                col.Children.Add(reflHost);
            }

            // Running indicator for a few sample entries
            bool showIndicator = indicatorStyle != "none" && (kind is "command" or "app" || item.S("target") == "clock");
            if (showIndicator)
            {
                UIElement indicator = indicatorStyle switch
                {
                    "neonBar" => new Border { Width = iconSize * 0.44, Height = 3, CornerRadius = new(2), Background = Brush(acHex), HorizontalAlignment = HorizontalAlignment.Center },
                    "glowDot" => new Ellipse { Width = 6, Height = 6, Fill = Brush(acHex), HorizontalAlignment = HorizontalAlignment.Center },
                    _ => new Border { Width = 10, Height = 4, CornerRadius = new(2), BorderBrush = Brush(acHex), BorderThickness = new(1.2), HorizontalAlignment = HorizontalAlignment.Center }
                };
                col.Children.Add(indicator);
            }

            if (labelMode == "always" && labelPos == "below")
                col.Children.Add(CenterLabel(NexusItemDisplayLabel(item), 10, false, txHex));

            slots.Add((col, transform, item, slotCursor));
            slotCursor += 1.0;
            itemsRow.Children.Add(col);
        }

        if (slots.Count == 0)
            itemsRow.Children.Add(Txt(L("Empty dock — add apps, commands, or modules below", "الشريط فارغ — أضف تطبيقات أو أوامر أو وحدات بالأسفل"), 13, false, txHex));

        shelfBorder.Child = new ScrollViewer
        {
            Content = itemsRow,
            HorizontalScrollMode = ScrollMode.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        void ResetMagnify()
        {
            hoverPill.Visibility = Visibility.Collapsed;
            foreach (var slot in slots)
            {
                slot.Transform.ScaleX = 1;
                slot.Transform.ScaleY = 1;
                slot.Transform.TranslateY = 0;
            }
        }

        itemsRow.PointerMoved += (_, e) =>
        {
            if (slots.Count == 0 || hoverEffect == "none") return;
            var pos = e.GetCurrentPoint(itemsRow).Position;
            double peak = hoverEffect is "magnify" or "fluidWave" ? magScalePct / 100.0 : 1.15;
            double step = Math.Max(1, iconSize + spacing);
            int nearestIdx = -1;
            double bestDistPx = double.MaxValue;
            double hoveredIdx = 0;
            var centers = new double[slots.Count];
            for (int i = 0; i < slots.Count; i++)
            {
                var pt = slots[i].Visual.TransformToVisual(itemsRow).TransformPoint(new Windows.Foundation.Point(slots[i].Visual.ActualWidth / 2.0, 0));
                centers[i] = pt.X;
                double dx = Math.Abs(pos.X - pt.X);
                if (dx < bestDistPx) { bestDistPx = dx; nearestIdx = i; }
            }
            if (nearestIdx >= 0)
            {
                double delta = (pos.X - centers[nearestIdx]) / step;
                hoveredIdx = Math.Clamp(nearestIdx + delta, 0, Math.Max(0, slots.Count - 1));
            }
            for (int i = 0; i < slots.Count; i++)
            {
                double dist = Math.Abs(hoveredIdx - i);
                double scale = NexusDockLogic.MagnifyFactor(dist, magRange, peak);
                slots[i].Transform.ScaleX = scale;
                slots[i].Transform.ScaleY = scale;
                slots[i].Transform.TranslateY = -(scale - 1.0) * 18.0;
            }
            if (nearestIdx >= 0 && labelMode == "hover")
            {
                hoverPillText.Text = NexusItemDisplayLabel(slots[nearestIdx].Item);
                hoverPill.Visibility = Visibility.Visible;
            }
        };
        itemsRow.PointerExited += (_, _) => ResetMagnify();

        stage.Children.Add(shelfBorder);
        AutomationProperties.SetAutomationId(stage, "Ouzen.Nexus.Preview");
        return stage;
    }

    async Task EditNexusItemDialog(Obj item, Obj nx)
    {
        var working = item.Copy();
        string kind = working.S("kind");
        var form = Stack(10);
        var labelBox = Field(form, L("Display label", "الاسم الظاهر"), working.S("label"));
        TextBox? targetBox = null;
        if (kind is "app" or "url" or "gridstack")
        {
            string hdr = kind switch
            {
                "url" => L("Website URL (https://...)", "رابط الموقع (https://...)"),
                "gridstack" => L("Local folder path", "مسار المجلد المحلي"),
                _ => L("Executable or local file path", "مسار التطبيق أو الملف المحلي")
            };
            targetBox = Field(form, hdr, working.S("target"));
            if (kind == "app")
                form.Children.Add(Btn(L("Browse file…", "استعراض ملف…"), async () => { var picked = await Pick(false); if (picked.Count > 0) targetBox.Text = picked[0].Path; }));
            if (kind == "gridstack")
                form.Children.Add(Btn(L("Browse folder…", "استعراض مجلد…"), async () => { var f = await Folder(); if (f != null) targetBox.Text = f.Path; }));
        }
        else if (kind == "command")
        {
            var labels = NexusDockLogic.Commands.Select(c => L(c.NameEn, c.NameAr)).ToArray();
            int idx = Math.Max(0, Array.FindIndex(NexusDockLogic.Commands, c => c.Id == working.S("target")));
            Select(form, L("Built-in Nexus command", "أمر نيكسوس الداخلي"), labels, idx, n => working["target"] = NexusDockLogic.Commands[n].Id);
        }
        else if (kind == "module")
        {
            var labels = NexusDockLogic.Modules.Select(m => L(m.NameEn, m.NameAr)).ToArray();
            int idx = Math.Max(0, Array.FindIndex(NexusDockLogic.Modules, m => m.Id == working.S("target")));
            Select(form, L("Iconic module", "الوحدة الحية"), labels, idx, n => working["target"] = NexusDockLogic.Modules[n].Id);
        }

        var iconBox = Field(form, L("Custom icon path (.ico / .png, optional)", "مسار أيقونة مخصصة (.ico / .png، اختياري)"), working.S("iconPath"));
        form.Children.Add(Btn(L("Choose custom icon…", "اختيار أيقونة مخصصة…"), async () =>
        {
            var picked = await Pick(false, ".ico", ".png");
            if (picked.Count > 0) iconBox.Text = picked[0].Path;
        }));

        if (kind is "subdock" or "launchpad")
        {
            Line(form);
            form.Children.Add(Txt(L("Nested items (max 24)", "العناصر الفرعية (بحد أقصى 24)"), 14, true));
            var childList = Stack(6);
            void PaintChildren()
            {
                childList.Children.Clear();
                var arr = working.A("children");
                for (int ci = 0; ci < arr.Count; ci++)
                {
                    int localIdx = ci;
                    if (arr[ci] is not Obj child) continue;
                    var rm = IconBtn("\uE74D", L("Remove", "حذف"), () => { arr.RemoveAt(localIdx); PaintChildren(); });
                    childList.Children.Add(Box(Pair(Txt(NexusItemDisplayLabel(child) + " · " + child.S("kind"), 13, false, fg, true), rm), 8));
                }
                if (arr.Count == 0) childList.Children.Add(Hint(L("No nested items yet.", "لا توجد عناصر فرعية بعد.")));
            }
            PaintChildren();
            form.Children.Add(childList);
            if (working.A("children").Count < NexusDockLogic.MaxChildren)
            {
                var addChildBtns = Row(8);
                addChildBtns.Children.Add(Btn(L("+ Add app", "+ إضافة تطبيق"), async () =>
                {
                    var picked = await Pick(false);
                    if (picked.Count > 0 && working.A("children").Count < NexusDockLogic.MaxChildren)
                    {
                        working.A("children").Add(NexusDockLogic.NewItem("app", Path.GetFileNameWithoutExtension(picked[0].Path), picked[0].Path));
                        PaintChildren();
                    }
                }));
                addChildBtns.Children.Add(Act(L("+ Add command", "+ إضافة أمر"), () =>
                {
                    if (working.A("children").Count < NexusDockLogic.MaxChildren)
                    {
                        working.A("children").Add(NexusDockLogic.NewItem("command", L("Explorer", "مستكشف الملفات"), "explorer"));
                        PaintChildren();
                    }
                }));
                form.Children.Add(addChildBtns);
            }
        }

        if (!await Dialog(L("Edit Dock Item", "تعديل عنصر الشريط"), form, L("Apply", "تطبيق")))
            return;

        item["label"] = labelBox.Text.Trim();
        item["target"] = targetBox != null ? targetBox.Text.Trim() : working.S("target");
        item["iconPath"] = iconBox.Text.Trim();
        if (kind is "subdock" or "launchpad")
            item["children"] = working.A("children").DeepClone();
        try
        {
            NexusDockLogic.ValidateNexus(nx);
            MarkNexusDirty(true);
        }
        catch (Exception ex) { Warn(ex.Message); }
    }

    async Task AddNexusQuickItem(Obj nx, Obj dock, string kind)
    {
        var list = dock.A("items");
        if (list.Count >= NexusDockLogic.MaxItems)
        {
            Warn(L("Maximum number of dock items reached (64).", "تم بلوغ الحد الأقصى لعناصر الشريط (64)."));
            return;
        }
        switch (kind)
        {
            case "app":
                var picked = await Pick(true);
                foreach (var f in picked)
                    if (list.Count < NexusDockLogic.MaxItems && NexusDockLogic.IsSafeLocalPath(f.Path))
                        list.Add(NexusDockLogic.NewItem("app", Path.GetFileNameWithoutExtension(f.Path), f.Path));
                if (picked.Count > 0) MarkNexusDirty(true);
                break;
            case "gridstack":
                var folder = await Folder();
                if (folder != null && NexusDockLogic.IsSafeLocalPath(folder.Path))
                {
                    string lbl = Path.GetFileName(folder.Path.TrimEnd('\\', '/'));
                    list.Add(NexusDockLogic.NewItem("gridstack", string.IsNullOrWhiteSpace(lbl) ? folder.Path : lbl, folder.Path));
                    MarkNexusDirty(true);
                }
                break;
            case "url":
                var urlForm = Stack(8);
                var nameField = Field(urlForm, L("Name", "الاسم"), "Ouzen GitHub");
                var urlField = Field(urlForm, L("URL (https://...)", "الرابط (https://...)"), "https://github.com");
                if (await Dialog(L("Add Website", "إضافة موقع ويب"), urlForm, L("Add", "إضافة")))
                {
                    if (!NexusDockLogic.IsSafeUrl(urlField.Text.Trim()))
                    { Warn(L("Enter a valid http:// or https:// URL.", "أدخل رابطاً صالحاً يبدأ بـ http:// أو https://.")); return; }
                    list.Add(NexusDockLogic.NewItem("url", nameField.Text.Trim(), urlField.Text.Trim()));
                    MarkNexusDirty(true);
                }
                break;
            case "command":
                var cmdForm = Stack(8);
                int selCmd = 0;
                Select(cmdForm, L("Choose internal command", "اختر أمراً داخلياً"),
                    NexusDockLogic.Commands.Select(c => $"{L(c.NameEn, c.NameAr)} ({L(c.CategoryEn, c.CategoryAr)})").ToArray(),
                    0, n => selCmd = n);
                if (await Dialog(L("Add Internal Command", "إضافة أمر داخلي"), cmdForm, L("Add", "إضافة")))
                {
                    var cmd = NexusDockLogic.Commands[selCmd];
                    list.Add(NexusDockLogic.NewItem("command", L(cmd.NameEn, cmd.NameAr), cmd.Id));
                    MarkNexusDirty(true);
                }
                break;
            case "module":
                var modForm = Stack(8);
                int selMod = 0;
                Select(modForm, L("Choose live module", "اختر وحدة حيّة"),
                    NexusDockLogic.Modules.Select(m => $"{L(m.NameEn, m.NameAr)} — {L(m.DescEn, m.DescAr)}").ToArray(),
                    0, n => selMod = n);
                if (await Dialog(L("Add Iconic Module", "إضافة وحدة حيّة"), modForm, L("Add", "إضافة")))
                {
                    var mod = NexusDockLogic.Modules[selMod];
                    list.Add(NexusDockLogic.NewItem("module", L(mod.NameEn, mod.NameAr), mod.Id));
                    MarkNexusDirty(true);
                }
                break;
            case "subdock":
                var subName = await Prompt(L("Sub-Dock name", "اسم الشريط الفرعي"), L("Tools", "أدوات"));
                if (subName != null) { list.Add(NexusDockLogic.NewItem("subdock", subName)); MarkNexusDirty(true); }
                break;
            case "launchpad":
                var lpName = await Prompt(L("Launch Pad name", "اسم منصة الإطلاق"), L("Launch Pad", "منصة الإطلاق"));
                if (lpName != null) { list.Add(NexusDockLogic.NewItem("launchpad", lpName)); MarkNexusDirty(true); }
                break;
            case "separator":
                list.Add(NexusDockLogic.NewItem("separator", ""));
                MarkNexusDirty(true);
                break;
        }
    }

    void NexusDockPage()
    {
        var nx = NexusDraft();
        var docks = nx.A("docks");
        var dock = ActiveNexusDock(nx);
        bool enabled = nx.B("enabled");
        int enabledCount = docks.OfType<Obj>().Count(d => d.B("enabled", true));

        // 1. Top control & multi-dock bar
        var topBar = Stack(10);
        var statusRow = Row(10);
        statusRow.Children.Add(new Border
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = Brush(enabled ? WorkspaceAccent : muted)
        });
        statusRow.Children.Add(Txt(enabled
            ? L($"Nexus Dock Active · {enabledCount} dock(s)", $"نيكسوس دوك مفعّل · {enabledCount} شريط")
            : L("Nexus Dock Off", "نيكسوس دوك متوقف"), 15, true, fg, true));
        if (nexusDirty)
        {
            statusRow.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = Brush(Tint(elevated, "#F5A623", 0.28)),
                BorderBrush = Brush("#F5A623", 180),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 2, 8, 2),
                Child = Txt(L("Unsaved changes", "تغييرات غير محفوظة"), 11, true, "#F5A623")
            });
        }

        var globalToggle = new ToggleSwitch
        {
            IsOn = enabled,
            OnContent = L("Enabled", "مفعّل"),
            OffContent = L("Disabled", "متوقف"),
            MinWidth = 0
        };
        globalToggle.Toggled += (_, _) =>
        {
            if (rendering) return;
            bool next = globalToggle.IsOn;
            nx["enabled"] = next;
            Run(async () => await SaveNexusDraft());
        };
        topBar.Children.Add(Pair(statusRow, globalToggle, 12));

        var actionsRow = Row(8);
        var dockNames = docks.OfType<Obj>().Select(d => d.S("name", d.S("id"))).ToArray();
        int activeIdx = Math.Max(0, docks.OfType<Obj>().ToList().FindIndex(d => d.S("id") == dock.S("id")));
        var dockPicker = new ComboBox
        {
            ItemsSource = dockNames,
            SelectedIndex = activeIdx,
            MinWidth = 170,
            FontFamily = InterfaceFont,
            Background = Brush(elevated),
            Foreground = Brush(fg),
            BorderBrush = Brush(border),
            CornerRadius = new CornerRadius(12)
        };
        dockPicker.SelectionChanged += (_, _) =>
        {
            if (rendering || dockPicker.SelectedIndex < 0) return;
            var chosen = docks[dockPicker.SelectedIndex]!.AsObject();
            nx["activeDockId"] = chosen.S("id");
            Draw();
        };
        actionsRow.Children.Add(dockPicker);

        actionsRow.Children.Add(Btn(L("+ New Dock", "+ شريط جديد"), async () =>
        {
            if (docks.Count >= NexusDockLogic.MaxDocks) { Warn(L("Maximum 6 docks allowed.", "الحد الأقصى 6 أشرطة.")); return; }
            var name = await Prompt(L("New dock name", "اسم الشريط الجديد"), $"Dock {docks.Count + 1}");
            if (name == null) return;
            var created = NexusDockLogic.DefaultDock("nexus-" + Guid.NewGuid().ToString("N")[..8], name);
            docks.Add(created);
            nx["activeDockId"] = created.S("id");
            MarkNexusDirty(true);
        }, false, "\uE710"));

        actionsRow.Children.Add(Act(L("Duplicate", "تكرار"), () =>
        {
            if (docks.Count >= NexusDockLogic.MaxDocks) { Warn(L("Maximum 6 docks allowed.", "الحد الأقصى 6 أشرطة.")); return; }
            var dup = NexusDockLogic.CloneDock(dock, dock.S("name", "Dock") + " Copy");
            docks.Add(dup);
            nx["activeDockId"] = dup.S("id");
            MarkNexusDirty(true);
        }, false, "\uE8C8"));

        if (docks.Count > 1)
        {
            actionsRow.Children.Add(Btn(L("Delete", "حذف"), async () =>
            {
                if (!await Confirm(L("Delete this dock configuration?", "حذف هذا الشريط؟"))) return;
                docks.Remove(dock);
                nx["activeDockId"] = docks[0]!.AsObject().S("id");
                MarkNexusDirty(true);
            }, false, "\uE74D"));
        }

        if (nexusDirty)
        {
            actionsRow.Children.Add(Act(L("Discard", "تراجع"), () =>
            {
                nexusDraft = null;
                nexusDraftRevision = -1;
                nexusDirty = false;
                Draw();
            }, false, "\uE7A7"));
        }

        var saveBtn = Btn(L("Save & Apply", "حفظ وتطبيق"), SaveNexusDraft, true, "\uE74E");
        AutomationProperties.SetAutomationId(saveBtn, "Ouzen.Nexus.Save");
        actionsRow.Children.Add(saveBtn);
        topBar.Children.Add(Strip(actionsRow));
        items.Children.Add(Box(topBar, 14));

        // 2. Interactive Live Preview Stage
        items.Children.Add(BuildNexusPreviewStage(dock));

        // 3. 7 Authentic Nexus Tabs
        string[] tabIds = ["content", "modules", "position", "appearance", "effects", "behavior", "docks"];
        string[] tabNames =
        [
            L("Content", "المحتوى"),
            L("Modules", "الوحدات"),
            L("Position", "الموضع"),
            L("Appearance & Themes", "المظهر والثيمات"),
            L("Effects", "المؤثرات"),
            L("Behavior & Alarms", "السلوك والمنبّهات"),
            L("Docks Manager", "إدارة الأشرطة")
        ];
        int currentTabIdx = Math.Max(0, Array.IndexOf(tabIds, nexusTab));
        items.Children.Add(FilterBar(tabNames, currentTabIdx, n => { nexusTab = tabIds[n]; Draw(); }, true,
            tabIds.Select(t => "Ouzen.Nexus.Tab." + t).ToArray()));

        void BindToggle(StackPanel p, string label, Obj target, string key, bool fallback = false, bool redraw = false)
            => Toggle(p, label, target.B(key, fallback), v => { target[key] = v; MarkNexusDirty(redraw); });

        void BindRange(StackPanel p, string label, Obj target, string key, int fallback, int min, int max, string suffix, bool redraw = false)
            => RangeControl(p, label, target, key, fallback, min, max, suffix, _ => MarkNexusDirty(redraw));

        void BindChoice(StackPanel p, string label, Obj target, string key, NexusOption[] opts, string fallback, bool redraw = false)
        {
            string[] values = opts.Select(o => o.Id).ToArray();
            string[] labels = opts.Select(o => L(o.NameEn, o.NameAr)).ToArray();
            int idx = Math.Max(0, Array.IndexOf(values, target.S(key, fallback)));
            Select(p, label, labels, idx, n => { target[key] = values[n]; MarkNexusDirty(redraw); });
        }

        double avail = WidthAvailable;

        switch (nexusTab)
        {
            case "content":
            {
                var addSec = Section(L("Add to Dock", "إضافة إلى الشريط"), L("Pin applications, folders as Grid Stacks, websites, internal Nexus commands, or live modules. You can also drop files here.", "ثبّت التطبيقات أو المجلدات كمكدّس شبكي أو المواقع أو أوامر نيكسوس الداخلية أو الوحدات الحية. يمكنك أيضاً سحب الملفات هنا."));
                var addButtons = new UIElement[]
                {
                    Btn(L("App / File", "تطبيق / ملف"), () => AddNexusQuickItem(nx, dock, "app"), false, "\uE71D"),
                    Btn(L("Grid Stack", "مكدّس مجلد"), () => AddNexusQuickItem(nx, dock, "gridstack"), false, "\uE8B7"),
                    Btn(L("Website", "موقع ويب"), () => AddNexusQuickItem(nx, dock, "url"), false, "\uE774"),
                    Btn(L("Internal Command", "أمر داخلي"), () => AddNexusQuickItem(nx, dock, "command"), false, "\uE90F"),
                    Btn(L("Iconic Module", "وحدة حيّة"), () => AddNexusQuickItem(nx, dock, "module"), false, "\uE9D9"),
                    Btn(L("Sub-Dock", "شريط فرعي"), () => AddNexusQuickItem(nx, dock, "subdock"), false, "\uE8F1"),
                    Btn(L("Launch Pad", "منصة إطلاق"), () => AddNexusQuickItem(nx, dock, "launchpad"), false, "\uE80A"),
                    Btn(L("Separator", "فاصل"), () => AddNexusQuickItem(nx, dock, "separator"), false, "\uE76F")
                };
                addSec.Children.Add(Across(addButtons, avail >= 900 ? 4 : 2, 8));

                var list = dock.A("items");
                var itemsSec = Section(L($"Dock Items ({list.Count}/{NexusDockLogic.MaxItems})", $"عناصر الشريط ({list.Count}/{NexusDockLogic.MaxItems})"));
                if (list.Count == 0) itemsSec.Children.Add(Hint(L("No items pinned yet.", "لا توجد عناصر مثبتة بعد.")));
                for (int i = 0; i < list.Count; i++)
                {
                    int idx = i;
                    if (list[i] is not Obj entry) continue;
                    var info = Row(12);
                    info.Children.Add(entry.S("kind") == "separator"
                        ? new Border { Width = 36, Height = 36, CornerRadius = new(10), Background = Brush(elevated), Child = Symbol("\uE76F", 16, muted) }
                        : BuildNexusIconBadge(entry, dock, 36));
                    var textCol = Stack(1);
                    textCol.Children.Add(Txt(NexusItemDisplayLabel(entry), 14, true, fg, true));
                    textCol.Children.Add(Hint(NexusItemSubtitle(entry)));
                    info.Children.Add(textCol);

                    var btns = Row(4);
                    if (idx > 0) btns.Children.Add(IconBtn("\uE70E", L("Move up", "تحريك لأعلى"), () => { var node = list[idx]!.DeepClone(); list.RemoveAt(idx); list.Insert(idx - 1, node); MarkNexusDirty(true); }));
                    if (idx + 1 < list.Count) btns.Children.Add(IconBtn("\uE70D", L("Move down", "تحريك لأسفل"), () => { var node = list[idx]!.DeepClone(); list.RemoveAt(idx); list.Insert(idx + 1, node); MarkNexusDirty(true); }));
                    if (entry.S("kind") != "separator")
                        btns.Children.Add(IconBtn("\uE70F", L("Edit", "تعديل"), () => Run(() => EditNexusItemDialog(entry, nx))));
                    btns.Children.Add(IconBtn("\uE74D", L("Delete", "حذف"), () => { list.RemoveAt(idx); MarkNexusDirty(true); }));
                    itemsSec.Children.Add(new Border { CornerRadius = new(12), Background = Brush(elevated), BorderBrush = Brush(border), BorderThickness = new(1), Padding = new Thickness(10, 8, 10, 8), Child = Pair(info, btns, 8) });
                }

                var runSec = Section(L("Running Applications", "التطبيقات المفتوحة"));
                BindToggle(runSec, L("Show running applications on dock", "عرض التطبيقات المفتوحة في الشريط"), dock, "showRunningApps", true);
                BindToggle(runSec, L("Group multiple windows of the same app", "تجميع نوافذ نفس التطبيق معاً"), dock, "groupRunningWindows", true);
                BindToggle(runSec, L("Separate running apps from pinned icons", "فصل التطبيقات المفتوحة عن الأيقونات المثبتة"), dock, "separateRunningApps", true);
                BindToggle(runSec, L("Minimize windows to dock", "تصغير النوافذ نحو الشريط"), dock, "minimizeToDock", false);
                BindToggle(runSec, L("Show system tray indicator", "إظهار مؤشر منطقة الإشعارات"), dock, "showSystemTrayIndicator", false);
                BindToggle(runSec, L("Show Nexus control icon", "إظهار أيقونة التحكم بنيكسوس"), dock, "showControlIcon", true);
                break;
            }
            case "modules":
            {
                var modRoot = nx["modules"] as Obj;
                if (modRoot == null) { modRoot = NexusDockLogic.DefaultModules(); nx["modules"] = modRoot; }
                var dockItems = dock.A("items");
                var cards = new List<UIElement>();
                foreach (var mod in NexusDockLogic.Modules)
                {
                    if (modRoot[mod.Id] is not Obj mc) { mc = new Obj { ["enabled"] = false, ["style"] = mod.DefaultStyle }; modRoot[mod.Id] = mc; }
                    bool pinned = dockItems.OfType<Obj>().Any(x => x.S("kind") == "module" && x.S("target") == mod.Id);
                    var card = Stack(8);
                    var head = Row(10);
                    head.Children.Add(new Border { Width = 38, Height = 38, CornerRadius = new(11), Background = Brush(Tint(elevated, WorkspaceAccent, 0.16)), Child = Symbol(mod.Glyph, 18, WorkspaceAccent) });
                    var titles = Stack(1);
                    titles.Children.Add(Txt(L(mod.NameEn, mod.NameAr), 15, true));
                    titles.Children.Add(Hint(L(mod.DescEn, mod.DescAr)));
                    head.Children.Add(titles);
                    card.Children.Add(head);

                    BindToggle(card, L("Enable module", "تفعيل الوحدة"), mc, "enabled", true);
                    int sIdx = Math.Max(0, Array.IndexOf(mod.Styles, mc.S("style", mod.DefaultStyle)));
                    Select(card, L("Visual style", "نمط العرض"), mod.Styles, sIdx, n => { mc["style"] = mod.Styles[n]; MarkNexusDirty(); });
                    if (mod.Id == "clock")
                    {
                        BindToggle(card, L("12-hour format", "نظام 12 ساعة"), mc, "hour12", false);
                        BindToggle(card, L("Show seconds", "إظهار الثواني"), mc, "seconds", false);
                    }
                    card.Children.Add(Act(pinned ? L("Unpin from active dock", "إزالة من الشريط") : L("Pin to active dock", "تثبيت في الشريط"), () =>
                    {
                        var existing = dockItems.OfType<Obj>().FirstOrDefault(x => x.S("kind") == "module" && x.S("target") == mod.Id);
                        if (existing != null) dockItems.Remove(existing);
                        else if (dockItems.Count < NexusDockLogic.MaxItems) dockItems.Add(NexusDockLogic.NewItem("module", L(mod.NameEn, mod.NameAr), mod.Id));
                        MarkNexusDirty(true);
                    }, !pinned, pinned ? "\uE77A" : "\uE718"));
                    cards.Add(Box(card, 14));
                }
                items.Children.Add(Across(cards, avail >= 900 ? 3 : avail >= 600 ? 2 : 1, 12));
                break;
            }
            case "position":
            {
                var pSec = Section(L("Screen Placement & Space Mode", "موضع الشاشة ونمط المساحة"));
                var dispIds = new List<string> { "" };
                var dispLabels = new List<string> { L("Primary display", "الشاشة الرئيسية") };
                foreach (var d in vm.Displays.OfType<Obj>())
                {
                    dispIds.Add(d.S("id"));
                    dispLabels.Add(d.S("name", d.S("id")) + (d.B("primary") ? L(" (Primary)", " (رئيسية)") : ""));
                }
                int dIdx = Math.Max(0, dispIds.IndexOf(dock.S("screen")));
                Select(pSec, L("Display monitor", "الشاشة"), dispLabels, dIdx, n => { dock["screen"] = dispIds[n]; MarkNexusDirty(); });
                BindChoice(pSec, L("Screen edge", "حافة الشاشة"), dock, "edge", NexusDockLogic.Edges, "bottom", true);
                BindChoice(pSec, L("Alignment", "المحاذاة"), dock, "alignment", NexusDockLogic.Alignments, "center");
                BindRange(pSec, L("Distance from edge", "المسافة عن الحافة"), dock, "edgeOffset", 12, 0, 200, " px");
                BindChoice(pSec, L("Window stacking (Z-Order)", "ترتيب النوافذ"), dock, "zOrder", NexusDockLogic.ZOrders, "alwaysOnTop");
                BindChoice(pSec, L("Behavior with windows", "نمط المساحة والتفاعل"), dock, "spaceMode", NexusDockLogic.SpaceModes, "overlay");
                BindRange(pSec, L("Auto-hide reveal delay", "تأخير الإخفاء التلقائي"), dock, "autoHideDelayMs", 650, 100, 2500, " ms");
                BindToggle(pSec, L("Reveal on screen-edge bump", "إظهار عند ملامسة حافة الشاشة"), dock, "edgeBumpReveal", true);
                BindToggle(pSec, L("Respect Windows taskbar bounds", "احترام حدود شريط مهام ويندوز"), dock, "respectTaskbar", true);
                break;
            }
            case "appearance":
            {
                var themeSec = Section(L("10 Built-in Nexus Themes", "10 ثيمات نيكسوس جاهزة"));
                string curTheme = dock.S("theme", "ouzen_lime_neon");
                var themeCards = NexusDockLogic.Themes.Select(preset =>
                {
                    bool active = curTheme == preset.Id;
                    var body = Stack(6);
                    var swatches = Row(4);
                    swatches.Children.Add(new Border { Width = 22, Height = 16, CornerRadius = new(4), Background = Brush(preset.Bg), BorderBrush = Brush(border), BorderThickness = new(1) });
                    swatches.Children.Add(new Border { Width = 22, Height = 16, CornerRadius = new(4), Background = Brush(preset.Accent) });
                    swatches.Children.Add(new Border { Width = 22, Height = 16, CornerRadius = new(4), Background = Brush(preset.Text), BorderBrush = Brush(border), BorderThickness = new(1) });
                    body.Children.Add(swatches);
                    body.Children.Add(Txt(L(preset.NameEn, preset.NameAr), 13, true, fg, true));
                    body.Children.Add(Hint($"{preset.Style} · {preset.Opacity}%"));
                    return (UIElement)Tile(L(preset.NameEn, preset.NameAr), body, () =>
                    {
                        NexusDockLogic.ApplyThemePreset(dock, preset.Id);
                        MarkNexusDirty(true);
                    }, active, 10);
                });
                themeSec.Children.Add(Across(themeCards, avail >= 980 ? 5 : avail >= 620 ? 3 : 2, 8));

                var styleSec = Section(L("Dimensions, Glass & Reflections", "الأبعاد والزجاج والانعكاسات"));
                BindChoice(styleSec, L("Background style", "نمط الخلفية"), dock, "backgroundStyle", NexusDockLogic.BackgroundStyles, "neonEdge", true);
                BindRange(styleSec, L("Icon size", "حجم الأيقونات"), dock, "iconSize", 52, 28, 96, " px", true);
                BindRange(styleSec, L("Icon spacing", "المسافة بين الأيقونات"), dock, "iconSpacing", 10, 2, 32, " px", true);
                BindRange(styleSec, L("Dock opacity", "شفافية الشريط"), dock, "opacity", 88, 20, 100, "%", true);
                BindRange(styleSec, L("Corner radius", "استدارة الحواف"), dock, "cornerRadius", 20, 0, 36, " px", true);
                BindToggle(styleSec, L("Enable backdrop blur behind dock", "تفعيل التغبيش الخلفي للزجاج"), dock, "blurBehind", true);
                BindToggle(styleSec, L("Lock theme when applying Ouzen themes", "تثبيت الثيم عند تغيير ثيم أوزن العام"), dock, "lockTheme", false);
                Line(styleSec);
                BindToggle(styleSec, L("Live icon reflections", "انعكاسات الأيقونات الحية"), dock, "reflections", true, true);
                BindRange(styleSec, L("Reflection opacity", "شدة الانعكاس"), dock, "reflectionOpacity", 38, 10, 80, "%", true);
                BindRange(styleSec, L("Reflection height", "ارتفاع الانعكاس"), dock, "reflectionHeight", 42, 20, 70, "%", true);

                var colSec = Section(L("Colors, Labels & Indicators", "الألوان والأسماء ومؤشر التشغيل"));
                ColorChoices(colSec, L("Background color", "لون الخلفية"), dock, "backgroundColor", "#151819");
                ColorChoices(colSec, L("Accent & glow color", "لون التمييز والتوهّج"), dock, "accentColor", "#E8FF39");
                ColorChoices(colSec, L("Text color", "لون النص"), dock, "textColor", "#F5F6F1");
                BindChoice(colSec, L("Label visibility", "إظهار أسماء الأيقونات"), dock, "labelMode", NexusDockLogic.LabelModes, "hover", true);
                BindChoice(colSec, L("Label position", "موضع الاسم"), dock, "labelPosition", NexusDockLogic.LabelPositions, "above", true);
                BindRange(colSec, L("Label font size", "حجم خط الاسم"), dock, "fontSize", 12, 9, 18, " pt");
                BindChoice(colSec, L("Running indicator style", "شكل مؤشر التطبيق المفتوح"), dock, "runningIndicatorStyle", NexusDockLogic.IndicatorStyles, "neonBar", true);
                colSec.Children.Add(Act(L("Refresh preview with new colors", "تحديث المعاينة بالألوان الجديدة"), () => { MarkNexusDirty(true); }, false, "\uE72C"));
                break;
            }
            case "effects":
            {
                var effSec = Section(L("Hover, Launch & Attention Animations", "حركات التحويم والتشغيل والتنبيه"));
                BindChoice(effSec, L("Mouse-over effect", "مؤثر التحويم"), dock, "hoverEffect", NexusDockLogic.HoverEffects, "magnify", true);
                BindRange(effSec, L("Magnification peak scale", "نسبة التكبير القصوى"), dock, "magnifyScale", 155, 110, 220, "%", true);
                BindRange(effSec, L("Magnification spread (icons)", "نطاق موجة التكبير"), dock, "magnifyRange", 3, 1, 5, " icons", true);
                BindChoice(effSec, L("Launch effect", "مؤثر تشغيل التطبيق"), dock, "launchEffect", NexusDockLogic.LaunchEffects, "bounce");
                BindChoice(effSec, L("Attention effect", "مؤثر التنبيه"), dock, "attentionEffect", NexusDockLogic.AttentionEffects, "bounce");
                BindChoice(effSec, L("Delete effect", "مؤثر الحذف"), dock, "deleteEffect", NexusDockLogic.DeleteEffects, "poof");
                BindChoice(effSec, L("Animation speed", "سرعة الحركة"), dock, "animationSpeed", NexusDockLogic.AnimationSpeeds, "normal");
                BindToggle(effSec, L("Fluid wave ripple", "تموّج سائل ناعم"), dock, "fluidRipple", true);

                var snd = nx["sounds"] as Obj;
                if (snd == null) { snd = NexusDockLogic.DefaultConfig()["sounds"]!.DeepClone().AsObject(); nx["sounds"] = snd; }
                var sndSec = Section(L("Sound Effects", "المؤثرات الصوتية"));
                BindToggle(sndSec, L("Enable dock sound effects", "تفعيل أصوات الشريط"), snd, "enabled", false);
                BindRange(sndSec, L("Volume", "مستوى الصوت"), snd, "volume", 45, 0, 100, "%");
                BindToggle(sndSec, L("Play on hover", "صوت عند التحويم"), snd, "onHover", false);
                BindToggle(sndSec, L("Play on launch", "صوت عند التشغيل"), snd, "onLaunch", true);
                BindToggle(sndSec, L("Play on attention", "صوت عند التنبيه"), snd, "onAttention", true);
                BindToggle(sndSec, L("Play on item delete", "صوت عند الحذف"), snd, "onDelete", true);
                break;
            }
            case "behavior":
            {
                var bSec = Section(L("Interaction & Hotkey", "السلوك والاختصار العام"));
                int hkIdx = Math.Max(0, Array.IndexOf(NexusDockLogic.Hotkeys, nx.S("hotkey", "Ctrl+Shift+Space")));
                Select(bSec, L("Global bring-to-front hotkey", "اختصار إظهار الشريط"), NexusDockLogic.Hotkeys, hkIdx, n => { nx["hotkey"] = NexusDockLogic.Hotkeys[n]; MarkNexusDirty(); });
                BindToggle(bSec, L("Auto-hide only when focused", "إخفاء تلقائي عند التركيز فقط"), dock, "autoHideOnlyWhenFocused", true);
                BindToggle(bSec, L("Open Grid Stack folders as menus", "فتح المجلدات كقائمة شبكية"), dock, "openFoldersAsMenus", true);
                BindToggle(bSec, L("Confirm before deleting items", "تأكيد قبل حذف العناصر"), dock, "confirmDelete", true);
                BindToggle(bSec, L("Enable drag & drop pinning", "تفعيل السحب والإفلات"), dock, "dragAndDropEnabled", true);
                BindToggle(bSec, L("Lock dock icons (prevent edits)", "قفل الأيقونات ضد التعديل"), dock, "lockIcons", false);
                BindToggle(bSec, L("Single-instance smart launch", "فتح النافذة المفتوحة إن وجدت"), dock, "singleInstanceLaunch", true);
                BindToggle(bSec, L("Show live window previews", "عرض معاينة النوافذ المفتوحة"), dock, "showWindowPreviews", true);
                BindToggle(bSec, L("Keyboard navigation", "التنقل بلوحة المفاتيح"), dock, "keyboardNavigation", true);
                BindToggle(bSec, L("Multi-monitor independent profiles", "ملفات مستقلة لكل شاشة"), dock, "multiMonitorProfiles", false);
                BindRange(bSec, L("Tooltip delay", "تأخير ظهور التلميح"), dock, "hoverTooltipDelayMs", 120, 0, 1000, " ms");

                var alarms = nx.A("alarms");
                var alSec = Section(L($"Scheduled Alarms ({alarms.Count}/{NexusDockLogic.MaxAlarms})", $"المنبّهات المجدولة ({alarms.Count}/{NexusDockLogic.MaxAlarms})"), L("Run gentle local reminders or allowed built-in commands on a schedule.", "تشغيل تنبيهات محلية أو أوامر نيكسوس داخلية في مواعيد محددة."));
                alSec.Children.Add(Btn(L("+ Add Alarm", "+ إضافة منبّه"), async () =>
                {
                    if (alarms.Count >= NexusDockLogic.MaxAlarms) { Warn(L("Maximum 16 alarms reached.", "تم بلوغ الحد الأقصى 16 منبّهاً.")); return; }
                    var form = Stack(8);
                    var lbl = Field(form, L("Alarm label", "اسم المنبّه"), L("Break reminder", "استراحة قصيرة"));
                    var hourBox = new NumberBox { Header = L("Hour (0–23)", "الساعة (0–23)"), Minimum = 0, Maximum = 23, Value = 12, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, Background = Brush(elevated), Foreground = Brush(fg) };
                    var minBox = new NumberBox { Header = L("Minute (0–59)", "الدقيقة (0–59)"), Minimum = 0, Maximum = 59, Value = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, Background = Brush(elevated), Foreground = Brush(fg) };
                    form.Children.Add(Across([hourBox, minBox], 2, 8));
                    int repIdx = 1;
                    Select(form, L("Repeat", "التكرار"), NexusDockLogic.RepeatModes.Select(r => L(r.NameEn, r.NameAr)).ToArray(), repIdx, n => repIdx = n);
                    string[] cmdChoices = ["", ..NexusDockLogic.Commands.Select(c => c.Id)];
                    string[] cmdLabels = [L("Sound notification only", "تنبيه صوتي فقط"), ..NexusDockLogic.Commands.Select(c => L(c.NameEn, c.NameAr))];
                    int cmdIdx = 0;
                    Select(form, L("Action", "الإجراء"), cmdLabels, 0, n => cmdIdx = n);
                    if (!await Dialog(L("New Alarm", "منبّه جديد"), form, L("Add", "إضافة"))) return;
                    alarms.Add(new Obj
                    {
                        ["id"] = "al-" + Guid.NewGuid().ToString("N")[..8],
                        ["label"] = lbl.Text.Trim(),
                        ["hour"] = (int)Math.Clamp(double.IsNaN(hourBox.Value) ? 12 : hourBox.Value, 0, 23),
                        ["minute"] = (int)Math.Clamp(double.IsNaN(minBox.Value) ? 0 : minBox.Value, 0, 59),
                        ["repeat"] = NexusDockLogic.RepeatModes[repIdx].Id,
                        ["command"] = cmdChoices[cmdIdx],
                        ["enabled"] = true
                    });
                    MarkNexusDirty(true);
                }, false, "\uE823"));

                if (alarms.Count == 0) alSec.Children.Add(Hint(L("No alarms configured.", "لا توجد منبّهات مضافة.")));
                for (int i = 0; i < alarms.Count; i++)
                {
                    int idx = i;
                    if (alarms[i] is not Obj al) continue;
                    var left = Stack(1);
                    left.Children.Add(Txt($"{al.I("hour", 0):00}:{al.I("minute", 0):00} · {al.S("label")}", 14, true));
                    left.Children.Add(Hint($"{al.S("repeat", "daily")} · {(al.S("command").Length > 0 ? al.S("command") : L("Notification", "تنبيه"))}"));
                    var right = Row(6);
                    var sw = new ToggleSwitch { IsOn = al.B("enabled", true), OnContent = "", OffContent = "", MinWidth = 0, Width = 48 };
                    sw.Toggled += (_, _) => { if (!rendering) { al["enabled"] = sw.IsOn; MarkNexusDirty(); } };
                    right.Children.Add(sw);
                    right.Children.Add(IconBtn("\uE74D", L("Delete alarm", "حذف المنبّه"), () => { alarms.RemoveAt(idx); MarkNexusDirty(true); }));
                    alSec.Children.Add(Box(Pair(left, right), 10));
                }
                break;
            }
            case "docks":
            {
                var mgr = Section(L($"All Nexus Docks ({docks.Count}/{NexusDockLogic.MaxDocks})", $"جميع أشرطة نيكسوس ({docks.Count}/{NexusDockLogic.MaxDocks})"), L("Run multiple independent docks simultaneously on different edges or displays.", "تشغيل عدة أشرطة مستقلة معاً على حواف أو شاشات مختلفة."));
                var cards = new List<UIElement>();
                foreach (var entry in docks.OfType<Obj>().ToList())
                {
                    bool isCur = entry.S("id") == dock.S("id");
                    var c = Stack(8);
                    c.Children.Add(Pair(Txt(entry.S("name", entry.S("id")), 15, true), new Border
                    {
                        CornerRadius = new(8),
                        Background = Brush(isCur ? WorkspacePrimaryFill : elevated),
                        Padding = new Thickness(8, 2, 8, 2),
                        Child = Txt(isCur ? L("Active", "محدد") : entry.S("edge", "bottom"), 11, true, isCur ? OnFill(WorkspacePrimaryFill) : muted)
                    }));
                    c.Children.Add(Hint($"{entry.A("items").Count} {L("items", "عنصر")} · {entry.S("theme")} · {entry.S("spaceMode")}"));
                    var row = Row(6);
                    var onSw = new ToggleSwitch { IsOn = entry.B("enabled", true), OnContent = L("On", "نشط"), OffContent = L("Off", "متوقف"), MinWidth = 0 };
                    onSw.Toggled += (_, _) => { if (!rendering) { entry["enabled"] = onSw.IsOn; MarkNexusDirty(); } };
                    row.Children.Add(onSw);
                    row.Children.Add(Act(L("Select", "تعديل"), () => { nx["activeDockId"] = entry.S("id"); nexusTab = "content"; Draw(); }, isCur));
                    if (docks.Count > 1)
                        row.Children.Add(IconBtn("\uE74D", L("Delete", "حذف"), () =>
                        {
                            docks.Remove(entry);
                            if (nx.S("activeDockId") == entry.S("id")) nx["activeDockId"] = docks[0]!.AsObject().S("id");
                            MarkNexusDirty(true);
                        }));
                    c.Children.Add(Strip(row));
                    cards.Add(Box(c, 12));
                }
                mgr.Children.Add(Across(cards, avail >= 860 ? 2 : 1, 10));
                break;
            }
        }
    }
}
