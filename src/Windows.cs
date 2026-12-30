using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Chengyu
{
    // Enumerates, watches (real-time SetWinEventHook), and manages active top-level user application windows
    // (native Windows Taskbar parity: UWP ApplicationFrameHost resolution, active/minimized tracking, toggle focus/minimize).
    internal static class WindowsList
    {
        const int GWL_EXSTYLE = -20;
        const long WS_EX_TOOLWINDOW = 0x00000080L;
        const long WS_EX_APPWINDOW = 0x00040000L;
        const uint GW_OWNER = 4;
        const int DWMWA_CLOAKED = 14;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const int SW_RESTORE = 9;
        const int SW_MINIMIZE = 6;
        const uint WM_CLOSE = 0x0010;
        const uint WM_GETICON = 0x007F;
        const int GCLP_HICON = -14;
        const int GCLP_HICONSM = -34;

        // WinEventHook constants for instant native taskbar sync
        const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
        const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
        const uint EVENT_OBJECT_CREATE = 0x8000;
        const uint EVENT_OBJECT_DESTROY = 0x8001;
        const uint EVENT_OBJECT_SHOW = 0x8002;
        const uint EVENT_OBJECT_HIDE = 0x8003;
        const uint EVENT_OBJECT_NAMECHANGE = 0x800C;

        static readonly uint SelfPid = (uint)Process.GetCurrentProcess().Id;
        static readonly HashSet<string> IgnoredClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow", "ApplicationFrameInputSinkWindow",
            "EdgeUiInputTopWndClass", "NativeHWNDHost", "TaskListThumbnailWnd",
            "MultitaskingViewFrame", "ForegroundStaging"
        };

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        static WinEventDelegate hookDelegate; // keep alive against GC
        static readonly List<IntPtr> hooks = new List<IntPtr>();
        static Action watchCallback;
        static IntPtr lastExternalForeground = IntPtr.Zero;
        static long lastExternalFgLostTick;
        static long lastNotifyTick;

        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int maxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int maxCount);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hWinEventHook);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int attrValue, int attrSize);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr hProcess, int flags, StringBuilder exeName, ref int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr handle);

        static string ProcessPath(uint pid)
        {
            IntPtr proc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (proc == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(520);
                int len = sb.Capacity;
                return QueryFullProcessImageName(proc, 0, sb, ref len) ? sb.ToString(0, len) : "";
            }
            catch { return ""; }
            finally { CloseHandle(proc); }
        }

        // Resolve real app process behind Windows 10/11 UWP ApplicationFrameHost wrapper windows
        static void ResolveRealProcess(IntPtr topHwnd, uint topPid, out string path, out string procName)
        {
            path = ProcessPath(topPid);
            procName = "";
            if (path.Length > 0)
            {
                try { procName = Path.GetFileNameWithoutExtension(path); } catch { }
            }
            if (!String.Equals(procName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                return;

            string realPath = "";
            EnumChildWindows(topHwnd, delegate(IntPtr child, IntPtr l) {
                uint cpid;
                GetWindowThreadProcessId(child, out cpid);
                if (cpid != 0 && cpid != topPid)
                {
                    string cp = ProcessPath(cpid);
                    if (cp.Length > 0)
                    {
                        realPath = cp;
                        return false;
                    }
                }
                return true;
            }, IntPtr.Zero);

            if (realPath.Length > 0)
            {
                path = realPath;
                try { procName = Path.GetFileNameWithoutExtension(realPath); } catch { }
            }
        }

        static bool IsTaskbarWindow(IntPtr h, StringBuilder clsBuf, out uint pid, out string cls)
        {
            pid = 0; cls = "";
            if (!IsWindowVisible(h)) return false;
            if (GetWindowTextLength(h) <= 0) return false;
            GetWindowThreadProcessId(h, out pid);
            if (pid == 0 || pid == SelfPid) return false;

            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            bool isApp = (ex & WS_EX_APPWINDOW) != 0;
            if ((ex & WS_EX_TOOLWINDOW) != 0 && !isApp) return false;
            if (GetWindow(h, GW_OWNER) != IntPtr.Zero && !isApp) return false;

            int cloaked = 0;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                return false;

            clsBuf.Length = 0;
            GetClassName(h, clsBuf, clsBuf.Capacity);
            cls = clsBuf.ToString();
            if (IgnoredClasses.Contains(cls) || cls.StartsWith("WPE", StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        public static void StartWatcher(Action onChanged)
        {
            StopWatcher();
            watchCallback = onChanged;
            hookDelegate = OnWinEvent;
            uint flags = WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS;
            var ranges = new[]
            {
                new[] { EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND },
                new[] { EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND },
                new[] { EVENT_OBJECT_CREATE, EVENT_OBJECT_HIDE },
                new[] { EVENT_OBJECT_NAMECHANGE, EVENT_OBJECT_NAMECHANGE }
            };
            foreach (var r in ranges)
            {
                IntPtr h = SetWinEventHook(r[0], r[1], IntPtr.Zero, hookDelegate, 0, 0, flags);
                if (h != IntPtr.Zero) hooks.Add(h);
            }
        }

        public static void StopWatcher()
        {
            foreach (var h in hooks)
            {
                try { UnhookWinEvent(h); } catch { }
            }
            hooks.Clear();
            watchCallback = null;
        }

        static void OnWinEvent(IntPtr hHook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero) return;
            if (evt >= EVENT_OBJECT_CREATE)
            {
                if (idObject != 0 || idChild != 0) return; // OBJID_WINDOW only
                if (GetParent(hwnd) != IntPtr.Zero) return; // ignore child controls/webviews
                if (evt == EVENT_OBJECT_NAMECHANGE && !IsWindowVisible(hwnd)) return;
            }

            if (evt == EVENT_SYSTEM_FOREGROUND)
            {
                var clsBuf = new StringBuilder(64);
                GetClassName(hwnd, clsBuf, clsBuf.Capacity);
                string c = clsBuf.ToString();
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid != SelfPid && c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd" && c != "Shell_SecondaryTrayWnd")
                {
                    lastExternalForeground = hwnd;
                }
                else
                {
                    lastExternalFgLostTick = Environment.TickCount;
                }
            }

            long now = Environment.TickCount;
            if (Math.Abs(now - lastNotifyTick) < 220) return;
            lastNotifyTick = now;

            var cb = watchCallback;
            if (cb != null) cb();
        }

        public static object[] List()
        {
            var items = new List<object>();
            IntPtr fg = GetForegroundWindow();
            var clsBuf = new StringBuilder(128);

            EnumWindows(delegate(IntPtr h, IntPtr l) {
                uint pid; string cls;
                if (!IsTaskbarWindow(h, clsBuf, out pid, out cls)) return true;

                int titleLen = GetWindowTextLength(h);
                var titleBuf = new StringBuilder(Math.Min(titleLen + 2, 260));
                GetWindowText(h, titleBuf, titleBuf.Capacity);
                string title = titleBuf.ToString().Trim();
                if (title.Length == 0) return true;

                string path, procName;
                ResolveRealProcess(h, pid, out path, out procName);

                string appKey;
                if (String.Equals(cls, "CabinetWClass", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(procName, "explorer", StringComparison.OrdinalIgnoreCase))
                    appKey = "explorer";
                else if (path.Length > 0)
                    appKey = path.ToLowerInvariant();
                else if (procName.Length > 0)
                    appKey = procName.ToLowerInvariant();
                else
                    appKey = "hwnd:" + h.ToInt64();

                items.Add(new
                {
                    hwnd = h.ToInt64().ToString(),
                    title,
                    proc = procName,
                    path,
                    cls,
                    appKey,
                    minimized = IsIconic(h),
                    active = h == fg
                });
                return items.Count < 48;
            }, IntPtr.Zero);

            return items.ToArray();
        }

        public static string WindowIconData(string arg)
        {
            IntPtr h = ParseHandle(arg);
            if (h == IntPtr.Zero) return "";
            try
            {
                IntPtr hIcon = IntPtr.Zero;
                SendMessageTimeout(h, WM_GETICON, (IntPtr)1, IntPtr.Zero, 2, 120, out hIcon); // ICON_BIG
                if (hIcon == IntPtr.Zero) SendMessageTimeout(h, WM_GETICON, (IntPtr)2, IntPtr.Zero, 2, 120, out hIcon); // ICON_SMALL2
                if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(h, GCLP_HICON);
                if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(h, GCLP_HICONSM);
                if (hIcon == IntPtr.Zero) return "";
                using (Icon ic = Icon.FromHandle(hIcon))
                using (Bitmap bmp = ic.ToBitmap())
                using (var ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    return "data:image/png;base64," + Convert.ToBase64String(ms.GetBuffer(), 0, (int)ms.Length);
                }
            }
            catch { return ""; }
        }

        static IntPtr ParseHandle(string arg)
        {
            long val;
            if (!Int64.TryParse(arg, out val) || val == 0) return IntPtr.Zero;
            IntPtr h = new IntPtr(val);
            return IsWindow(h) ? h : IntPtr.Zero;
        }

        public static bool Focus(string arg)
        {
            IntPtr h = ParseHandle(arg);
            if (h == IntPtr.Zero) return false;
            if (IsIconic(h)) ShowWindowAsync(h, SW_RESTORE);
            lastExternalForeground = h;
            return SetForegroundWindow(h);
        }

        // Native taskbar click behavior: restore/focus if minimized or inactive; minimize if already the active foreground app!
        public static bool Toggle(string arg)
        {
            IntPtr h = ParseHandle(arg);
            if (h == IntPtr.Zero) return false;
            if (IsIconic(h))
            {
                ShowWindowAsync(h, SW_RESTORE);
                lastExternalForeground = h;
                return SetForegroundWindow(h);
            }
            IntPtr fg = GetForegroundWindow();
            bool wasJustActive = fg == h || (h == lastExternalForeground && Math.Abs(Environment.TickCount - lastExternalFgLostTick) < 950);
            if (wasJustActive)
            {
                if (lastExternalForeground == h) lastExternalForeground = IntPtr.Zero;
                return ShowWindowAsync(h, SW_MINIMIZE);
            }
            lastExternalForeground = h;
            return SetForegroundWindow(h);
        }

        public static bool Minimize(string arg)
        {
            IntPtr h = ParseHandle(arg);
            if (h == IntPtr.Zero) return false;
            return ShowWindowAsync(h, SW_MINIMIZE);
        }

        public static bool HasUnminimized()
        {
            bool found = false;
            var clsBuf = new StringBuilder(128);
            EnumWindows(delegate(IntPtr h, IntPtr l) {
                uint pid; string cls;
                if (IsIconic(h) || !IsTaskbarWindow(h, clsBuf, out pid, out cls)) return true;
                found = true;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        public static bool Close(string arg)
        {
            IntPtr h = ParseHandle(arg);
            if (h == IntPtr.Zero) return false;
            return PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
