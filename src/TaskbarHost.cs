using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Chengyu
{
    // Safely hides/restores Windows native taskbar (Shell_TrayWnd & secondary monitor taskbars)
    // and manages left-edge Windows AppBar workspace reservation (SHAppBarMessage ABE_LEFT)
    // with guaranteed automatic cleanup on exit, hide, crash, or logoff.
    internal static class TaskbarHost
    {
        const int SW_HIDE = 0;
        const int SW_SHOW = 5;
        const uint ABM_NEW = 0x00000000;
        const uint ABM_REMOVE = 0x00000001;
        const uint ABM_QUERYPOS = 0x00000002;
        const uint ABM_SETPOS = 0x00000003;
        const uint ABE_LEFT = 0;
        internal const uint AppBarCallbackMsg = 0x0400 + 0x57;

        static bool weHidNativeTaskbar;
        static long peekUntilTick;
        static bool appBarRegistered;
        static IntPtr appBarHwnd = IntPtr.Zero;

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder sb, int maxCount);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int cmd);

        [DllImport("user32.dll")]
        static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("shell32.dll")]
        static extern IntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        static List<IntPtr> FindTaskbarWindows()
        {
            var list = new List<IntPtr>();
            IntPtr main = FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) list.Add(main);

            var sb = new System.Text.StringBuilder(64);
            EnumWindows(delegate(IntPtr h, IntPtr l) {
                sb.Length = 0;
                GetClassName(h, sb, sb.Capacity);
                if (sb.ToString() == "Shell_SecondaryTrayWnd") list.Add(h);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        internal static bool IsNativeTaskbarHidden { get { return weHidNativeTaskbar; } }

        internal static void SetNativeTaskbarHidden(bool hide)
        {
            if (hide)
            {
                try
                {
                    foreach (var h in FindTaskbarWindows())
                    {
                        if (IsWindow(h) && IsWindowVisible(h))
                            ShowWindow(h, SW_HIDE);
                    }
                    weHidNativeTaskbar = true;
                }
                catch { }
            }
            else
            {
                RestoreNativeTaskbar();
            }
        }

        internal static void KeepNativeTaskbarHidden()
        {
            if (!weHidNativeTaskbar) return;
            if (peekUntilTick != 0)
            {
                if (Environment.TickCount - peekUntilTick < 0) return;
                peekUntilTick = 0;
            }
            try
            {
                foreach (var h in FindTaskbarWindows())
                {
                    if (IsWindow(h) && IsWindowVisible(h))
                        ShowWindow(h, SW_HIDE);
                }
            }
            catch { }
        }

        // Temporarily reveals Windows' native taskbar (e.g. for accessing app-specific native tray submenus)
        // and automatically re-hides it once the peek window expires.
        internal static void PeekNativeTaskbar(int durationMs)
        {
            if (!weHidNativeTaskbar) return;
            peekUntilTick = Environment.TickCount + Math.Max(3000, durationMs);
            try
            {
                foreach (var h in FindTaskbarWindows())
                {
                    if (IsWindow(h)) ShowWindow(h, SW_SHOW);
                }
            }
            catch { }
        }

        internal static void RestoreNativeTaskbar()
        {
            if (!weHidNativeTaskbar) return;
            weHidNativeTaskbar = false;
            try
            {
                foreach (var h in FindTaskbarWindows())
                {
                    if (IsWindow(h)) ShowWindow(h, SW_SHOW);
                }
            }
            catch { }
        }

        internal static Rectangle RegisterLeftAppBar(IntPtr hwnd, Rectangle area, int width)
        {
            if (hwnd == IntPtr.Zero) return new Rectangle(area.Left, area.Top, width, area.Height);
            try
            {
                if (appBarRegistered && appBarHwnd != hwnd) UnregisterAppBar();
                var abd = new APPBARDATA
                {
                    cbSize = Marshal.SizeOf(typeof(APPBARDATA)),
                    hWnd = hwnd,
                    uCallbackMessage = AppBarCallbackMsg,
                    uEdge = ABE_LEFT
                };
                if (!appBarRegistered)
                {
                    SHAppBarMessage(ABM_NEW, ref abd);
                    appBarRegistered = true;
                    appBarHwnd = hwnd;
                }
                abd.rc = new RECT
                {
                    Left = area.Left,
                    Top = area.Top,
                    Right = area.Left + width,
                    Bottom = area.Bottom
                };
                SHAppBarMessage(ABM_QUERYPOS, ref abd);
                abd.rc.Right = abd.rc.Left + width;
                SHAppBarMessage(ABM_SETPOS, ref abd);
                return new Rectangle(abd.rc.Left, abd.rc.Top, Math.Max(width, abd.rc.Right - abd.rc.Left), Math.Max(200, abd.rc.Bottom - abd.rc.Top));
            }
            catch
            {
                return new Rectangle(area.Left, area.Top, width, area.Height);
            }
        }

        internal static void UnregisterAppBar()
        {
            if (!appBarRegistered) return;
            appBarRegistered = false;
            try
            {
                if (appBarHwnd != IntPtr.Zero)
                {
                    var abd = new APPBARDATA
                    {
                        cbSize = Marshal.SizeOf(typeof(APPBARDATA)),
                        hWnd = appBarHwnd
                    };
                    SHAppBarMessage(ABM_REMOVE, ref abd);
                }
            }
            catch { }
            finally { appBarHwnd = IntPtr.Zero; }
        }

        internal static void RestoreAll()
        {
            UnregisterAppBar();
            RestoreNativeTaskbar();
        }
    }
}
