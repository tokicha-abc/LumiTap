// ページの印：蛍光色の記号（□ ○ △ ◇ ⬡ ☆ ＋ ♡）
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace LumiTap
{
    public static class PageLook
    {
        public static readonly string[] Kinds = { "square", "circle", "triangle", "diamond", "hexagon", "star", "plus", "heart" };
        // 蛍光色のパレット（ページの色の選択肢）
        public static readonly string[] Neon = { "#6c8cff", "#5fd8ff", "#ff6bd6", "#a6ff5f", "#ffc84d", "#b48cff", "#ff7a6b", "#5fffc8" };

        public static string KindOf(AppConfig c, int i)
        {
            var p = c.Pages[i];
            return Array.IndexOf(Kinds, p.Symbol) >= 0 ? p.Symbol : Kinds[i % Kinds.Length];
        }

        public static Color ColorOf(AppConfig c, int i)
        {
            var p = c.Pages[i];
            return Colors2.Parse(string.IsNullOrEmpty(p.Color) ? Neon[i % Neon.Length] : p.Color);
        }

        public static string NameOf(int i) { return "ページ" + (i + 1); }

        // 新しいページ：まだ使っていない記号と色を選ぶ
        public static void AssignNew(AppConfig c, PageDef p)
        {
            var usedK = new HashSet<string>();
            var usedC = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < c.Pages.Count; i++)
            {
                if (c.Pages[i] == p) continue;
                usedK.Add(KindOf(c, i));
                usedC.Add(Colors2.Hex(ColorOf(c, i)));
            }
            p.Symbol = Array.Find(Kinds, k => !usedK.Contains(k)) ?? Kinds[c.Pages.Count % Kinds.Length];
            p.Color = Array.Find(Neon, n => !usedC.Contains(n)) ?? Neon[c.Pages.Count % Neon.Length];
        }

        // 0〜1 の正方形の中の形
        public static Geometry Shape(string kind, double s)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                Action<Point[]> poly = pts =>
                {
                    ctx.BeginFigure(new Point(pts[0].X * s, pts[0].Y * s), false, true);
                    for (int i = 1; i < pts.Length; i++) ctx.LineTo(new Point(pts[i].X * s, pts[i].Y * s), true, true);
                };
                switch (kind)
                {
                    case "circle":
                        ctx.BeginFigure(new Point(0.5 * s, 0.06 * s), false, true);
                        ctx.ArcTo(new Point(0.5 * s, 0.94 * s), new Size(0.44 * s, 0.44 * s), 0, false, SweepDirection.Clockwise, true, true);
                        ctx.ArcTo(new Point(0.5 * s, 0.06 * s), new Size(0.44 * s, 0.44 * s), 0, false, SweepDirection.Clockwise, true, true);
                        break;
                    case "triangle":
                        poly(new[] { new Point(0.5, 0.07), new Point(0.95, 0.88), new Point(0.05, 0.88) });
                        break;
                    case "diamond":
                        poly(new[] { new Point(0.5, 0.03), new Point(0.97, 0.5), new Point(0.5, 0.97), new Point(0.03, 0.5) });
                        break;
                    case "hexagon":
                        {
                            var pts = new Point[6];
                            for (int i = 0; i < 6; i++)
                            {
                                double a = Math.PI / 180 * (60 * i - 90);
                                pts[i] = new Point(0.5 + 0.47 * Math.Cos(a), 0.5 + 0.47 * Math.Sin(a));
                            }
                            poly(pts);
                            break;
                        }
                    case "star":
                        {
                            var pts = new Point[10];
                            for (int i = 0; i < 10; i++)
                            {
                                double a = Math.PI / 180 * (36 * i - 90), r = i % 2 == 0 ? 0.49 : 0.21;
                                pts[i] = new Point(0.5 + r * Math.Cos(a), 0.54 + r * Math.Sin(a));
                            }
                            poly(pts);
                            break;
                        }
                    case "plus":
                        {
                            double a = 0.35, b = 0.65, lo = 0.05, hi = 0.95;
                            poly(new[]
                            {
                                new Point(a, lo), new Point(b, lo), new Point(b, a), new Point(hi, a), new Point(hi, b), new Point(b, b),
                                new Point(b, hi), new Point(a, hi), new Point(a, b), new Point(lo, b), new Point(lo, a), new Point(a, a),
                            });
                            break;
                        }
                    case "heart":
                        ctx.BeginFigure(new Point(0.5 * s, 0.9 * s), false, true);
                        ctx.BezierTo(new Point(0.15 * s, 0.66 * s), new Point(0.0 * s, 0.42 * s), new Point(0.08 * s, 0.24 * s), true, true);
                        ctx.BezierTo(new Point(0.17 * s, 0.05 * s), new Point(0.42 * s, 0.06 * s), new Point(0.5 * s, 0.26 * s), true, true);
                        ctx.BezierTo(new Point(0.58 * s, 0.06 * s), new Point(0.83 * s, 0.05 * s), new Point(0.92 * s, 0.24 * s), true, true);
                        ctx.BezierTo(new Point(1.0 * s, 0.42 * s), new Point(0.85 * s, 0.66 * s), new Point(0.5 * s, 0.9 * s), true, true);
                        break;
                    default: // square
                        {
                            double m = 0.1 * s, r = 0.16 * s, e = s - m;
                            ctx.BeginFigure(new Point(m + r, m), false, true);
                            ctx.LineTo(new Point(e - r, m), true, true);
                            ctx.ArcTo(new Point(e, m + r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true);
                            ctx.LineTo(new Point(e, e - r), true, true);
                            ctx.ArcTo(new Point(e - r, e), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true);
                            ctx.LineTo(new Point(m + r, e), true, true);
                            ctx.ArcTo(new Point(m, e - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true);
                            ctx.LineTo(new Point(m, m + r), true, true);
                            ctx.ArcTo(new Point(m + r, m), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true);
                            break;
                        }
                }
            }
            g.Freeze();
            return g;
        }
    }

    // ネオン管のように光る記号。Lit = 点灯（今のページ）、消灯時は控えめに
    public sealed class PageSymbol : FrameworkElement
    {
        public static readonly DependencyProperty KindProperty = DependencyProperty.Register("Kind", typeof(string), typeof(PageSymbol),
            new FrameworkPropertyMetadata("square", FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty ColorProperty = DependencyProperty.Register("Color", typeof(Color), typeof(PageSymbol),
            new FrameworkPropertyMetadata(Colors.White, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((PageSymbol)d).UpdateGlow()));
        public static readonly DependencyProperty LitProperty = DependencyProperty.Register("Lit", typeof(bool), typeof(PageSymbol),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((PageSymbol)d).UpdateGlow()));

        public string Kind { get { return (string)GetValue(KindProperty); } set { SetValue(KindProperty, value); } }
        public Color Color { get { return (Color)GetValue(ColorProperty); } set { SetValue(ColorProperty, value); } }
        public bool Lit { get { return (bool)GetValue(LitProperty); } set { SetValue(LitProperty, value); } }
        public double Stroke = 1.6;

        public PageSymbol() { IsHitTestVisible = false; SnapsToDevicePixels = true; UpdateGlow(); }

        void UpdateGlow()
        {
            Effect = Lit ? new DropShadowEffect { ShadowDepth = 0, BlurRadius = Math.Max(6, Width > 0 && !double.IsNaN(Width) ? Width * 0.6 : 10), Color = Color, Opacity = 0.95 } : null;
            Opacity = Lit ? 1 : 0.42;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double s = Math.Min(ActualWidth, ActualHeight);
            if (s <= 0) return;
            var geo = Shape();
            var c = Color;
            // 点灯中は内側をほんのり満たす。線は色を少し白に寄せて、ネオン管の芯のように
            var fill = Lit ? Colors2.Brush(Colors2.Alpha(c, 0.16)) : null;
            var core = Lit ? Colors2.Mix(c, 0.8, Colors.White) : c;
            var pen = new Pen(Colors2.Brush(core), Math.Max(1, Stroke * s / 16)) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            dc.PushTransform(new TranslateTransform((ActualWidth - s) / 2, (ActualHeight - s) / 2));
            dc.DrawGeometry(fill, pen, geo);
            dc.Pop();
        }

        Geometry Shape() { return PageLook.Shape(Kind, Math.Min(ActualWidth, ActualHeight)); }
    }
}
