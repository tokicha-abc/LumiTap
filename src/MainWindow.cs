// メインウィンドウ：ボタン盤・下部バー・枠の光・リサイズ・ドラッグ＆ドロップ
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LumiTap
{
    public sealed partial class MainWindow : Window
    {
        static AppConfig C { get { return App.Config; } }
        public const double BarH = 56;

        readonly bool windowed;
        IntPtr hwnd;
        double scale = 1;
        bool placing;
        Look look = new Look();

        readonly Grid frame = new Grid();
        readonly Border bgLayer = new Border();
        readonly Rectangle winGlow = new Rectangle { IsHitTestVisible = false };
        readonly Grid deckHost = new Grid();
        readonly DeckPanel deck = new DeckPanel();
        readonly Grid bar = new Grid { Height = BarH, VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent };
        readonly StackPanel pagesPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        readonly Brand brand = new Brand();
        readonly Grid barRight = new Grid { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        readonly StackPanel barButtons = new StackPanel { Orientation = Orientation.Horizontal };
        readonly Border reveal = new Border { Background = Brushes.Transparent, Margin = new Thickness(-6), Cursor = Cursors.Hand, ToolTip = "メニューを表示" };
        readonly TextBlock editHint = new TextBlock { Text = "編集モード：タップで編集・ドラッグで入れ替え・ファイルをドロップで追加", FontSize = 13, Foreground = Ui.MutedBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        BarButton btnEdit, btnSettings, btnFull, btnHide;
        readonly Border edgeLine = new Border { IsHitTestVisible = false };
        readonly Illumination illum = new Illumination();
        readonly Grid edges = new Grid();
        readonly Border toast = new Border();
        readonly TextBlock toastText = new TextBlock { FontSize = 14, Foreground = Ui.TextBrush, TextWrapping = TextWrapping.Wrap };
        readonly Grid overlay = new Grid { Visibility = Visibility.Collapsed };
        public readonly DialogHost Dialogs;

        int PageIndex { get { return App.State.PageIndex; } set { App.State.PageIndex = value; } }
        bool Editing { get { return App.State.Editing; } set { App.State.Editing = value; } }
        PageDef CurrentPage { get { if (PageIndex >= C.Pages.Count) PageIndex = 0; return C.Pages[PageIndex]; } }

        public MainWindow(bool windowed, bool transparent)
        {
            this.windowed = windowed;
            Title = "LumiTap";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = transparent;
            Background = transparent ? Brushes.Transparent : Colors2.Brush(Colors2.Parse(C.Background));
            ShowInTaskbar = C.ShowInTaskbar;
            Topmost = C.AlwaysOnTop;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = 1000; Height = 640; Left = -32000; Top = -32000;
            FontFamily = new FontFamily(Styles.Font);
            Foreground = Ui.TextBrush;
            Stylus.SetIsPressAndHoldEnabled(this, false);
            Stylus.SetIsFlicksEnabled(this, false);
            Stylus.SetIsTapFeedbackEnabled(this, false);
            try { Icon = App.WindowIcon; } catch { }
            // 小さい文字をくっきり表示（.NET のバージョンで定義場所が違うので名前で探す）
            try
            {
                var to = typeof(Window).Assembly.GetType("System.Windows.Media.TextOptions");
                var dp = to == null ? null : to.GetField("TextFormattingModeProperty").GetValue(null) as DependencyProperty;
                if (dp != null) SetValue(dp, Enum.Parse(dp.PropertyType, "Display"));
            }
            catch { }

            Dialogs = new DialogHost(overlay);
            Build();

            SourceInitialized += (s, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                UpdateScale();
                Place();
            };
            Loaded += (s, e) => { Render(); brand.Start(); };
            Closed += (s, e) => { brand.Stop(); illum.Suspend(); };
            // 隠している間はアニメーションを止める（CPU を使わない）
            IsVisibleChanged += (s, e) =>
            {
                if (!IsVisible) illum.Suspend();
                else if (IsLoaded) Render();
            };
            SizeChanged += (s, e) => { UpdateScale(); UpdateClip(); UpdateGlowMask(); OnUserBoundsChange(); };
            LocationChanged += (s, e) => { UpdateScale(); OnUserBoundsChange(); };
            PreviewKeyDown += OnKey;
            brand.Paused = () => !IsVisible || !C.ShowBrand || brand.Opacity == 0;
        }

        // ================================================================ 組み立て

        void Build()
        {
            Content = frame;
            frame.Children.Add(bgLayer);
            frame.Children.Add(winGlow);

            deckHost.Children.Add(deck);
            frame.Children.Add(deckHost);

            // 下部バー
            bar.Children.Add(pagesPanel);
            bar.Children.Add(brand);
            btnEdit = new BarButton("✎", "編集モード", () => SetEditing(!Editing));
            btnSettings = new BarButton("⚙", "設定", () => OpenSettings());
            btnFull = new BarButton("⛶", "全画面 / ウィンドウ切り替え（F11）", () => App.Instance.SetFullscreen(!C.Fullscreen));
            btnHide = new BarButton("–", "隠す（トレイから再表示）", () => { App.Instance.SaveNow(); App.Instance.HideWindow(); });
            barButtons.Children.Add(editHint);
            barButtons.Children.Add(btnEdit);
            barButtons.Children.Add(btnSettings);
            barButtons.Children.Add(btnFull);
            barButtons.Children.Add(btnHide);
            barRight.Children.Add(barButtons);
            barRight.Children.Add(reveal);
            bar.Children.Add(barRight);
            frame.Children.Add(bar);
            barButtons.SizeChanged += (s, e) => UpdateBrand();
            pagesPanel.SizeChanged += (s, e) => UpdateBrand();
            WireBar();

            frame.Children.Add(edgeLine);
            frame.Children.Add(illum);

            BuildEdges();
            frame.Children.Add(edges);

            // トースト
            toast.Child = toastText;
            toast.Background = Colors2.Brush("#1f232c");
            toast.CornerRadius = new CornerRadius(12);
            toast.Padding = new Thickness(20, 12, 20, 12);
            toast.HorizontalAlignment = HorizontalAlignment.Center;
            toast.VerticalAlignment = VerticalAlignment.Bottom;
            toast.Margin = new Thickness(0, 0, 0, BarH + 16);
            toast.IsHitTestVisible = false;
            toast.Opacity = 0;
            toast.RenderTransform = new TranslateTransform(0, 20);
            toast.Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 8, BlurRadius = 30, Opacity = 0.5, Direction = 270 };
            frame.Children.Add(toast);

            frame.Children.Add(overlay);

            // 下へのタッチ・クリック
            deck.Background = Brushes.Transparent;
            WireDeckInput();
            AllowDrop = true;
        }

        // ================================================================ 描画

        void UpdateScale()
        {
            var src = PresentationSource.FromVisual(this);
            double s = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1;
            if (Math.Abs(s - scale) > 0.001)
            {
                scale = s;
                if (IsLoaded) Render();
            }
        }

        // 物理ピクセルちょうどの太さ（150% で 1px が 1.5 ピクセルになって線の濃さがばらつかないように）
        double Snap(double dip) { return Math.Max(1, Math.Round(dip * scale)) / scale; }

        double WinRadius { get { return windowed ? C.WindowRadius : 0; } }

        bool renderQueued;
        public void RenderSoon()
        {
            if (renderQueued) return;
            renderQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { renderQueued = false; Render(); }));
        }

        public void Render()
        {
            var c = C;
            if (PageIndex >= c.Pages.Count) PageIndex = 0;
            var accent = Colors2.Parse(c.AccentColor);
            Styles.SetAccent(Application.Current, accent);
            var bgc = Colors2.Parse(c.Background, Colors2.Parse(AppConfig.DefaultBackground));
            // 背景の不透明度。0% でもごくわずかに色を残し、ボタンの間をクリックしても下のウィンドウに抜けないようにする
            double op = AllowsTransparency ? Math.Max(c.BackgroundOpacity / 100.0, 2 / 255.0) : 1;
            bgLayer.Background = Colors2.Brush(Colors2.Alpha(bgc, op));
            if (!AllowsTransparency) Background = bgLayer.Background;

            double r = WinRadius;
            // ウィンドウの枠の線（いちばん外側）
            var line = Colors2.AccentMix(accent, c.LineWindow, 0.5);
            // ウェーブのときは、線とグラデーションをウェーブ側で描く
            bool wave = windowed && c.IllumMode == "wave";
            edgeLine.Visibility = windowed && line.HasValue && !wave ? Visibility.Visible : Visibility.Collapsed;
            if (line.HasValue) edgeLine.BorderBrush = Colors2.Brush(line.Value);
            edgeLine.BorderThickness = new Thickness(Snap(1));
            edgeLine.CornerRadius = new CornerRadius(r);
            // 縁のグラデーション：線より少し控えめな濃さで、指定の幅だけ内側へ薄れていく
            var glow = c.GlowWindow > 0 ? Colors2.AccentMix(accent, Math.Round(c.LineWindow * 0.9), 0.5) : null;
            winGlow.Visibility = windowed && glow.HasValue && !wave ? Visibility.Visible : Visibility.Collapsed;
            if (glow.HasValue) winGlow.Fill = Colors2.Brush(glow.Value);
            UpdateGlowMask();
            UpdateClip();
            illum.Apply(c, accent, r, windowed, Snap(2));

            // ボタンの見た目
            double t = c.LineTile;
            look = new Look
            {
                Accent = accent,
                Neon = Colors2.AccentMix(accent, t, 0.5),
                NeonGlow = Colors2.AccentMix(accent, Math.Round(t * 0.55), 0.7),
                NeonGlowIn = Colors2.AccentMix(accent, Math.Round(t * 0.3), 0.7),
                NeonGlowStrong = t > 0 ? Colors2.AccentMix(accent, Math.Min(100, Math.Round(t * 0.9) + 10), 0.7) : null,
                NeonCore = t > 0 ? (Color?)Colors2.Mix(accent, 0.65, Colors.White) : null,
                NeonW = Snap(2),
                RingW = Snap(2),
                EdgeW = Snap(1),
                Radius = c.TileRadius,
                IconRadius = c.IconRadius,
                IconAspect = c.IconAspect,
                ShowLabels = c.ShowLabels,
                Editing = Editing,
                Config = c,
            };

            // 外側の余白。ウィンドウ表示時は角丸にボタンが食い込まないよう角丸の半分以上にする
            double pad = c.Padding;
            if (windowed) pad = Math.Max(pad, Math.Ceiling(r / 2));
            deckHost.Margin = new Thickness(pad, pad, pad, BarH);
            deck.Columns = c.Columns;
            deck.Rows = c.Rows;
            deck.Gap = c.Gap;
            deck.Square = c.SquareTiles;

            var p = CurrentPage;
            c.EnsureSlots(p);
            deck.Children.Clear();
            for (int i = 0; i < c.SlotCount; i++) deck.Children.Add(CreateTile(p.Buttons[i], i));
            deck.InvalidateMeasure();

            bar.Margin = new Thickness(pad, 0, pad, 0);
            RenderTabs();
            brand.SetAccent(accent);
            UpdateBrand();
            editHint.Visibility = Editing ? Visibility.Visible : Visibility.Collapsed;
            btnEdit.SetActive(Editing);
            edges.Visibility = windowed && !c.LockWindow ? Visibility.Visible : Visibility.Collapsed;
            UpdateBarVisibility(false);
            if (ShowInTaskbar != c.ShowInTaskbar) ShowInTaskbar = c.ShowInTaskbar;
            if (Topmost != c.AlwaysOnTop) Topmost = c.AlwaysOnTop;
        }

        void UpdateClip()
        {
            double r = WinRadius;
            if (windowed && r > 0 && ActualWidth > 0)
                frame.Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), r, r);
            else frame.Clip = null;
            if (IsLoaded) UpdateBrand();
        }

        // 幅が狭いとき・ページタブや右下のアイコンと重なるときはアプリ名を隠す
        void UpdateBrand()
        {
            double half = bar.ActualWidth / 2;
            double room = half - 60;
            bool fits = ActualWidth >= 520 && pagesPanel.ActualWidth < room && barButtons.ActualWidth < room;
            brand.Visibility = C.ShowBrand ? Visibility.Visible : Visibility.Collapsed;
            brand.Opacity = fits ? 1 : 0;
        }

        string glowSig;
        void UpdateGlowMask()
        {
            if (!windowed || winGlow.Visibility != Visibility.Visible || ActualWidth <= 0) return;
            double g = C.GlowWindow;
            var sig = ActualWidth + "x" + ActualHeight + "|" + WinRadius + "|" + g;
            if (sig == glowSig) return;
            glowSig = sig;
            winGlow.OpacityMask = Masks.Frame(new Size(ActualWidth, ActualHeight), WinRadius, new[] { g, g / 4, 1.0 });
        }

        void RenderTabs()
        {
            pagesPanel.Children.Clear();
            if (C.Pages.Count < 2 && !Editing) return;
            pagesPanel.Margin = new Thickness(-8, 0, 0, 0);
            for (int i = 0; i < C.Pages.Count; i++)
            {
                int idx = i;
                var pg = C.Pages[i];
                bool active = i == PageIndex;
                // 名前の代わりに、蛍光色の記号で示す（今のページは点灯、ほかは控えめ）
                var g = new Grid { Cursor = Cursors.Hand, Background = Brushes.Transparent, Width = 36, Height = 44, AllowDrop = true, ToolTip = PageLook.NameOf(i) };
                var sym = new PageSymbol
                {
                    Width = 16, Height = 16,
                    Kind = PageLook.KindOf(C, i),
                    Color = PageLook.ColorOf(C, i),
                    Lit = active,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                g.Children.Add(sym);
                if (!active)
                {
                    g.MouseEnter += (s, e) => sym.Opacity = 0.75;
                    g.MouseLeave += (s, e) => sym.Opacity = 0.42;
                }
                g.MouseLeftButtonUp += (s, e) => GoToPage(idx);
                g.TouchUp += (s, e) => { e.Handled = true; GoToPage(idx); };
                g.MouseLeftButtonDown += (s, e) => e.Handled = true; // バーのドラッグ移動にしない
                g.TouchDown += (s, e) => e.Handled = true;
                // ボタンをページタブにドラッグすると、そのページへ移動
                g.DragOver += (s, e) =>
                {
                    e.Effects = dragFrom.HasValue && idx != PageIndex ? DragDropEffects.Move : DragDropEffects.None;
                    e.Handled = true;
                };
                g.Drop += (s, e) =>
                {
                    e.Handled = true;
                    if (!dragFrom.HasValue || idx == PageIndex) return;
                    var src = CurrentPage;
                    var dst = C.Pages[idx];
                    C.EnsureSlots(dst);
                    int empty = -1;
                    for (int k = 0; k < C.SlotCount; k++) if (dst.Buttons[k] == null) { empty = k; break; }
                    if (empty < 0) { Toast("移動先のページに空きがありません", true); return; }
                    dst.Buttons[empty] = src.Buttons[dragFrom.Value];
                    src.Buttons[dragFrom.Value] = null;
                    dragFrom = null;
                    App.Instance.Save();
                    RenderSoon();
                    Toast(PageLook.NameOf(idx) + " へ移動しました");
                };
                pagesPanel.Children.Add(g);
            }
        }

        public void GoToPage(int i)
        {
            if (i < 0 || i >= C.Pages.Count) return;
            PageIndex = i;
            Render();
        }

        public void SetEditing(bool on)
        {
            Editing = on;
            Render();
            if (on) Toast("編集モード：ボタンをタップで編集");
        }

        // ================================================================ 下部バー

        sealed class BarButton : Border
        {
            readonly TextBlock glyph;
            bool active;
            public BarButton(string text, string tip, Action onClick)
            {
                Width = 44; Height = 44;
                CornerRadius = new CornerRadius(12);
                Background = Brushes.Transparent;
                Cursor = Cursors.Hand;
                ToolTip = tip;
                Margin = new Thickness(4, 0, 0, 0);
                glyph = new TextBlock { Text = text, FontSize = 20, FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI"), Foreground = Ui.MutedBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Child = glyph;
                MouseEnter += (s, e) => { if (!active) { Background = new SolidColorBrush(Color.FromArgb(10, 255, 255, 255)); glyph.Foreground = Ui.TextBrush; } };
                MouseLeave += (s, e) => { if (!active) { Background = Brushes.Transparent; glyph.Foreground = Ui.MutedBrush; } };
                MouseLeftButtonDown += (s, e) => e.Handled = true;
                MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
                TouchDown += (s, e) => e.Handled = true;
                TouchUp += (s, e) => { e.Handled = true; onClick(); };
            }
            public void SetActive(bool on)
            {
                active = on;
                if (on)
                {
                    Background = Brushes.Transparent;
                    glyph.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                    SetResourceReference(BorderBrushProperty, "AccentBrush");
                    BorderThickness = new Thickness(1);
                }
                else
                {
                    glyph.Foreground = IsMouseOver ? Ui.TextBrush : Ui.MutedBrush;
                    BorderThickness = new Thickness(0);
                }
            }
        }

        bool barShown;
        DispatcherTimer barTimer;
        void ShowBar(int ms = 4000)
        {
            barShown = true;
            UpdateBarVisibility(true);
            if (barTimer != null) barTimer.Stop();
            barTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            barTimer.Tick += (s, e) => { barTimer.Stop(); barShown = false; UpdateBarVisibility(true); };
            barTimer.Start();
        }

        void UpdateBarVisibility(bool animate)
        {
            bool vis = Editing || barShown;
            double to = vis ? 1 : 0;
            if (animate) barButtons.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(250)));
            else { barButtons.BeginAnimation(OpacityProperty, null); barButtons.Opacity = to; }
            // 隠れている間は透明な受け皿で最初の操作を受け止め、見えないボタンを誤って押さないようにする
            reveal.Visibility = vis ? Visibility.Collapsed : Visibility.Visible;
        }

        void WireBar()
        {
            reveal.MouseEnter += (s, e) => { if (e.StylusDevice == null) ShowBar(); };
            reveal.MouseLeftButtonDown += (s, e) => { e.Handled = true; ShowBar(); };
            reveal.TouchDown += (s, e) => { e.Handled = true; ShowBar(); };
            barRight.MouseEnter += (s, e) => { if (barShown && barTimer != null) barTimer.Stop(); };
            barRight.MouseLeave += (s, e) => { if (barShown) ShowBar(1500); };
            barButtons.PreviewMouseLeftButtonUp += (s, e) => { if (barShown) ShowBar(); };
            barButtons.PreviewTouchUp += (s, e) => { if (barShown) ShowBar(); };
            // バーの空いている所をつかむとウィンドウを移動
            bar.MouseLeftButtonDown += (s, e) =>
            {
                if (!windowed || C.LockWindow || e.Handled) return;
                try { DragMove(); } catch { }
                SaveBoundsNow();
            };
        }

        // ================================================================ トースト

        DispatcherTimer toastTimer;
        public void Toast(string msg, bool error = false)
        {
            toastText.Text = msg;
            toast.Background = Colors2.Brush(error ? "#4a1f25" : "#1f232c");
            toast.MaxWidth = Math.Max(200, ActualWidth * 0.8);
            var tt = (TranslateTransform)toast.RenderTransform;
            toast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)));
            if (toastTimer != null) toastTimer.Stop();
            toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(error ? 4000 : 1800) };
            toastTimer.Tick += (s, e) =>
            {
                toastTimer.Stop();
                toast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)));
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(20, TimeSpan.FromMilliseconds(200)));
            };
            toastTimer.Start();
        }

        // ================================================================ ボタン

        Tile CreateTile(ButtonDef btn, int index)
        {
            var t = new Tile(btn, index, look);
            t.DragEnter += TileDragOver;
            t.DragOver += TileDragOver;
            t.DragLeave += (s, e) => ((Tile)s).SetDropTarget(false);
            t.Drop += TileDrop;
            return t;
        }

        static Tile TileFrom(object src)
        {
            var d = src as DependencyObject;
            while (d != null && !(d is Tile))
                d = (d is Visual || d is System.Windows.Media.Media3D.Visual3D) ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d as Tile;
        }

        Tile TileAtPoint(Point pInWindow)
        {
            var pt = TranslatePoint(pInWindow, deck);
            var hit = VisualTreeHelper.HitTest(deck, pt);
            return hit == null ? null : TileFrom(hit.VisualHit);
        }

        // ---- 押す・離す・スワイプ（マウスとタッチを同じ流れで扱う）
        Point downPos;
        Tile downTile;
        bool tracking, swipeOk, dragging;
        int? dragFrom;

        void WireDeckInput()
        {
            deck.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (FromTouch()) return;
                PointerDown(e.GetPosition(this), TileFrom(e.OriginalSource));
            };
            deck.PreviewMouseMove += (s, e) =>
            {
                if (FromTouch() || !tracking) return;
                if (e.LeftButton != MouseButtonState.Pressed) { tracking = false; if (downTile != null) downTile.SetPressed(false); return; }
                var pos = e.GetPosition(this);
                PointerMove(pos, TileAtPoint(pos));
                // 編集モード中：ドラッグで入れ替え
                if (Editing && downTile != null && downTile.Btn != null && !dragging && (pos - downPos).Length > 6)
                    StartTileDrag(downTile);
            };
            deck.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (FromTouch()) return;
                var pos = e.GetPosition(this);
                PointerUp(pos, TileAtPoint(pos));
            };
            deck.MouseLeave += (s, e) => { if (downTile != null) downTile.SetPressed(false); };

            deck.PreviewTouchDown += (s, e) =>
            {
                lastTouch = Environment.TickCount;
                deck.CaptureTouch(e.TouchDevice);
                var pos = e.GetTouchPoint(this).Position;
                PointerDown(pos, TileAtPoint(pos));
                e.Handled = true;
            };
            deck.PreviewTouchMove += (s, e) =>
            {
                if (!tracking) return;
                var pos = e.GetTouchPoint(this).Position;
                PointerMove(pos, TileAtPoint(pos));
                e.Handled = true;
            };
            deck.PreviewTouchUp += (s, e) =>
            {
                lastTouch = Environment.TickCount;
                var pos = e.GetTouchPoint(this).Position;
                deck.ReleaseTouchCapture(e.TouchDevice);
                PointerUp(pos, TileAtPoint(pos));
                e.Handled = true;
            };
        }

        int lastTouch = Environment.TickCount - 100000;
        // タッチ操作の直後に届くマウスの操作は二重になるので無視する
        bool FromTouch() { return unchecked(Environment.TickCount - lastTouch) < 700; }

        void PointerDown(Point pos, Tile tile)
        {
            tracking = true;
            downPos = pos;
            downTile = tile;
            swipeOk = !Editing && C.Pages.Count > 1;
            if (tile != null && (tile.Btn != null || Editing)) tile.SetPressed(true);
        }

        void PointerMove(Point pos, Tile over)
        {
            if (downTile != null && over != downTile) downTile.SetPressed(false);
        }

        void PointerUp(Point pos, Tile over)
        {
            if (!tracking) return;
            tracking = false;
            var t = downTile;
            downTile = null;
            if (t != null) t.SetPressed(false);
            double dx = pos.X - downPos.X, dy = pos.Y - downPos.Y;
            if (swipeOk && Math.Abs(dx) > 120 && Math.Abs(dx) > Math.Abs(dy) * 1.5)
            {
                int n = C.Pages.Count;
                GoToPage((PageIndex + (dx < 0 ? 1 : -1) + n) % n);
                return;
            }
            if (t != null && over == t && !dragging) Click(t);
        }

        void Click(Tile t)
        {
            if (Dialogs.IsOpen) return;
            if (Editing) OpenEditor(t.Index);
            else if (t.Btn != null) Run(t);
        }

        readonly HashSet<string> busy = new HashSet<string>();
        void Run(Tile t)
        {
            var btn = t.Btn;
            if (btn.Type == "page")
            {
                int i = C.Pages.FindIndex(p => p.Id == btn.Target);
                if (i < 0) Toast("移動先のページが見つかりません", true);
                else GoToPage(i);
                return;
            }
            if (btn.Type != "action") // 音量などは続けて押せるように
            {
                if (busy.Contains(btn.Id)) return; // 連打防止
                busy.Add(btn.Id);
                Ui.Later(700, () => busy.Remove(btn.Id));
            }
            var err = Shell.Launch(btn);
            t.Flash(err == null);
            if (err != null) Toast("起動できませんでした：" + err, true);
        }

        void StartTileDrag(Tile t)
        {
            dragging = true;
            tracking = false;
            t.SetPressed(false);
            t.SetDragging(true);
            dragFrom = t.Index;
            try { DragDrop.DoDragDrop(t, new DataObject("LumiTap.Tile", t.Index), DragDropEffects.Move); }
            catch { }
            t.SetDragging(false);
            dragFrom = null;
            dragging = false;
            downTile = null;
        }

        void TileDragOver(object sender, DragEventArgs e)
        {
            var t = (Tile)sender;
            bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
            bool tile = e.Data.GetDataPresent("LumiTap.Tile") && dragFrom.HasValue && dragFrom.Value != t.Index;
            e.Effects = files ? DragDropEffects.Copy : tile ? DragDropEffects.Move : DragDropEffects.None;
            t.SetDropTarget(files || tile);
            e.Handled = true;
        }

        async void TileDrop(object sender, DragEventArgs e)
        {
            var t = (Tile)sender;
            t.SetDropTarget(false);
            e.Handled = true;
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) await AddFiles(t.Index, files);
                return;
            }
            if (e.Data.GetDataPresent("LumiTap.Tile") && dragFrom.HasValue && dragFrom.Value != t.Index)
            {
                var b = CurrentPage.Buttons;
                int a = dragFrom.Value;
                var tmp = b[a]; b[a] = b[t.Index]; b[t.Index] = tmp;
                dragFrom = null;
                App.Instance.Save();
                RenderSoon();
            }
        }

        // ================================================================ ファイルのドロップ

        static ButtonDef ButtonFromPath(string p)
        {
            var info = Shell.Describe(p);
            var icon = info.Type == "url" ? null : Shell.IconFor(info.IconSource ?? info.Target);
            return new ButtonDef
            {
                Type = info.Type,
                Label = info.Label,
                Target = info.Target,
                Args = info.Args ?? "",
                Cwd = info.Cwd ?? "",
                Icon = icon,
            };
        }

        async Task AddFiles(int startIndex, string[] files)
        {
            var p = CurrentPage;
            C.EnsureSlots(p);
            int placed = 0, slot = startIndex;
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f)) continue;
                if (placed == 0 && p.Buttons[slot] != null)
                {
                    if (!await Dialogs.Confirm("「" + p.Buttons[slot].Label + "」を置き換えますか？", "置き換える")) return;
                }
                else if (placed > 0)
                {
                    // 2個目以降は次の空きスロットへ
                    while (slot < C.SlotCount && p.Buttons[slot] != null) slot++;
                    if (slot >= C.SlotCount) { Toast("空きスロットが足りません", true); break; }
                }
                p.Buttons[slot] = ButtonFromPath(f);
                placed++;
                slot++;
            }
            if (placed > 0)
            {
                App.Instance.Save();
                Render();
                Toast(placed + " 件追加しました");
            }
        }

        // ================================================================ キー操作

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F11) { e.Handled = true; App.Instance.SetFullscreen(!C.Fullscreen); return; }
            if (Dialogs.IsOpen)
            {
                if (e.Key == Key.Escape && !InOpenDropDown(e.OriginalSource as DependencyObject)) { e.Handled = true; Dialogs.EscapeTop(); }
                return;
            }
            if (e.Key == Key.Escape && Editing) { SetEditing(false); e.Handled = true; }
            if (e.Key == Key.Right) { GoToPage(Math.Min(PageIndex + 1, C.Pages.Count - 1)); e.Handled = true; }
            if (e.Key == Key.Left) { GoToPage(Math.Max(PageIndex - 1, 0)); e.Handled = true; }
        }

        // 開いているドロップダウンの中の操作か
        static bool InOpenDropDown(DependencyObject d)
        {
            var item = d as ComboBoxItem;
            if (item != null) d = ItemsControl.ItemsControlFromItemContainer(item);
            var cb = d as ComboBox;
            return cb != null && cb.IsDropDownOpen;
        }

        // ================================================================ ウィンドウの位置と大きさ

        public MonitorInfo Monitor { get { return App.PickMonitor(); } }

        static PxRect CenterIn(PxRect area, double w, double h, double s)
        {
            int ww = (int)Math.Round(Math.Max(240 * s, Math.Min(w, area.W)));
            int hh = (int)Math.Round(Math.Max(160 * s, Math.Min(h, area.H)));
            return new PxRect(area.X + (area.W - ww) / 2, area.Y + (area.H - hh) / 2, ww, hh);
        }

        // 保存済みのウィンドウ位置が、表示先モニター上にあればそのまま使う
        static PxRect WindowRectFor(MonitorInfo m)
        {
            var b = C.WindowBoundsPx;
            if (b.HasValue)
            {
                var r = b.Value;
                double cx = r.X + r.W / 2.0, cy = r.Y + r.H / 2.0;
                if (m.Bounds.Contains(cx, cy)) return r;
                // 別のモニター：見た目の大きさ（DIP）を保って移す
                var old = Native.MonitorAt((int)cx, (int)cy);
                double k = old != null && old.Scale > 0 ? m.Scale / old.Scale : 1;
                return CenterIn(m.Work, r.W * k, r.H * k, m.Scale);
            }
            double w = (C.LegacyWidth > 0 ? C.LegacyWidth : 1000) * m.Scale;
            double h = (C.LegacyHeight > 0 ? C.LegacyHeight : 640) * m.Scale;
            return CenterIn(m.Work, w, h, m.Scale);
        }

        public void Place()
        {
            if (hwnd == IntPtr.Zero) return;
            var m = App.PickMonitor();
            if (m == null) return;
            placing = true;
            var r = windowed ? WindowRectFor(m) : m.Bounds;
            Native.SetBoundsPx(hwnd, r, C.AlwaysOnTop);
            // 拡大率の違うモニターへ移すと Windows が大きさを変えることがあるので、もう一度合わせる
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (hwnd == IntPtr.Zero) return;
                Native.SetBoundsPx(hwnd, r, C.AlwaysOnTop);
                Ui.Later(300, () => placing = false);
            }));
        }

        DispatcherTimer boundsTimer;
        void OnUserBoundsChange()
        {
            if (!windowed || placing || hwnd == IntPtr.Zero || !IsVisible) return;
            if (boundsTimer != null) boundsTimer.Stop();
            boundsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            boundsTimer.Tick += (s, e) => { boundsTimer.Stop(); SaveBoundsNow(); };
            boundsTimer.Start();
        }

        public void SaveBoundsNow()
        {
            if (!windowed || placing || hwnd == IntPtr.Zero) return;
            if (boundsTimer != null) boundsTimer.Stop();
            var r = Native.GetWindowRectPx(hwnd);
            if (r.W <= 0 || r.H <= 0) return;
            C.WindowBoundsPx = r;
            // 別のモニターへドラッグされたら、そのモニターを表示先として記憶
            var m = Native.MonitorOfWindow(hwnd);
            var cur = App.PickMonitor();
            if (m != null && cur != null && m.Key != cur.Key) C.DisplayKey = m.Key;
            App.Instance.SaveNow();
            App.Instance.RefreshTray();
            if (settingsSync != null) settingsSync();
        }

        public PxRect? CurrentBounds { get { return hwnd == IntPtr.Zero ? (PxRect?)null : Native.GetWindowRectPx(hwnd); } }
        public double Scale { get { return scale; } }

        public PxRect? SetWindowSize(string preset, double wDip, double hDip)
        {
            if (!windowed || hwnd == IntPtr.Zero) return null;
            var m = App.PickMonitor();
            var wa = m.Work;
            double s = m.Scale;
            var cur = Native.GetWindowRectPx(hwnd);
            PxRect b;
            switch (preset)
            {
                case "left": b = new PxRect(wa.X, wa.Y, wa.W / 2, wa.H); break;
                case "right": b = new PxRect(wa.X + (wa.W + 1) / 2, wa.Y, wa.W / 2, wa.H); break;
                case "top": b = new PxRect(wa.X, wa.Y, wa.W, wa.H / 2); break;
                case "bottom": b = new PxRect(wa.X, wa.Y + (wa.H + 1) / 2, wa.W, wa.H / 2); break;
                case "fill": b = wa; break;
                case "center": b = CenterIn(wa, cur.W, cur.H, s); break;
                default:
                    {
                        // 幅・高さ指定：中心を保ったままサイズ変更し、画面からはみ出さないよう調整
                        int w = (int)Math.Round(Math.Max(240 * s, Math.Min(wDip > 0 ? wDip * s : cur.W, wa.W)));
                        int h = (int)Math.Round(Math.Max(160 * s, Math.Min(hDip > 0 ? hDip * s : cur.H, wa.H)));
                        int x = (int)Math.Round(cur.X + (cur.W - w) / 2.0), y = (int)Math.Round(cur.Y + (cur.H - h) / 2.0);
                        x = Math.Min(Math.Max(x, wa.X), wa.Right - w);
                        y = Math.Min(Math.Max(y, wa.Y), wa.Bottom - h);
                        b = new PxRect(x, y, w, h);
                        break;
                    }
            }
            placing = true;
            Native.SetBoundsPx(hwnd, b, null);
            C.WindowBoundsPx = b;
            App.Instance.SaveNow();
            Ui.Later(300, () => placing = false);
            return b;
        }

        // ---- 端・角のハンドルをドラッグしてリサイズ（タッチでも操作できるように）
        sealed class Grip { public string Edge; public PxRect Start; public Native.POINT Cursor; }
        Grip grip;

        void BuildEdges()
        {
            const double E = 6, K = 14;
            Action<string, HorizontalAlignment, VerticalAlignment, double, double, Thickness, Cursor> add = (edge, ha, va, bw, bh, m, cur) =>
            {
                var b = new Border { Background = Brushes.Transparent, HorizontalAlignment = ha, VerticalAlignment = va, Margin = m, Cursor = cur };
                if (!double.IsNaN(bw)) b.Width = bw;
                if (!double.IsNaN(bh)) b.Height = bh;
                b.MouseLeftButtonDown += (s, e) =>
                {
                    if (!windowed || C.LockWindow || hwnd == IntPtr.Zero) return;
                    Native.POINT p;
                    Native.GetCursorPos(out p);
                    grip = new Grip { Edge = edge, Start = Native.GetWindowRectPx(hwnd), Cursor = p };
                    b.CaptureMouse();
                    e.Handled = true;
                };
                b.MouseMove += (s, e) =>
                {
                    if (grip == null || !b.IsMouseCaptured) return;
                    Native.POINT p;
                    Native.GetCursorPos(out p);
                    int dx = p.X - grip.Cursor.X, dy = p.Y - grip.Cursor.Y;
                    var st = grip.Start;
                    int minW = (int)Math.Round(240 * scale), minH = (int)Math.Round(160 * scale);
                    int x = st.X, y = st.Y, w = st.W, h = st.H;
                    if (grip.Edge.Contains("e")) w = Math.Max(minW, st.W + dx);
                    if (grip.Edge.Contains("s")) h = Math.Max(minH, st.H + dy);
                    if (grip.Edge.Contains("w")) { w = Math.Max(minW, st.W - dx); x = st.X + st.W - w; }
                    if (grip.Edge.Contains("n")) { h = Math.Max(minH, st.H - dy); y = st.Y + st.H - h; }
                    Native.SetBoundsPx(hwnd, new PxRect(x, y, w, h), null);
                };
                MouseButtonEventHandler end = (s, e) =>
                {
                    if (grip == null) return;
                    grip = null;
                    b.ReleaseMouseCapture();
                    SaveBoundsNow();
                };
                b.MouseLeftButtonUp += end;
                b.LostMouseCapture += (s, e) => { if (grip != null) { grip = null; SaveBoundsNow(); } };
                edges.Children.Add(b);
            };
            var S = HorizontalAlignment.Stretch; var L = HorizontalAlignment.Left; var R = HorizontalAlignment.Right;
            var T = VerticalAlignment.Top; var B = VerticalAlignment.Bottom; var V = VerticalAlignment.Stretch;
            add("n", S, T, double.NaN, E, new Thickness(K, 0, K, 0), Cursors.SizeNS);
            add("s", S, B, double.NaN, E, new Thickness(K, 0, K, 0), Cursors.SizeNS);
            add("e", R, V, E, double.NaN, new Thickness(0, K, 0, K), Cursors.SizeWE);
            add("w", L, V, E, double.NaN, new Thickness(0, K, 0, K), Cursors.SizeWE);
            add("nw", L, T, K, K, new Thickness(0), Cursors.SizeNWSE);
            add("se", R, B, K, K, new Thickness(0), Cursors.SizeNWSE);
            add("ne", R, T, K, K, new Thickness(0), Cursors.SizeNESW);
            add("sw", L, B, K, K, new Thickness(0), Cursors.SizeNESW);
        }
    }
}
