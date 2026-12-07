// 設定画面
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LumiTap
{
    public sealed partial class MainWindow
    {
        Action settingsSync;      // ウィンドウの大きさが変わったとき、幅・高さの欄を合わせる
        Grid settingsLayer;
        static Color? bulkColor;  // 一括で揃える色（選んだ色を覚えておく）
        public bool SettingsOpen { get { return settingsLayer != null; } }

        static TextBox NumberBox(int value, int min, int max, Action<int> onChange)
        {
            var tb = new TextBox { Text = value.ToString() };
            Action commit = () =>
            {
                int v;
                if (!int.TryParse(tb.Text.Trim(), out v)) v = value;
                v = Util.Clamp(v, min, max);
                tb.Text = v.ToString();
                if (v != value) { value = v; onChange(v); }
            };
            tb.LostKeyboardFocus += (s, e) => commit();
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) { commit(); e.Handled = true; } };
            tb.PreviewTextInput += (s, e) => { e.Handled = !e.Text.All(char.IsDigit); };
            return tb;
        }

        static Grid Grid2(UIElement a, UIElement b)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(b, 2);
            g.Children.Add(a);
            g.Children.Add(b);
            return g;
        }

        void Changed() { App.Instance.Save(); RenderSoon(); }

        public void OpenSettings()
        {
            if (settingsLayer != null) return;
            var c = C;
            var root = new StackPanel();
            root.Children.Add(Ui.H2("設定"));

            // ================================================================ 配色
            root.Children.Add(Ui.H3("配色", true));
            var accentSw = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var bgSw = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var bulkSw = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var savedSw = new WrapPanel { Margin = new Thickness(0, 12, 0, 4) };
            Action renderSw = null;

            Ui.ColorField accentField = null;
            accentField = new Ui.ColorField(Colors2.Parse(c.AccentColor), col => { C.Accent = Colors2.Hex(col); Changed(); renderSw(); });
            var accentPanel = new StackPanel();
            accentPanel.Children.Add(Ui.Row(accentField.Root,
                Ui.Btn("既定に戻す", () => { C.Accent = null; accentField.Set(Colors2.Parse(C.AccentColor)); Changed(); renderSw(); }),
                Ui.Btn("この色を保存", () => AddSavedColor(Colors2.Hex(accentField.Value)))));
            accentPanel.Children.Add(accentSw);
            root.Children.Add(Ui.Field("テーマカラー（押したとき・今のページの印・設定画面のボタンなど）", accentPanel));

            root.Children.Add(Ui.H4("ウィンドウの枠"));
            var lineWin = new Ui.Range(0, 100, c.LineWindow, v => v + "%", v => { C.LineWindow = v; Changed(); });
            root.Children.Add(Ui.Field("線の濃さ（0% で線なし）", lineWin.Root));
            var glowWin = new Ui.Range(0, 60, c.GlowWindow, v => v + "px", v => { C.GlowWindow = v; Changed(); });
            root.Children.Add(Ui.Field("グラデーションの幅（縁から内側へ薄れていく距離。0 でなし）", glowWin.Root));

            root.Children.Add(Ui.H4("ボタンの枠"));
            var lineTile = new Ui.Range(0, 100, c.LineTile, v => v + "%", v => { C.LineTile = v; Changed(); });
            root.Children.Add(Ui.Field("光の強さ（枠の線と、外側・内側へにじむ光。0% で枠なし）", lineTile.Root));
            var tileR = new Ui.Range(0, 24, c.TileRadius, v => v + "px", v => { C.TileRadius = v; Changed(); });
            root.Children.Add(Ui.Field("角丸", tileR.Root));

            root.Children.Add(Ui.H4("枠のイルミネーション（ウィンドウ表示時）"));
            var illumOpts = new StackPanel();
            Ui.Range speedRange = null;
            var illumSeg = new Ui.Segmented(new[] { Ui.KV("off", "なし"), Ui.KV("breathe", "呼吸"), Ui.KV("wave", "ウェーブ") }, c.IllumMode, v =>
            {
                C.Illumination = v;
                illumOpts.Visibility = v == "off" ? Visibility.Collapsed : Visibility.Visible;
                speedRange.Set(C.IllumSpeed);
                Changed();
            });
            root.Children.Add(illumSeg.Root);
            // 呼吸は 1 回の秒数、ウェーブは一周の秒数（設定値の 3 倍）を表示
            speedRange = new Ui.Range(2, 20, c.IllumSpeed, v => C.IllumMode == "wave" ? (v * 3) + "秒で一周" : v + "秒", v => { C.IllumSpeed = v; Changed(); });
            speedRange.Out.MinWidth = 84;
            illumOpts.Children.Add(Ui.Field("速さ（小さいほど速い）", speedRange.Root));
            illumOpts.Children.Add(Ui.Field("光の明るさ", new Ui.Range(10, 100, c.IllumPower, v => v + "%", v => { C.IllumPower = v; Changed(); }).Root));
            var colorSeg = new Ui.Segmented(new[] { Ui.KV("accent", "テーマカラー"), Ui.KV("rainbow", "虹色に変化") }, c.IllumRainbow ? "rainbow" : "accent", v => { C.IllumColor = v; Changed(); });
            illumOpts.Children.Add(Ui.Field("光の色", colorSeg.Root));
            illumOpts.Visibility = c.IllumMode == "off" ? Visibility.Collapsed : Visibility.Visible;
            root.Children.Add(illumOpts);

            root.Children.Add(Ui.H4("既定の配色"));
            Ui.ColorField bgField = null, bulkField = null;
            Action<bool> resetColors = async includeButtons =>
            {
                var colored = C.Pages.SelectMany(p => p.Buttons).Where(b => b != null && b.Color != null).ToList();
                var msg = includeButtons && colored.Count > 0
                    ? "ウィンドウの背景色・テーマカラーと、" + colored.Count + " 個のボタンの個別の色を既定の配色に戻しますか？"
                    : "ウィンドウの背景色とテーマカラーを既定の配色に戻しますか？";
                if (!await Dialogs.Confirm(msg, "戻す")) return;
                C.Background = AppConfig.DefaultBackground;
                C.Accent = null;
                C.LineWindow = AppConfig.DefaultLineWindow;
                C.LineTile = AppConfig.DefaultLineTile;
                C.GlowWindow = AppConfig.DefaultGlowWindow;
                C.TileRadius = AppConfig.DefaultTileRadius;
                if (includeButtons) foreach (var b in colored) b.Color = null;
                App.Instance.Save();
                Render();
                bgField.Set(Colors2.Parse(C.Background));
                accentField.Set(Colors2.Parse(C.AccentColor));
                lineWin.Set(C.LineWindow);
                lineTile.Set(C.LineTile);
                glowWin.Set(C.GlowWindow);
                tileR.Set(C.TileRadius);
                bulkColor = null;
                bulkField.Set(Colors2.Tile);
                renderSw();
                Toast("既定の配色に戻しました");
            };
            var resetPanel = new StackPanel();
            resetPanel.Children.Add(Ui.Row(Ui.Btn("背景色とテーマカラーを戻す", () => resetColors(false)), Ui.Btn("ボタンの色も含めてすべて戻す", () => resetColors(true))));
            resetPanel.Children.Add(Ui.Note("保存した色はそのまま残ります。"));
            root.Children.Add(Ui.Field("ウィンドウ背景 #14161c・ボタン #1b1e26・テーマカラー #6c8cff・ウィンドウの線 25%・グラデーション 16px・ボタンの光 75%・ボタンの角丸 12px に戻します", resetPanel));

            // ================================================================ 表示
            root.Children.Add(Ui.H3("表示"));
            var mons = Native.Monitors();
            var monItems = new List<KeyValuePair<string, string>> { Ui.KV("auto", "自動（サブモニターを優先）") };
            foreach (var m in mons) monItems.Add(Ui.KV(m.Key, m.Label));
            var monBox = Ui.Combo(monItems, c.DisplayKey != null && mons.Any(m => m.Key == c.DisplayKey) ? c.DisplayKey : "auto");
            monBox.SelectionChanged += (s, e) =>
            {
                var v = Ui.ComboValue(monBox);
                C.DisplayKey = v == "auto" ? null : v;
                App.Instance.SaveNow();
                Place();
                App.Instance.RefreshTray();
            };
            root.Children.Add(Ui.Field("表示するモニター", monBox));
            root.Children.Add(Grid2(
                Ui.Field("列数", NumberBox(c.Columns, 1, 12, v => { C.Columns = v; Changed(); })),
                Ui.Field("行数", NumberBox(c.Rows, 1, 10, v => { C.Rows = v; Changed(); }))));
            root.Children.Add(Ui.Field("ボタン同士の間隔", new Ui.Range(0, 48, c.Gap, v => v + "px", v => { C.Gap = v; Changed(); }).Root));
            root.Children.Add(Ui.Field("外側の余白（ウィンドウの縁とボタンの間）", new Ui.Range(0, 80, c.Padding, v => v + "px", v => { C.Padding = v; Changed(); }).Root));
            bgField = new Ui.ColorField(Colors2.Parse(c.Background), col => { C.Background = Colors2.Hex(col); Changed(); renderSw(); });
            var bgPanel = new StackPanel();
            bgPanel.Children.Add(Ui.Row(bgField.Root, Ui.Btn("この色を保存", () => AddSavedColor(Colors2.Hex(bgField.Value)))));
            bgPanel.Children.Add(bgSw);
            root.Children.Add(Ui.Field("ウィンドウの背景色", bgPanel));
            var bgOp = new Ui.Range(0, 100, c.BackgroundOpacity, v => v + "%", v => { C.BackgroundOpacity = v; Changed(); });
            // 全画面で 100% をまたいだときは、つまみを離してからウィンドウを作り直す
            bgOp.Slider.PreviewMouseLeftButtonUp += (s, e) => Ui.Later(50, App.Instance.EnsureTransparencyMode);
            bgOp.Slider.PreviewTouchUp += (s, e) => Ui.Later(50, App.Instance.EnsureTransparencyMode);
            bgOp.Slider.LostKeyboardFocus += (s, e) => App.Instance.EnsureTransparencyMode();
            root.Children.Add(Ui.Field("背景の不透明度（下げると後ろのデスクトップが透けて見えます。ボタンはそのまま）", bgOp.Root));

            // ================================================================ 表示サイズ
            root.Children.Add(Ui.H3("表示サイズ"));
            var modeSeg = new Ui.Segmented(new[] { Ui.KV("fullscreen", "全画面"), Ui.KV("window", "ウィンドウ（サイズ自由）") }, c.Fullscreen ? "fullscreen" : "window",
                v => App.Instance.SetFullscreen(v == "fullscreen"));
            root.Children.Add(modeSeg.Root);
            var winPanel = new StackPanel { Visibility = c.Fullscreen ? Visibility.Collapsed : Visibility.Visible };
            var cur = CurrentBounds;
            int curW = cur.HasValue ? (int)Math.Round(cur.Value.W / scale) : 1000, curH = cur.HasValue ? (int)Math.Round(cur.Value.H / scale) : 640;
            TextBox wBox = null, hBox = null;
            Action applySize = () =>
            {
                int w, h;
                int.TryParse(wBox.Text, out w);
                int.TryParse(hBox.Text, out h);
                ShowBounds(SetWindowSize(null, w, h), wBox, hBox);
            };
            wBox = new TextBox { Text = curW.ToString() };
            hBox = new TextBox { Text = curH.ToString() };
            foreach (var tb in new[] { wBox, hBox })
            {
                var t = tb;
                t.PreviewTextInput += (s, e) => { e.Handled = !e.Text.All(char.IsDigit); };
                t.KeyDown += (s, e) => { if (e.Key == Key.Enter) { applySize(); e.Handled = true; } };
                t.LostKeyboardFocus += (s, e) => applySize();
            }
            winPanel.Children.Add(Grid2(Ui.Field("幅（px）", wBox), Ui.Field("高さ（px）", hBox)));
            Func<string, string, double, double, Button> preset = (label, p, w, h) => Ui.Btn(label, () => ShowBounds(SetWindowSize(p, w, h), wBox, hBox));
            winPanel.Children.Add(Ui.Row(
                preset("小", null, 480, 320), preset("中", null, 800, 500), preset("大", null, 1280, 720),
                preset("左半分", "left", 0, 0), preset("右半分", "right", 0, 0), preset("上半分", "top", 0, 0),
                preset("下半分", "bottom", 0, 0), preset("画面いっぱい", "fill", 0, 0), preset("中央へ", "center", 0, 0)));
            winPanel.Children.Add(Ui.Note("ウィンドウの端や四隅をドラッグしてもサイズを変えられます。下のバーの空いている所をつかむと移動できます。"));
            winPanel.Children.Add(Ui.Field("ウィンドウの角丸", new Ui.Range(0, 40, c.WindowRadius, v => v + "px", v => { C.WindowRadius = v; Changed(); }).Root));
            winPanel.Children.Add(Ui.Check("サイズと位置を固定（誤操作防止）", c.LockWindow, v => { C.LockWindow = v; App.Instance.SaveNow(); Render(); }));
            root.Children.Add(winPanel);
            settingsSync = () =>
            {
                var b = CurrentBounds;
                if (b.HasValue) ShowBounds(b, wBox, hBox);
            };

            // ================================================================ ボタン
            root.Children.Add(Ui.H3("ボタン"));
            var aspectBox = Ui.Combo(new[]
            {
                Ui.KV("1:1", "1:1（正方形にそろえる）"),
                Ui.KV("4:3", "4:3（横長にそろえる）"),
                Ui.KV("16:9", "16:9（ワイドにそろえる）"),
                Ui.KV("3:4", "3:4（縦長にそろえる）"),
                Ui.KV("original", "元の画像の比率のまま"),
            }, c.IconAspect);
            aspectBox.SelectionChanged += (s, e) => { C.IconAspect = Ui.ComboValue(aspectBox); Changed(); };
            root.Children.Add(Ui.Field("画像アイコンの比率", aspectBox));
            root.Children.Add(Ui.Note("そろえるときは、画像の中央を基準にはみ出した部分を切り取ります。"));
            root.Children.Add(Ui.Field("画像アイコンの角丸（既定）", new Ui.Range(0, 50, c.IconRadius, v => v + "%", v => { C.IconRadius = v; Changed(); }).Root));
            root.Children.Add(Ui.Check("ボタンを正方形に保つ", c.SquareTiles, v => { C.SquareTiles = v; Changed(); }));
            root.Children.Add(Ui.Check("ボタン名を表示（既定。ボタンごとに編集画面で変更可）", c.ShowLabels, v => { C.ShowLabels = v; Changed(); }));

            // ================================================================ 一括で揃える
            root.Children.Add(Ui.H3("ボタンの背景色を一括で揃える"));
            bulkField = new Ui.ColorField(bulkColor ?? Colors2.Tile, col => { bulkColor = col; renderSw(); });
            Action<List<PageDef>, string> bulkApply = async (pages, where) =>
            {
                var color = Colors2.Hex(bulkField.Value);
                var targets = pages.SelectMany(p => p.Buttons).Where(b => b != null).ToList();
                if (targets.Count == 0) { Toast("ボタンがありません", true); return; }
                if (!await Dialogs.Confirm(where + "の " + targets.Count + " 個のボタンの背景色を " + color + " にしますか？", "揃える")) return;
                foreach (var b in targets) b.Color = color;
                App.Instance.Save();
                Render();
                Toast(targets.Count + " 個のボタンの色を揃えました");
            };
            var bulkPanel = new StackPanel();
            bulkPanel.Children.Add(Ui.Row(bulkField.Root,
                Ui.Btn("このページに適用", () => bulkApply(new List<PageDef> { CurrentPage }, "このページ")),
                Ui.Btn("全ページに適用", () => bulkApply(C.Pages, "全ページ"))));
            bulkPanel.Children.Add(bulkSw);
            bulkPanel.Children.Add(Ui.Row(Ui.Btn("個別の色をすべて解除（既定の色に戻す）", async () =>
            {
                var targets = C.Pages.SelectMany(p => p.Buttons).Where(b => b != null && b.Color != null).ToList();
                if (targets.Count == 0) { Toast("個別に色を付けたボタンはありません"); return; }
                if (!await Dialogs.Confirm(targets.Count + " 個のボタンの個別の色を解除して、既定の色に戻しますか？", "解除する")) return;
                foreach (var b in targets) b.Color = null;
                App.Instance.Save();
                Render();
                Toast("既定の色に戻しました");
            })));
            root.Children.Add(Ui.Field(null, bulkPanel));

            // ================================================================ 保存した色
            root.Children.Add(Ui.H3("保存した色"));
            root.Children.Add(Ui.Note("ボタン編集・ウィンドウの背景色・一括変更で使えます。× で削除。"));
            root.Children.Add(savedSw);
            var newColor = new Ui.ColorField(Colors2.Parse("#4c8dff"), null);
            root.Children.Add(Ui.Row(newColor.Root, Ui.Btn("＋ 色を追加", () => AddSavedColor(Colors2.Hex(newColor.Value)))));

            renderSw = () =>
            {
                Ui.Swatches(accentSw, C.SavedColors, C.AccentColor, col => { C.Accent = col; accentField.Set(Colors2.Parse(col)); Changed(); renderSw(); }, null);
                Ui.Swatches(bgSw, C.SavedColors, C.Background, col => { C.Background = col; bgField.Set(Colors2.Parse(col)); Changed(); renderSw(); }, null);
                Ui.Swatches(bulkSw, C.SavedColors, Colors2.Hex(bulkField.Value), col => { bulkColor = Colors2.Parse(col); bulkField.Set(bulkColor.Value); renderSw(); }, null);
                Ui.Swatches(savedSw, C.SavedColors, null, null, i => { C.SavedColors.RemoveAt(i); App.Instance.Save(); renderSw(); });
            };
            renderSw();
            onSettingsColorsChanged = renderSw;

            // ================================================================ その他
            root.Children.Add(Ui.H3("その他"));
            root.Children.Add(Ui.Check("常に最前面に表示", c.AlwaysOnTop, v => { C.AlwaysOnTop = v; App.Instance.SaveNow(); Topmost = v; if (hwnd != IntPtr.Zero) Native.SetTopmost(hwnd, v); }));
            root.Children.Add(Ui.Check("タスクバーに表示する（オフのときはタスクトレイのアイコンから操作）", c.ShowInTaskbar, v => { C.ShowInTaskbar = v; App.Instance.SaveNow(); ShowInTaskbar = v; }));
            root.Children.Add(Ui.Check("画面下部にアプリ名を表示", c.ShowBrand, v => { C.ShowBrand = v; Changed(); }));
            root.Children.Add(Ui.Check("隠している間はメモリを解放する（再表示に少し時間がかかります）", c.FreeMemoryWhenHidden, v => { C.FreeMemoryWhenHidden = v; App.Instance.SaveNow(); }));
            CheckBox auto = null;
            auto = Ui.Check("Windows 起動時に自動で起動", Shell.GetAutostart(), v => { auto.IsChecked = Shell.SetAutostart(v); });
            root.Children.Add(auto);

            // ================================================================ ページ
            root.Children.Add(Ui.H3("ページ"));
            root.Children.Add(Ui.Note("ページは左下に、ここで選んだ記号と色で表示されます。"));
            var pageList = new StackPanel();
            Action renderPages = null;
            renderPages = () =>
            {
                pageList.Children.Clear();
                for (int i = 0; i < C.Pages.Count; i++)
                {
                    int idx = i;
                    var p = C.Pages[i];
                    // 1 ページ分：記号のプレビュー・順番・削除 ／ 記号の選択 ／ 色の選択
                    var card = new StackPanel();
                    var g = new Grid();
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var kind = PageLook.KindOf(C, idx);
                    var col = PageLook.ColorOf(C, idx);
                    var preview = new PageSymbol { Width = 26, Height = 26, Kind = kind, Color = col, Lit = true, Margin = new Thickness(4, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
                    var title = Ui.Text(PageLook.NameOf(idx) + (idx == PageIndex ? "（表示中）" : ""), 14);
                    title.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetColumn(title, 1);
                    var up = Ui.Btn("↑", () => MovePage(idx, -1, renderPages));
                    up.IsEnabled = idx > 0;
                    up.Margin = new Thickness(6, 0, 0, 0);
                    var del = Ui.Btn("削除", async () =>
                    {
                        int used = p.Buttons.Count(b => b != null);
                        if (used > 0 && !await Dialogs.Confirm(PageLook.NameOf(idx) + " には " + used + " 個のボタンがあります。削除しますか？", "削除する", true)) return;
                        C.Pages.RemoveAt(idx);
                        if (PageIndex >= C.Pages.Count) PageIndex = C.Pages.Count - 1;
                        App.Instance.Save();
                        renderPages();
                        Render();
                    }, "danger");
                    del.IsEnabled = C.Pages.Count > 1;
                    del.Margin = new Thickness(6, 0, 0, 0);
                    Grid.SetColumn(up, 2);
                    Grid.SetColumn(del, 3);
                    g.Children.Add(preview);
                    g.Children.Add(title);
                    g.Children.Add(up);
                    g.Children.Add(del);
                    card.Children.Add(g);

                    Action changed = () => { App.Instance.Save(); renderPages(); RenderTabs(); RenderSoon(); };
                    // 記号
                    var kinds = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                    foreach (var k in PageLook.Kinds)
                    {
                        var kk = k;
                        bool sel = k == kind;
                        var kb = new Border
                        {
                            Width = 36, Height = 36, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 6, 6),
                            BorderThickness = new Thickness(sel ? 2 : 1), Background = Colors2.Brush("#0f121a"), Cursor = Cursors.Hand,
                            Child = new PageSymbol { Width = 18, Height = 18, Kind = k, Color = col, Lit = sel },
                        };
                        if (sel) kb.SetResourceReference(Border.BorderBrushProperty, "AccentBrush"); else kb.BorderBrush = Ui.LineBrush;
                        kb.MouseLeftButtonUp += (s, e) => { p.Symbol = kk; changed(); };
                        kinds.Children.Add(kb);
                    }
                    card.Children.Add(kinds);
                    // 色（蛍光色から選ぶ／自由に選ぶ）
                    var colors = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
                    foreach (var n in PageLook.Neon)
                    {
                        var nn = n;
                        bool sel = string.Equals(Colors2.Hex(col), n, StringComparison.OrdinalIgnoreCase);
                        var cb = new Border
                        {
                            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 8, 6), Cursor = Cursors.Hand,
                            Background = Colors2.Brush(n), BorderThickness = new Thickness(2),
                            BorderBrush = sel ? Brushes.White : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                        };
                        cb.MouseLeftButtonUp += (s, e) => { p.Color = nn; changed(); };
                        colors.Children.Add(cb);
                    }
                    var custom = new Ui.ColorField(col, cc => { p.Color = Colors2.Hex(cc); App.Instance.Save(); RenderTabs(); RenderSoon(); preview.Color = cc; }, 40, 26);
                    custom.Root.ToolTip = "好きな色を選ぶ";
                    colors.Children.Add(custom.Root);
                    card.Children.Add(colors);

                    var frameB = new Border
                    {
                        Child = card, Padding = new Thickness(12, 10, 12, 6), Margin = new Thickness(0, 0, 0, 8),
                        CornerRadius = new CornerRadius(10), Background = Colors2.Brush("#12151c"),
                        BorderBrush = Colors2.Brush("#232835"), BorderThickness = new Thickness(1),
                    };
                    pageList.Children.Add(frameB);
                }
            };
            renderPages();
            root.Children.Add(pageList);
            root.Children.Add(Ui.Row(Ui.Btn("＋ ページを追加", () =>
            {
                var np = new PageDef { Name = "ページ" + (C.Pages.Count + 1) };
                C.Pages.Add(np);
                PageLook.AssignNew(C, np);
                App.Instance.Save();
                renderPages();
                Render();
            })));

            // ================================================================ バックアップ
            root.Children.Add(Ui.H3("バックアップ"));
            root.Children.Add(Ui.Row(
                Ui.Btn("設定を書き出す…", () =>
                {
                    var path = Shell.PickJson(this, true);
                    if (path == null) return;
                    try
                    {
                        File.WriteAllText(path, Json.Stringify(C.ToJson()), new System.Text.UTF8Encoding(false));
                        Toast("設定を書き出しました");
                    }
                    catch (Exception e) { Toast("書き出せませんでした：" + e.Message, true); }
                }),
                Ui.Btn("設定を読み込む…", () =>
                {
                    var path = Shell.PickJson(this, false);
                    if (path == null) return;
                    try
                    {
                        var obj = Json.Parse(File.ReadAllText(path)) as Dictionary<string, object>;
                        if (obj == null || !(obj.ContainsKey("pages") && obj["pages"] is List<object>)) throw new FormatException("LumiTap の設定ファイルではありません");
                        var nc = AppConfig.FromJson(obj);
                        CloseSettings();
                        App.Instance.ReplaceConfig(nc, "設定を読み込みました");
                    }
                    catch (Exception e) { Toast("読み込めませんでした：" + e.Message, true); }
                })));

            // ================================================================ 操作
            var act = new Grid { Margin = new Thickness(0, 22, 0, 0) };
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            act.Children.Add(Ui.Btn("LumiTap を終了", async () =>
            {
                if (await Dialogs.Confirm("LumiTap を終了しますか？", "終了する", true)) App.Instance.Quit();
            }, "danger"));
            var closeBtn = Ui.Btn("閉じる", () => CloseSettings(), "primary");
            Grid.SetColumn(closeBtn, 2);
            act.Children.Add(closeBtn);
            root.Children.Add(act);

            settingsLayer = Dialogs.Open(root, 560, CloseSettings);
        }

        void ShowBounds(PxRect? b, TextBox w, TextBox h)
        {
            if (!b.HasValue) return;
            if (!w.IsKeyboardFocused) w.Text = ((int)Math.Round(b.Value.W / scale)).ToString();
            if (!h.IsKeyboardFocused) h.Text = ((int)Math.Round(b.Value.H / scale)).ToString();
        }

        public void CloseSettings()
        {
            if (settingsLayer == null) return;
            Dialogs.Close(settingsLayer);
            settingsLayer = null;
            settingsSync = null;
            onSettingsColorsChanged = null;
            App.Instance.SaveNow();
        }

        void MovePage(int i, int dir, Action renderPages)
        {
            int j = i + dir;
            if (j < 0 || j >= C.Pages.Count) return;
            var cur = CurrentPage;
            var tmp = C.Pages[i]; C.Pages[i] = C.Pages[j]; C.Pages[j] = tmp;
            PageIndex = C.Pages.IndexOf(cur);
            App.Instance.Save();
            renderPages();
            Render();
        }
    }
}
