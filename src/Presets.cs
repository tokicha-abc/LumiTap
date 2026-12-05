// よく使う機能（編集画面のプリセット）と、Windows の操作（音量・再生・ロック）
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace LumiTap
{
    // Windows の操作（ボタンの種類 "action"）
    public static class Actions
    {
        public sealed class Def
        {
            public string Id, Label, Glyph;
            public byte Vk;  // 0 = キー操作ではない
        }

        // 記号は Windows 標準のアイコン用フォント（Segoe Fluent Icons / Segoe MDL2 Assets）の文字
        public static readonly List<Def> All = new List<Def>
        {
            new Def { Id = "volume-up",   Label = "音量を上げる",     Glyph = "", Vk = 0xAF },
            new Def { Id = "volume-down", Label = "音量を下げる",     Glyph = "", Vk = 0xAE },
            new Def { Id = "mute",        Label = "ミュート切り替え", Glyph = "", Vk = 0xAD },
            new Def { Id = "play-pause",  Label = "再生 / 一時停止",  Glyph = "", Vk = 0xB3 },
            new Def { Id = "next",        Label = "次の曲",           Glyph = "", Vk = 0xB0 },
            new Def { Id = "prev",        Label = "前の曲",           Glyph = "", Vk = 0xB1 },
            new Def { Id = "lock",        Label = "画面をロック",     Glyph = "", Vk = 0 },
        };

        public static Def Find(string id) { return All.Find(a => a.Id == id); }

        public static string Glyph(string id) { var d = Find(id); return d == null ? "" : d.Glyph; }

        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern bool LockWorkStation();

        public static string Run(string id)
        {
            var d = Find(id);
            if (d == null) return "操作が設定されていません";
            if (d.Id == "lock") { LockWorkStation(); return null; }
            const uint EXTENDED = 0x1, KEYUP = 0x2;
            keybd_event(d.Vk, 0, EXTENDED, UIntPtr.Zero);
            keybd_event(d.Vk, 0, EXTENDED | KEYUP, UIntPtr.Zero);
            return null;
        }
    }

    // 編集画面の「よく使う機能から選ぶ」
    public sealed class Preset
    {
        public string Category, Label, Type, Target, Args = "", IconPath, Glyph;

        public ButtonDef ToButton()
        {
            var b = new ButtonDef { Type = Type, Label = Label, Target = Target, Args = Args };
            if (Type != "action")
            {
                var src = IconPath ?? Target;
                b.Icon = Shell.IconFor(src);
            }
            if (b.Icon == null) b.Emoji = Glyph ?? (Type == "action" ? Actions.Glyph(Target) : "");
            return b;
        }

        static string Sys(string exe) { return Path.Combine(Environment.SystemDirectory, exe); }
        static string Win(string exe) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), exe); }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        static string Downloads()
        {
            try
            {
                IntPtr p;
                if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0)
                {
                    var s = Marshal.PtrToStringUni(p);
                    Marshal.FreeCoTaskMem(p);
                    return s;
                }
            }
            catch { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        public static List<Preset> All()
        {
            string settingsIcon = Win(@"ImmersiveControlPanel\SystemSettings.exe");
            if (!File.Exists(settingsIcon)) settingsIcon = null;
            var list = new List<Preset>
            {
                // ---- システム
                new Preset { Category = "システム", Label = "タスクマネージャー", Type = "app", Target = Sys("Taskmgr.exe") },
                new Preset { Category = "システム", Label = "音量ミキサー", Type = "app", Target = Sys("SndVol.exe") },
                new Preset { Category = "システム", Label = "設定", Type = "url", Target = "ms-settings:", IconPath = settingsIcon, Glyph = "" },
                new Preset { Category = "システム", Label = "サウンド設定", Type = "url", Target = "ms-settings:sound", IconPath = settingsIcon, Glyph = "" },
                new Preset { Category = "システム", Label = "ディスプレイ設定", Type = "url", Target = "ms-settings:display", IconPath = settingsIcon, Glyph = "" },
                new Preset { Category = "システム", Label = "Bluetooth", Type = "url", Target = "ms-settings:bluetooth", IconPath = settingsIcon, Glyph = "" },
                new Preset { Category = "システム", Label = "ネットワーク", Type = "url", Target = "ms-settings:network", IconPath = settingsIcon, Glyph = "" },
                new Preset { Category = "システム", Label = "コントロールパネル", Type = "app", Target = Sys("control.exe") },
                new Preset { Category = "システム", Label = "デバイスマネージャー", Type = "app", Target = Sys("devmgmt.msc") },

                // ---- フォルダ
                new Preset { Category = "フォルダ", Label = "PC", Type = "folder", Target = "shell:MyComputerFolder" },
                new Preset { Category = "フォルダ", Label = "ダウンロード", Type = "folder", Target = Downloads() },
                new Preset { Category = "フォルダ", Label = "デスクトップ", Type = "folder", Target = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) },
                new Preset { Category = "フォルダ", Label = "ドキュメント", Type = "folder", Target = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) },
                new Preset { Category = "フォルダ", Label = "ピクチャ", Type = "folder", Target = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) },
                new Preset { Category = "フォルダ", Label = "ごみ箱", Type = "folder", Target = "shell:RecycleBinFolder" },

                // ---- ツール
                new Preset { Category = "ツール", Label = "エクスプローラー", Type = "app", Target = Win("explorer.exe") },
                new Preset { Category = "ツール", Label = "電卓", Type = "app", Target = Sys("calc.exe") },
                new Preset { Category = "ツール", Label = "メモ帳", Type = "app", Target = Sys("notepad.exe") },
                new Preset { Category = "ツール", Label = "ペイント", Type = "app", Target = Sys("mspaint.exe") },
                new Preset { Category = "ツール", Label = "画面の切り取り", Type = "url", Target = "ms-screenclip:", Glyph = "" },
                new Preset { Category = "ツール", Label = "コマンドプロンプト", Type = "app", Target = Sys("cmd.exe") },
                new Preset { Category = "ツール", Label = "PowerShell", Type = "app", Target = Sys(@"WindowsPowerShell\v1.0\powershell.exe") },
            };
            // Windows ターミナルは入っているときだけ
            var wt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\wt.exe");
            if (File.Exists(wt)) list.Add(new Preset { Category = "ツール", Label = "ターミナル", Type = "app", Target = wt });
            // ---- 操作（音量・再生・ロック）
            foreach (var a in Actions.All)
                list.Add(new Preset { Category = "操作", Label = a.Label, Type = "action", Target = a.Id, Glyph = a.Glyph });
            // 存在しないアプリ（古い Windows など）は出さない
            list.RemoveAll(p => p.Type == "app" && !File.Exists(p.Target));
            return list;
        }
    }
}
