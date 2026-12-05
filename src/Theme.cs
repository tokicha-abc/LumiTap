// 色の計算・光（グロー）の描画・入力部品の見た目
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace LumiTap
{
    public static class Colors2
    {
        public static readonly Color Text = Parse("#e4e6ec");
        public static readonly Color Muted = Parse("#6b7080");
        public static readonly Color Danger = Parse("#ff5a5f");
        public static readonly Color Tile = Parse(AppConfig.DefaultTile);

        public static Color Parse(string s, Color? fallback = null)
        {
            var fb = fallback ?? Color.FromRgb(0x6c, 0x8c, 0xff);
            if (string.IsNullOrWhiteSpace(s)) return fb;
            s = s.Trim();
            try
            {
                if (s.StartsWith("#"))
                {
                    var h = s.Substring(1);
                    if (h.Length == 3) h = "" + h[0] + h[0] + h[1] + h[1] + h[2] + h[2];
                    if (h.Length == 6)
                        return Color.FromRgb(byte.Parse(h.Substring(0, 2), NumberStyles.HexNumber), byte.Parse(h.Substring(2, 2), NumberStyles.HexNumber), byte.Parse(h.Substring(4, 2), NumberStyles.HexNumber));
                    if (h.Length == 8) // CSS 形式 #rrggbbaa
                        return Color.FromArgb(byte.Parse(h.Substring(6, 2), NumberStyles.HexNumber), byte.Parse(h.Substring(0, 2), NumberStyles.HexNumber), byte.Parse(h.Substring(2, 2), NumberStyles.HexNumber), byte.Parse(h.Substring(4, 2), NumberStyles.HexNumber));
                }
                var c = ColorConverter.ConvertFromString(s);
                if (c is Color) return (Color)c;
            }
            catch { }
            return fb;
        }

        public static string Hex(Color c) { return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2"); }

        public static Color Alpha(Color c, double a) { return Color.FromArgb((byte)Math.Round(Util.Clamp(a, 0, 1) * 255), c.R, c.G, c.B); }

        // color-mix(in srgb, a p, b)
        public static Color Mix(Color a, double p, Color b)
        {
            return Color.FromArgb(255,
                (byte)Math.Round(a.R * p + b.R * (1 - p)),
                (byte)Math.Round(a.G * p + b.G * (1 - p)),
                (byte)Math.Round(a.B * p + b.B * (1 - p)));
        }

        public static SolidColorBrush Brush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static SolidColorBrush Brush(string hex) { return Brush(Parse(hex)); }

        // ---- HSL
        public static void ToHsl(Color c, out double h, out double s, out double l)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            l = (max + min) / 2;
            if (max == min) { h = 0; s = 0; return; }
            double d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h *= 60;
        }

        public static Color FromHsl(double h, double s, double l, byte a = 255)
        {
            h = ((h % 360) + 360) % 360 / 360.0;
            Func<double, double, double, double> hue = (p, q, t) =>
            {
                if (t < 0) t += 1; if (t > 1) t -= 1;
                if (t < 1 / 6.0) return p + (q - p) * 6 * t;
                if (t < 1 / 2.0) return q;
                if (t < 2 / 3.0) return p + (q - p) * (2 / 3.0 - t) * 6;
                return p;
            };
            double r, g, b;
            if (s == 0) r = g = b = l;
            else
            {
                double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
                r = hue(p, q, h + 1 / 3.0); g = hue(p, q, h); b = hue(p, q, h - 1 / 3.0);
            }
            return Color.FromArgb(a, (byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));
        }

        // CSS の hue-rotate に近い色相の回転（彩度・明るさは保つ）
        public static Color HueRotate(Color c, double deg)
        {
            double h, s, l;
            ToHsl(c, out h, out s, out l);
            return FromHsl(h + deg, s, l, c.A);
        }

        // 薄めたテーマカラー。低い % ほど強めに持ち上げる（curve < 1）。0 なら null
        public static Color? AccentMix(Color accent, double pct, double curve = 1)
        {
            if (!(pct > 0)) return null;
            double eff = Math.Round(100 * Math.Pow(Math.Min(100, pct) / 100, curve));
            return Alpha(accent, eff / 100);
        }
    }

    // ================================================================ 光（ぼかした影）の描画
    // CSS の box-shadow（ぼかし・広がり）を、少しずつ太さの違う角丸の枠を重ねて再現する。
    // 効果（Effect）を使わないので描画が軽く、描き残しも出ない。
    public static class GlowPainter
    {
        // 正規分布の累積（ぼかしの形）
        static double Phi(double x)
        {
            double t = 1 / (1 + 0.3275911 * Math.Abs(x) / Math.Sqrt(2));
            double y = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x / 2);
            return x >= 0 ? (1 + y) / 2 : (1 - y) / 2;
        }

        static Geometry Ring(Rect outer, double ro, Rect inner, double ri)
        {
            var g = new GeometryGroup { FillRule = FillRule.EvenOdd };
            g.Children.Add(new RectangleGeometry(outer, ro, ro));
            if (inner.Width > 0 && inner.Height > 0) g.Children.Add(new RectangleGeometry(inner, Math.Max(0, ri), Math.Max(0, ri)));
            g.Freeze();
            return g;
        }

        static Rect Deflate(Rect r, double d)
        {
            double w = Math.Max(0, r.Width - 2 * d), h = Math.Max(0, r.Height - 2 * d);
            return new Rect(r.X + d, r.Y + d, w, h);
        }

        // 枠の線（内側に幅 w）
        public static void Stroke(DrawingContext dc, Rect box, double radius, Color c, double w)
        {
            if (c.A == 0 || w <= 0) return;
            dc.DrawGeometry(Colors2.Brush(c), null, Ring(box, radius, Deflate(box, w), radius - w));
        }

        // 内側へのぼかし（inset 0 0 blur spread color）
        public static void Inset(DrawingContext dc, Rect box, double radius, Color c, double blur, double spread, double step = 1.5)
        {
            if (c.A == 0) return;
            double sigma = Math.Max(0.01, blur / 2);
            double depth = Math.Min(spread + blur * 1.3 + 0.5, Math.Min(box.Width, box.Height) / 2);
            if (depth <= 0) return;
            int n = Math.Max(2, (int)Math.Ceiling(depth / step));
            double ca = c.A / 255.0;
            var t = new double[n + 1];
            var target = new double[n + 2];
            for (int k = 1; k <= n; k++)
            {
                t[k] = depth * k / n;
                double mid = (depth * (k - 0.5)) / n;
                double p = blur <= 0 ? (mid < spread ? 1 : 0) : 1 - Phi((mid - spread) / sigma);
                target[k] = Util.Clamp(p * ca, 0, 0.999);
            }
            double qNext = 1; // Q(n+1)
            var alphas = new double[n + 1];
            for (int k = n; k >= 1; k--)
            {
                double q = 1 - target[k];
                alphas[k] = Util.Clamp(1 - q / qNext, 0, 1);
                qNext = q;
            }
            for (int k = 1; k <= n; k++)
            {
                if (alphas[k] <= 0.002) continue;
                var inner = Deflate(box, t[k]);
                dc.DrawGeometry(Colors2.Brush(Colors2.Alpha(c, alphas[k])), null, Ring(box, radius, inner, radius - t[k]));
            }
        }

        // 外側へのぼかし（0 0 blur color）。box の外側だけに描く
        public static void Outer(DrawingContext dc, Rect box, double radius, Color c, double blur, double step = 1.5)
        {
            if (c.A == 0 || blur <= 0) return;
            double sigma = blur / 2;
            double reach = blur * 1.3 + 0.5;
            int n = Math.Max(2, (int)Math.Ceiling(reach / step));
            double ca = c.A / 255.0;
            var t = new double[n + 1];
            var target = new double[n + 2];
            for (int k = 1; k <= n; k++)
            {
                t[k] = reach * k / n;
                double mid = reach * (k - 0.5) / n;
                target[k] = Util.Clamp((1 - Phi(mid / sigma)) * ca, 0, 0.999);
            }
            double qNext = 1;
            var alphas = new double[n + 1];
            for (int k = n; k >= 1; k--)
            {
                double q = 1 - target[k];
                alphas[k] = Util.Clamp(1 - q / qNext, 0, 1);
                qNext = q;
            }
            for (int k = 1; k <= n; k++)
            {
                if (alphas[k] <= 0.002) continue;
                var outer = new Rect(box.X - t[k], box.Y - t[k], box.Width + 2 * t[k], box.Height + 2 * t[k]);
                dc.DrawGeometry(Colors2.Brush(Colors2.Alpha(c, alphas[k])), null, Ring(outer, radius + t[k], box, radius));
            }
        }
    }

    // 角丸の光る枠を描く部品。Paint に描き方を渡す
    public sealed class PaintedLayer : FrameworkElement
    {
        public Action<DrawingContext, Size> Paint;
        public PaintedLayer() { IsHitTestVisible = false; SnapsToDevicePixels = true; }
        protected override void OnRender(DrawingContext dc)
        {
            if (Paint != null && ActualWidth > 0 && ActualHeight > 0) Paint(dc, new Size(ActualWidth, ActualHeight));
        }
    }

    // ================================================================ 入力部品の見た目（暗い配色）
    public static class Styles
    {
#if TESTFONT
        public const string Font = "Segoe UI, Yu Gothic UI, Meiryo UI, Meiryo, Noto Sans CJK JP"; // 試験用（Windows 以外で日本語を表示）
#else
        public const string Font = "Segoe UI, Yu Gothic UI, Meiryo UI, Meiryo";
#endif

        public static void Install(Application app)
        {
            app.Resources["AccentBrush"] = new SolidColorBrush(Colors2.Parse(AppConfig.DefaultAccent));
            app.Resources["AccentSoftBrush"] = new SolidColorBrush(Colors2.Alpha(Colors2.Parse(AppConfig.DefaultAccent), 0.12));
            try
            {
                var rd = (ResourceDictionary)XamlReader.Parse(Xaml);
                app.Resources.MergedDictionaries.Add(rd);
            }
            catch (Exception e)
            {
                Util.Log("見た目の読み込みに失敗: " + e);
            }
        }

        public static void SetAccent(Application app, Color accent)
        {
            app.Resources["AccentBrush"] = new SolidColorBrush(accent);
            app.Resources["AccentSoftBrush"] = new SolidColorBrush(Colors2.Alpha(accent, 0.12));
        }

        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='#e4e6ec'/>
    <Setter Property='Background' Value='#232a3a'/>
    <Setter Property='BorderBrush' Value='#2f3749'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='14,8'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' SnapsToDevicePixels='True'>
            <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='Bd' Property='Background' Value='#2b3346'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Primary' TargetType='Button'>
    <Setter Property='Foreground' Value='White'/>
    <Setter Property='Padding' Value='16,8'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='Bd' Background='{DynamicResource AccentBrush}' CornerRadius='8' SnapsToDevicePixels='True'>
            <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='Bd' Property='Opacity' Value='0.88'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='TextBox'>
    <Setter Property='Foreground' Value='#e4e6ec'/>
    <Setter Property='Background' Value='#0f121a'/>
    <Setter Property='BorderBrush' Value='#2a3142'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Padding' Value='7,7'/>
    <Setter Property='CaretBrush' Value='#e4e6ec'/>
    <Setter Property='SelectionBrush' Value='{DynamicResource AccentBrush}'/>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' SnapsToDevicePixels='True'>
            <Grid>
              <TextBlock x:Name='Ph' Text='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' Foreground='#4a5062' Margin='{TemplateBinding Padding}'
                         Padding='2,0,0,0' VerticalAlignment='Center' IsHitTestVisible='False' Visibility='Collapsed'
                         TextTrimming='CharacterEllipsis'/>
              <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center' Focusable='False'
                            HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='Text' Value=''>
              <Setter TargetName='Ph' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='#e4e6ec'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border x:Name='Bd' Background='Transparent' CornerRadius='6' Padding='10,7'>
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'>
              <Setter TargetName='Bd' Property='Background' Value='#2b3346'/>
            </Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter Property='Foreground' Value='{DynamicResource AccentBrush}'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='#e4e6ec'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Height' Value='38'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='MaxDropDownHeight' Value='320'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton Focusable='False' ClickMode='Press'
                          IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border x:Name='Bd' Background='#0f121a' BorderBrush='#2a3142' BorderThickness='1' CornerRadius='8' SnapsToDevicePixels='True'>
                    <Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,13,0' Data='M0,0 L4.5,4.5 L9,0'
                          Stroke='#8b90a0' StrokeThickness='1.6'/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsChecked' Value='True'>
                      <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter IsHitTestVisible='False' Margin='11,0,32,0' VerticalAlignment='Center'
                              Content='{TemplateBinding SelectionBoxItem}'
                              ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/>
            <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='None'
                   IsOpen='{TemplateBinding IsDropDownOpen}'>
              <Border Background='#1a1e27' BorderBrush='#2a3142' BorderThickness='1' CornerRadius='8' Padding='4' Margin='0,4,0,0'
                      MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'
                      MaxHeight='{TemplateBinding MaxDropDownHeight}'>
                <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
                  <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='SliderFill' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RepeatButton'>
          <Grid Background='Transparent'>
            <Border Height='4' CornerRadius='2' Background='{DynamicResource AccentBrush}' VerticalAlignment='Center'/>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='SliderRest' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RepeatButton'>
          <Grid Background='Transparent'>
            <Border Height='4' CornerRadius='2' Background='#2f3749' VerticalAlignment='Center'/>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='Slider'>
    <Setter Property='IsMoveToPointEnabled' Value='True'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Height' Value='26'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Slider'>
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Style='{StaticResource SliderFill}' Command='Slider.DecreaseLarge'/>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Style='{StaticResource SliderRest}' Command='Slider.IncreaseLarge'/>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Ellipse Width='16' Height='16' Fill='{DynamicResource AccentBrush}' Stroke='#0f121a' StrokeThickness='2'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#e4e6ec'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='Auto'/>
              <ColumnDefinition Width='*'/>
            </Grid.ColumnDefinitions>
            <Border x:Name='Box' Width='18' Height='18' CornerRadius='4' BorderThickness='1.5' BorderBrush='#3a4256' Background='#0f121a' VerticalAlignment='Top' Margin='0,1,0,0'>
              <Path x:Name='Mark' Data='M3.5,8.5 L7,12 L13.5,4.5' Stroke='White' StrokeThickness='2' Visibility='Collapsed' Margin='-0.5,-0.5,0,0'/>
            </Border>
            <ContentPresenter Grid.Column='1' Margin='10,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='False'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Box' Property='Background' Value='{DynamicResource AccentBrush}'/>
              <Setter TargetName='Box' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
              <Setter TargetName='Mark' Property='Visibility' Value='Visible'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/>
    <Setter Property='MinWidth' Value='10'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border CornerRadius='4' Background='#2f3749' Margin='2'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ToolTip'>
    <Setter Property='Foreground' Value='#e4e6ec'/>
    <Setter Property='Background' Value='#1f232c'/>
    <Setter Property='BorderBrush' Value='#2a3142'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Padding' Value='8,5'/>
  </Style>
</ResourceDictionary>";
    }
}
