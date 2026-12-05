// 枠のイルミネーション（呼吸・ウェーブ・虹色）と、画面下部のアプリ名の点灯
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace LumiTap
{
    public static class Masks
    {
        // 縁から内側へ薄れていく光の形（白＋透明度）。OpacityMask に使う
        public static Brush Frame(Size size, double radius, params double[][] layers)
        {
            if (size.Width <= 0 || size.Height <= 0) return null;
            var dg = new DrawingGroup();
            using (var dc = dg.Open())
            {
                var box = new Rect(0, 0, size.Width, size.Height);
                dc.DrawRectangle(Brushes.Transparent, null, box); // 大きさを固定するため
                foreach (var l in layers) // { ぼかし, 広がり, 濃さ }
                    GlowPainter.Inset(dc, box, radius, Colors2.Alpha(Colors.White, l[2]), l[0], l[1], 1.5);
            }
            dg.Freeze();
            var b = new DrawingBrush(dg)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, size.Width, size.Height),
            };
            RenderOptions.SetCachingHint(b, CachingHint.Cache);
            b.Freeze();
            return b;
        }
    }

    public sealed class Illumination : Grid
    {
        string signature;
        string mode = "off";
        double radius;
        readonly List<Action<Size>> onSize = new List<Action<Size>>();

        public Illumination()
        {
            IsHitTestVisible = false;
            SizeChanged += (s, e) => { foreach (var a in onSize) a(e.NewSize); };
        }

        public void Suspend()
        {
            signature = null;
            Children.Clear();
            onSize.Clear();
        }

        static void Fps(Timeline t) { Timeline.SetDesiredFrameRate(t, 30); }

        // 色の変化（虹色）：色相を一周させる
        static void Rainbow(SolidColorBrush b, Color baseColor, double seconds)
        {
            var a = new ColorAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(seconds), RepeatBehavior = RepeatBehavior.Forever };
            for (int i = 0; i <= 12; i++)
                a.KeyFrames.Add(new LinearColorKeyFrame(Colors2.HueRotate(baseColor, i * 30), KeyTime.FromPercent(i / 12.0)));
            Fps(a);
            b.BeginAnimation(SolidColorBrush.ColorProperty, a);
        }

        static DoubleAnimation Swing(double from, double to, double seconds)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            Fps(a);
            return a;
        }

        double lineW = 2;
        public void Apply(AppConfig c, Color accent, double winRadius, bool windowed, double lineWidth)
        {
            string m = windowed ? c.IllumMode : "off";
            lineW = lineWidth;
            var sig = string.Join("|", m, c.IllumSpeed, c.IllumColor, Colors2.Hex(accent), winRadius, lineWidth, c.GlowWindow, c.LineWindow);
            Opacity = Math.Pow(c.IllumPower / 100.0, 0.6);
            if (sig == signature) return;
            signature = sig;
            mode = m;
            radius = winRadius;
            Children.Clear();
            onSize.Clear();
            Visibility = m == "off" ? Visibility.Collapsed : Visibility.Visible;
            if (m == "off") return;

            double speed = c.IllumSpeed;
            if (m == "wave")
            {
                BuildWave(accent, c.IllumRainbow, speed, c);
                var sz0 = new Size(ActualWidth, ActualHeight);
                if (sz0.Width > 0) foreach (var a in onSize) a(sz0);
                return;
            }
            var fill = new SolidColorBrush(accent);
            var core = new SolidColorBrush(Colors2.Mix(accent, 0.75, Colors.White));
            if (c.IllumRainbow)
            {
                Rainbow(fill, accent, speed * 2);
                Rainbow(core, core.Color, speed * 2);
            }
            BuildBreathe(fill, core, speed);
            var sz = new Size(ActualWidth, ActualHeight);
            if (sz.Width > 0) foreach (var a in onSize) a(sz);
        }

        // ---------------------------------------------------------------- ウェーブ
        // 枠の線と縁の光を、色の帯がゆっくり回るグラデーションで塗る。明るさは変えず、色の配分だけが移ろう
        public static readonly Color[] RainbowStops =
        {
            Colors2.Parse("#ff5f6d"), Colors2.Parse("#ffb259"), Colors2.Parse("#f7f36b"), Colors2.Parse("#6dffa0"),
            Colors2.Parse("#5fd8ff"), Colors2.Parse("#6c7bff"), Colors2.Parse("#c66bff"), Colors2.Parse("#ff5f6d"),
        };

        // 中心からの角度で色が決まる画像（上が 0 度、時計回り）。pos は 0〜1 の位置（null なら等間隔）
        public static BitmapSource ConicImage(Color[] cols, double[] pos, int n = 256)
        {
            if (pos == null)
            {
                pos = new double[cols.Length];
                for (int i = 0; i < cols.Length; i++) pos[i] = (double)i / (cols.Length - 1);
            }
            var px = new byte[n * n * 4];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    double ang = Math.Atan2(x + 0.5 - n / 2.0, -(y + 0.5 - n / 2.0));
                    if (ang < 0) ang += 2 * Math.PI;
                    double t = ang / (2 * Math.PI);
                    int i = 0;
                    while (i < pos.Length - 2 && t > pos[i + 1]) i++;
                    double f = pos[i + 1] > pos[i] ? Util.Clamp((t - pos[i]) / (pos[i + 1] - pos[i]), 0, 1) : 0;
                    var a = cols[i]; var b = cols[i + 1];
                    int o = (y * n + x) * 4;
                    px[o] = (byte)Math.Round(a.B + (b.B - a.B) * f);
                    px[o + 1] = (byte)Math.Round(a.G + (b.G - a.G) * f);
                    px[o + 2] = (byte)Math.Round(a.R + (b.R - a.R) * f);
                    px[o + 3] = 255;
                }
            var bmp = BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, px, n * 4);
            bmp.Freeze();
            return bmp;
        }

        void BuildWave(Color accent, bool rainbow, double speed, AppConfig c)
        {
            BitmapSource img = rainbow
                ? ConicImage(RainbowStops, null)
                // テーマカラーと、その両隣の色相の色でつくる 2〜3 色の帯
                : ConicImage(new[] { accent, Colors2.HueRotate(accent, 40), Colors2.HueRotate(accent, -35), accent, accent },
                             new[] { 0, 0.3, 0.5, 0.75, 1.0 });
            var rot = new RotateTransform(0, 0.5, 0.5);
            var tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(1.5, 1.5, 0.5, 0.5)); // 回しても四隅が欠けないように
            tg.Children.Add(rot);
            var brush = new ImageBrush(img) { Stretch = Stretch.Fill, RelativeTransform = tg };
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.Linear);
            // 一周の時間：速さの設定 × 3 秒（既定 6 → 18 秒で一周）
            var spin = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(speed * 3)) { RepeatBehavior = RepeatBehavior.Forever };
            Fps(spin);
            rot.BeginAnimation(RotateTransform.AngleProperty, spin);

            // 縁のグラデーション：設定の「グラデーションの幅」「線の濃さ」に合わせ、色だけウェーブにする
            double g = c.GlowWindow;
            var gc = g > 0 ? Colors2.AccentMix(accent, Math.Round(c.LineWindow * 0.9), 0.5) : null;
            if (gc.HasValue)
            {
                var glow = new Rectangle { Fill = brush, Opacity = Math.Max(0.35, gc.Value.A / 255.0) };
                Children.Add(glow);
                double rg = radius;
                onSize.Add(sz => glow.OpacityMask = Masks.Frame(sz, rg, new[] { g, g / 4, 1.0 }));
            }
            // 枠の線：いちばん外側に、ウィンドウの角丸とぴったり同じ形で描く（はみ出さない）
            var line = new Border
            {
                BorderBrush = brush,
                BorderThickness = new Thickness(lineW),
                CornerRadius = new CornerRadius(radius),
                Opacity = 0.95,
                SnapsToDevicePixels = true,
            };
            Children.Add(line);
        }

        // ---------------------------------------------------------------- 呼吸
        // 吸う：縁の光が強くなり、内側へのグラデーションが深く入り込む。吐く：縁へ戻っていき、弱まる
        void BuildBreathe(Brush fill, Brush core, double speed)
        {
            var rest = new Rectangle { Fill = fill };
            var peak = new Rectangle { Fill = fill, Opacity = 0 };
            Children.Add(rest);
            Children.Add(peak);
            var line = new Border
            {
                BorderBrush = core,
                BorderThickness = new Thickness(lineW),
                Margin = new Thickness(1.5),
                CornerRadius = new CornerRadius(Math.Max(0, radius - 1.5)),
                Opacity = 0.25,
            };
            Children.Add(line);
            double half = speed / 2;
            line.BeginAnimation(OpacityProperty, Swing(0.25, 1, half));
            peak.BeginAnimation(OpacityProperty, Swing(0, 1, half));
            rest.BeginAnimation(OpacityProperty, Swing(1, 0, half));
            double r = radius;
            onSize.Add(sz =>
            {
                rest.OpacityMask = Masks.Frame(sz, r, new[] { 4.0, 0, 0.35 }, new[] { 10.0, 0, 0.10 });
                peak.OpacityMask = Masks.Frame(sz, r, new[] { 18.0, 2, 0.75 }, new[] { 90.0, 10, 0.38 });
            });
        }
    }

    // ================================================================ 画面下部のアプリ名
    // L → u → m → i → T → a → p の順に、1文字ずつランダムな色でゆっくり点灯・消灯し、
    // 最後に全文字そろって点灯・消灯。色を選び直して繰り返す。消えている間は控えめなグレー
    public sealed class Brand : StackPanel
    {
        sealed class Letter
        {
            public TextBlock Text;
            public SolidColorBrush Fg;
            public DropShadowEffect Glow;
        }

        readonly List<Letter> letters = new List<Letter>();
        readonly Ellipse dot;
        static readonly Color Off = Colors2.Alpha(Colors2.Muted, 0.75);
        bool running;
        public Func<bool> Paused = () => false;

        public Brand()
        {
            Orientation = Orientation.Horizontal;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
            IsHitTestVisible = false;
            dot = new Ellipse { Width = 5, Height = 5, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            Children.Add(dot);
            double spacing = 12 * 0.26;
            foreach (var ch in "LumiTap")
            {
                var l = new Letter { Fg = new SolidColorBrush(Off), Glow = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 9, Opacity = 0, Color = Colors.White } };
                l.Text = new TextBlock
                {
                    Text = ch.ToString(),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = l.Fg,
                    Effect = l.Glow,
                    Margin = new Thickness(0, 0, spacing, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                letters.Add(l);
                Children.Add(l.Text);
            }
        }

        public void SetAccent(Color accent)
        {
            dot.Fill = Colors2.Brush(accent);
            dot.Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 8, Color = accent, Opacity = 0.75 };
        }

        double lastHue = Util.Rand() * 360;
        Color NextColor()
        {
            lastHue = (lastHue + 70 + Util.Rand() * 220) % 360;
            return Colors2.FromHsl(lastHue, 0.9, 0.68);
        }

        static void Anim(Letter l, Color to, double glow, double ms)
        {
            var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            var ca = new ColorAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
            Timeline.SetDesiredFrameRate(ca, 30);
            l.Fg.BeginAnimation(SolidColorBrush.ColorProperty, ca);
            if (glow > 0)
            {
                l.Glow.BeginAnimation(DropShadowEffect.ColorProperty, null);
                l.Glow.Color = to;
            }
            var ga = new DoubleAnimation(glow, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
            Timeline.SetDesiredFrameRate(ga, 30);
            l.Glow.BeginAnimation(DropShadowEffect.OpacityProperty, ga);
        }

        public async void Start()
        {
            if (running) return;
            running = true;
            const int oneIn = 900, oneHold = 250, oneOut = 900, oneGap = 120;
            const int allIn = 1300, allHold = 900, allOut = 1500, rest = 1200;
            await Ui.Delay(600);
            while (running)
            {
                if (Paused()) { await Ui.Delay(2000); continue; }
                // 1) 1文字ずつ
                foreach (var l in letters)
                {
                    if (!running) return;
                    Anim(l, NextColor(), 0.85, oneIn);
                    await Ui.Delay(oneIn + oneHold);
                    Anim(l, Off, 0, oneOut);
                    await Ui.Delay(oneOut + oneGap);
                }
                if (!running) return;
                // 2) 全文字そろって
                foreach (var l in letters) Anim(l, NextColor(), 0.85, allIn);
                await Ui.Delay(allIn + allHold);
                foreach (var l in letters) Anim(l, Off, 0, allOut);
                await Ui.Delay(allOut + rest);
            }
        }

        public void Stop() { running = false; }
    }
}
