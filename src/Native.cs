// Windows API の呼び出し（モニター・ウィンドウ位置・アイコン・ショートカット）
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace LumiTap
{
    public sealed class MonitorInfo
    {
        public string Key;        // \\.\DISPLAY1 など
        public PxRect Bounds;     // 物理ピクセル
        public PxRect Work;       // タスクバーを除いた領域（物理ピクセル）
        public bool Primary;
        public double Scale = 1;  // 拡大率（1.5 = 150%）
        public string Name;       // モニターの名前
        public int Index;
        public string Label
        {
            get
            {
                return (Index + 1) + ": " + (string.IsNullOrEmpty(Name) ? "ディスプレイ" : Name) +
                       " (" + Math.Round(Bounds.W / Scale) + "×" + Math.Round(Bounds.H / Scale) + ")" + (Primary ? " メイン" : "");
            }
        }
    }

    public static class Native
    {
        // ---------------------------------------------------------------- 構造体
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rc, IntPtr data);

        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;
        const uint MONITOR_DEFAULTTONEAREST = 2;

        public static void TrimMemory()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static PxRect GetWindowRectPx(IntPtr hwnd)
        {
            RECT r;
            GetWindowRect(hwnd, out r);
            return new PxRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        public static void SetBoundsPx(IntPtr hwnd, PxRect r, bool? topmost)
        {
            IntPtr after = IntPtr.Zero;
            uint flags = SWP_NOACTIVATE;
            if (topmost.HasValue) after = topmost.Value ? HWND_TOPMOST : HWND_NOTOPMOST;
            else flags |= SWP_NOZORDER;
            SetWindowPos(hwnd, after, r.X, r.Y, r.W, r.H, flags);
        }

        public static void SetTopmost(IntPtr hwnd, bool on)
        {
            SetWindowPos(hwnd, on ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // ---------------------------------------------------------------- モニター

        public static List<MonitorInfo> Monitors()
        {
            var list = new List<MonitorInfo>();
            var names = FriendlyNames();
            MonitorEnumProc proc = (IntPtr h, IntPtr hdc, ref RECT rc, IntPtr data) =>
            {
                var mi = MonitorFrom(h, names);
                if (mi != null) list.Add(mi);
                return true;
            };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
            GC.KeepAlive(proc);
            // 左から順に番号を付ける
            list.Sort((a, b) => a.Bounds.X != b.Bounds.X ? a.Bounds.X.CompareTo(b.Bounds.X) : a.Bounds.Y.CompareTo(b.Bounds.Y));
            for (int i = 0; i < list.Count; i++) list[i].Index = i;
            return list;
        }

        static MonitorInfo MonitorFrom(IntPtr h, Dictionary<string, string> names)
        {
            var info = new MONITORINFOEX();
            info.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
            if (!GetMonitorInfo(h, ref info)) return null;
            var m = new MonitorInfo();
            m.Key = info.szDevice;
            m.Bounds = new PxRect(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right - info.rcMonitor.Left, info.rcMonitor.Bottom - info.rcMonitor.Top);
            m.Work = new PxRect(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right - info.rcWork.Left, info.rcWork.Bottom - info.rcWork.Top);
            m.Primary = (info.dwFlags & 1) != 0;
            try
            {
                uint dx, dy;
                if (GetDpiForMonitor(h, 0, out dx, out dy) == 0 && dx > 0) m.Scale = dx / 96.0;
            }
            catch { }
            string n;
            if (names != null && m.Key != null && names.TryGetValue(m.Key, out n)) m.Name = n;
            return m;
        }

        public static MonitorInfo MonitorOfWindow(IntPtr hwnd)
        {
            var h = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            return h == IntPtr.Zero ? null : MonitorFrom(h, null);
        }

        public static MonitorInfo MonitorAt(int x, int y)
        {
            var h = MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST);
            return h == IntPtr.Zero ? null : MonitorFrom(h, null);
        }

        // ---- モニターの名前（例：DELL U2720Q）
        [StructLayout(LayoutKind.Sequential)] struct LUID { public uint Low; public int High; }
        [StructLayout(LayoutKind.Sequential)] struct PATH_SOURCE_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint statusFlags; }
        [StructLayout(LayoutKind.Sequential)] struct RATIONAL { public uint Num, Den; }
        [StructLayout(LayoutKind.Sequential)]
        struct PATH_TARGET_INFO
        {
            public LUID adapterId; public uint id; public uint modeInfoIdx; public uint outputTechnology; public uint rotation;
            public uint scaling; public RATIONAL refreshRate; public uint scanLineOrdering; public int targetAvailable; public uint statusFlags;
        }
        [StructLayout(LayoutKind.Sequential)] struct PATH_INFO { public PATH_SOURCE_INFO source; public PATH_TARGET_INFO target; public uint flags; }
        [StructLayout(LayoutKind.Explicit, Size = 64)] struct MODE_INFO { [FieldOffset(0)] public uint infoType; [FieldOffset(4)] public uint id; [FieldOffset(8)] public LUID adapterId; }
        [StructLayout(LayoutKind.Sequential)] struct DEVICE_INFO_HEADER { public uint type; public uint size; public LUID adapterId; public uint id; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct TARGET_DEVICE_NAME
        {
            public DEVICE_INFO_HEADER header; public uint flags; public uint outputTechnology; public ushort edidManufactureId;
            public ushort edidProductCodeId; public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string monitorDevicePath;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SOURCE_DEVICE_NAME
        {
            public DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName;
        }
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPath, out uint numMode);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint numPath, [Out] PATH_INFO[] paths, ref uint numMode, [Out] MODE_INFO[] modes, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TARGET_DEVICE_NAME req);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SOURCE_DEVICE_NAME req);

        static Dictionary<string, string> FriendlyNames()
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                uint np, nm;
                if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return r;
                var paths = new PATH_INFO[np];
                var modes = new MODE_INFO[nm];
                if (QueryDisplayConfig(2, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return r;
                for (int i = 0; i < np; i++)
                {
                    var src = new SOURCE_DEVICE_NAME();
                    src.header.type = 1;
                    src.header.size = (uint)Marshal.SizeOf(typeof(SOURCE_DEVICE_NAME));
                    src.header.adapterId = paths[i].source.adapterId;
                    src.header.id = paths[i].source.id;
                    if (DisplayConfigGetDeviceInfo(ref src) != 0) continue;
                    var tgt = new TARGET_DEVICE_NAME();
                    tgt.header.type = 2;
                    tgt.header.size = (uint)Marshal.SizeOf(typeof(TARGET_DEVICE_NAME));
                    tgt.header.adapterId = paths[i].target.adapterId;
                    tgt.header.id = paths[i].target.id;
                    if (DisplayConfigGetDeviceInfo(ref tgt) != 0) continue;
                    if (!string.IsNullOrEmpty(src.viewGdiDeviceName) && !string.IsNullOrEmpty(tgt.monitorFriendlyDeviceName))
                        r[src.viewGdiDeviceName] = tgt.monitorFriendlyDeviceName;
                }
            }
            catch { }
            return r;
        }

        // ---------------------------------------------------------------- アイコン

        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        public static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFO
        {
            public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
            public int c0, c1, c2, c3;
        }

        [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr h, int size, out BITMAP bmp);
        [DllImport("gdi32.dll")] public static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, [Out] byte[] bits, ref BITMAPINFO bmi, uint usage);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        // HBITMAP（32bit）を BGRA の配列にする。premultiplied = 色が透明度で掛け合わされているか
        public static byte[] HBitmapToBgra(IntPtr hbm, out int w, out int h, out bool premultiplied)
        {
            w = h = 0; premultiplied = false;
            BITMAP bm;
            if (GetObject(hbm, Marshal.SizeOf(typeof(BITMAP)), out bm) == 0) return null;
            w = bm.bmWidth; h = Math.Abs(bm.bmHeight);
            if (w <= 0 || h <= 0) return null;
            var bmi = new BITMAPINFO { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32, biCompression = 0 };
            var bits = new byte[w * h * 4];
            IntPtr dc = GetDC(IntPtr.Zero);
            try { if (GetDIBits(dc, hbm, 0, (uint)h, bits, ref bmi, 0) == 0) return null; }
            finally { ReleaseDC(IntPtr.Zero, dc); }
            bool anyAlpha = false, straight = false;
            for (int i = 0; i < bits.Length; i += 4)
            {
                byte a = bits[i + 3];
                if (a != 0) anyAlpha = true;
                if (bits[i] > a || bits[i + 1] > a || bits[i + 2] > a) straight = true;
            }
            if (!anyAlpha)
            {
                // 透明度のない画像。真っ黒（描けていない）なら使わない
                bool anyColor = false;
                for (int i = 0; i < bits.Length && !anyColor; i += 4) if (bits[i] != 0 || bits[i + 1] != 0 || bits[i + 2] != 0) anyColor = true;
                if (!anyColor) return null;
                for (int i = 3; i < bits.Length; i += 4) bits[i] = 255;
                straight = true;
            }
            premultiplied = !straight;
            return bits;
        }

        // ---------------------------------------------------------------- ショートカット（.lnk）

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            void Resolve(IntPtr hwnd, uint fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        public sealed class LinkInfo { public string Target = "", Args = "", Cwd = "", Icon = ""; }

        public static LinkInfo ReadShortcut(string path)
        {
            object o = null;
            try
            {
                o = new CShellLink();
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Load(path, 0);
                var link = (IShellLinkW)o;
                var sb = new StringBuilder(1024);
                var r = new LinkInfo();
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                r.Target = sb.ToString();
                sb.Clear();
                link.GetArguments(sb, sb.Capacity);
                r.Args = sb.ToString();
                sb.Clear();
                link.GetWorkingDirectory(sb, sb.Capacity);
                r.Cwd = Environment.ExpandEnvironmentVariables(sb.ToString());
                sb.Clear();
                int idx;
                link.GetIconLocation(sb, sb.Capacity, out idx);
                r.Icon = Environment.ExpandEnvironmentVariables(sb.ToString());
                return r;
            }
            catch { return null; }
            finally { if (o != null) Marshal.ReleaseComObject(o); }
        }
    }
}
