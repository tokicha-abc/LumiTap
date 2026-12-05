// ボタンの編集画面
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LumiTap
{
    public sealed partial class MainWindow
    {
        static readonly Dictionary<string, string> TypePlaceholder = new Dictionary<string, string>
        {
            { "app", @"C:\Program Files\...\app.exe" },
            { "folder", @"C:\Users\you\Documents" },
            { "file", @"C:\Users\you\Documents\memo.txt" },
            { "url", "https://example.com" },
            { "command", "start ms-settings:   /   shutdown /s /t 0" },
        };
        static readonly Dictionary<string, string> TypeNote = new Dictionary<string, string>
        {
            { "app", ".exe やショートカット（.lnk）を指定。ファイルをボタンにドロップしても登録できます。" },
            { "folder", "エクスプローラーでフォルダを開きます。" },
            { "file", "関連付けられたアプリで開きます。" },
            { "url", "既定のブラウザで開きます。アイコンは絵文字か画像で設定してください。" },
            { "command", "コマンドプロンプト経由で実行します。内容に注意してください。" },
            { "page", "別のページに切り替えます（Stream Deck のフォルダのように使えます）。" },
            { "action", "音量や再生をキーボードの専用キーと同じように操作します。続けて押せます。" },
        };

        static string Unquote(string s)
        {
            s = (s ?? "").Trim();
            var m = Regex.Match(s, "^\"(.*)\"$");
            return m.Success ? m.Groups[1].Value : s;
        }

        void OpenEditor(int index)
        {
            var existing = CurrentPage.Buttons[index];
            var draft = existing != null ? existing.Clone() : new ButtonDef();
            int pageIdx = PageIndex;

            var root = new StackPanel();
            root.Children.Add(Ui.H2("ボタンを編集"));

            // ---- 上段：プレビューとアイコンの操作（画像をドロップで反映）
            var dropZone = new Border
            {
                BorderThickness = new Thickness(1.5),
                BorderBrush = Brushes.Transparent,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(8),
                Margin = new Thickness(-8, 0, -8, 6),
                AllowDrop = true,
                Background = Brushes.Transparent,
            };
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var previewHost = new Grid { Width = 120, Height = 120, Margin = new Thickness(0, 0, 18, 0) };
            top.Children.Add(previewHost);
            var hint = Ui.Text("ここに画像をドロップ", 11, Ui.MutedBrush);
            hint.HorizontalAlignment = HorizontalAlignment.Right;
            hint.VerticalAlignment = VerticalAlignment.Bottom;
            hint.Margin = new Thickness(0, 0, 2, -4);
            hint.IsHitTestVisible = false;
            Grid.SetColumnSpan(hint, 2);

            var emojiBox = Ui.Input(draft.Emoji, "🎮");
            emojiBox.Width = 70;
            emojiBox.MaxLength = 8;
            emojiBox.TextAlignment = TextAlignment.Center;
            var emojiRow = new StackPanel { Orientation = Orientation.Horizontal };
            var emojiLabel = Ui.Text("絵文字", 13, Ui.MutedBrush);
            emojiLabel.VerticalAlignment = VerticalAlignment.Center;
            emojiLabel.Margin = new Thickness(0, 0, 10, 0);
            emojiRow.Children.Add(emojiLabel);
            emojiRow.Children.Add(emojiBox);

            Button btnAuto = null;
            Action updatePreview = null;

            Func<string> readTarget = null;
            btnAuto = Ui.Btn("アイコン自動取得", () =>
            {
                var target = readTarget();
                if (target.Length == 0) return;
                var icon = Shell.IconFor(target);
                if (icon != null) { draft.Icon = icon; draft.Emoji = ""; emojiBox.Text = ""; updatePreview(); }
                else Toast("アイコンを取得できませんでした", true);
            });
            var btnImage = Ui.Btn("画像を選択…", () =>
            {
                var p = Shell.Pick(this, "image");
                if (p == null) return;
                var icon = Shell.IconFor(p);
                if (icon != null) { draft.Icon = icon; draft.Emoji = ""; emojiBox.Text = ""; updatePreview(); }
                else Toast("画像を読み込めませんでした", true);
            });
            var btnClear = Ui.Btn("アイコンなし", () => { draft.Icon = null; draft.Emoji = ""; emojiBox.Text = ""; updatePreview(); });
            var actions = Ui.Row(btnAuto, btnImage, emojiRow, btnClear);
            actions.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(actions, 1);
            top.Children.Add(actions);
            top.Children.Add(hint);
            dropZone.Child = top;
            root.Children.Add(dropZone);
            Action openPresets = null;
            var presetBtn = Ui.Btn("★ よく使う機能から選ぶ…", () => openPresets());
            presetBtn.HorizontalAlignment = HorizontalAlignment.Left;
            presetBtn.Margin = new Thickness(0, 4, 0, 2);
            root.Children.Add(presetBtn);

            // ---- 種類
            var typeBox = Ui.Combo(new[]
            {
                Ui.KV("app", "アプリ（.exe / ショートカット）"),
                Ui.KV("folder", "フォルダ"),
                Ui.KV("file", "ファイル"),
                Ui.KV("url", "Webサイト（URL）"),
                Ui.KV("command", "コマンド"),
                Ui.KV("page", "ページへ移動"),
                Ui.KV("action", "Windows の操作（音量・再生など）"),
            }, draft.Type);
            root.Children.Add(Ui.Field("種類", typeBox));

            // ---- 名前・名前の表示
            var nameBox = Ui.Input(draft.Label, "表示名");
            var showBox = Ui.Combo(new[] { Ui.KV("default", "既定（設定に従う）"), Ui.KV("show", "表示する"), Ui.KV("hide", "表示しない") },
                draft.ShowLabel == true ? "show" : draft.ShowLabel == false ? "hide" : "default");
            var nameGrid = new Grid();
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            var f1 = Ui.Field("名前", nameBox);
            f1.Margin = new Thickness(0, 12, 12, 12);
            var f2 = Ui.Field("名前の表示", showBox);
            Grid.SetColumn(f2, 1);
            nameGrid.Children.Add(f1);
            nameGrid.Children.Add(f2);
            root.Children.Add(nameGrid);

            // ---- 起動先
            var targetBox = Ui.Input(draft.Type == "page" ? "" : draft.Target);
            readTarget = () => Unquote(targetBox.Text);
            var browse = Ui.Btn("参照…", null);
            browse.Margin = new Thickness(8, 0, 0, 0);
            var targetRow = new Grid();
            targetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            targetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(browse, 1);
            targetRow.Children.Add(targetBox);
            targetRow.Children.Add(browse);
            var rowTarget = Ui.Field("起動先", targetRow);
            root.Children.Add(rowTarget);

            // ---- 移動先ページ
            // 移動先ページ：記号と色で選ぶ
            var pageBox = new ComboBox { Focusable = false, ItemTemplate = PageChoice.Template() };
            for (int i = 0; i < C.Pages.Count; i++)
            {
                if (i == pageIdx) continue;
                var pc = new PageChoice { Id = C.Pages[i].Id, Kind = PageLook.KindOf(C, i), Color = PageLook.ColorOf(C, i), Label = PageLook.NameOf(i) };
                pageBox.Items.Add(pc);
                if (draft.Type == "page" && draft.Target == pc.Id) pageBox.SelectedItem = pc;
            }
            if (pageBox.SelectedIndex < 0 && pageBox.Items.Count > 0) pageBox.SelectedIndex = 0;
            Func<string> pageValue = () => { var pc = pageBox.SelectedItem as PageChoice; return pc == null ? null : pc.Id; };
            var rowPage = Ui.Field("移動先ページ", pageBox);
            root.Children.Add(rowPage);

            // ---- Windows の操作
            var actionItems = new List<KeyValuePair<string, string>>();
            foreach (var a in Actions.All) actionItems.Add(Ui.KV(a.Id, a.Label));
            var actionBox = Ui.Combo(actionItems, draft.Type == "action" ? draft.Target : null);
            var rowAction = Ui.Field("操作", actionBox);
            root.Children.Add(rowAction);

            // ---- 引数
            var argsBox = Ui.Input(draft.Args, "--profile \"Work\"");
            var rowArgs = Ui.Field("引数（任意）", argsBox);
            root.Children.Add(rowArgs);

            // ---- 画像の角丸
            Ui.Range iconR = null;
            var iconRReset = Ui.Btn("既定に戻す", () => { draft.IconRadius = null; updatePreview(); });
            iconRReset.Margin = new Thickness(10, 0, 0, 0);
            iconR = new Ui.Range(0, 50, draft.IconRadius ?? C.IconRadius, v => draft.IconRadius == null ? v + "%（既定）" : v + "%", v => { draft.IconRadius = v; updatePreview(); }, iconRReset);
            iconR.Out.MinWidth = 90;
            var rowIconR = Ui.Field("画像の角丸", iconR.Root);
            root.Children.Add(rowIconR);

            // ---- 背景色
            var swatches = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            Ui.ColorField colorField = null;
            Action renderSwatches = null;
            colorField = new Ui.ColorField(string.IsNullOrEmpty(draft.Color) ? Colors2.Tile : Colors2.Parse(draft.Color, Colors2.Tile), c =>
            {
                draft.Color = Colors2.Hex(c);
                updatePreview();
                renderSwatches();
            });
            var colorRow = Ui.Row(colorField.Root,
                Ui.Btn("既定に戻す", () => { draft.Color = null; colorField.Set(Colors2.Tile); updatePreview(); renderSwatches(); }),
                Ui.Btn("この色を保存", () => AddSavedColor(Colors2.Hex(colorField.Value))));
            var colorPanel = new StackPanel();
            colorPanel.Children.Add(colorRow);
            colorPanel.Children.Add(swatches);
            root.Children.Add(Ui.Field("背景色", colorPanel));
            renderSwatches = () => Ui.Swatches(swatches, C.SavedColors, draft.Color, c =>
            {
                draft.Color = c;
                colorField.Set(Colors2.Parse(c));
                updatePreview();
                renderSwatches();
            }, null);
            renderSwatches();
            onSavedColorsChanged = renderSwatches;

            var note = Ui.Note("");
            root.Children.Add(note);

            // ---- 操作ボタン
            Grid layer = null;
            Func<ButtonDef> readEditor = () =>
            {
                draft.Type = Ui.ComboValue(typeBox) ?? "app";
                draft.Label = nameBox.Text.Trim();
                draft.Target = draft.Type == "page" ? (pageValue() ?? "")
                             : draft.Type == "action" ? (Ui.ComboValue(actionBox) ?? "")
                             : readTarget();
                draft.Args = draft.Type == "app" ? argsBox.Text.Trim() : "";
                draft.Emoji = emojiBox.Text.Trim();
                var sv = Ui.ComboValue(showBox);
                draft.ShowLabel = sv == "show" ? true : sv == "hide" ? (bool?)false : null;
                if (draft.Label.Length == 0)
                {
                    if (draft.Type == "page")
                    {
                        int pi = C.Pages.FindIndex(x => x.Id == draft.Target);
                        draft.Label = pi >= 0 ? PageLook.NameOf(pi) : "";
                    }
                    else if (draft.Type == "action")
                    {
                        var ad = Actions.Find(draft.Target);
                        draft.Label = ad != null ? ad.Label : "";
                    }
                    else if (draft.Target.Length > 0)
                    {
                        var parts = draft.Target.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
                        var last = parts.Length > 0 ? parts[parts.Length - 1] : draft.Target;
                        draft.Label = Regex.Replace(last, @"\.[^.]+$", "");
                    }
                }
                return draft;
            };
            Action close = () => { onSavedColorsChanged = null; Dialogs.Close(layer); };
            Action save = () =>
            {
                var b = readEditor();
                if (b.Target.Length == 0)
                {
                    Toast(b.Type == "page" ? "移動先のページを選んでください" : "起動先を入力してください", true);
                    return;
                }
                C.Pages[pageIdx].Buttons[index] = b;
                App.Instance.Save();
                close();
                Render();
            };
            var del = Ui.Btn("削除", () =>
            {
                C.Pages[pageIdx].Buttons[index] = null;
                App.Instance.Save();
                close();
                Render();
            }, "danger");
            del.Visibility = existing != null ? Visibility.Visible : Visibility.Collapsed;
            var test = Ui.Btn("試しに起動", () =>
            {
                var b = readEditor();
                if (b.Type == "page") return;
                var err = Shell.Launch(b);
                Toast(err == null ? "起動しました" : "起動できませんでした：" + err, err != null);
            });
            var cancel = Ui.Btn("キャンセル", () => close());
            var ok = Ui.Btn("保存", () => save(), "primary");
            var act = new Grid { Margin = new Thickness(0, 22, 0, 0) };
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            test.Margin = new Thickness(0, 0, 8, 0);
            cancel.Margin = new Thickness(0, 0, 8, 0);
            right.Children.Add(test);
            right.Children.Add(cancel);
            right.Children.Add(ok);
            Grid.SetColumn(right, 2);
            act.Children.Add(del);
            act.Children.Add(right);
            root.Children.Add(act);

            // ---- 動き
            Action syncType = () =>
            {
                var t = Ui.ComboValue(typeBox) ?? "app";
                draft.Type = t;
                rowTarget.Visibility = t == "page" || t == "action" ? Visibility.Collapsed : Visibility.Visible;
                rowPage.Visibility = t == "page" ? Visibility.Visible : Visibility.Collapsed;
                rowAction.Visibility = t == "action" ? Visibility.Visible : Visibility.Collapsed;
                rowArgs.Visibility = t == "app" ? Visibility.Visible : Visibility.Collapsed;
                bool fileLike = t == "app" || t == "folder" || t == "file";
                browse.Visibility = fileLike ? Visibility.Visible : Visibility.Collapsed;
                btnAuto.Visibility = fileLike ? Visibility.Visible : Visibility.Collapsed;
                string ph;
                Ui.Placeholder(targetBox, TypePlaceholder.TryGetValue(t, out ph) ? ph : "");
                string n;
                note.Text = TypeNote.TryGetValue(t, out n) ? n : "";
                if (t == "page" && pageBox.Items.Count == 0) note.Text = "移動先のページがありません。設定 → ページ から追加してください。";
            };

            updatePreview = () =>
            {
                var shown = draft.Clone();
                shown.Label = nameBox.Text.Length > 0 ? nameBox.Text : (string.IsNullOrEmpty(draft.Label) ? "名前" : draft.Label);
                var sv = Ui.ComboValue(showBox);
                shown.ShowLabel = sv == "show" ? true : sv == "hide" ? (bool?)false : null;
                shown.Type = Ui.ComboValue(typeBox) ?? "app";
                if (shown.Type == "page") shown.Target = pageValue() ?? "";
                var lk = new Look
                {
                    Accent = look.Accent, Neon = look.Neon, NeonGlow = look.NeonGlow, NeonGlowIn = look.NeonGlowIn,
                    NeonGlowStrong = look.NeonGlowStrong, NeonCore = look.NeonCore, NeonW = look.NeonW, RingW = look.RingW,
                    Radius = look.Radius, IconRadius = look.IconRadius, IconAspect = look.IconAspect, ShowLabels = look.ShowLabels, Editing = false,
                    Config = C,
                };
                previewHost.Children.Clear();
                previewHost.Children.Add(new Tile(shown, -1, lk, true) { IsHitTestVisible = false });
                // 画像の角丸は画像アイコンのときだけ表示
                rowIconR.Visibility = draft.Icon != null ? Visibility.Visible : Visibility.Collapsed;
                iconR.Set(draft.IconRadius ?? C.IconRadius);
            };

            typeBox.SelectionChanged += (s, e) => { syncType(); updatePreview(); };
            nameBox.TextChanged += (s, e) => updatePreview();
            showBox.SelectionChanged += (s, e) => updatePreview();
            pageBox.SelectionChanged += (s, e) => updatePreview();
            actionBox.SelectionChanged += (s, e) => { draft.Target = Ui.ComboValue(actionBox) ?? ""; updatePreview(); };

            // よく使う機能：選ぶと種類・起動先・名前・アイコンをまとめて入れる
            openPresets = () =>
            {
                var panel = new StackPanel();
                panel.Children.Add(Ui.H2("よく使う機能"));
                Grid layerP = null;
                string cat = null;
                WrapPanel wrap = null;
                foreach (var pr in Preset.All())
                {
                    if (pr.Category != cat)
                    {
                        cat = pr.Category;
                        panel.Children.Add(Ui.H4(cat));
                        wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                        panel.Children.Add(wrap);
                    }
                    var preset = pr;
                    wrap.Children.Add(PresetChip(preset, () =>
                    {
                        var b = preset.ToButton();
                        Ui.SetCombo(typeBox, b.Type);
                        draft.Type = b.Type;
                        if (b.Type == "action") Ui.SetCombo(actionBox, b.Target);
                        else targetBox.Text = b.Target;
                        argsBox.Text = b.Args ?? "";
                        draft.Cwd = "";
                        nameBox.Text = b.Label;
                        draft.Icon = b.Icon;
                        draft.Emoji = b.Emoji ?? "";
                        emojiBox.Text = draft.Emoji;
                        draft.Icon = b.Icon; // 絵文字欄の変更で消えるので入れ直す
                        syncType();
                        updatePreview();
                        Dialogs.Close(layerP);
                    }));
                }
                var closeRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
                closeRow.Children.Add(Ui.Btn("閉じる", () => Dialogs.Close(layerP)));
                panel.Children.Add(closeRow);
                layerP = Dialogs.Open(panel, 560);
            };
            targetBox.LostKeyboardFocus += (s, e) =>
            {
                if (draft.Icon == null && emojiBox.Text.Length == 0)
                {
                    var target = readTarget();
                    if (target.Length > 0 && (File.Exists(target) || Directory.Exists(target)))
                    {
                        var icon = Shell.IconFor(target);
                        if (icon != null) { draft.Icon = icon; updatePreview(); }
                    }
                }
            };
            browse.Click += (s, e) =>
            {
                var t = Ui.ComboValue(typeBox) ?? "app";
                var p = Shell.Pick(this, t == "folder" ? "folder" : t == "app" ? "app" : "file");
                if (p == null) return;
                var info = Shell.Describe(p);
                Ui.SetCombo(typeBox, info.Type);
                targetBox.Text = info.Target;
                if (!string.IsNullOrEmpty(info.Args)) argsBox.Text = info.Args;
                draft.Cwd = info.Cwd ?? "";
                if (nameBox.Text.Length == 0) nameBox.Text = info.Label;
                syncType();
                var icon = Shell.IconFor(info.IconSource ?? info.Target);
                if (icon != null) { draft.Icon = icon; draft.Emoji = ""; emojiBox.Text = ""; }
                updatePreview();
            };
            emojiBox.TextChanged += (s, e) =>
            {
                draft.Emoji = emojiBox.Text.Trim();
                if (draft.Emoji.Length > 0) draft.Icon = null;
                updatePreview();
            };

            // 画像（や exe・ショートカット）をアイコン欄へドラッグ＆ドロップして反映
            dropZone.DragEnter += (s, e) => DropHover(dropZone, hint, e);
            dropZone.DragOver += (s, e) => DropHover(dropZone, hint, e);
            dropZone.DragLeave += (s, e) => { dropZone.BorderBrush = Brushes.Transparent; dropZone.Background = Brushes.Transparent; hint.Foreground = Ui.MutedBrush; };
            dropZone.Drop += (s, e) =>
            {
                e.Handled = true;
                dropZone.BorderBrush = Brushes.Transparent;
                dropZone.Background = Brushes.Transparent;
                hint.Foreground = Ui.MutedBrush;
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                var icon = Shell.IconFor(files[0]);
                if (icon == null) { Toast("このファイルからはアイコンを作れませんでした", true); return; }
                draft.Icon = icon;
                draft.Emoji = "";
                emojiBox.Text = "";
                updatePreview();
                Toast("アイコンを変更しました");
            };

            root.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && e.OriginalSource is TextBox) { e.Handled = true; save(); }
            };

            syncType();
            updatePreview();
            layer = Dialogs.Open(root, 560, close);
            nameBox.Focus();
        }

        // 移動先ページの選択肢（記号＋ページ番号）
        public sealed class PageChoice
        {
            public string Id { get; set; }
            public string Kind { get; set; }
            public Color Color { get; set; }
            public string Label { get; set; }

            public static DataTemplate Template()
            {
                var sp = new FrameworkElementFactory(typeof(StackPanel));
                sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
                var sym = new FrameworkElementFactory(typeof(PageSymbol));
                sym.SetValue(FrameworkElement.WidthProperty, 15.0);
                sym.SetValue(FrameworkElement.HeightProperty, 15.0);
                sym.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                sym.SetBinding(PageSymbol.KindProperty, new System.Windows.Data.Binding("Kind"));
                sym.SetBinding(PageSymbol.ColorProperty, new System.Windows.Data.Binding("Color"));
                var tb = new FrameworkElementFactory(typeof(TextBlock));
                tb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Label"));
                tb.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 0, 0));
                tb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                sp.AppendChild(sym);
                sp.AppendChild(tb);
                return new DataTemplate { VisualTree = sp };
            }
        }

        // よく使う機能の 1 項目（アイコン＋名前）
        static Border PresetChip(Preset p, Action onPick)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            FrameworkElement icon;
            string iconUrl = p.Type == "action" ? null : Shell.IconFor(p.IconPath ?? p.Target);
            var img = Shell.FromDataUrl(iconUrl);
            if (img != null) icon = new Image { Source = img, Width = 20, Height = 20 };
            else icon = new TextBlock
            {
                Text = p.Glyph ?? (p.Type == "action" ? Actions.Glyph(p.Target) : "\uE8A7"),
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets, Segoe UI Symbol"),
                FontSize = 16, Width = 20, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Foreground = Ui.TextBrush,
            };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            sp.Children.Add(icon);
            sp.Children.Add(new TextBlock { Text = p.Label, FontSize = 13, Foreground = Ui.TextBrush, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var b = new Border
            {
                Child = sp,
                Padding = new Thickness(10, 7, 12, 7),
                Margin = new Thickness(0, 0, 8, 8),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                BorderBrush = Colors2.Brush("#2f3749"),
                Background = Colors2.Brush("#1d2230"),
                Cursor = Cursors.Hand,
                ToolTip = p.Type == "action" ? null : p.Target,
            };
            b.MouseEnter += (s, e) => b.Background = Colors2.Brush("#2b3346");
            b.MouseLeave += (s, e) => b.Background = Colors2.Brush("#1d2230");
            b.MouseLeftButtonUp += (s, e) => onPick();
            b.TouchUp += (s, e) => { e.Handled = true; onPick(); };
            return b;
        }

        void DropHover(Border zone, TextBlock hint, DragEventArgs e)
        {
            e.Handled = true;
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.None; return; }
            e.Effects = DragDropEffects.Copy;
            zone.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            zone.Background = new SolidColorBrush(Colors2.Alpha(look.Accent, 0.08));
            hint.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }

        // ================================================================ 保存した色（パレット）

        const int MaxSavedColors = 24;
        Action onSavedColorsChanged;   // 編集画面の色一覧を描き直す
        Action onSettingsColorsChanged; // 設定画面の色一覧を描き直す

        void AddSavedColor(string color)
        {
            var c = (color ?? "").ToLowerInvariant();
            if (C.SavedColors.Contains(c)) { Toast("この色はすでに保存されています"); return; }
            C.SavedColors.Add(c);
            if (C.SavedColors.Count > MaxSavedColors) C.SavedColors.RemoveAt(0);
            App.Instance.Save();
            Toast("色を保存しました");
            RefreshSwatches();
        }

        void RefreshSwatches()
        {
            if (onSavedColorsChanged != null) onSavedColorsChanged();
            if (onSettingsColorsChanged != null) onSettingsColorsChanged();
        }
    }
}
