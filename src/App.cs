// 起動・常駐（タスクトレイ）・ウィンドウの表示/非表示・二重起動の防止
using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace LumiTap
{
    public sealed class UiState
    {
        public int PageIndex;
        public bool Editing;
    }

    public sealed class App : Application
    {
        public static App Instance;
        public static AppConfig Config;
        public static readonly UiState State = new UiState();
        public static ImageSource WindowIcon;

        MainWindow win;
        Forms.NotifyIcon tray;
        DispatcherTimer saveTimer;
        static Mutex mutex;
        static EventWaitHandle showEvent;

        [STAThread]
        public static void Main()
        {
            bool created;
            mutex = new Mutex(true, "Local\\LumiTap.SingleInstance", out created);
            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\LumiTap.Show");
            if (!created)
            {
                // すでに起動中 → そちらのウィンドウを表示して終了
                showEvent.Set();
                return;
            }
            var app = new App();
            app.Run();
            GC.KeepAlive(mutex);
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Instance = this;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += (s, ex) =>
            {
                Util.Log("エラー: " + ex.Exception);
                ex.Handled = true;
                try { if (win != null) win.Toast("エラーが発生しました：" + ex.Exception.Message, true); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, ex) => Util.Log("致命的なエラー: " + ex.ExceptionObject);

            Styles.Install(this);
            Config = AppConfig.Load();
            WindowIcon = LoadIconImage();
            CreateTray();
            ShowWindow();

            // 2つ目の起動 → ウィンドウを表示
            ThreadPool.RegisterWaitForSingleObject(showEvent, (st, to) => Dispatcher.BeginInvoke(new Action(() => ShowWindow())), null, -1, false);
            // モニターの抜き差し・拡大率の変更に追従
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, ev) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (win != null) win.Place();
                RefreshTray();
            }));
        }

        static ImageSource LoadIconImage()
        {
            try
            {
                var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("LumiTap.icon.png");
                if (s == null) return null;
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = s;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        // ---------------------------------------------------------------- 設定の保存
        public void Save()
        {
            if (saveTimer == null)
            {
                saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                saveTimer.Tick += (s, e) => { saveTimer.Stop(); Config.Save(); };
            }
            saveTimer.Stop();
            saveTimer.Start();
        }

        public void SaveNow()
        {
            if (saveTimer != null) saveTimer.Stop();
            Config.Save();
        }

        public void ReplaceConfig(AppConfig c, string message)
        {
            Config = c;
            State.PageIndex = 0;
            SaveNow();
            RecreateWindow(false);
            if (win != null && message != null) win.Toast(message);
            RefreshTray();
        }

        // ---------------------------------------------------------------- モニター
        public static MonitorInfo PickMonitor()
        {
            var list = Native.Monitors();
            if (list.Count == 0) return null;
            if (Config.DisplayKey != null)
            {
                var d = list.FirstOrDefault(m => string.Equals(m.Key, Config.DisplayKey, StringComparison.OrdinalIgnoreCase));
                if (d != null) return d;
            }
            // 指定なし（または外れた）→ メイン以外を優先
            return list.FirstOrDefault(m => !m.Primary) ?? list.FirstOrDefault(m => m.Primary) ?? list[0];
        }

        // ---------------------------------------------------------------- ウィンドウ
        public void ShowWindow(bool openSettings = false)
        {
            if (win == null)
            {
                win = new MainWindow(!Config.Fullscreen, Config.NeedsTransparency);
                var w = win;
                w.Closed += (s, e) => { if (win == w) win = null; };
                if (openSettings) w.Loaded += (s, e) => w.OpenSettings();
                w.Show();
            }
            else
            {
                if (!win.IsVisible) win.Show();
                win.Place();
                if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
                if (openSettings) win.OpenSettings();
            }
            win.Activate();
            RefreshTray();
        }

        // トレイへ隠す。設定がオンなら、ウィンドウごと閉じてメモリを解放する
        public void HideWindow()
        {
            if (win == null) return;
            win.SaveBoundsNow();
            SaveNow();
            if (Config.FreeMemoryWhenHidden)
            {
                var w = win;
                win = null;
                w.Close();
                Shell.ClearImageCache();
            }
            else win.Hide();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Native.TrimMemory));
            RefreshTray();
        }

        public void ToggleWindow()
        {
            if (win != null && win.IsVisible) HideWindow();
            else ShowWindow();
        }

        // 全画面⇔ウィンドウ：ウィンドウの作りが違う（角丸のための透明化）ので作り直す
        public void SetFullscreen(bool on)
        {
            if (Config.Fullscreen == on && win != null) { win.Place(); return; }
            if (win != null) win.SaveBoundsNow();
            Config.Fullscreen = on;
            SaveNow();
            RecreateWindow(win != null && win.SettingsOpen);
            RefreshTray();
        }

        // 透過の要・不要が変わったら作り直す（全画面で背景を透かすとき）
        public void EnsureTransparencyMode()
        {
            if (win != null && win.AllowsTransparency != Config.NeedsTransparency)
                RecreateWindow(win.SettingsOpen);
        }

        void RecreateWindow(bool reopenSettings)
        {
            if (win != null)
            {
                var old = win;
                win = null;
                old.Close();
            }
            ShowWindow(reopenSettings);
        }

        public void ShowAndRun(Action<MainWindow> action)
        {
            ShowWindow();
            var w = win;
            if (w == null) return;
            if (w.IsLoaded) action(w);
            else w.Loaded += (s, e) => action(w);
        }

        public void Quit()
        {
            try { if (win != null) win.SaveBoundsNow(); } catch { }
            SaveNow();
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            Shutdown();
        }

        // ---------------------------------------------------------------- タスクトレイ
        void CreateTray()
        {
            tray = new Forms.NotifyIcon { Text = "LumiTap", Visible = true };
            try
            {
                var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("LumiTap.icon.ico");
                if (s != null) tray.Icon = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize);
            }
            catch { }
            if (tray.Icon == null) tray.Icon = System.Drawing.SystemIcons.Application;
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) ToggleWindow(); };
            tray.ContextMenuStrip = new Forms.ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, Font = new System.Drawing.Font("Yu Gothic UI", 9.5f) };
            tray.ContextMenuStrip.Opening += (s, e) => BuildTrayMenu();
            BuildTrayMenu();
        }

        public void RefreshTray() { /* メニューは開くたびに作り直す */ }

        void BuildTrayMenu()
        {
            var menu = tray.ContextMenuStrip;
            menu.Items.Clear();
            Func<string, Action, Forms.ToolStripMenuItem> item = (text, a) =>
            {
                var it = new Forms.ToolStripMenuItem(text) { ForeColor = System.Drawing.Color.FromArgb(228, 230, 236) };
                if (a != null) it.Click += (s, e) => Dispatcher.BeginInvoke(a);
                return it;
            };
            Func<bool, string> mark = on => on ? "✓  " : "      ";
            menu.Items.Add(item("表示 / 非表示", ToggleWindow));
            menu.Items.Add(item(mark(Config.Fullscreen) + "全画面表示", () => SetFullscreen(!Config.Fullscreen)));
            menu.Items.Add(item("編集モード", () => ShowAndRun(w => w.SetEditing(!State.Editing))));
            menu.Items.Add(item("設定…", () => ShowAndRun(w => w.OpenSettings())));
            var monMenu = item("表示するモニター", null);
            var current = PickMonitor();
            foreach (var m in Native.Monitors())
            {
                var key = m.Key;
                monMenu.DropDownItems.Add(item(mark(current != null && current.Key == key) + m.Label, () =>
                {
                    Config.DisplayKey = key;
                    SaveNow();
                    if (win != null) win.Place();
                }));
            }
            monMenu.DropDown.BackColor = System.Drawing.Color.FromArgb(26, 30, 39);
            menu.Items.Add(monMenu);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(item("終了", Quit));
        }

        // 暗い配色のメニュー
        sealed class DarkMenuRenderer : Forms.ToolStripProfessionalRenderer
        {
            public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }
            protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = System.Drawing.Color.FromArgb(160, 165, 180);
                base.OnRenderArrow(e);
            }
            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = System.Drawing.Color.FromArgb(228, 230, 236);
                base.OnRenderItemText(e);
            }
        }

        sealed class DarkColors : Forms.ProfessionalColorTable
        {
            static readonly System.Drawing.Color Bg = System.Drawing.Color.FromArgb(26, 30, 39);
            static readonly System.Drawing.Color Hover = System.Drawing.Color.FromArgb(43, 51, 70);
            static readonly System.Drawing.Color Line = System.Drawing.Color.FromArgb(42, 49, 66);
            public override System.Drawing.Color ToolStripDropDownBackground { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientBegin { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientMiddle { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientEnd { get { return Bg; } }
            public override System.Drawing.Color MenuBorder { get { return Line; } }
            public override System.Drawing.Color MenuItemBorder { get { return Hover; } }
            public override System.Drawing.Color MenuItemSelected { get { return Hover; } }
            public override System.Drawing.Color MenuItemSelectedGradientBegin { get { return Hover; } }
            public override System.Drawing.Color MenuItemSelectedGradientEnd { get { return Hover; } }
            public override System.Drawing.Color MenuItemPressedGradientBegin { get { return Hover; } }
            public override System.Drawing.Color MenuItemPressedGradientEnd { get { return Hover; } }
            public override System.Drawing.Color SeparatorDark { get { return Line; } }
            public override System.Drawing.Color SeparatorLight { get { return Bg; } }
        }
    }
}
