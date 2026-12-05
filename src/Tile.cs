// ボタン（タイル）：ネオン管のような光る枠・押し込み・起動時の虹色の光
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace LumiTap
{
    // 描画のための見た目の設定（MainWindow.Render で計算）
    public sealed class Look
    {
        public Color Accent;
        public Color? Neon, NeonGlow, NeonGlowIn, NeonGlowStrong, NeonCore;
        public double NeonW = 2, RingW = 2, EdgeW = 1;
        public double Radius = 12;
        public int IconRadius;
        public string IconAspect = "1:1";
        public bool ShowLabels = true;
        public bool Editing;
        public Color TileColor = Colors2.Tile;
        public AppConfig Config;   // ページへ移動ボタンの印を描くため
    }

    public sealed class Tile : Grid
    {
        public const double Reach = 20; // 外側の光が届く距離（余裕を持たせる）
        public readonly int Index;
        public readonly ButtonDef Btn;
        readonly Look look;
        readonly bool preview;

        readonly ScaleTransform scale = new ScaleTransform(1, 1);
        PaintedLayer glowNormal, glowPressed, glowLaunched, glowFailed;
        readonly Border bg;
        readonly Grid content = new Grid();
        readonly Grid fxHost = new Grid { IsHitTestVisible = false };
        Border iconBox;
        FrameworkElement iconInner;
        TextBlock emoji, label, badge, plus;
        PageSymbol pageIcon;
        Rectangle dashed;
        Border dropRing;

        public Tile(ButtonDef btn, int index, Look look, bool preview = false)
        {
            Btn = btn;
            Index = index;
            this.look = look;
            this.preview = preview;
            Background = Brushes.Transparent;
            RenderTransform = scale;
            RenderTransformOrigin = new Point(0.5, 0.5);
            SnapsToDevicePixels = true;
            Focusable = false;
            AllowDrop = !preview;

            bool empty = btn == null;
            if (!empty || preview)
            {
                Cursor = Cursors.Hand;
            }
            else if (look.Editing) Cursor = Cursors.Hand;

            // 背景
            bg = new Border { CornerRadius = new CornerRadius(look.Radius), IsHitTestVisible = false };
            if (!empty)
            {
                if (!string.IsNullOrEmpty(btn.Color)) bg.Background = Colors2.Brush(Colors2.Parse(btn.Color, look.TileColor));
                else bg.Background = Colors2.Brush(Colors2.Alpha(look.TileColor, 0.7));
            }
            Children.Add(bg);

            if (!empty)
            {
                if (look.Editing && !preview)
                {
                    // 編集モード：揺らさず、細い枠だけで示す
                    var ring = new Border { CornerRadius = new CornerRadius(look.Radius), BorderThickness = new Thickness(1), BorderBrush = Colors2.Brush(Colors2.Alpha(look.Accent, 0.35)), IsHitTestVisible = false };
                    Children.Add(ring);
                }
                else
                {
                    glowNormal = Layer(Normal);
                    Children.Add(glowNormal);
                }
            }
            else if (look.Editing && !preview)
            {
                dashed = new Rectangle
                {
                    RadiusX = look.Radius, RadiusY = look.Radius, StrokeThickness = 2, Stroke = Colors2.Brush("#262a34"),
                    StrokeDashArray = new DoubleCollection { 3, 2 }, IsHitTestVisible = false, SnapsToDevicePixels = true,
                };
                Children.Add(dashed);
                plus = new TextBlock { Text = "+", Foreground = Ui.MutedBrush, FontWeight = FontWeights.Light, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(0, -4, 0, 0) };
                Children.Add(plus);
                MouseEnter += (s, e) => { dashed.SetResourceReference(Shape.StrokeProperty, "AccentBrush"); plus.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush"); };
                MouseLeave += (s, e) => { dashed.Stroke = Colors2.Brush("#262a34"); plus.Foreground = Ui.MutedBrush; };
            }

            content.IsHitTestVisible = false;
            Children.Add(content);
            Children.Add(fxHost);
            if (!empty) BuildContent();

            dropRing = new Border { CornerRadius = new CornerRadius(look.Radius + 3), BorderThickness = new Thickness(3), Margin = new Thickness(-5), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            dropRing.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            Children.Add(dropRing);

            if (!empty)
            {
                var tip = !string.IsNullOrEmpty(btn.Label) ? btn.Label : btn.Target;
                if (!string.IsNullOrEmpty(tip) && !preview)
                {
                    ToolTip = tip;
                    ToolTipService.SetInitialShowDelay(this, 900);
                }
            }
            SizeChanged += (s, e) => LayoutContent();
        }

        PaintedLayer Layer(Action<DrawingContext, Rect> paint)
        {
            return new PaintedLayer
            {
                Margin = new Thickness(-Reach),
                Paint = (dc, size) =>
                {
                    var box = new Rect(Reach, Reach, Math.Max(0, size.Width - 2 * Reach), Math.Max(0, size.Height - 2 * Reach));
                    paint(dc, box);
                },
            };
        }

        // ---- 光る枠：普段・押したとき・起動した直後・失敗
        // CSS 版の box-shadow と同じ構成（枠の線、外側へ 14px のにじみ、内側へのにじみ）
        void Normal(DrawingContext dc, Rect box)
        {
            double r = look.Radius;
            if (look.NeonGlowIn.HasValue) GlowPainter.Inset(dc, box, r, look.NeonGlowIn.Value, 10, 0);
            if (look.NeonGlow.HasValue) GlowPainter.Outer(dc, box, r, look.NeonGlow.Value, 14);
            GlowPainter.Stroke(dc, box, r, look.Neon ?? Color.FromArgb(15, 255, 255, 255), look.NeonW);
        }
        void Pressed(DrawingContext dc, Rect box)
        {
            double r = look.Radius;
            if (look.NeonGlowStrong.HasValue)
            {
                GlowPainter.Inset(dc, box, r, look.NeonGlowStrong.Value, 22, 0);
                GlowPainter.Outer(dc, box, r, look.NeonGlowStrong.Value, 14);
            }
            GlowPainter.Stroke(dc, box, r, look.NeonCore ?? look.Accent, look.NeonW);
        }
        void Launched(DrawingContext dc, Rect box)
        {
            double r = look.Radius;
            if (look.NeonGlow.HasValue) GlowPainter.Inset(dc, box, r, look.NeonGlow.Value, 16, 0);
            if (look.NeonGlowStrong.HasValue) GlowPainter.Outer(dc, box, r, look.NeonGlowStrong.Value, 14);
            GlowPainter.Stroke(dc, box, r, look.NeonCore ?? look.Accent, look.NeonW);
        }
        void Failed(DrawingContext dc, Rect box)
        {
            double r = look.Radius;
            GlowPainter.Inset(dc, box, r, Colors2.Alpha(Colors2.Danger, 0.3), 12, 0);
            GlowPainter.Outer(dc, box, r, Colors2.Alpha(Colors2.Danger, 0.45), 14);
            GlowPainter.Stroke(dc, box, r, Colors2.Danger, look.NeonW);
        }

        PaintedLayer Ensure(ref PaintedLayer layer, Action<DrawingContext, Rect> paint)
        {
            if (layer == null)
            {
                layer = Layer(paint);
                layer.Opacity = 0;
                Children.Insert(Children.IndexOf(content), layer);
            }
            return layer;
        }

        static void Fade(UIElement e, double to, double ms)
        {
            if (e == null) return;
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            e.BeginAnimation(OpacityProperty, a);
        }

        // ---------------------------------------------------------------- 中身（アイコン・名前）

        bool LabelVisible
        {
            get
            {
                bool on = Btn.ShowLabel ?? look.ShowLabels;
                return on && !string.IsNullOrEmpty(Btn.Label);
            }
        }

        static double? AspectOf(string a)
        {
            switch (a)
            {
                case "4:3": return 4.0 / 3;
                case "3:4": return 3.0 / 4;
                case "16:9": return 16.0 / 9;
                case "original": return null;
                default: return 1;
            }
        }

        void BuildContent()
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            iconBox = new Border { HorizontalAlignment = HorizontalAlignment.Center };
            var img = Shell.FromDataUrl(Btn.Icon);
            if (img != null)
            {
                var brush = new ImageBrush(img);
                var aspect = AspectOf(look.IconAspect);
                if (aspect.HasValue)
                {
                    brush.Stretch = Stretch.UniformToFill; // 枠いっぱいに、中央で切り抜く
                    iconBox.Tag = aspect.Value;
                }
                else
                {
                    brush.Stretch = Stretch.Fill;
                    iconBox.Tag = img.PixelHeight > 0 ? (double)img.PixelWidth / img.PixelHeight : 1.0;
                }
                RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
                var b = new Border { Background = brush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                iconInner = b;
                iconBox.Child = b;
            }
            else if (Btn.Type == "page" && string.IsNullOrEmpty(Btn.Emoji) && look.Config != null && look.Config.Pages.FindIndex(p => p.Id == Btn.Target) >= 0)
            {
                // ページへ移動：移動先ページの印（蛍光の記号）をアイコンにする
                int pi = look.Config.Pages.FindIndex(p => p.Id == Btn.Target);
                pageIcon = new PageSymbol { Kind = PageLook.KindOf(look.Config, pi), Color = PageLook.ColorOf(look.Config, pi), Lit = true };
                iconBox.Child = pageIcon;
            }
            else
            {
                emoji = new TextBlock
                {
                    Text = !string.IsNullOrEmpty(Btn.Emoji) ? Btn.Emoji : Btn.Type == "action" ? Actions.Glyph(Btn.Target) : DefaultEmoji(Btn.Type),
                    // 絵文字と、Windows 標準のアイコン用フォント（音量・再生などの記号）
                    FontFamily = new FontFamily("Segoe UI Emoji, Segoe Fluent Icons, Segoe MDL2 Assets, Segoe UI Symbol"),
                    Foreground = Ui.TextBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                };
                iconBox.Child = emoji;
            }
            sp.Children.Add(iconBox);
            if (LabelVisible)
            {
                label = new TextBlock
                {
                    Text = Btn.Label,
                    FontWeight = FontWeights.Medium,
                    Foreground = Colors2.Brush("#c9ccd4"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextWrapping = TextWrapping.NoWrap,
                };
                sp.Children.Add(label);
            }
            content.Children.Add(sp);
            if (Btn.Type == "page")
            {
                badge = new TextBlock { Text = "›", Foreground = Ui.TextBrush, Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
                content.Children.Add(badge);
            }
        }

        public static string DefaultEmoji(string type)
        {
            switch (type)
            {
                case "app": return "🚀";
                case "folder": return "📁";
                case "file": return "📄";
                case "url": return "🌐";
                case "command": return "⌨";
                case "page": return "🗂";
                default: return "🔘";
            }
        }

        // 大きさに合わせてアイコン・文字の大きさを決める（CSS のコンテナ単位と同じ比率）
        void LayoutContent()
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            double pad = preview ? 10 : w * 0.08;
            double cw = Math.Max(1, w - 2 * pad), ch = Math.Max(1, h - 2 * pad);
            double m = Math.Min(cw, ch);
            if (plus != null) plus.FontSize = Math.Max(8, m * 0.4);
            if (Btn == null) return;
            bool hasLabel = label != null;
            double icon = m * (hasLabel ? 0.58 : 0.72);
            iconBox.Width = icon;
            iconBox.Height = icon;
            if (iconInner != null)
            {
                double a = iconBox.Tag is double ? (double)iconBox.Tag : 1;
                double iw = icon, ih = icon;
                if (a > 1) ih = icon / a; else if (a < 1) iw = icon * a;
                iconInner.Width = iw;
                iconInner.Height = ih;
                int r = Btn.IconRadius ?? look.IconRadius;
                ((Border)iconInner).CornerRadius = new CornerRadius(icon * r / 100.0);
            }
            if (emoji != null) emoji.FontSize = Math.Max(6, m * (hasLabel ? 0.46 : 0.58));
            if (pageIcon != null)
            {
                double ps = Math.Max(8, m * (hasLabel ? 0.4 : 0.5));
                pageIcon.Width = pageIcon.Height = ps;
                pageIcon.Stroke = 1.4;
                ((System.Windows.Media.Effects.DropShadowEffect)pageIcon.Effect).BlurRadius = ps * 0.5;
            }
            if (label != null)
            {
                label.FontSize = Util.Clamp(cw * 0.11, 11, 22);
                label.MaxWidth = cw;
                label.Margin = new Thickness(0, ch * 0.06, 0, 0);
            }
            if (badge != null)
            {
                badge.FontSize = Util.Clamp(cw * 0.09, 10, 18);
                badge.Margin = new Thickness(0, h * 0.06 - badge.FontSize * 0.25, w * 0.07, 0);
            }
        }

        // ---------------------------------------------------------------- 押し込み・起動

        bool pressed;
        public void SetPressed(bool on)
        {
            if (pressed == on) return;
            pressed = on;
            double s = on ? 0.965 : 1;
            var ease = new SineEase { EasingMode = EasingMode.EaseOut };
            var a = new DoubleAnimation(s, TimeSpan.FromMilliseconds(on ? 80 : 140)) { EasingFunction = ease };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            if (Btn == null || (look.Editing && !preview)) return;
            var p = Ensure(ref glowPressed, Pressed);
            if (on)
            {
                Fade(p, 1, 80);
                Fade(glowNormal, 0, 80);
            }
            else
            {
                Fade(p, 0, 300);
                if (!launchedOn) Fade(glowNormal, 1, 300);
            }
        }

        bool launchedOn;
        public void Flash(bool ok)
        {
            if (Btn == null) return;
            var layer = ok ? Ensure(ref glowLaunched, Launched) : Ensure(ref glowFailed, Failed);
            launchedOn = true;
            layer.BeginAnimation(OpacityProperty, null);
            layer.Opacity = 1;
            if (glowNormal != null) { glowNormal.BeginAnimation(OpacityProperty, null); glowNormal.Opacity = 0; }
            Ui.Later(600, () =>
            {
                launchedOn = false;
                Fade(layer, 0, 300);
                if (!pressed) Fade(glowNormal, 1, 300);
            });
            if (ok) PlayRainbow();
        }

        // 起動したとき：虹色の光が縁の全周に同時に灯り、外側へ波紋のように広がって消える
        static ImageSource conic;
        static ImageSource Conic()
        {
            if (conic != null) return conic;
            const int N = 128;
            var stops = new[] { "#ff5f6d", "#ffb259", "#f7f36b", "#6dffa0", "#5fd8ff", "#6c7bff", "#c66bff", "#ff5f6d" };
            var cols = new Color[stops.Length];
            for (int i = 0; i < stops.Length; i++) cols[i] = Colors2.Parse(stops[i]);
            var px = new byte[N * N * 4];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    double dx = x + 0.5 - N / 2.0, dy = y + 0.5 - N / 2.0;
                    double ang = Math.Atan2(dx, -dy); // 上が 0 度、時計回り
                    if (ang < 0) ang += 2 * Math.PI;
                    double t = ang / (2 * Math.PI) * (stops.Length - 1);
                    int i0 = Math.Min(stops.Length - 2, (int)Math.Floor(t));
                    double f = t - i0;
                    var a = cols[i0]; var b = cols[i0 + 1];
                    int o = (y * N + x) * 4;
                    px[o] = (byte)(a.B + (b.B - a.B) * f);
                    px[o + 1] = (byte)(a.G + (b.G - a.G) * f);
                    px[o + 2] = (byte)(a.R + (b.R - a.R) * f);
                    px[o + 3] = 255;
                }
            var bmp = BitmapSource.Create(N, N, 96, 96, PixelFormats.Bgra32, null, px, N * 4);
            bmp.Freeze();
            conic = bmp;
            return conic;
        }

        Border RainbowRing(double thickness, double durationMs, double delayMs, out RotateTransform rot)
        {
            rot = new RotateTransform(0, 0.5, 0.5);
            // 回しても四隅が欠けないよう、虹の模様をひと回り大きく敷く（中心からの角度で色が決まるので見た目は変わらない）
            var tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(1.5, 1.5, 0.5, 0.5));
            tg.Children.Add(rot);
            var brush = new ImageBrush(Conic()) { Stretch = Stretch.Fill, RelativeTransform = tg };
            var ring = new Border
            {
                CornerRadius = new CornerRadius(look.Radius),
                BorderThickness = new Thickness(thickness),
                BorderBrush = brush,
                Opacity = 0,
                RenderTransformOrigin = new Point(0.5, 0.5),
            };
            var spin = new DoubleAnimation(0, 150, TimeSpan.FromMilliseconds(durationMs)) { BeginTime = TimeSpan.FromMilliseconds(delayMs) };
            Timeline.SetDesiredFrameRate(spin, 60);
            rot.BeginAnimation(RotateTransform.AngleProperty, spin);
            return ring;
        }

        void PlayRainbow()
        {
            fxHost.Children.Clear();
            RotateTransform rot;
            // 外へ広がる虹の波紋（2重）：縁から全方向へ同じ距離だけ、ふわっと広がって消える
            double w = Math.Max(1, ActualWidth), h = Math.Max(1, ActualHeight);
            for (int i = 0; i < 2; i++)
            {
                double delay = i * 140;
                double spread = i == 0 ? 20 : 26;   // 外へ広がる距離（px）
                var wave = RainbowRing(i == 0 ? 4 : 6, 900, delay, out rot);
                wave.Effect = new BlurEffect { Radius = i == 0 ? 9 : 14, KernelType = KernelType.Gaussian };
                var sc = new ScaleTransform(1, 1);
                wave.RenderTransform = sc;
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                // 縦横で倍率を変えて、上下左右とも同じ距離だけ広げる
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, (w + 2 * spread) / w, TimeSpan.FromMilliseconds(900)) { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = ease });
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, (h + 2 * spread) / h, TimeSpan.FromMilliseconds(900)) { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = ease });
                var op = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
                op.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                op.KeyFrames.Add(new EasingDoubleKeyFrame(i == 0 ? 1 : 0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90)), new SineEase { EasingMode = EasingMode.EaseOut }));
                op.KeyFrames.Add(new LinearDoubleKeyFrame(i == 0 ? 0.85 : 0.65, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(315))));
                op.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900)), new SineEase { EasingMode = EasingMode.EaseOut }));
                wave.BeginAnimation(OpacityProperty, op);
                fxHost.Children.Add(wave);
            }
            // 縁に灯る虹（ゆっくり色が回る）
            var core = RainbowRing(look.RingW, 950, 0, out rot);
            var cop = new DoubleAnimationUsingKeyFrames();
            cop.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            cop.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(114)), new SineEase { EasingMode = EasingMode.EaseOut }));
            cop.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(522))));
            cop.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(950)), new SineEase { EasingMode = EasingMode.EaseOut }));
            core.BeginAnimation(OpacityProperty, cop);
            fxHost.Children.Add(core);
            var host = fxHost;
            Ui.Later(1300, () => host.Children.Clear());
        }

        // ---------------------------------------------------------------- ドラッグ中の表示
        public void SetDropTarget(bool on) { dropRing.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }
        public void SetDragging(bool on) { Opacity = on ? 0.35 : 1; }
    }

    // ボタンの並び（グリッド）。正方形にするときは中央にまとめる
    public sealed class DeckPanel : Panel
    {
        public int Columns = 5, Rows = 3;
        public double Gap = 16;
        public bool Square;

        void Cells(Size s, out double cw, out double chh, out double ox, out double oy)
        {
            int c = Math.Max(1, Columns), r = Math.Max(1, Rows);
            double W = double.IsInfinity(s.Width) ? 800 : s.Width, H = double.IsInfinity(s.Height) ? 480 : s.Height;
            cw = Math.Max(0, (W - Gap * (c - 1)) / c);
            chh = Math.Max(0, (H - Gap * (r - 1)) / r);
            ox = 0; oy = 0;
            if (Square)
            {
                double size = Math.Max(20, Math.Floor(Math.Min(cw, chh)));
                cw = chh = size;
                ox = (W - (size * c + Gap * (c - 1))) / 2;
                oy = (H - (size * r + Gap * (r - 1))) / 2;
            }
        }

        protected override Size MeasureOverride(Size available)
        {
            double cw, ch, ox, oy;
            Cells(available, out cw, out ch, out ox, out oy);
            foreach (UIElement e in InternalChildren) e.Measure(new Size(cw, ch));
            return new Size(double.IsInfinity(available.Width) ? 0 : available.Width, double.IsInfinity(available.Height) ? 0 : available.Height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            double cw, ch, ox, oy;
            Cells(final, out cw, out ch, out ox, out oy);
            int i = 0;
            foreach (UIElement e in InternalChildren)
            {
                int col = i % Math.Max(1, Columns), row = i / Math.Max(1, Columns);
                e.Arrange(new Rect(ox + col * (cw + Gap), oy + row * (ch + Gap), cw, ch));
                i++;
            }
            return final;
        }
    }
}
