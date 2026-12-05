// 起動処理・ファイル情報・アイコン・自動起動・ファイル選択
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace LumiTap
{
    public sealed class PathInfo
    {
        public string Type = "file", Label = "", Target = "", Args = "", Cwd = "", IconSource;
        public bool Exists;
    }

    public static class Shell
    {
        // ---------------------------------------------------------------- 起動（エラーならメッセージ、成功なら null）
        public static string Launch(ButtonDef b)
        {
            try
            {
                var target = (b.Target ?? "").Trim();
                if (b.Type == "action") return Actions.Run(target);
                if (target.Length == 0) return "起動先が設定されていません";
                // shell:Downloads などの特別なフォルダはそのまま開く
                if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                {
                    using (Process.Start(new ProcessStartInfo("explorer.exe", target) { UseShellExecute = true })) { }
                    return null;
                }
                switch (b.Type)
                {
                    case "url":
                        {
                            var url = System.Text.RegularExpressions.Regex.IsMatch(target, "^[a-zA-Z][a-zA-Z0-9+.-]*:") ? target : "https://" + target;
                            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                            return null;
                        }
                    case "command":
                        {
                            // コマンドプロンプト経由で実行（例: shutdown /s /t 0, start ms-settings: など）
                            var psi = new ProcessStartInfo("cmd.exe", "/d /s /c \"" + target + "\"")
                            {
                                UseShellExecute = false,
                                CreateNoWindow = true,
                                WindowStyle = ProcessWindowStyle.Hidden,
                                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                            };
                            using (Process.Start(psi)) { }
                            return null;
                        }
                    case "app":
                        {
                            if (!File.Exists(target) && !Directory.Exists(target)) return "見つかりません: " + target;
                            var args = (b.Args ?? "").Trim();
                            var psi = new ProcessStartInfo(target) { UseShellExecute = true };
                            if (args.Length > 0) psi.Arguments = args;
                            var cwd = string.IsNullOrEmpty(b.Cwd) ? Path.GetDirectoryName(target) : b.Cwd;
                            if (!string.IsNullOrEmpty(cwd) && Directory.Exists(cwd)) psi.WorkingDirectory = cwd;
                            using (Process.Start(psi)) { }
                            return null;
                        }
                    default: // folder / file
                        {
                            if (!File.Exists(target) && !Directory.Exists(target)) return "見つかりません: " + target;
                            using (Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })) { }
                            return null;
                        }
                }
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        // ---------------------------------------------------------------- ファイル情報

        public static PathInfo Describe(string p)
        {
            var info = new PathInfo { Target = p, Label = SafeName(p) };
            if (Directory.Exists(p))
            {
                info.Exists = true;
                info.Type = "folder";
                var n = Path.GetFileName(p.TrimEnd('\\', '/'));
                info.Label = string.IsNullOrEmpty(n) ? p : n;
                return info;
            }
            if (!File.Exists(p)) return info;
            info.Exists = true;
            var ext = (Path.GetExtension(p) ?? "").ToLowerInvariant();
            if (ext == ".lnk")
            {
                var link = Native.ReadShortcut(p);
                if (link != null && link.Target.Length > 0)
                {
                    info.Target = link.Target;
                    info.Args = link.Args;
                    info.Cwd = link.Cwd;
                    info.IconSource = !string.IsNullOrEmpty(link.Icon) && File.Exists(link.Icon) && !link.Icon.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? link.Icon : link.Target;
                    info.Type = Directory.Exists(link.Target) ? "folder" : (link.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "app" : "file");
                }
                else
                {
                    // ストアアプリなど、パスを持たないショートカットはそのまま開く
                    info.Type = "app";
                    info.IconSource = p;
                }
                return info;
            }
            if (ext == ".exe" || ext == ".bat" || ext == ".cmd" || ext == ".msc") info.Type = "app";
            if (ext == ".url")
            {
                // インターネットショートカット
                try
                {
                    var line = File.ReadAllLines(p).FirstOrDefault(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase));
                    if (line != null) { info.Type = "url"; info.Target = line.Substring(4).Trim(); info.IconSource = p; }
                }
                catch { }
            }
            return info;
        }

        static string SafeName(string p)
        {
            try { var n = Path.GetFileNameWithoutExtension(p); return string.IsNullOrEmpty(n) ? p : n; }
            catch { return p; }
        }

        // ---------------------------------------------------------------- アイコン（PNG の data URL）

        static readonly string[] ImageExt = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico", ".tif", ".tiff" };

        public static bool IsImage(string p)
        {
            var ext = (Path.GetExtension(p) ?? "").ToLowerInvariant();
            return ImageExt.Contains(ext);
        }

        public static string IconFor(string p)
        {
            if (string.IsNullOrEmpty(p)) return null;
            try
            {
                if (IsImage(p) && File.Exists(p))
                {
                    var img = LoadImageFile(p);
                    if (img != null) return ToDataUrl(img);
                }
                if (File.Exists(p) || Directory.Exists(p) || p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                {
                    var icon = ShellIcon(p, 128);
                    if (icon != null) return ToDataUrl(icon);
                }
            }
            catch (Exception e) { Util.Log("アイコンの取得に失敗: " + p + " : " + e.Message); }
            return null;
        }

        // 画像ファイルを読み込み、幅 128px にそろえる（ico は一番大きい画像を使う）
        static BitmapSource LoadImageFile(string p)
        {
            using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                BitmapSource f = dec.Frames.OrderByDescending(x => x.PixelWidth * x.PixelHeight).FirstOrDefault();
                if (f == null) return null;
                if (f.PixelWidth != 128 && f.PixelWidth > 0)
                {
                    double s = 128.0 / f.PixelWidth;
                    f = new TransformedBitmap(f, new ScaleTransform(s, s));
                }
                var conv = new FormatConvertedBitmap(f, PixelFormats.Bgra32, null, 0);
                conv.Freeze();
                return conv;
            }
        }

        static BitmapSource ShellIcon(string p, int size)
        {
            Native.IShellItemImageFactory f = null;
            try
            {
                Native.SHCreateItemFromParsingName(p, IntPtr.Zero, typeof(Native.IShellItemImageFactory).GUID, out f);
                IntPtr hbm;
                // 4 = アイコンのみ、1 = 大きいサイズも可
                int hr = f.GetImage(new Native.SIZE { cx = size, cy = size }, 4, out hbm);
                if (hr != 0 || hbm == IntPtr.Zero) hr = f.GetImage(new Native.SIZE { cx = size, cy = size }, 0, out hbm);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                try
                {
                    int w, h; bool pre;
                    var bits = Native.HBitmapToBgra(hbm, out w, out h, out pre);
                    if (bits == null) return null;
                    var src = BitmapSource.Create(w, h, 96, 96, pre ? PixelFormats.Pbgra32 : PixelFormats.Bgra32, null, bits, w * 4);
                    src.Freeze();
                    return src;
                }
                finally { Native.DeleteObject(hbm); }
            }
            catch { return null; }
            finally { if (f != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(f); }
        }

        public static string ToDataUrl(BitmapSource img)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(img));
            using (var ms = new MemoryStream())
            {
                enc.Save(ms);
                return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
            }
        }

        // data URL → 画像（同じ画像は使い回す）
        static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();
        public static void ClearImageCache() { cache.Clear(); }
        public static BitmapSource FromDataUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            BitmapSource r;
            if (cache.TryGetValue(url, out r)) return r;
            try
            {
                int comma = url.IndexOf(',');
                if (comma < 0) return null;
                var bytes = Convert.FromBase64String(url.Substring(comma + 1));
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bi.StreamSource = new MemoryStream(bytes);
                bi.EndInit();
                bi.Freeze();
                r = bi;
            }
            catch { r = null; }
            if (cache.Count > 400) cache.Clear();
            cache[url] = r;
            return r;
        }

        // ---------------------------------------------------------------- Windows 起動時に自動で起動

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string ExePath { get { return Process.GetCurrentProcess().MainModule.FileName; } }

        public static bool GetAutostart()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    var v = k == null ? null : k.GetValue("LumiTap") as string;
                    return v != null && v.IndexOf(ExePath, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        public static bool SetAutostart(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue("LumiTap", "\"" + ExePath + "\"");
                    else if (k.GetValue("LumiTap") != null) k.DeleteValue("LumiTap");
                }
            }
            catch (Exception e) { Util.Log("自動起動の設定に失敗: " + e.Message); }
            return GetAutostart();
        }

        // ---------------------------------------------------------------- ファイル選択

        public static string Pick(Window owner, string kind)
        {
            if (kind == "folder")
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog())
                {
                    d.Description = "フォルダを選択";
                    d.ShowNewFolderButton = true;
                    return d.ShowDialog(new Win32Owner(owner)) == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
                }
            }
            using (var dlg = new System.Windows.Forms.OpenFileDialog { DereferenceLinks = false, CheckFileExists = true })
            {
                if (kind == "image") dlg.Filter = "画像|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.ico|すべて|*.*";
                else if (kind == "app") dlg.Filter = "アプリ|*.exe;*.lnk;*.bat;*.cmd;*.msc|すべて|*.*";
                else dlg.Filter = "すべて|*.*";
                return dlg.ShowDialog(new Win32Owner(owner)) == System.Windows.Forms.DialogResult.OK ? dlg.FileName : null;
            }
        }

        public static string PickJson(Window owner, bool save)
        {
            if (save)
            {
                using (var d = new System.Windows.Forms.SaveFileDialog { FileName = "lumitap-config.json", Filter = "JSON|*.json" })
                    return d.ShowDialog(new Win32Owner(owner)) == System.Windows.Forms.DialogResult.OK ? d.FileName : null;
            }
            using (var o = new System.Windows.Forms.OpenFileDialog { Filter = "JSON|*.json" })
                return o.ShowDialog(new Win32Owner(owner)) == System.Windows.Forms.DialogResult.OK ? o.FileName : null;
        }

        sealed class Win32Owner : System.Windows.Forms.IWin32Window
        {
            readonly IntPtr h;
            public Win32Owner(Window w) { h = w == null ? IntPtr.Zero : new System.Windows.Interop.WindowInteropHelper(w).Handle; }
            public IntPtr Handle { get { return h; } }
        }
    }
}
