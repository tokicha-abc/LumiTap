// 画面部品の組み立て（ダイアログ・色選び・スライダー行・切り替えボタンなど）
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LumiTap
{
    public static class Ui
    {
        public static readonly Brush TextBrush = Colors2.Brush("#e4e6ec");
        public static readonly Brush MutedBrush = Colors2.Brush("#6b7080");
        public static readonly Brush DangerBrush = Colors2.Brush("#ff5a5f");
        public static readonly Brush LineBrush = Colors2.Brush("#2a3142");

        public static TextBlock Text(string s, double size = 14, Brush fg = null, FontWeight? weight = null)
        {
            return new TextBlock
            {
                Text = s,
                FontSize = size,
                Foreground = fg ?? TextBrush,
                FontWeight = weight ?? FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
            };
        }

        public static TextBlock H2(string s) { var t = Text(s, 20, null, FontWeights.SemiBold); t.Margin = new Thickness(0, 0, 0, 16); return t; }
        public static TextBlock H3(string s, bool first = false) { var t = Text(s, 15, MutedBrush, FontWeights.SemiBold); t.Margin = new Thickness(0, first ? 0 : 22, 0, 8); return t; }
        public static TextBlock H4(string s) { var t = Text(s, 13, null, FontWeights.SemiBold); t.Margin = new Thickness(0, 20, 0, 4); return t; }
        public static TextBlock Note(string s) { var t = Text(s, 12, MutedBrush); t.Margin = new Thickness(0, 4, 0, 0); return t; }

        // 見出し付きの欄（ラベル → 部品）
        public static StackPanel Field(string label, UIElement control)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 12, 0, 12) };
            if (!string.IsNullOrEmpty(label))
            {
                var t = Text(label, 13, MutedBrush);
                t.Margin = new Thickness(0, 0, 0, 6);
                sp.Children.Add(t);
            }
            sp.Children.Add(control);
            return sp;
        }

        public static WrapPanel Row(params UIElement[] items)
        {
            var w = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items)
            {
                var fe = i as FrameworkElement;
                if (fe != null) fe.Margin = new Thickness(0, 0, 8, 8);
                w.Children.Add(i);
            }
            return w;
        }

        public static Button Btn(string text, Action onClick, string kind = null)
        {
            var b = new Button { Content = text, Focusable = false };
            if (kind == "primary") b.SetResourceReference(FrameworkElement.StyleProperty, "Primary");
            if (kind == "danger") b.Foreground = DangerBrush;
            if (onClick != null) b.Click += (s, e) => onClick();
            return b;
        }

        public static TextBox Input(string value = "", string placeholder = null)
        {
            var tb = new TextBox { Text = value ?? "" };
            if (!string.IsNullOrEmpty(placeholder)) Placeholder(tb, placeholder);
            return tb;
        }

        // 入力欄の薄い説明文
        // （見た目の定義で、Tag の文字を空欄のときだけ薄く表示する）
        public static void Placeholder(TextBox tb, string text) { tb.Tag = text; }

        public static ComboBox Combo(IList<KeyValuePair<string, string>> items, string value)
        {
            var cb = new ComboBox { Focusable = false };
            foreach (var kv in items) cb.Items.Add(new ComboBoxItem { Content = kv.Value, Tag = kv.Key });
            SetCombo(cb, value);
            return cb;
        }

        public static void SetCombo(ComboBox cb, string value)
        {
            foreach (ComboBoxItem i in cb.Items) if ((string)i.Tag == value) { cb.SelectedItem = i; return; }
            if (cb.Items.Count > 0 && cb.SelectedIndex < 0) cb.SelectedIndex = 0;
        }

        public static string ComboValue(ComboBox cb)
        {
            var i = cb.SelectedItem as ComboBoxItem;
            return i == null ? null : (string)i.Tag;
        }

        public static KeyValuePair<string, string> KV(string k, string v) { return new KeyValuePair<string, string>(k, v); }

        // スライダー＋値の表示
        public sealed class Range
        {
            public Grid Root;
            public Slider Slider;
            public TextBlock Out;
            Func<int, string> fmt;
            bool setting;
            public void Set(int v) { setting = true; Slider.Value = v; Out.Text = fmt(v); setting = false; }
            public Range(int min, int max, int value, Func<int, string> fmt, Action<int> onChange, UIElement extra = null)
            {
                this.fmt = fmt;
                Root = new Grid();
                Root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Slider = new Slider { Minimum = min, Maximum = max, Value = value, SmallChange = 1, LargeChange = 1, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
                Out = Text(fmt(value), 13);
                Out.MinWidth = 56;
                Out.Margin = new Thickness(10, 0, 0, 0);
                Out.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(Out, 1);
                Root.Children.Add(Slider);
                Root.Children.Add(Out);
                if (extra != null) { Grid.SetColumn(extra, 2); Root.Children.Add(extra); }
                Slider.ValueChanged += (s, e) =>
                {
                    int v = (int)Math.Round(Slider.Value);
                    Out.Text = this.fmt(v);
                    if (!setting && onChange != null) onChange(v);
                };
            }
        }

        public static CheckBox Check(string text, bool value, Action<bool> onChange)
        {
            var cb = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = TextBrush }, IsChecked = value, Margin = new Thickness(0, 8, 0, 8) };
            cb.Click += (s, e) => { if (onChange != null) onChange(cb.IsChecked == true); };
            return cb;
        }

        // 切り替えボタン（ラジオ）
        public sealed class Segmented
        {
            public UniformGrid Root = new UniformGrid { Rows = 1, Margin = new Thickness(0, 4, 0, 8) };
            readonly List<KeyValuePair<string, Border>> items = new List<KeyValuePair<string, Border>>();
            public string Value;
            public Segmented(IList<KeyValuePair<string, string>> options, string value, Action<string> onChange)
            {
                foreach (var o in options)
                {
                    var key = o.Key;
                    var b = new Border
                    {
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(10),
                        Margin = new Thickness(0, 0, 8, 0),
                        Cursor = Cursors.Hand,
                        Child = new TextBlock { Text = o.Value, FontSize = 14, Foreground = TextBrush, HorizontalAlignment = HorizontalAlignment.Center },
                    };
                    b.MouseLeftButtonUp += (s, e) => { Set(key); if (onChange != null) onChange(key); };
                    b.TouchUp += (s, e) => { Set(key); if (onChange != null) onChange(key); e.Handled = true; };
                    items.Add(new KeyValuePair<string, Border>(key, b));
                    Root.Children.Add(b);
                }
                Set(value);
            }
            public void Set(string v)
            {
                Value = v;
                foreach (var kv in items)
                {
                    bool on = kv.Key == v;
                    if (on)
                    {
                        kv.Value.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                        kv.Value.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
                    }
                    else
                    {
                        kv.Value.BorderBrush = LineBrush;
                        kv.Value.Background = Brushes.Transparent;
                    }
                }
            }
        }

        // 色の見本ボタン（クリックで色選び）
        public sealed class ColorField
        {
            public Border Root;
            Color color;
            public Color Value { get { return color; } }
            public Action<Color> OnInput;
            public ColorField(Color c, Action<Color> onInput, double w = 52, double h = 34)
            {
                color = c;
                OnInput = onInput;
                Root = new Border
                {
                    Width = w, Height = h, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
                    BorderBrush = LineBrush, Background = new SolidColorBrush(c), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 8, 0),
                    ToolTip = Colors2.Hex(c),
                };
                Root.MouseLeftButtonUp += (s, e) => Open();
                Root.TouchUp += (s, e) => { e.Handled = true; Open(); };
            }
            public void Set(Color c) { color = c; Root.Background = new SolidColorBrush(c); Root.ToolTip = Colors2.Hex(c); }
            void Open()
            {
                ColorPicker.Show(Root, color, c => { Set(c); if (OnInput != null) OnInput(c); });
            }
        }

        // 保存した色の一覧
        public static void Swatches(WrapPanel host, List<string> colors, string current, Action<string> onPick, Action<int> onDelete)
        {
            host.Children.Clear();
            if (colors == null || colors.Count == 0)
            {
                host.Children.Add(Text("保存した色はまだありません", 12, MutedBrush));
                return;
            }
            for (int i = 0; i < colors.Count; i++)
            {
                int idx = i;
                var c = colors[i];
                bool sel = current != null && string.Equals(c, current, StringComparison.OrdinalIgnoreCase);
                var g = new Grid { Width = 34, Height = 34, Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand };
                var b = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(2),
                    BorderBrush = sel ? Brushes.White : new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                    Background = Colors2.Brush(c),
                    ToolTip = onDelete != null ? c + "（クリックで削除）" : c,
                };
                if (sel)
                {
                    var ring = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), Margin = new Thickness(-4), IsHitTestVisible = false };
                    ring.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                    g.Children.Add(ring);
                }
                g.Children.Add(b);
                if (onDelete != null)
                {
                    var x = new Border
                    {
                        Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Colors2.Brush("#3a2028"),
                        BorderBrush = Colors2.Brush("#5a2a33"), BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -7, -7, 0),
                        Child = new TextBlock { Text = "×", FontSize = 11, Foreground = Colors2.Brush("#ff9aa0"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) },
                        IsHitTestVisible = false,
                    };
                    g.Children.Add(x);
                    g.MouseLeftButtonUp += (s, e) => onDelete(idx);
                }
                else
                {
                    g.MouseLeftButtonUp += (s, e) => onPick(c);
                }
                g.MouseEnter += (s, e) => { if (!sel) b.BorderBrush = new SolidColorBrush(Color.FromArgb(128, 255, 255, 255)); };
                g.MouseLeave += (s, e) => { if (!sel) b.BorderBrush = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)); };
                host.Children.Add(g);
            }
        }

        // 時間差で処理する（連続した変更をまとめる）
        public static void Later(int ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); a(); };
            t.Start();
        }

        public static Task Delay(int ms)
        {
            var tcs = new TaskCompletionSource<bool>();
            Later(ms, () => tcs.TrySetResult(true));
            return tcs.Task;
        }
    }

    // ================================================================ 色選び（ポップアップ）
    public static class ColorPicker
    {
        static Popup current;

        public static void Show(FrameworkElement anchor, Color start, Action<Color> onInput)
        {
            if (current != null) current.IsOpen = false;
            double h, s, v;
            ToHsv(start, out h, out s, out v);

            const double W = 232, H = 150;
            var hueBrush = new SolidColorBrush(FromHsv(h, 1, 1));
            var sv = new Grid { Width = W, Height = H, Cursor = Cursors.Cross, ClipToBounds = true };
            sv.Children.Add(new Border { Background = hueBrush, CornerRadius = new CornerRadius(6) });
            sv.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0) });
            sv.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) });
            var svCanvas = new Canvas { IsHitTestVisible = false };
            var svThumb = new Ellipse { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2, Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 3, Opacity = 0.8 } };
            svCanvas.Children.Add(svThumb);
            sv.Children.Add(svCanvas);

            var hueBar = new Grid { Width = W, Height = 14, Margin = new Thickness(0, 12, 0, 0), Cursor = Cursors.Hand };
            var hg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i <= 6; i++) hg.GradientStops.Add(new GradientStop(FromHsv(i * 60, 1, 1), i / 6.0));
            hueBar.Children.Add(new Border { Background = hg, CornerRadius = new CornerRadius(7) });
            var hueCanvas = new Canvas { IsHitTestVisible = false };
            var hueThumb = new Border { Width = 8, Height = 18, CornerRadius = new CornerRadius(3), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Margin = new Thickness(0, -2, 0, 0) };
            hueCanvas.Children.Add(hueThumb);
            hueBar.Children.Add(hueCanvas);

            var preview = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(6), BorderBrush = Ui.LineBrush, BorderThickness = new Thickness(1) };
            var hex = new TextBox { Width = 110, Margin = new Thickness(10, 0, 0, 0), FontSize = 13 };
            var bottom = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            bottom.Children.Add(preview);
            bottom.Children.Add(hex);
            var ok = Ui.Btn("OK", null, "primary");
            ok.Margin = new Thickness(10, 0, 0, 0);
            bottom.Children.Add(ok);

            var panel = new StackPanel();
            panel.Children.Add(sv);
            panel.Children.Add(hueBar);
            panel.Children.Add(bottom);

            var card = new Border
            {
                Background = Colors2.Brush("#1a1e27"),
                BorderBrush = Ui.LineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14),
                Child = panel,
                Margin = new Thickness(0, 6, 12, 12),
                Effect = new DropShadowEffect { ShadowDepth = 6, BlurRadius = 24, Opacity = 0.5 },
            };
            card.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty, new FontFamily(Styles.Font));

            var popup = new Popup
            {
                PlacementTarget = anchor,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                Child = card,
                PopupAnimation = PopupAnimation.Fade,
            };
            current = popup;

            bool updatingHex = false;
            Action update = () =>
            {
                var c = FromHsv(h, s, v);
                hueBrush.Color = FromHsv(h, 1, 1);
                Canvas.SetLeft(svThumb, s * W - 7);
                Canvas.SetTop(svThumb, (1 - v) * H - 7);
                Canvas.SetLeft(hueThumb, h / 360 * (W - 8));
                preview.Background = new SolidColorBrush(c);
                if (!updatingHex) hex.Text = Colors2.Hex(c);
            };
            // 連続した変更は少し間引いて反映する
            DispatcherTimer throttle = null;
            Action emit = () =>
            {
                if (throttle != null) return;
                throttle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                throttle.Tick += (s2, e2) => { throttle.Stop(); throttle = null; onInput(FromHsv(h, s, v)); };
                throttle.Start();
            };
            update();

            Action<Point> svAt = p => { s = Util.Clamp(p.X / W, 0, 1); v = 1 - Util.Clamp(p.Y / H, 0, 1); update(); emit(); };
            Action<Point> hueAt = p => { h = Util.Clamp(p.X / W, 0, 1) * 359.9; update(); emit(); };
            sv.MouseLeftButtonDown += (o, e) => { sv.CaptureMouse(); svAt(e.GetPosition(sv)); e.Handled = true; };
            sv.MouseMove += (o, e) => { if (sv.IsMouseCaptured) svAt(e.GetPosition(sv)); };
            sv.MouseLeftButtonUp += (o, e) => sv.ReleaseMouseCapture();
            hueBar.MouseLeftButtonDown += (o, e) => { hueBar.CaptureMouse(); hueAt(e.GetPosition(hueBar)); e.Handled = true; };
            hueBar.MouseMove += (o, e) => { if (hueBar.IsMouseCaptured) hueAt(e.GetPosition(hueBar)); };
            hueBar.MouseLeftButtonUp += (o, e) => hueBar.ReleaseMouseCapture();
            Action applyHex = () =>
            {
                var t = hex.Text.Trim();
                if (!t.StartsWith("#")) t = "#" + t;
                if (t.Length != 7 && t.Length != 4) return;
                var c = Colors2.Parse(t, Color.FromArgb(0, 0, 0, 0));
                if (c.A == 0) return;
                ToHsv(c, out h, out s, out v);
                updatingHex = true; update(); updatingHex = false;
                onInput(FromHsv(h, s, v));
            };
            hex.KeyDown += (o, e) => { if (e.Key == Key.Enter) { applyHex(); e.Handled = true; } };
            hex.LostKeyboardFocus += (o, e) => applyHex();
            ok.Click += (o, e) => { applyHex(); popup.IsOpen = false; };
            popup.Closed += (o, e) => { if (current == popup) current = null; onInput(FromHsv(h, s, v)); };
            popup.IsOpen = true;
        }

        static void ToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max;
            s = max == 0 ? 0 : d / max;
            if (d == 0) h = 0;
            else if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }

        public static Color FromHsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }
    }

    // ================================================================ ウィンドウ内のダイアログ
    public sealed class DialogHost
    {
        readonly Grid host;
        readonly List<Grid> stack = new List<Grid>();
        public DialogHost(Grid host) { this.host = host; }
        public bool IsOpen { get { return stack.Count > 0; } }
        public int Count { get { return stack.Count; } }

        public Grid Open(UIElement content, double maxWidth = 560, Action onEscape = null)
        {
            var layer = new Grid { Background = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)) };
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = content, Focusable = false, PanningMode = PanningMode.VerticalOnly };
            var card = new Border
            {
                Background = Colors2.Brush("#171a21"),
                BorderBrush = Colors2.Brush("#262a34"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(28, 24, 20, 24),
                MaxWidth = maxWidth,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = scroll,
                Effect = new DropShadowEffect { ShadowDepth = 20, BlurRadius = 60, Opacity = 0.6, Direction = 270 },
            };
            // 幅は 560px か、ウィンドウの 92% の小さい方。高さはウィンドウの 90% まで
            layer.SizeChanged += (s, e) =>
            {
                card.Width = Math.Min(maxWidth, Math.Max(200, e.NewSize.Width * 0.92));
                card.MaxHeight = Math.Max(160, e.NewSize.Height * 0.9);
            };
            scroll.Padding = new Thickness(0, 0, 8, 0);
            layer.Children.Add(card);
            layer.Tag = onEscape;
            // 背景のクリックは下に通さない
            layer.MouseDown += (s, e) => e.Handled = true;
            layer.TouchDown += (s, e) => { if (e.OriginalSource == layer) e.Handled = true; };
            stack.Add(layer);
            host.Children.Add(layer);
            host.Visibility = Visibility.Visible;
            layer.Opacity = 0;
            layer.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
            return layer;
        }

        public void Close(Grid layer)
        {
            if (layer == null || !stack.Contains(layer)) return;
            stack.Remove(layer);
            host.Children.Remove(layer);
            if (stack.Count == 0) host.Visibility = Visibility.Collapsed;
            Keyboard.ClearFocus();
        }

        public bool EscapeTop()
        {
            if (stack.Count == 0) return false;
            var top = stack[stack.Count - 1];
            var a = top.Tag as Action;
            if (a != null) a(); else Close(top);
            return true;
        }

        public void CloseAll() { foreach (var l in stack.ToArray()) Close(l); }

        // 確認（OK / キャンセル）
        public Task<bool> Confirm(string message, string okText = "OK", bool danger = false)
        {
            var tcs = new TaskCompletionSource<bool>();
            var sp = new StackPanel();
            var msg = Ui.Text(message, 15);
            msg.Margin = new Thickness(0, 4, 0, 20);
            sp.Children.Add(msg);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Grid layer = null;
            var cancel = Ui.Btn("キャンセル", () => { Close(layer); tcs.TrySetResult(false); });
            var ok = Ui.Btn(okText, () => { Close(layer); tcs.TrySetResult(true); }, danger ? "danger" : "primary");
            ok.Margin = new Thickness(8, 0, 0, 0);
            actions.Children.Add(cancel);
            actions.Children.Add(ok);
            sp.Children.Add(actions);
            layer = Open(sp, 440, () => { Close(layer); tcs.TrySetResult(false); });
            return tcs.Task;
        }
    }
}
