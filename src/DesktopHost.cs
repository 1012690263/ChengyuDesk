using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Chengyu
{
    // Integrates Chengyu Desk into the native Windows 10 / Windows 11 (including 24H2-26H2)
    // desktop layer: owned by Progman/WorkerW (survives Win+D), excluded from Taskbar/Alt+Tab/Peek,
    // pinned strictly behind normal application windows, with DWM per-pixel transparent overlay
    // and mouse interaction passthrough for Wallpaper Engine / Lively / live wallpaper engines.
    internal static class DesktopHost
    {
        const int GWL_STYLE = -16;
        const int GWLP_HWNDPARENT = -8;
        const int GWL_EXSTYLE = -20;
        const long WS_POPUP = 0x80000000L;
        const long WS_CHILD = 0x40000000L;
        const long WS_CLIPCHILDREN = 0x02000000L;
        const long WS_CLIPSIBLINGS = 0x04000000L;
        const long WS_CAPTION = 0x00C00000L;
        const long WS_THICKFRAME = 0x00040000L;
        const long WS_EX_TOOLWINDOW = 0x00000080L;
        const long WS_EX_APPWINDOW = 0x00040000L;
        const int DWMWA_EXCLUDED_FROM_PEEK = 12;
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWA_BORDER_COLOR = 34;
        const int DWMWCP_DONOTROUND = 1;
        const int DWMWA_COLOR_NONE = unchecked((int)0xFFFFFFFE);
        const uint WM_MOUSEMOVE = 0x0200;
        const uint WM_LBUTTONDOWN = 0x0201;
        const uint WM_LBUTTONUP = 0x0202;
        const int SW_HIDE = 0;
        const int SW_SHOW = 5;
        const uint SWP_NOSIZE = 0x0001;
        const uint SWP_NOMOVE = 0x0002;
        const uint SWP_NOACTIVATE = 0x0010;
        const uint SWP_FRAMECHANGED = 0x0020;
        const uint SWP_SHOWWINDOW = 0x0040;
        internal static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        internal static readonly IntPtr HWND_TOP = IntPtr.Zero;

        static bool weHidSystemIcons;
        static IntPtr cachedListView = IntPtr.Zero;
        static IntPtr attachedHost = IntPtr.Zero;
        static IntPtr cachedWallpaperHwnd = IntPtr.Zero;
        static long lastWallpaperProbeTick;
        static string cachedWeExe;

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        struct MARGINS
        {
            public int leftWidth;
            public int rightWidth;
            public int topHeight;
            public int bottomHeight;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc cb, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        static extern IntPtr ChildWindowFromPointEx(IntPtr hWndParent, POINT pt, uint uFlags);

        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int cmd);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int w, int h, uint flags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        internal static void FindShellDesktop(out IntPtr host, out IntPtr listView)
        {
            host = IntPtr.Zero;
            listView = IntPtr.Zero;
            IntPtr progman = FindWindow("Progman", null);
            IntPtr defView = IntPtr.Zero;

            // Windows 11 24H2 / 25H2 / 26H2: SHELLDLL_DefView lives directly under Progman.
            if (progman != IntPtr.Zero)
            {
                defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            }

            // Windows 10 / Windows 11 23H2: SHELLDLL_DefView may live under a WorkerW window.
            if (defView == IntPtr.Zero)
            {
                IntPtr foundDef = IntPtr.Zero;
                EnumWindows(delegate(IntPtr h, IntPtr l) {
                    IntPtr dv = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (dv != IntPtr.Zero)
                    {
                        foundDef = dv;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
                defView = foundDef;
            }

            if (defView != IntPtr.Zero)
            {
                IntPtr parent = GetParent(defView);
                host = parent != IntPtr.Zero ? parent : progman;
                listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
                if (listView == IntPtr.Zero)
                    listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
            }
            else
            {
                host = progman;
            }
        }

        internal static bool IsAttachedChild(IntPtr hwnd)
        {
            return hwnd != IntPtr.Zero && attachedHost != IntPtr.Zero &&
                   IsWindow(attachedHost) && GetParent(hwnd) == attachedHost;
        }

        internal static bool Attach(IntPtr hwnd, Rectangle workArea)
        {
            if (hwnd == IntPtr.Zero) return false;
            IntPtr host, listView;
            FindShellDesktop(out host, out listView);
            if (listView != IntPtr.Zero) cachedListView = listView;

            // Hide from Taskbar and Alt+Tab.
            SetToolWindowStyle(hwnd, true);

            // Exclude from Aero Peek / Win+Tab app preview.
            try
            {
                int exclude = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_EXCLUDED_FROM_PEEK, ref exclude, sizeof(int));
            }
            catch { }

            // Parent directly inside Progman (Win11 24H2-26H2) or SHELLDLL_DefView's WorkerW (Win10)
            // as a real WS_CHILD positioned at HWND_TOP (above WorkerW / Wallpaper Engine, below all apps).
            // Because WS_CHILD windows are NOT returned by EnumWindows(), Wallpaper Engine's
            // "Other application maximized/fullscreen: Pause" rule will NEVER pause the live wallpaper!
            if (host != IntPtr.Zero && IsWindow(host))
            {
                long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
                style = (style & ~WS_POPUP & ~WS_CAPTION & ~WS_THICKFRAME) | WS_CHILD | WS_CLIPCHILDREN | WS_CLIPSIBLINGS;
                SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
                SetParent(hwnd, host);
                attachedHost = host;
                PositionInHost(hwnd, workArea);
                return true;
            }

            attachedHost = IntPtr.Zero;
            PinToBottom(hwnd);
            return false;
        }

        internal static void PositionInHost(IntPtr hwnd, Rectangle workArea)
        {
            if (!IsAttachedChild(hwnd)) return;
            POINT topLeft = new POINT { X = workArea.X, Y = workArea.Y };
            ScreenToClient(attachedHost, ref topLeft);
            SetWindowPos(hwnd, HWND_TOP, topLeft.X, topLeft.Y, workArea.Width, workArea.Height,
                SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        }

        internal static void PinAboveWallpaper(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            if (IsAttachedChild(hwnd))
            {
                // Inside Progman, HWND_TOP keeps us strictly above WorkerW / Wallpaper Engine
                // while Progman itself remains behind all normal user application windows.
                SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            else
            {
                PinToBottom(hwnd);
            }
        }

        internal static void FocusHost(IntPtr hwnd)
        {
            if (IsAttachedChild(hwnd) && attachedHost != IntPtr.Zero)
                SetForegroundWindow(attachedHost);
        }

        internal static void EnsureAttached(IntPtr hwnd, Rectangle workArea)
        {
            if (hwnd == IntPtr.Zero) return;
            if (!IsAttachedChild(hwnd))
                Attach(hwnd, workArea);
            else
                PinAboveWallpaper(hwnd);
        }

        internal static void Detach(IntPtr hwnd)
        {
            RestoreSystemIcons();
            if (hwnd == IntPtr.Zero) { attachedHost = IntPtr.Zero; return; }
            if (GetParent(hwnd) != IntPtr.Zero)
            {
                SetParent(hwnd, IntPtr.Zero);
            }
            attachedHost = IntPtr.Zero;
            long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            style = (style & ~WS_CHILD) | WS_POPUP | WS_CLIPCHILDREN | WS_CLIPSIBLINGS;
            SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
            SetWindowLongPtr(hwnd, GWLP_HWNDPARENT, IntPtr.Zero);
            SetToolWindowStyle(hwnd, false);
            try
            {
                int exclude = 0;
                DwmSetWindowAttribute(hwnd, DWMWA_EXCLUDED_FROM_PEEK, ref exclude, sizeof(int));
            }
            catch { }
            SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_FRAMECHANGED);
        }

        internal static void PinToBottom(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        static void SetToolWindowStyle(IntPtr hwnd, bool toolWindow)
        {
            long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            if (toolWindow)
                style = (style | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
            else
                style = (style & ~WS_EX_TOOLWINDOW) | WS_EX_APPWINDOW;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | 0x0004 | SWP_FRAMECHANGED);
        }

        internal static void SetSystemIconsHidden(bool hide)
        {
            if (hide)
            {
                IntPtr host, listView;
                FindShellDesktop(out host, out listView);
                if (listView != IntPtr.Zero) cachedListView = listView;
                if (cachedListView != IntPtr.Zero && IsWindow(cachedListView) && IsWindowVisible(cachedListView))
                {
                    ShowWindow(cachedListView, SW_HIDE);
                    weHidSystemIcons = true;
                }
            }
            else
            {
                RestoreSystemIcons();
            }
        }

        internal static void RestoreSystemIcons()
        {
            if (!weHidSystemIcons) return;
            weHidSystemIcons = false;
            try
            {
                if (cachedListView != IntPtr.Zero && IsWindow(cachedListView))
                {
                    ShowWindow(cachedListView, SW_SHOW);
                    return;
                }
                IntPtr host, listView;
                FindShellDesktop(out host, out listView);
                if (listView != IntPtr.Zero && IsWindow(listView))
                    ShowWindow(listView, SW_SHOW);
            }
            catch { }
        }

        internal static void MinimizeOtherWindows()
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                shellType.InvokeMember("ToggleDesktop", System.Reflection.BindingFlags.InvokeMethod, null, shell, null);
            }
            catch { }
        }

        // Enable or disable DWM Sheet-of-Glass per-pixel alpha transparency so WebView2's
        // DirectComposition transparent background reveals Wallpaper Engine / live wallpapers below.
        internal static void SetTransparentFrame(IntPtr hwnd, bool transparent)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                var margins = transparent
                    ? new MARGINS { leftWidth = -1, rightWidth = -1, topHeight = -1, bottomHeight = -1 }
                    : new MARGINS { leftWidth = 0, rightWidth = 0, topHeight = 0, bottomHeight = 0 };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                int corner = DWMWCP_DONOTROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

                int border = transparent ? DWMWA_COLOR_NONE : unchecked((int)0xFFFFFFFF);
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
            }
            catch { }
        }

        static string EngineDisplayName(string procLower)
        {
            if (procLower == "wallpaper64" || procLower == "wallpaper32") return "Wallpaper Engine";
            if (procLower.StartsWith("lively")) return "Lively Wallpaper";
            if (procLower.StartsWith("sucrose")) return "Sucrose Wallpaper";
            if (procLower.Contains("rainwallpaper")) return "RainWallpaper";
            if (procLower.Contains("wallpaperalive")) return "Wallpaper Alive";
            if (procLower.Contains("upupoo")) return "UPUPOO 动态壁纸";
            if (procLower.Contains("desktoplivewallpapers")) return "Desktop Live Wallpapers";
            return "";
        }

        static string SafeProcessName(uint pid)
        {
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                    return p.ProcessName ?? "";
            }
            catch { return ""; }
        }

        static IntPtr ProbeLiveWallpaperWindow(out string winClass, out string winProc)
        {
            IntPtr found = IntPtr.Zero;
            string foundCls = "", foundProc = "";
            var containers = new List<IntPtr>();
            IntPtr progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero) containers.Add(progman);

            EnumWindows(delegate(IntPtr h, IntPtr l) {
                var sb = new StringBuilder(64);
                GetClassName(h, sb, sb.Capacity);
                if (sb.ToString() == "WorkerW" && IsWindowVisible(h))
                    containers.Add(h);
                return true;
            }, IntPtr.Zero);

            foreach (IntPtr host in containers)
            {
                EnumChildWindows(host, delegate(IntPtr child, IntPtr l) {
                    if (!IsWindowVisible(child)) return true;
                    var sb = new StringBuilder(128);
                    GetClassName(child, sb, sb.Capacity);
                    string cls = sb.ToString();
                    if (cls == "SHELLDLL_DefView" || cls == "SysListView32" || cls == "SysHeader32" || cls == "WorkerW")
                        return true;
                    uint pid;
                    GetWindowThreadProcessId(child, out pid);
                    string pn = SafeProcessName(pid);
                    string low = pn.ToLowerInvariant();
                    if (cls.StartsWith("WPE", StringComparison.OrdinalIgnoreCase) ||
                        EngineDisplayName(low).Length > 0)
                    {
                        found = child;
                        foundCls = cls;
                        foundProc = pn;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
                if (found != IntPtr.Zero) break;
            }

            winClass = foundCls;
            winProc = foundProc;
            cachedWallpaperHwnd = found;
            lastWallpaperProbeTick = Environment.TickCount;
            return found;
        }

        internal static object DetectLiveWallpaper()
        {
            string winClass, winProc;
            IntPtr hwnd = ProbeLiveWallpaperWindow(out winClass, out winProc);
            string engine = EngineDisplayName((winProc ?? "").ToLowerInvariant());
            string proc = winProc ?? "";
            bool running = hwnd != IntPtr.Zero;

            if (!running)
            {
                try
                {
                    foreach (var p in Process.GetProcesses())
                    {
                        try
                        {
                            string low = (p.ProcessName ?? "").ToLowerInvariant();
                            string eng = EngineDisplayName(low);
                            if (eng.Length > 0)
                            {
                                running = true;
                                engine = eng;
                                proc = p.ProcessName;
                                break;
                            }
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
                catch { }
            }
            if (running && engine.Length == 0) engine = "Wallpaper Engine";

            if (cachedWeExe == null)
            {
                try { cachedWeExe = Steam.FindWallpaperEngineExe() ?? ""; }
                catch { cachedWeExe = ""; }
            }

            return new
            {
                running,
                engine,
                process = proc,
                hasWindow = hwnd != IntPtr.Zero,
                windowClass = winClass,
                installedPath = cachedWeExe,
                canLaunch = cachedWeExe.Length > 0
            };
        }

        internal static bool LaunchWallpaperEngine()
        {
            try
            {
                if (cachedWeExe == null) cachedWeExe = Steam.FindWallpaperEngineExe() ?? "";
                if (cachedWeExe.Length > 0 && File.Exists(cachedWeExe))
                {
                    Process.Start(new ProcessStartInfo(cachedWeExe)
                    {
                        WorkingDirectory = Path.GetDirectoryName(cachedWeExe),
                        UseShellExecute = true
                    });
                    return true;
                }
                Process.Start(new ProcessStartInfo("steam://rungameid/431960") { UseShellExecute = true });
                return true;
            }
            catch { return false; }
        }

        // Forward empty-space mouse move / left-click directly to Wallpaper Engine's underlying HWND
        // so interactive Scene / Web / Audio-reactive wallpapers respond seamlessly behind Chengyu.
        internal static void ForwardWallpaperPointer(string kind, int buttons)
        {
            try
            {
                IntPtr target = cachedWallpaperHwnd;
                long now = Environment.TickCount;
                if (target == IntPtr.Zero || !IsWindow(target) || !IsWindowVisible(target) || Math.Abs(now - lastWallpaperProbeTick) > 3500)
                {
                    string c, p;
                    target = ProbeLiveWallpaperWindow(out c, out p);
                }
                if (target == IntPtr.Zero) return;

                Point screenPt = Cursor.Position;
                POINT pt = new POINT { X = screenPt.X, Y = screenPt.Y };
                if (!ScreenToClient(target, ref pt)) return;

                // Drill into nested Web/CEF render child if present (e.g. Wallpaper Engine Web wallpapers).
                for (int depth = 0; depth < 3; depth++)
                {
                    IntPtr child = ChildWindowFromPointEx(target, pt, 0x0001 | 0x0002); // skip invisible/disabled
                    if (child == IntPtr.Zero || child == target) break;
                    target = child;
                    pt = new POINT { X = screenPt.X, Y = screenPt.Y };
                    if (!ScreenToClient(target, ref pt)) return;
                }

                IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
                if (kind == "move")
                    PostMessage(target, WM_MOUSEMOVE, (IntPtr)(buttons & 1), lParam);
                else if (kind == "down")
                    PostMessage(target, WM_LBUTTONDOWN, (IntPtr)1, lParam);
                else if (kind == "up")
                    PostMessage(target, WM_LBUTTONUP, IntPtr.Zero, lParam);
            }
            catch { }
        }
    }
}
