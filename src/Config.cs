// 設定（%APPDATA%\LumiTap\config.json）。Electron 版と同じ形式で読み書きする。
// C# 版で増えた項目：displayKey（モニターの識別名）、windowBoundsPx（ウィンドウの位置・大きさ。物理ピクセル）
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace LumiTap
{
    public sealed class ButtonDef
    {
        public string Id = Util.Uid();
        public string Type = "app";        // app | folder | file | url | command | page
        public string Label = "";
        public string Target = "";
        public string Args = "";
        public string Cwd = "";
        public string Icon;                // PNG の data URL（null = なし）
        public string Emoji = "";
        public string Color;               // ボタンの背景色（null = 既定）
        public int? IconRadius;            // 画像の角丸（null = 既定）
        public bool? ShowLabel;            // 名前の表示（null = 既定）
        public Dictionary<string, object> Extra = new Dictionary<string, object>();

        public ButtonDef Clone() { return FromJson(ToJson()); }

        public Dictionary<string, object> ToJson()
        {
            var d = new Dictionary<string, object>();
            d["id"] = Id;
            d["type"] = Type;
            d["label"] = Label ?? "";
            d["target"] = Target ?? "";
            d["args"] = Args ?? "";
            d["cwd"] = Cwd ?? "";
            d["icon"] = Icon;
            d["emoji"] = Emoji ?? "";
            d["color"] = Color;
            d["iconRadius"] = IconRadius.HasValue ? (object)(double)IconRadius.Value : null;
            d["showLabel"] = ShowLabel.HasValue ? (object)ShowLabel.Value : null;
            foreach (var kv in Extra) if (!d.ContainsKey(kv.Key)) d[kv.Key] = kv.Value;
            return d;
        }

        public static ButtonDef FromJson(object o)
        {
            var d = o as Dictionary<string, object>;
            if (d == null) return null;
            var b = new ButtonDef();
            b.Id = J.Str(d, "id", null) ?? Util.Uid();
            b.Type = J.Str(d, "type", "app");
            b.Label = J.Str(d, "label", "");
            b.Target = J.Str(d, "target", "");
            b.Args = J.Str(d, "args", "");
            b.Cwd = J.Str(d, "cwd", "");
            b.Icon = J.Str(d, "icon", null);
            if (string.IsNullOrEmpty(b.Icon)) b.Icon = null;
            b.Emoji = J.Str(d, "emoji", "");
            b.Color = J.Str(d, "color", null);
            if (string.IsNullOrEmpty(b.Color)) b.Color = null;
            b.IconRadius = J.NInt(d, "iconRadius");
            b.ShowLabel = J.NBool(d, "showLabel");
            var known = new HashSet<string> { "id", "type", "label", "target", "args", "cwd", "icon", "emoji", "color", "iconRadius", "showLabel" };
            foreach (var kv in d) if (!known.Contains(kv.Key)) b.Extra[kv.Key] = kv.Value;
            return b;
        }
    }

    public sealed class PageDef
    {
        public string Id = Util.Uid();
        public string Name = "メイン";
        public string Symbol;   // ページの印の形（square / circle / triangle / ...）
        public string Color;    // ページの印の色
        public List<ButtonDef> Buttons = new List<ButtonDef>();
        public Dictionary<string, object> Extra = new Dictionary<string, object>();

        public Dictionary<string, object> ToJson()
        {
            var d = new Dictionary<string, object>();
            d["id"] = Id;
            d["name"] = Name;
            d["symbol"] = Symbol;
            d["color"] = Color;
            d["buttons"] = Buttons.Select(b => b == null ? null : (object)b.ToJson()).ToList();
            foreach (var kv in Extra) if (!d.ContainsKey(kv.Key)) d[kv.Key] = kv.Value;
            return d;
        }

        public static PageDef FromJson(object o)
        {
            var d = o as Dictionary<string, object>;
            if (d == null) return null;
            var p = new PageDef();
            p.Id = J.Str(d, "id", null) ?? Util.Uid();
            p.Name = J.Str(d, "name", "ページ");
            p.Symbol = J.Str(d, "symbol", null);
            p.Color = J.Str(d, "color", null);
            object bl;
            if (d.TryGetValue("buttons", out bl) && bl is List<object>)
                foreach (var x in (List<object>)bl) p.Buttons.Add(ButtonDef.FromJson(x));
            foreach (var kv in d) if (kv.Key != "id" && kv.Key != "name" && kv.Key != "buttons" && kv.Key != "symbol" && kv.Key != "color") p.Extra[kv.Key] = kv.Value;
            return p;
        }
    }

    public struct PxRect
    {
        public int X, Y, W, H;
        public PxRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        public int Right { get { return X + W; } }
        public int Bottom { get { return Y + H; } }
        public bool Contains(double px, double py) { return px >= X && px < X + W && py >= Y && py < Y + H; }
    }

    public sealed class AppConfig
    {
        public const string DefaultBackground = "#14161c";
        public const string DefaultTile = "#1b1e26";
        public const string DefaultAccent = "#6c8cff";
        public const int DefaultLineWindow = 25, DefaultLineTile = 75, DefaultGlowWindow = 16, DefaultTileRadius = 12;

        public int Version = 1;
        public string DisplayKey;          // 表示するモニター（null = サブモニターを自動選択）
        public int Columns = 5, Rows = 3;
        public bool Fullscreen = true;
        public PxRect? WindowBoundsPx;     // ウィンドウ表示時の位置と大きさ（物理ピクセル）
        public bool LockWindow;
        public bool SquareTiles;
        public int WindowRadius = 12;
        public int IconRadius = 0;
        public string IconAspect = "1:1";
        public bool AlwaysOnTop;
        public bool ShowInTaskbar;
        public bool FreeMemoryWhenHidden = true;
        public bool ShowBrand = true;
        public bool ShowLabels = true;
        public List<string> SavedColors = new List<string>();
        public string Accent;
        public int LineWindow = DefaultLineWindow;
        public int LineTile = DefaultLineTile;
        public int TileRadius = DefaultTileRadius;
        public int GlowWindow = DefaultGlowWindow;
        public string Illumination = "breathe";
        public int IllumSpeed = 6;
        public string IllumColor = "accent";
        public int IllumPower = 70;
        public int Gap = 16;
        public int Padding = 20;
        public string Background = DefaultBackground;
        public int BackgroundOpacity = 100;   // 背景の不透明度（%）。100 未満で下が透けて見える
        public bool NeedsTransparency { get { return !Fullscreen || BackgroundOpacity < 100; } }
        public List<PageDef> Pages = new List<PageDef> { new PageDef() };
        public Dictionary<string, object> Extra = new Dictionary<string, object>();

        // 旧形式（Electron 版）のウィンドウサイズ（DIP）。windowBoundsPx がないときの初期サイズに使う
        public double LegacyWidth, LegacyHeight;

        public string AccentColor { get { return string.IsNullOrEmpty(Accent) ? DefaultAccent : Accent; } }
        public string IllumMode
        {
            get
            {
                // 旧「ゆらめき」「流れる光」「反射光」は呼吸へ
                var m = Illumination;
                return m == "off" || m == "wave" ? m : "breathe";
            }
        }
        public bool IllumRainbow { get { return IllumColor == "rainbow"; } }
        public int SlotCount { get { return Columns * Rows; } }

        public void EnsureSlots(PageDef p)
        {
            while (p.Buttons.Count < SlotCount) p.Buttons.Add(null);
        }

        static readonly string[] Known = {
            "version","displayId","displayKey","columns","rows","fullscreen","windowBounds","windowBoundsPx","lockWindow","squareTiles",
            "windowRadius","iconRadius","iconAspect","alwaysOnTop","showInTaskbar","freeMemoryWhenHidden","showBrand","showLabels",
            "savedColors","accent","lineWindow","lineTile","tileRadius","glowWindow","illumination","illumSpeed","illumColor",
            "illumPower","gap","padding","background","backgroundOpacity","pages","theme" };

        public Dictionary<string, object> ToJson()
        {
            var d = new Dictionary<string, object>();
            d["version"] = (double)Version;
            if (Extra.ContainsKey("displayId")) d["displayId"] = Extra["displayId"]; else d["displayId"] = null;
            d["displayKey"] = DisplayKey;
            d["columns"] = (double)Columns;
            d["rows"] = (double)Rows;
            d["fullscreen"] = Fullscreen;
            if (Extra.ContainsKey("windowBounds")) d["windowBounds"] = Extra["windowBounds"]; else d["windowBounds"] = null;
            if (WindowBoundsPx.HasValue)
            {
                var r = WindowBoundsPx.Value;
                d["windowBoundsPx"] = new Dictionary<string, object> { { "x", (double)r.X }, { "y", (double)r.Y }, { "width", (double)r.W }, { "height", (double)r.H } };
            }
            else d["windowBoundsPx"] = null;
            d["lockWindow"] = LockWindow;
            d["squareTiles"] = SquareTiles;
            d["windowRadius"] = (double)WindowRadius;
            d["iconRadius"] = (double)IconRadius;
            d["iconAspect"] = IconAspect;
            d["alwaysOnTop"] = AlwaysOnTop;
            d["showInTaskbar"] = ShowInTaskbar;
            d["freeMemoryWhenHidden"] = FreeMemoryWhenHidden;
            d["showBrand"] = ShowBrand;
            d["showLabels"] = ShowLabels;
            d["savedColors"] = SavedColors.Cast<object>().ToList();
            d["accent"] = Accent;
            d["lineWindow"] = (double)LineWindow;
            d["lineTile"] = (double)LineTile;
            d["tileRadius"] = (double)TileRadius;
            d["glowWindow"] = (double)GlowWindow;
            d["illumination"] = Illumination;
            d["illumSpeed"] = (double)IllumSpeed;
            d["illumColor"] = IllumColor;
            d["illumPower"] = (double)IllumPower;
            d["gap"] = (double)Gap;
            d["padding"] = (double)Padding;
            d["background"] = Background;
            d["backgroundOpacity"] = (double)BackgroundOpacity;
            d["pages"] = Pages.Select(p => (object)p.ToJson()).ToList();
            foreach (var kv in Extra) if (!d.ContainsKey(kv.Key) && kv.Key != "theme") d[kv.Key] = kv.Value;
            return d;
        }

        public static AppConfig FromJson(object o)
        {
            var d = o as Dictionary<string, object>;
            if (d == null) throw new FormatException("設定ファイルの形式が正しくありません");
            var c = new AppConfig();
            c.Version = J.Int(d, "version", 1);
            c.DisplayKey = J.Str(d, "displayKey", null);
            c.Columns = Util.Clamp(J.Int(d, "columns", 5), 1, 12);
            c.Rows = Util.Clamp(J.Int(d, "rows", 3), 1, 10);
            c.Fullscreen = J.Bool(d, "fullscreen", true);
            object wb;
            if (d.TryGetValue("windowBoundsPx", out wb) && wb is Dictionary<string, object>)
            {
                var w = (Dictionary<string, object>)wb;
                int ww = J.Int(w, "width", 0), hh = J.Int(w, "height", 0);
                if (ww > 0 && hh > 0) c.WindowBoundsPx = new PxRect(J.Int(w, "x", 0), J.Int(w, "y", 0), ww, hh);
            }
            if (d.TryGetValue("windowBounds", out wb) && wb is Dictionary<string, object>)
            {
                var w = (Dictionary<string, object>)wb;
                c.LegacyWidth = J.Num(w, "width", 0);
                c.LegacyHeight = J.Num(w, "height", 0);
            }
            c.LockWindow = J.Bool(d, "lockWindow", false);
            c.SquareTiles = J.Bool(d, "squareTiles", false);
            c.WindowRadius = Util.Clamp(J.Int(d, "windowRadius", 12), 0, 40);
            c.IconRadius = Util.Clamp(J.Int(d, "iconRadius", 0), 0, 50);
            c.IconAspect = J.Str(d, "iconAspect", "1:1");
            c.AlwaysOnTop = J.Bool(d, "alwaysOnTop", false);
            c.ShowInTaskbar = J.Bool(d, "showInTaskbar", false);
            c.FreeMemoryWhenHidden = J.Bool(d, "freeMemoryWhenHidden", true);
            c.ShowBrand = J.Bool(d, "showBrand", true);
            c.ShowLabels = J.Bool(d, "showLabels", true);
            object sc;
            if (d.TryGetValue("savedColors", out sc) && sc is List<object>)
                c.SavedColors = ((List<object>)sc).OfType<string>().ToList();
            c.Accent = J.Str(d, "accent", null);
            if (string.IsNullOrEmpty(c.Accent)) c.Accent = null;
            c.LineWindow = Util.Clamp(J.Int(d, "lineWindow", DefaultLineWindow), 0, 100);
            c.LineTile = Util.Clamp(J.Int(d, "lineTile", DefaultLineTile), 0, 100);
            c.TileRadius = Util.Clamp(J.Int(d, "tileRadius", DefaultTileRadius), 0, 24);
            c.GlowWindow = Util.Clamp(J.Int(d, "glowWindow", DefaultGlowWindow), 0, 60);
            c.Illumination = J.Str(d, "illumination", "breathe");
            c.IllumSpeed = Util.Clamp(J.Int(d, "illumSpeed", 6), 2, 20);
            c.IllumColor = J.Str(d, "illumColor", "accent");
            c.IllumPower = Util.Clamp(J.Int(d, "illumPower", 70), 10, 100);
            c.Gap = Util.Clamp(J.Int(d, "gap", 16), 0, 48);
            c.Padding = Util.Clamp(J.Int(d, "padding", 20), 0, 80);
            c.Background = J.Str(d, "background", DefaultBackground);
            c.BackgroundOpacity = Util.Clamp(J.Int(d, "backgroundOpacity", 100), 0, 100);
            object pl;
            if (d.TryGetValue("pages", out pl) && pl is List<object>)
            {
                c.Pages = ((List<object>)pl).Select(PageDef.FromJson).Where(p => p != null).ToList();
            }
            if (c.Pages.Count == 0) c.Pages = new List<PageDef> { new PageDef() };
            foreach (var kv in d) if (Array.IndexOf(Known, kv.Key) < 0) c.Extra[kv.Key] = kv.Value;
            if (d.ContainsKey("displayId")) c.Extra["displayId"] = d["displayId"];
            if (d.ContainsKey("windowBounds")) c.Extra["windowBounds"] = d["windowBounds"];
            return c;
        }

        // ---------------------------------------------------------------- 読み書き

        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LumiTap"); } }
        public static string FilePath { get { return Path.Combine(Dir, "config.json"); } }
        static string LegacyPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TouchDeck", "config.json"); } }

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(FilePath) && File.Exists(LegacyPath))
                {
                    Directory.CreateDirectory(Dir);
                    File.Copy(LegacyPath, FilePath);
                }
            }
            catch { /* 引き継げなくても既定の設定で起動する */ }
            try
            {
                if (File.Exists(FilePath)) return FromJson(Json.Parse(File.ReadAllText(FilePath)));
            }
            catch (Exception e)
            {
                Util.Log("設定の読み込みに失敗: " + e.Message);
                try { File.Copy(FilePath, FilePath + ".broken", true); } catch { }
            }
            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, Json.Stringify(ToJson()), new System.Text.UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Util.Log("設定の保存に失敗: " + e.Message);
            }
        }
    }

    // JSON の値の取り出し
    static class J
    {
        public static string Str(Dictionary<string, object> d, string k, string def)
        {
            object v;
            if (!d.TryGetValue(k, out v) || v == null) return def;
            return v as string ?? Convert.ToString(v, CultureInfo.InvariantCulture);
        }
        public static double Num(Dictionary<string, object> d, string k, double def)
        {
            object v;
            if (!d.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (double)v;
            double r;
            if (v is string && double.TryParse((string)v, NumberStyles.Float, CultureInfo.InvariantCulture, out r)) return r;
            return def;
        }
        public static int Int(Dictionary<string, object> d, string k, int def)
        {
            double n = Num(d, k, double.NaN);
            return double.IsNaN(n) ? def : (int)Math.Round(n);
        }
        public static int? NInt(Dictionary<string, object> d, string k)
        {
            double n = Num(d, k, double.NaN);
            return double.IsNaN(n) ? (int?)null : (int)Math.Round(n);
        }
        public static bool Bool(Dictionary<string, object> d, string k, bool def)
        {
            object v;
            if (!d.TryGetValue(k, out v) || !(v is bool)) return def;
            return (bool)v;
        }
        public static bool? NBool(Dictionary<string, object> d, string k)
        {
            object v;
            if (!d.TryGetValue(k, out v) || !(v is bool)) return null;
            return (bool)v;
        }
    }

    public static class Util
    {
        static readonly Random rnd = new Random();
        public static string Uid()
        {
            const string cs = "abcdefghijklmnopqrstuvwxyz0123456789";
            var a = new char[8];
            lock (rnd) for (int i = 0; i < 8; i++) a[i] = cs[rnd.Next(cs.Length)];
            return new string(a);
        }
        public static double Rand() { lock (rnd) return rnd.NextDouble(); }
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }

        public static void Log(string msg)
        {
            try
            {
                Directory.CreateDirectory(AppConfig.Dir);
                File.AppendAllText(Path.Combine(AppConfig.Dir, "error.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
