using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Chengyu
{
    // Windows system extensions: user-scoped startup toggle, recycle bin status/empty,
    // fullscreen game/video auto-sleep detection, clipboard paste to local clips, theme IO, safe URL launch.
    internal static class SystemExt
    {
        const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        const string RunValueName = "ChengyuDesk";
        const uint SHERB_NOCONFIRMATION = 0x00000001;
        const uint SHERB_NOPROGRESSUI = 0x00000002;

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct SHQUERYRBINFO
        {
            public int cbSize;
            public long i64Size;
            public long i64NumItems;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHQueryRecycleBin(string rootPath, ref SHQUERYRBINFO info);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHEmptyRecycleBin(IntPtr hwnd, string rootPath, uint flags);

        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int state);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int maxCount);

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        static readonly uint SelfPid = (uint)Process.GetCurrentProcess().Id;

        public static bool GetAutoStart()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key == null) return false;
                    var val = key.GetValue(RunValueName) as string;
                    return !String.IsNullOrEmpty(val);
                }
            }
            catch { return false; }
        }

        public static bool SetAutoStart(bool enable, bool allowWrite)
        {
            if (!allowWrite) return enable;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return false;
                    if (enable)
                        key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
                    else
                        key.DeleteValue(RunValueName, false);
                }
                return GetAutoStart();
            }
            catch { return GetAutoStart(); }
        }

        public static object QueryRecycleBin()
        {
            try
            {
                var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
                int hr = SHQueryRecycleBin(null, ref info);
                if (hr == 0) return new { count = info.i64NumItems, bytes = info.i64Size };
            }
            catch { }
            return new { count = 0L, bytes = 0L };
        }

        public static object EmptyRecycleBin(IntPtr hwnd)
        {
            try
            {
                SHEmptyRecycleBin(hwnd, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI);
            }
            catch { }
            return QueryRecycleBin();
        }

        public static bool IsFullscreenBusy(IntPtr selfHwnd)
        {
            try
            {
                int qstate;
                if (SHQueryUserNotificationState(out qstate) == 0)
                {
                    // 2 = QUNS_BUSY, 3 = QUNS_RUNNING_D3D_FULL_SCREEN, 4 = QUNS_PRESENTATION_MODE
                    if (qstate == 2 || qstate == 3 || qstate == 4) return true;
                }
            }
            catch { }

            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == selfHwnd) return false;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == SelfPid) return false;

                var cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" ||
                    c.StartsWith("WPE", StringComparison.OrdinalIgnoreCase))
                    return false;

                RECT r;
                if (!GetWindowRect(fg, out r)) return false;
                var scr = Screen.FromHandle(fg).Bounds;
                // Borderless fullscreen game or fullscreen browser video covers full monitor bounds (including taskbar area)
                return r.Left <= scr.Left + 2 && r.Top <= scr.Top + 2 &&
                       r.Right >= scr.Right - 2 && r.Bottom >= scr.Bottom - 2;
            }
            catch { return false; }
        }

        public static object ReadClipboard(string profileDir)
        {
            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    var list = Clipboard.GetFileDropList();
                    var items = new List<object>();
                    foreach (string p in list)
                    {
                        if (Library.Local(p) && (File.Exists(p) || Directory.Exists(p)))
                            items.Add(Library.Item(p));
                        if (items.Count >= 40) break;
                    }
                    if (items.Count > 0) return new { kind = "files", items = items.ToArray() };
                }
                if (Clipboard.ContainsImage())
                {
                    using (Image img = Clipboard.GetImage())
                    {
                        if (img != null)
                        {
                            string dir = Path.Combine(profileDir, "Clips");
                            Directory.CreateDirectory(dir);
                            string file = Path.Combine(dir, "clip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                            img.Save(file, ImageFormat.Png);
                            return new { kind = "image", item = Library.Item(file) };
                        }
                    }
                }
                if (Clipboard.ContainsText())
                {
                    string text = Clipboard.GetText();
                    if (!String.IsNullOrWhiteSpace(text))
                        return new { kind = "text", text = text.Length > 3000 ? text.Substring(0, 3000) : text };
                }
            }
            catch { }
            return new { kind = "empty" };
        }

        public static bool CopyText(string text)
        {
            try
            {
                if (!String.IsNullOrEmpty(text)) Clipboard.SetText(text);
                return true;
            }
            catch { return false; }
        }

        public static string SaveTheme(IWin32Window owner, string jsonText)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "导出澄屿桌面主题方案";
                dlg.Filter = "澄屿主题文件 (*.cytheme)|*.cytheme|JSON 文件 (*.json)|*.json";
                dlg.DefaultExt = "cytheme";
                dlg.AddExtension = true;
                dlg.FileName = "澄屿主题_" + DateTime.Now.ToString("yyyyMMdd") + ".cytheme";
                if (dlg.ShowDialog(owner) != DialogResult.OK) return "";
                File.WriteAllText(dlg.FileName, jsonText ?? "{}", new UTF8Encoding(false));
                return dlg.FileName;
            }
        }

        public static string LoadTheme(IWin32Window owner)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "导入澄屿桌面主题方案";
                dlg.Filter = "澄屿主题文件 (*.cytheme;*.json)|*.cytheme;*.json";
                if (dlg.ShowDialog(owner) != DialogResult.OK) return "";
                return File.ReadAllText(dlg.FileName, Encoding.UTF8);
            }
        }

        public static void OpenUrl(string raw)
        {
            Uri uri;
            if (!Uri.TryCreate(raw, UriKind.Absolute, out uri))
                throw new InvalidOperationException("网址格式无效");
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("仅允许打开 http / https 网址");
            using (Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })) { }
        }
    }
}
