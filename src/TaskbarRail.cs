using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Chengyu
{
    // Ultra-lightweight native TopMost floating vertical taskbar (~3 MB RAM, 0.00% idle GPU).
    // Renders crisp 32-bit per-pixel ARGB frosted glass via UpdateLayeredWindow, stays visible over
    // maximized applications (optional SHAppBarMessage workspace reservation), and smoothly glides
    // in/out on left-edge mouse hover when Auto-Hide is enabled.
    internal sealed class TaskbarRail : Form
    {
        internal sealed class PinSpec
        {
            public string Name;
            public string Path;
            public string Icon;
            public string Kind;
            public string TargetLower;
        }

        sealed class WinSpec
        {
            public string Hwnd;
            public string Title;
            public string Proc;
            public string Path;
            public string Cls;
            public string AppKey;
            public bool Minimized;
            public bool Active;
        }

        sealed class Slot
        {
            public string Id;
            public string Kind; // "brand", "search", "matrix", "pin", "live", "settings", "wifi", "battery", "clock"
            public string Label;
            public string Tip;
            public string Path;
            public string CustomIcon;
            public int PinIndex = -1;
            public List<WinSpec> Wins;
            public Rectangle Rect;
            public bool IsRunning { get { return Wins != null && Wins.Count > 0; } }
            public bool IsActive { get { return Wins != null && Wins.Any(w => w.Active); } }
            public bool AllMinimized { get { return Wins != null && Wins.Count > 0 && Wins.All(w => w.Minimized); } }
        }

        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_TOPMOST = 0x00000008;
        const byte AC_SRC_OVER = 0;
        const byte AC_SRC_ALPHA = 1;
        const int ULW_ALPHA = 2;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObj);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT tme);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);

        [StructLayout(LayoutKind.Sequential)]
        struct TRACKMOUSEEVENT { public int cbSize; public uint dwFlags; public IntPtr hwndTrack; public uint dwHoverTime; }

        readonly Action<string, string> onAction;
        readonly Dictionary<string, Bitmap> iconBitmaps = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> iconLoading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> runningOrder = new List<string>();
        readonly List<Slot> slots = new List<Slot>();
        readonly Timer edgeTimer = new Timer { Interval = 45 };
        readonly Timer animTimer = new Timer { Interval = 15 };
        readonly Timer clockTimer = new Timer { Interval = 15000 };
        readonly ToolTip tip = new ToolTip { InitialDelay = 260, ReshowDelay = 120, AutoPopDelay = 4500 };

        List<PinSpec> pins = new List<PinSpec>();
        List<WinSpec> windows = new List<WinSpec>();
        Screen targetScreen = Screen.PrimaryScreen;
        Rectangle dockBounds;
        int railWidth = 68;
        float dpiScale = 1f;
        int scrollOffset;
        int maxScroll;
        int hoverIndex = -1;
        int popupDepth;
        bool darkTheme;
        bool autoHide;
        bool hideNativeTaskbar;
        bool mouseInside;
        bool revealed = true;
        bool hiddenForFullscreen;
        bool trackingLeave;
        bool directClose;
        float slidePos = 1f; // 1 = fully visible, 0 = hidden off left edge
        float slideTarget = 1f;
        long leaveTick;
        long edgeTouchTick;
        string wifiName = "网络";
        int wifiSpeed = -1;
        bool wifiOnline = true;
        int batteryPct = -1;
        bool batteryCharging;
        string lastClock = "";
        string lastTipText = "";
        int separatorY = -1;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                return cp;
            }
        }

        public TaskbarRail(Action<string, string> actionHandler)
        {
            onAction = actionHandler;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AllowDrop = true;
            Text = "澄屿任务栏";

            edgeTimer.Tick += OnEdgeTick;
            animTimer.Tick += OnAnimTick;
            clockTimer.Tick += delegate {
                string now = DateTime.Now.ToString("HH:mm");
                if (now != lastClock) { lastClock = now; Redraw(); }
            };
        }

        public int RailWidth { get { return railWidth; } }
        public bool IsAutoHide { get { return autoHide; } }
        public bool IsHiddenNativeTaskbar { get { return hideNativeTaskbar; } }
        public void AllowDirectClose() { directClose = true; edgeTimer.Stop(); animTimer.Stop(); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            edgeTimer.Start();
            clockTimer.Start();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)TaskbarHost.AppBarCallbackMsg)
            {
                // Keep position accurate if Windows notifies AppBar change
                BeginInvoke(new Action(UpdateLayoutBounds));
                return;
            }
            if (m.Msg == 0x0021) // WM_MOUSEACTIVATE
            {
                m.Result = (IntPtr)3; // MA_NOACTIVATE — never steal focus on click
                return;
            }
            if (m.Msg == 0x02A3) // WM_MOUSELEAVE
            {
                trackingLeave = false;
                mouseInside = false;
                leaveTick = Environment.TickCount;
                if (hoverIndex != -1) { hoverIndex = -1; ClearTip(); Redraw(); }
                return;
            }
            base.WndProc(ref m);
        }

        public void Configure(Screen scr, bool dark, bool autoHideBar, bool hideTaskbar, List<PinSpec> newPins)
        {
            bool autoChanged = autoHide != autoHideBar;
            targetScreen = scr ?? Screen.PrimaryScreen;
            darkTheme = dark;
            autoHide = autoHideBar;
            hideNativeTaskbar = hideTaskbar;
            if (newPins != null)
            {
                pins = newPins;
                foreach (var p in pins)
                {
                    if (String.IsNullOrEmpty(p.TargetLower) && !String.IsNullOrEmpty(p.Path) && !p.Path.StartsWith("@"))
                        p.TargetLower = (Library.ResolveTarget(p.Path) ?? "").ToLowerInvariant();
                }
            }

            try
            {
                uint winDpi = IsHandleCreated ? GetDpiForWindow(Handle) : 0;
                dpiScale = winDpi >= 96 ? winDpi / 96f : Math.Max(1f, DeviceDpi / 96f);
            }
            catch { dpiScale = Math.Max(1f, DeviceDpi / 96f); }
            railWidth = Math.Max(52, Math.Min(88, (int)Math.Round(48 * dpiScale)));

            TaskbarHost.SetNativeTaskbarHidden(hideNativeTaskbar && Visible);
            UpdateLayoutBounds();

            if (autoHide)
            {
                if (autoChanged || !mouseInside)
                {
                    revealed = false;
                    slideTarget = 0f;
                    if (!animTimer.Enabled) animTimer.Start();
                }
            }
            else
            {
                revealed = true;
                slidePos = 1f;
                slideTarget = 1f;
                ApplySlidePosition();
            }
            RebuildSlots();
            Redraw();
        }

        public void SetSystemStatus(string ssid, int speed, bool online, int battery, bool charging)
        {
            bool dirty = ssid != wifiName || speed != wifiSpeed || online != wifiOnline ||
                         battery != batteryPct || charging != batteryCharging;
            wifiName = String.IsNullOrEmpty(ssid) ? (online ? "已连接网络" : "未连接网络") : ssid;
            wifiSpeed = speed;
            wifiOnline = online;
            batteryPct = battery;
            batteryCharging = charging;
            if (dirty && Visible && IsHandleCreated) Redraw();
        }

        public void UpdateWindows(object[] rawList)
        {
            var parsed = new List<WinSpec>();
            if (rawList != null)
            {
                foreach (var obj in rawList)
                {
                    var t = obj.GetType();
                    parsed.Add(new WinSpec
                    {
                        Hwnd = Convert.ToString(t.GetProperty("hwnd").GetValue(obj, null)),
                        Title = Convert.ToString(t.GetProperty("title").GetValue(obj, null)),
                        Proc = Convert.ToString(t.GetProperty("proc").GetValue(obj, null)),
                        Path = Convert.ToString(t.GetProperty("path").GetValue(obj, null)),
                        Cls = Convert.ToString(t.GetProperty("cls").GetValue(obj, null)),
                        AppKey = Convert.ToString(t.GetProperty("appKey").GetValue(obj, null)),
                        Minimized = Convert.ToBoolean(t.GetProperty("minimized").GetValue(obj, null)),
                        Active = Convert.ToBoolean(t.GetProperty("active").GetValue(obj, null))
                    });
                }
            }
            windows = parsed;
            if (IsHandleCreated && Visible)
            {
                RebuildSlots();
                Redraw();
            }
        }

        public void SetFullscreenYield(bool fullscreenBusy)
        {
            if (hiddenForFullscreen == fullscreenBusy) return;
            hiddenForFullscreen = fullscreenBusy;
            if (!IsHandleCreated || !Visible) return;
            if (fullscreenBusy && !autoHide)
            {
                // Yield cleanly during fullscreen games/videos unless user slides mouse to left edge
                revealed = false;
                slideTarget = 0f;
                if (!animTimer.Enabled) animTimer.Start();
            }
            else if (!fullscreenBusy && !autoHide)
            {
                revealed = true;
                slideTarget = 1f;
                if (!animTimer.Enabled) animTimer.Start();
            }
        }

        public void UpdateLayoutBounds()
        {
            if (!IsHandleCreated) return;
            Rectangle fullArea = hideNativeTaskbar ? targetScreen.Bounds : targetScreen.WorkingArea;
            if (Visible && !autoHide)
            {
                dockBounds = TaskbarHost.RegisterLeftAppBar(Handle, fullArea, railWidth);
            }
            else
            {
                TaskbarHost.UnregisterAppBar();
                dockBounds = new Rectangle(fullArea.Left, fullArea.Top, railWidth, fullArea.Height);
            }
            ApplySlidePosition();
            RebuildSlots();
            Redraw();
        }

        void ApplySlidePosition()
        {
            if (!IsHandleCreated || dockBounds.Width <= 0 || dockBounds.Height <= 0) return;
            int offset = (int)Math.Round((1f - slidePos) * (railWidth + 4));
            int x = dockBounds.Left - offset;
            // Keep 1px sensor slice only via Cursor polling; completely off-screen when slidePos == 0
            SetWindowPos(Handle, HWND_TOPMOST, x, dockBounds.Top, dockBounds.Width, dockBounds.Height, 0x0010 | 0x0040);
        }

        void OnEdgeTick(object sender, EventArgs e)
        {
            if (!IsHandleCreated || !Visible) return;
            if (hideNativeTaskbar) TaskbarHost.KeepNativeTaskbarHidden();

            bool autoMode = autoHide || hiddenForFullscreen;
            if (!autoMode) return;

            Point cur = Cursor.Position;
            bool inY = cur.Y >= dockBounds.Top && cur.Y <= dockBounds.Bottom;
            bool atLeftEdge = inY && cur.X <= dockBounds.Left + 2 && cur.X >= dockBounds.Left - 4;
            bool insideBar = inY && cur.X >= dockBounds.Left && cur.X <= dockBounds.Left + railWidth + 6;

            if (!revealed)
            {
                if (atLeftEdge)
                {
                    if (edgeTouchTick == 0) edgeTouchTick = Environment.TickCount;
                    int delay = hiddenForFullscreen ? 260 : 50;
                    if (Math.Abs(Environment.TickCount - edgeTouchTick) >= delay)
                    {
                        revealed = true;
                        slideTarget = 1f;
                        if (!animTimer.Enabled) animTimer.Start();
                    }
                }
                else edgeTouchTick = 0;
            }
            else
            {
                edgeTouchTick = 0;
                if (insideBar || mouseInside || popupDepth > 0)
                {
                    leaveTick = Environment.TickCount;
                }
                else
                {
                    if (leaveTick == 0) leaveTick = Environment.TickCount;
                    if (Math.Abs(Environment.TickCount - leaveTick) > 420)
                    {
                        revealed = false;
                        slideTarget = 0f;
                        hoverIndex = -1;
                        ClearTip();
                        if (!animTimer.Enabled) animTimer.Start();
                    }
                }
            }
        }

        void OnAnimTick(object sender, EventArgs e)
        {
            float diff = slideTarget - slidePos;
            if (Math.Abs(diff) < 0.015f)
            {
                slidePos = slideTarget;
                ApplySlidePosition();
                animTimer.Stop();
                return;
            }
            slidePos += diff * 0.28f;
            ApplySlidePosition();
        }

        static string ExeStem(string p)
        {
            if (String.IsNullOrEmpty(p) || p.StartsWith("@") || p.StartsWith("steam:")) return "";
            string file = Path.GetFileName(p).ToLowerInvariant();
            if (!file.EndsWith(".exe")) return "";
            string stem = file.Substring(0, file.Length - 4);
            if (stem == "explorer" || stem == "launcher" || stem == "update" || stem == "setup" ||
                stem == "uninstall" || stem == "helper" || stem == "svchost" || stem == "cmd" || stem == "powershell")
                return "";
            return stem;
        }

        static string FriendlyName(string proc, string title)
        {
            string low = (proc ?? "").ToLowerInvariant();
            switch (low)
            {
                case "msedge": return "Edge 浏览器";
                case "chrome": return "Chrome 浏览器";
                case "firefox": return "Firefox";
                case "explorer": return "文件资源管理器";
                case "code": return "Visual Studio Code";
                case "wechat": case "weixin": return "微信";
                case "qq": return "QQ";
                case "cloudmusic": return "网易云音乐";
                case "qqmusic": return "QQ 音乐";
                case "sodamusic": return "汽水音乐";
                case "spotify": return "Spotify";
                case "steam": case "steamwebhelper": return "Steam";
                case "wps": return "WPS Office";
                case "taskmgr": return "任务管理器";
                case "notepad": return "记事本";
                case "windowsterminal": return "终端";
                case "blender": return "Blender";
                case "clash-verge": return "Clash Verge";
                case "antigravity": return "Antigravity";
                case "systemsettings": return "系统设置";
                case "calculatorapp": return "计算器";
            }
            if (!String.IsNullOrEmpty(proc)) return proc;
            return !String.IsNullOrEmpty(title) ? (title.Length > 18 ? title.Substring(0, 18) : title) : "应用";
        }

        void RebuildSlots()
        {
            slots.Clear();
            separatorY = -1;
            int w = dockBounds.Width > 0 ? dockBounds.Width : railWidth;
            int h = dockBounds.Height > 0 ? dockBounds.Height : targetScreen.Bounds.Height;
            int btn = Math.Max(38, (int)Math.Round(w * 0.78));
            int padX = (w - btn) / 2;
            int gap = Math.Max(5, (int)Math.Round(btn * 0.14));
            int y = (int)Math.Round(12 * dpiScale);

            // Top utility buttons
            slots.Add(new Slot { Id = "brand", Kind = "brand", Label = "澄屿桌面", Tip = "澄屿桌面（单击显示桌面 / 右键任务栏菜单）", Rect = new Rectangle(padX, y, btn, btn) });
            y += btn + gap + (int)Math.Round(2 * dpiScale);
            int utilH = Math.Max(32, (int)Math.Round(btn * 0.86));
            slots.Add(new Slot { Id = "search", Kind = "search", Label = "搜索", Tip = "极速搜索 / 计算器 (Ctrl + K)", Rect = new Rectangle(padX, y, btn, utilH) });
            y += utilH + gap;
            slots.Add(new Slot { Id = "matrix", Kind = "matrix", Label = "3D 格子", Tip = "3D 棱镜格子 (Ctrl + M)", Rect = new Rectangle(padX, y, btn, utilH) });
            y += utilH + gap + (int)Math.Round(10 * dpiScale);

            int appAreaTop = y;
            int bottomItemH = Math.Max(28, (int)Math.Round(27 * dpiScale));
            int batItemH = Math.Max(34, (int)Math.Round(32 * dpiScale));
            int clkItemH = Math.Max(26, (int)Math.Round(24 * dpiScale));
            int bGap = Math.Max(3, (int)Math.Round(3 * dpiScale));
            int bottomTotalH = bottomItemH * 5 + batItemH + clkItemH + bGap * 7 + (int)Math.Round(24 * dpiScale);
            int appAreaBottom = Math.Max(appAreaTop + btn, h - bottomTotalH);

            // Group open windows by appKey with stable ordering
            var groups = new Dictionary<string, List<WinSpec>>(StringComparer.OrdinalIgnoreCase);
            foreach (var win in windows)
            {
                string key = !String.IsNullOrEmpty(win.AppKey) ? win.AppKey : ("hwnd:" + win.Hwnd);
                List<WinSpec> list;
                if (!groups.TryGetValue(key, out list)) { list = new List<WinSpec>(); groups[key] = list; }
                list.Add(win);
            }
            runningOrder.RemoveAll(k => !groups.ContainsKey(k));
            foreach (var k in groups.Keys) if (!runningOrder.Contains(k)) runningOrder.Add(k);

            var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var appSlots = new List<Slot>();

            for (int i = 0; i < pins.Count; i++)
            {
                var p = pins[i];
                string pLow = (p.Path ?? "").ToLowerInvariant();
                string matchedKey = null;
                if (pLow == "@pc" && groups.ContainsKey("explorer") && !claimed.Contains("explorer"))
                {
                    matchedKey = "explorer";
                }
                else
                {
                    string target = !String.IsNullOrEmpty(p.TargetLower) ? p.TargetLower : pLow;
                    string stem = ExeStem(target);
                    foreach (var kv in groups)
                    {
                        if (claimed.Contains(kv.Key)) continue;
                        var first = kv.Value[0];
                        string wPath = (first.Path ?? "").ToLowerInvariant();
                        string wProc = (first.Proc ?? "").ToLowerInvariant();
                        if ((!String.IsNullOrEmpty(target) && wPath == target) || (!String.IsNullOrEmpty(stem) && wProc == stem))
                        {
                            matchedKey = kv.Key;
                            break;
                        }
                    }
                }
                List<WinSpec> matchedWins = null;
                if (matchedKey != null) { claimed.Add(matchedKey); matchedWins = groups[matchedKey]; }
                string tipText = p.Name;
                if (matchedWins != null && matchedWins.Count > 0)
                    tipText = matchedWins.Count > 1 ? p.Name + "（" + matchedWins.Count + " 个窗口）" : p.Name + " · " + matchedWins[0].Title;
                appSlots.Add(new Slot
                {
                    Id = "pin:" + i,
                    Kind = "pin",
                    Label = p.Name,
                    Tip = tipText,
                    Path = p.Path,
                    CustomIcon = p.Icon,
                    PinIndex = i,
                    Wins = matchedWins
                });
            }

            int liveStartIndex = appSlots.Count;
            foreach (var k in runningOrder)
            {
                if (claimed.Contains(k)) continue;
                var list = groups[k];
                var first = list[0];
                string name = FriendlyName(first.Proc, first.Title);
                string tipText = list.Count > 1 ? name + "（" + list.Count + " 个窗口）" : name + " · " + first.Title;
                appSlots.Add(new Slot
                {
                    Id = "live:" + k,
                    Kind = "live",
                    Label = name,
                    Tip = tipText,
                    Path = first.Path,
                    Wins = list
                });
            }

            // Layout app slots with virtual scroll
            int step = btn + gap;
            int totalH = appSlots.Count * step + (appSlots.Count > liveStartIndex && liveStartIndex > 0 ? 10 : 0);
            int availH = Math.Max(1, appAreaBottom - appAreaTop);
            maxScroll = Math.Max(0, totalH - availH);
            if (scrollOffset > maxScroll) scrollOffset = maxScroll;
            if (scrollOffset < 0) scrollOffset = 0;

            int curY = appAreaTop - scrollOffset;
            for (int i = 0; i < appSlots.Count; i++)
            {
                if (i == liveStartIndex && liveStartIndex > 0)
                {
                    int sy = curY + 2;
                    if (sy >= appAreaTop && sy <= appAreaBottom) separatorY = sy;
                    curY += 10;
                }
                var s = appSlots[i];
                s.Rect = new Rectangle(padX, curY, btn, btn);
                if (s.Rect.Bottom > appAreaTop + 2 && s.Rect.Top < appAreaBottom - 2)
                {
                    slots.Add(s);
                    EnsureIconLoaded(s);
                }
                curY += step;
            }

            // Bottom system & desktop tool buttons (+, 拖动布局, 设置, 后台托盘 ^, Wi-Fi, 电池, 时钟)
            int by = h - (int)Math.Round(8 * dpiScale);
            by -= clkItemH;
            lastClock = DateTime.Now.ToString("HH:mm");
            slots.Add(new Slot { Id = "clock", Kind = "clock", Label = lastClock, Tip = DateTime.Now.ToString("yyyy年M月d日 dddd") + "（点击打开日历待办）", Rect = new Rectangle(2, by, w - 4, clkItemH) });
            by -= (batItemH + bGap);
            string batTip = batteryPct >= 0 ? ("电池电量 " + batteryPct + "%" + (batteryCharging ? "（充电中）" : "")) : "电源设置";
            slots.Add(new Slot { Id = "battery", Kind = "battery", Label = batteryPct >= 0 ? batteryPct + "%" : "", Tip = batTip, Rect = new Rectangle(padX, by, btn, batItemH) });
            by -= (bottomItemH + bGap);
            string wifiTip = wifiOnline ? (wifiName + (wifiSpeed > 0 ? " · " + wifiSpeed + " Mbps" : "")) : "网络未连接";
            slots.Add(new Slot { Id = "wifi", Kind = "wifi", Label = "网络", Tip = wifiTip + "（点击管理网络）", Rect = new Rectangle(padX, by, btn, bottomItemH) });
            by -= (bottomItemH + bGap);
            slots.Add(new Slot { Id = "tray", Kind = "tray", Label = "后台托盘", Tip = "后台托盘（查看、唤出或关闭最小化到右下角的后台应用）", Rect = new Rectangle(padX, by, btn, bottomItemH) });
            by -= (bottomItemH + bGap + (int)Math.Round(4 * dpiScale));
            slots.Add(new Slot { Id = "settings", Kind = "settings", Label = "设置", Tip = "个性化设置", Rect = new Rectangle(padX, by, btn, bottomItemH) });
            by -= (bottomItemH + bGap);
            slots.Add(new Slot { Id = "layout", Kind = "layout", Label = "调整布局", Tip = "调整桌面布局（自由拖动所有组件）", Rect = new Rectangle(padX, by, btn, bottomItemH) });
            by -= (bottomItemH + bGap);
            slots.Add(new Slot { Id = "add", Kind = "add", Label = "添加", Tip = "添加分组、贴纸、悬浮图标或映射文件夹", Rect = new Rectangle(padX, by, btn, bottomItemH) });
        }

        string IconKeyFor(Slot s)
        {
            if (!String.IsNullOrEmpty(s.CustomIcon)) return "file:" + s.CustomIcon;
            if (!String.IsNullOrEmpty(s.Path) && !s.Path.StartsWith("@")) return "app:" + s.Path;
            if (s.IsRunning && s.Wins[0] != null) return "hwnd:" + s.Wins[0].Hwnd;
            return "";
        }

        void EnsureIconLoaded(Slot s)
        {
            string key = IconKeyFor(s);
            if (String.IsNullOrEmpty(key)) return;
            lock (iconBitmaps) { if (iconBitmaps.ContainsKey(key)) return; }
            lock (iconLoading) { if (!iconLoading.Add(key)) return; }

            Task.Run(() => {
                Bitmap bmp = null;
                try
                {
                    if (key.StartsWith("file:"))
                    {
                        string f = key.Substring(5);
                        if (File.Exists(f))
                            using (var img = Image.FromFile(f)) bmp = new Bitmap(img, new Size(48, 48));
                    }
                    else
                    {
                        string dataUrl = key.StartsWith("app:") ? Library.AppIcon(key.Substring(4))
                            : WindowsList.WindowIconData(key.Substring(5));
                        if (!String.IsNullOrEmpty(dataUrl))
                        {
                            int comma = dataUrl.IndexOf(',');
                            if (comma > 0)
                            {
                                byte[] bytes = Convert.FromBase64String(dataUrl.Substring(comma + 1));
                                using (var ms = new MemoryStream(bytes))
                                using (var img = Image.FromStream(ms))
                                    bmp = new Bitmap(img);
                            }
                        }
                    }
                }
                catch { }
                lock (iconBitmaps) { if (bmp != null) iconBitmaps[key] = bmp; }
                lock (iconLoading) { iconLoading.Remove(key); }
                if (bmp != null && IsHandleCreated && !IsDisposed)
                {
                    try { BeginInvoke(new Action(Redraw)); } catch { }
                }
            });
        }

        static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public void Redraw()
        {
            if (!IsHandleCreated || IsDisposed || dockBounds.Width <= 0 || dockBounds.Height <= 0) return;
            int w = dockBounds.Width, h = dockBounds.Height;
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    // Translucent crystal glass rail backdrop matching Chengyu theme
                    Color topBg = darkTheme ? Color.FromArgb(204, 22, 24, 38) : Color.FromArgb(196, 249, 247, 253);
                    Color botBg = darkTheme ? Color.FromArgb(214, 16, 18, 30) : Color.FromArgb(182, 238, 242, 252);
                    using (var bgBrush = new LinearGradientBrush(new Rectangle(0, 0, w, h), topBg, botBg, 90f))
                        g.FillRectangle(bgBrush, 0, 0, w - 1, h);

                    // Subtle prismatic right border bevel
                    using (var rim = new LinearGradientBrush(new Point(0, 0), new Point(0, h),
                        darkTheme ? Color.FromArgb(95, 114, 228, 255) : Color.FromArgb(170, 255, 255, 255),
                        darkTheme ? Color.FromArgb(90, 200, 142, 255) : Color.FromArgb(120, 180, 198, 235)))
                    using (var pen = new Pen(rim, 1f))
                        g.DrawLine(pen, w - 1, 0, w - 1, h);

                    Color ink = darkTheme ? Color.FromArgb(242, 244, 252) : Color.FromArgb(38, 37, 49);
                    Color muted = darkTheme ? Color.FromArgb(185, 190, 212) : Color.FromArgb(96, 98, 114);
                    Color accent = darkTheme ? Color.FromArgb(255, 177, 206) : Color.FromArgb(155, 70, 101);
                    Color hoverFill = darkTheme ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(115, 255, 255, 255);
                    Color activeFill = darkTheme ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(165, 255, 255, 255);
                    Color divColor = darkTheme ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(42, 38, 37, 49);

                    // Dividers below top buttons, between pinned/running apps, and above bottom area
                    if (slots.Count >= 3)
                    {
                        int d1 = slots[2].Rect.Bottom + 5;
                        using (var p = new Pen(divColor, 1f)) g.DrawLine(p, w * 0.28f, d1, w * 0.72f, d1);
                    }
                    if (separatorY > 0)
                    {
                        using (var p = new Pen(divColor, 1f)) g.DrawLine(p, w * 0.26f, separatorY, w * 0.74f, separatorY);
                    }
                    var addSlot = slots.FirstOrDefault(s => s.Kind == "add");
                    if (addSlot != null)
                    {
                        int d2 = addSlot.Rect.Top - 5;
                        using (var p = new Pen(divColor, 1f)) g.DrawLine(p, w * 0.28f, d2, w * 0.72f, d2);
                    }
                    var traySlot = slots.FirstOrDefault(s => s.Kind == "tray");
                    if (traySlot != null)
                    {
                        int d3 = traySlot.Rect.Top - 3;
                        using (var p = new Pen(divColor, 1f)) g.DrawLine(p, w * 0.30f, d3, w * 0.70f, d3);
                    }

                    // Draw each slot
                    for (int i = 0; i < slots.Count; i++)
                    {
                        var s = slots[i];
                        bool hovered = i == hoverIndex;
                        if (s.IsActive || hovered)
                        {
                            using (var path = RoundedRect(s.Rect, 10))
                            using (var br = new SolidBrush(s.IsActive ? activeFill : hoverFill))
                                g.FillPath(br, path);
                            if (s.IsActive)
                            {
                                using (var path = RoundedRect(s.Rect, 10))
                                using (var pen = new Pen(darkTheme ? Color.FromArgb(80, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255), 1f))
                                    g.DrawPath(pen, path);
                            }
                        }

                        // Native taskbar left-edge running/active indicator pill
                        if (s.IsRunning)
                        {
                            int pillW = Math.Max(3, (int)Math.Round(3.2f * dpiScale));
                            int pillH = (int)Math.Round((s.IsActive ? 18 : (s.AllMinimized ? 6 : 10)) * dpiScale);
                            Color pillCol = s.IsActive ? accent : Color.FromArgb(s.AllMinimized ? 120 : 185, ink);
                            var pr = new Rectangle(1, s.Rect.Y + (s.Rect.Height - pillH) / 2, pillW, pillH);
                            using (var ppath = RoundedRect(pr, Math.Max(1, pillW / 2)))
                            using (var pbr = new SolidBrush(pillCol))
                                g.FillPath(pbr, ppath);
                        }

                        DrawSlotContent(g, s, ink, muted, accent, hovered);

                        // Multi-window count badge
                        if (s.Wins != null && s.Wins.Count > 1)
                        {
                            string cnt = s.Wins.Count > 9 ? "9+" : s.Wins.Count.ToString();
                            int bd = Math.Max(14, (int)Math.Round(13 * dpiScale));
                            var cr = new Rectangle(s.Rect.Right - bd, s.Rect.Bottom - bd, bd, bd);
                            using (var br = new SolidBrush(darkTheme ? Color.FromArgb(240, 240, 248) : Color.FromArgb(36, 34, 44)))
                                g.FillEllipse(br, cr);
                            using (var f = new Font("Segoe UI", Math.Max(9f, 9f * dpiScale), FontStyle.Bold, GraphicsUnit.Pixel))
                            using (var tb = new SolidBrush(darkTheme ? Color.FromArgb(32, 32, 46) : Color.White))
                            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                                g.DrawString(cnt, f, tb, cr, sf);
                        }
                    }
                }

                // Present 32bpp premultiplied alpha directly to DWM (0 flicker, cached on GPU)
                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
                try
                {
                    hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                    oldBmp = SelectObject(memDc, hBmp);
                    int offset = (int)Math.Round((1f - slidePos) * (railWidth + 4));
                    var dst = new POINT { X = dockBounds.Left - offset, Y = dockBounds.Top };
                    var size = new SIZE { cx = w, cy = h };
                    var src = new POINT { X = 0, Y = 0 };
                    var blend = new BLENDFUNCTION { BlendOp = AC_SRC_OVER, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = AC_SRC_ALPHA };
                    UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, ULW_ALPHA);
                }
                finally
                {
                    if (oldBmp != IntPtr.Zero) SelectObject(memDc, oldBmp);
                    if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
                    DeleteDC(memDc);
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        void DrawSlotContent(Graphics g, Slot s, Color ink, Color muted, Color accent, bool hovered)
        {
            int cx = s.Rect.X + s.Rect.Width / 2;
            int cy = s.Rect.Y + s.Rect.Height / 2;

            if (s.Kind == "brand")
            {
                // Chengyu sailboat logo
                float sc = Math.Min(s.Rect.Width, s.Rect.Height) / 34f;
                var state = g.Save();
                g.TranslateTransform(cx - 16 * sc, cy - 16 * sc);
                g.ScaleTransform(sc, sc);
                using (var br = new SolidBrush(ink))
                {
                    using (var p1 = new GraphicsPath())
                    {
                        p1.AddLines(new[] { new PointF(16.2f, 4f), new PointF(16.2f, 20.5f), new PointF(5f, 20.5f) });
                        p1.CloseFigure();
                        g.FillPath(br, p1);
                    }
                    using (var p2 = new GraphicsPath())
                    {
                        p2.AddLines(new[] { new PointF(18.4f, 10f), new PointF(27f, 20.5f), new PointF(18.4f, 20.5f) });
                        p2.CloseFigure();
                        g.FillPath(br, p2);
                    }
                    using (var p3 = new GraphicsPath())
                    {
                        p3.AddLines(new[] { new PointF(3f, 22.8f), new PointF(29f, 22.8f), new PointF(24f, 26.8f), new PointF(8f, 26.8f) });
                        p3.CloseFigure();
                        g.FillPath(br, p3);
                    }
                }
                g.Restore(state);
                return;
            }

            if (s.Kind == "search")
            {
                float d = dpiScale;
                using (var pen = new Pen(ink, 1.7f * d) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawEllipse(pen, cx - 7 * d, cy - 7 * d, 11 * d, 11 * d);
                    g.DrawLine(pen, cx + 2.5f * d, cy + 2.5f * d, cx + 7.5f * d, cy + 7.5f * d);
                }
                return;
            }

            if (s.Kind == "matrix")
            {
                float d = dpiScale;
                using (var br = new SolidBrush(ink))
                {
                    for (int r = -1; r <= 1; r++)
                        for (int c = -1; c <= 1; c++)
                            g.FillRectangle(br, cx + (c * 5 - 1.5f) * d, cy + (r * 5 - 1.5f) * d, 3.2f * d, 3.2f * d);
                }
                return;
            }

            if (s.Kind == "add")
            {
                float d = dpiScale;
                using (var pen = new Pen(ink, 1.75f * d) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, cx - 6.5f * d, cy, cx + 6.5f * d, cy);
                    g.DrawLine(pen, cx, cy - 6.5f * d, cx, cy + 6.5f * d);
                }
                return;
            }

            if (s.Kind == "layout")
            {
                // 4-way move/drag arrows icon matching the original left rail layout button
                float d = dpiScale;
                using (var pen = new Pen(ink, 1.55f * d) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLine(pen, cx - 7 * d, cy, cx + 7 * d, cy);
                    g.DrawLine(pen, cx, cy - 7 * d, cx, cy + 7 * d);
                    g.DrawLines(pen, new[] { new PointF(cx - 2.3f * d, cy - 4.7f * d), new PointF(cx, cy - 7 * d), new PointF(cx + 2.3f * d, cy - 4.7f * d) });
                    g.DrawLines(pen, new[] { new PointF(cx - 2.3f * d, cy + 4.7f * d), new PointF(cx, cy + 7 * d), new PointF(cx + 2.3f * d, cy + 4.7f * d) });
                    g.DrawLines(pen, new[] { new PointF(cx - 4.7f * d, cy - 2.3f * d), new PointF(cx - 7 * d, cy), new PointF(cx - 4.7f * d, cy + 2.3f * d) });
                    g.DrawLines(pen, new[] { new PointF(cx + 4.7f * d, cy - 2.3f * d), new PointF(cx + 7 * d, cy), new PointF(cx + 4.7f * d, cy + 2.3f * d) });
                }
                return;
            }

            if (s.Kind == "settings")
            {
                float d = dpiScale;
                using (var pen = new Pen(ink, 1.6f * d) { StartCap = LineCap.Round })
                using (var br = new SolidBrush(ink))
                {
                    g.DrawLine(pen, cx - 7 * d, cy - 4 * d, cx + 7 * d, cy - 4 * d);
                    g.DrawLine(pen, cx - 7 * d, cy + 4 * d, cx + 7 * d, cy + 4 * d);
                    g.FillEllipse(br, cx - 4 * d, cy - 6.5f * d, 5 * d, 5 * d);
                    g.FillEllipse(br, cx + 1 * d, cy + 1.5f * d, 5 * d, 5 * d);
                }
                return;
            }

            if (s.Kind == "tray")
            {
                // System tray overflow chevron (^) matching native taskbar hidden icons button
                float d = dpiScale;
                bool open = activeTray != null && !activeTray.IsDisposed && activeTray.Visible;
                Color tc = (open || hovered) ? accent : ink;
                using (var pen = new Pen(tc, 1.85f * d) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    if (open)
                        g.DrawLines(pen, new[] { new PointF(cx - 5.2f * d, cy - 2.2f * d), new PointF(cx, cy + 3.0f * d), new PointF(cx + 5.2f * d, cy - 2.2f * d) });
                    else
                        g.DrawLines(pen, new[] { new PointF(cx - 5.2f * d, cy + 2.2f * d), new PointF(cx, cy - 3.0f * d), new PointF(cx + 5.2f * d, cy + 2.2f * d) });
                }
                return;
            }

            if (s.Kind == "wifi")
            {
                float d = dpiScale;
                Color wc = wifiOnline ? ink : muted;
                using (var pen = new Pen(wc, 1.6f * d) { StartCap = LineCap.Round })
                using (var br = new SolidBrush(wc))
                {
                    g.DrawArc(pen, cx - 9 * d, cy - 6 * d, 18 * d, 16 * d, 225, 90);
                    g.DrawArc(pen, cx - 6 * d, cy - 3 * d, 12 * d, 11 * d, 225, 90);
                    g.FillEllipse(br, cx - 1.6f * d, cy + 3.5f * d, 3.2f * d, 3.2f * d);
                }
                return;
            }

            if (s.Kind == "battery")
            {
                float d = dpiScale;
                Color bc = batteryCharging ? Color.FromArgb(18, 150, 108) : (batteryPct >= 0 && batteryPct <= 20 ? Color.FromArgb(224, 73, 84) : ink);
                using (var pen = new Pen(bc, 1.4f * d))
                using (var br = new SolidBrush(bc))
                {
                    g.DrawRectangle(pen, cx - 8 * d, cy - 11 * d, 14 * d, 8 * d);
                    g.FillRectangle(br, cx + 6 * d, cy - 9 * d, 2 * d, 4 * d);
                    float fillW = batteryPct >= 0 ? Math.Max(1.5f * d, 10f * d * batteryPct / 100f) : 8f * d;
                    g.FillRectangle(br, cx - 6 * d, cy - 9 * d, fillW, 4 * d);
                }
                if (batteryPct >= 0)
                {
                    using (var f = new Font("Segoe UI", 10.5f * d, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var br = new SolidBrush(ink))
                    using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center })
                        g.DrawString(batteryPct + "%", f, br, cx, cy + 0.5f * d, sf);
                }
                return;
            }

            if (s.Kind == "clock")
            {
                float d = dpiScale;
                using (var f = new Font("Segoe UI Variable", 12.5f * d, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var br = new SolidBrush(ink))
                using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(lastClock, f, br, s.Rect, sf);
                return;
            }

            // App Icon (Pinned or Live Running)
            int icoSize = Math.Max(22, (int)Math.Round(s.Rect.Width * (hovered ? 0.72 : 0.66)));
            var ir = new Rectangle(cx - icoSize / 2, cy - icoSize / 2, icoSize, icoSize);
            Bitmap bmp = null;
            string key = IconKeyFor(s);
            if (!String.IsNullOrEmpty(key)) lock (iconBitmaps) { iconBitmaps.TryGetValue(key, out bmp); }

            if (bmp != null)
            {
                g.DrawImage(bmp, ir);
            }
            else if (s.Path == "@pc")
            {
                using (var br = new SolidBrush(Color.FromArgb(36, 130, 236)))
                using (var path = RoundedRect(ir, 5))
                    g.FillPath(br, path);
                using (var pen = new Pen(Color.White, 1.6f))
                    g.DrawRectangle(pen, ir.X + 5, ir.Y + 5, ir.Width - 10, ir.Height - 12);
            }
            else
            {
                Color c1 = Color.FromArgb(79, 198, 255), c2 = Color.FromArgb(50, 104, 233);
                using (var path = RoundedRect(ir, 7))
                using (var br = new LinearGradientBrush(ir, c1, c2, 135f))
                    g.FillPath(br, path);
                string ch = !String.IsNullOrEmpty(s.Label) ? s.Label.Substring(0, 1).ToUpperInvariant() : "?";
                using (var f = new Font("Segoe UI", 10.5f, FontStyle.Bold))
                using (var tb = new SolidBrush(Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(ch, f, tb, ir, sf);
            }
        }

        int HitTest(Point pt)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Rect.Contains(pt)) return i;
            return -1;
        }

        void ClearTip()
        {
            if (lastTipText.Length > 0) { tip.SetToolTip(this, ""); lastTipText = ""; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            mouseInside = true;
            if (!trackingLeave)
            {
                var tme = new TRACKMOUSEEVENT { cbSize = Marshal.SizeOf(typeof(TRACKMOUSEEVENT)), dwFlags = 2, hwndTrack = Handle };
                trackingLeave = TrackMouseEvent(ref tme);
            }
            int idx = HitTest(e.Location);
            if (idx != hoverIndex)
            {
                hoverIndex = idx;
                Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
                string newTip = idx >= 0 ? (slots[idx].Tip ?? slots[idx].Label ?? "") : "";
                if (newTip != lastTipText) { lastTipText = newTip; tip.SetToolTip(this, newTip); }
                Redraw();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (maxScroll <= 0) return;
            scrollOffset = Math.Max(0, Math.Min(maxScroll, scrollOffset - Math.Sign(e.Delta) * 34));
            RebuildSlots();
            Redraw();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int idx = HitTest(e.Location);
            if (e.Button == MouseButtons.Right)
            {
                ShowSlotMenu(idx >= 0 ? slots[idx] : null, PointToScreen(e.Location));
                return;
            }
            if (idx < 0) return;
            var s = slots[idx];

            if (e.Button == MouseButtons.Middle)
            {
                if (!String.IsNullOrEmpty(s.Path)) Library.Open(s.Path, false);
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            switch (s.Kind)
            {
                case "brand": onAction("showDesktop", ""); break;
                case "search": onAction("search", ""); break;
                case "matrix": onAction("matrix", ""); break;
                case "add": onAction("add", ""); break;
                case "layout": onAction("layout", ""); break;
                case "settings": onAction("settings", ""); break;
                case "tray": ToggleTrayPopup(s); break;
                case "wifi": onAction("wifi", ""); break;
                case "battery": Connections.Action("battery"); break;
                case "clock": onAction("calendar", ""); break;
                case "pin":
                case "live":
                    if (!s.IsRunning)
                    {
                        if (!String.IsNullOrEmpty(s.Path)) Library.Open(s.Path, false);
                    }
                    else if (s.Wins.Count == 1)
                    {
                        WindowsList.Toggle(s.Wins[0].Hwnd);
                        onAction("pollWindows", "");
                    }
                    else
                    {
                        ShowWindowSwitcher(s, PointToScreen(new Point(Width + 6, s.Rect.Top)));
                    }
                    break;
            }
        }

        GlassMenu activeMenu;
        TrayPopup activeTray;

        void ToggleTrayPopup(Slot s)
        {
            if (activeTray != null && !activeTray.IsDisposed && activeTray.Visible)
            {
                activeTray.Dismiss();
                activeTray = null;
                Redraw();
                return;
            }
            if (activeMenu != null && !activeMenu.IsDisposed) { activeMenu.Dismiss(); activeMenu = null; }
            var pop = new TrayPopup(
                darkTheme,
                dpiScale,
                delegate { onAction("peekNativeTaskbar", ""); },
                delegate(string msg) { onAction("toast", msg); }
            );
            activeTray = pop;
            popupDepth++;
            pop.FormClosed += delegate {
                if (activeTray == pop) activeTray = null;
                popupDepth = Math.Max(0, popupDepth - 1);
                leaveTick = Environment.TickCount;
                pop.Dispose();
                if (IsHandleCreated && !IsDisposed) Redraw();
            };
            int anchorY = s != null ? PointToScreen(new Point(0, s.Rect.Bottom)).Y : dockBounds.Bottom - 20;
            pop.ShowAt(new Point(dockBounds.Left + railWidth + 8, anchorY));
            Redraw();
        }

        void ShowWindowSwitcher(Slot s, Point screenPt)
        {
            var items = new List<GlassMenu.Entry>();
            foreach (var w in s.Wins)
            {
                var cap = w;
                string txt = cap.Title.Length > 34 ? cap.Title.Substring(0, 34) + "…" : cap.Title;
                items.Add(new GlassMenu.Entry
                {
                    Text = txt,
                    Sub = cap.Active ? "当前活动窗口" : (cap.Minimized ? "已最小化 · 点击还原" : "点击切换到前台"),
                    Badge = cap.Active ? "active" : (cap.Minimized ? "min" : "win"),
                    OnClick = delegate { WindowsList.Focus(cap.Hwnd); onAction("pollWindows", ""); },
                    OnCloseRow = delegate { WindowsList.Close(cap.Hwnd); onAction("pollWindows", ""); }
                });
            }
            items.Add(GlassMenu.Sep());
            if (!String.IsNullOrEmpty(s.Path))
                items.Add(new GlassMenu.Entry { Text = "打开新窗口", Badge = "plus", OnClick = delegate { Library.Open(s.Path, false); } });
            items.Add(new GlassMenu.Entry
            {
                Text = "关闭全部 " + s.Wins.Count + " 个窗口",
                Badge = "close",
                Danger = true,
                OnClick = delegate {
                    foreach (var w in s.Wins) WindowsList.Close(w.Hwnd);
                    onAction("pollWindows", "");
                }
            });
            ShowGlassMenu(s.Label, s.Wins.Count + " 个窗口", items, screenPt);
        }

        void ShowSlotMenu(Slot s, Point screenPt)
        {
            var items = new List<GlassMenu.Entry>();
            string title = "";
            string sub = "";
            if (s != null && (s.Kind == "pin" || s.Kind == "live"))
            {
                title = s.Label;
                sub = s.IsRunning ? (s.Wins.Count > 1 ? s.Wins.Count + " 个窗口" : "运行中") : "已固定";
                if (s.IsRunning)
                {
                    if (s.Wins.Count == 1)
                    {
                        var w = s.Wins[0];
                        items.Add(new GlassMenu.Entry { Text = w.Minimized ? "还原并切换窗口" : "切换到此窗口", Badge = "active", OnClick = delegate { WindowsList.Focus(w.Hwnd); onAction("pollWindows", ""); } });
                        if (!w.Minimized)
                            items.Add(new GlassMenu.Entry { Text = "最小化窗口", Badge = "min", OnClick = delegate { WindowsList.Minimize(w.Hwnd); onAction("pollWindows", ""); } });
                    }
                    else
                    {
                        foreach (var w in s.Wins.Take(6))
                        {
                            var cap = w;
                            items.Add(new GlassMenu.Entry
                            {
                                Text = cap.Title.Length > 28 ? cap.Title.Substring(0, 28) + "…" : cap.Title,
                                Badge = cap.Active ? "active" : (cap.Minimized ? "min" : "win"),
                                OnClick = delegate { WindowsList.Focus(cap.Hwnd); onAction("pollWindows", ""); },
                                OnCloseRow = delegate { WindowsList.Close(cap.Hwnd); onAction("pollWindows", ""); }
                            });
                        }
                    }
                    items.Add(GlassMenu.Sep());
                }
                if (!String.IsNullOrEmpty(s.Path))
                    items.Add(new GlassMenu.Entry { Text = s.IsRunning ? "打开新窗口" : "打开 " + s.Label, Badge = "plus", OnClick = delegate { Library.Open(s.Path, false); } });
                if (s.Kind == "pin")
                    items.Add(new GlassMenu.Entry { Text = "从左侧任务栏取消固定", OnClick = delegate { onAction("unpin", s.PinIndex.ToString()); } });
                else if (!String.IsNullOrEmpty(s.Path))
                    items.Add(new GlassMenu.Entry { Text = "固定到左侧任务栏", Badge = "plus", OnClick = delegate { onAction("pin", s.Label + "\t" + s.Path); } });
                if (s.IsRunning)
                {
                    items.Add(GlassMenu.Sep());
                    items.Add(new GlassMenu.Entry
                    {
                        Text = s.Wins.Count > 1 ? "关闭全部 " + s.Wins.Count + " 个窗口" : "关闭窗口",
                        Badge = "close",
                        Danger = true,
                        OnClick = delegate {
                            foreach (var w in s.Wins) WindowsList.Close(w.Hwnd);
                            onAction("pollWindows", "");
                        }
                    });
                }
            }
            else
            {
                title = "澄屿任务栏";
                items.Add(new GlassMenu.Entry { Text = "显示澄屿桌面 (Win + D)", OnClick = delegate { onAction("showDesktop", ""); } });
                items.Add(new GlassMenu.Entry { Text = "调整桌面布局（拖动组件）", OnClick = delegate { onAction("layout", ""); } });
                items.Add(new GlassMenu.Entry { Text = "添加自由组件 / 分组", Badge = "plus", OnClick = delegate { onAction("add", ""); } });
                items.Add(new GlassMenu.Entry { Text = "后台托盘（查看 / 关闭后台应用）", OnClick = delegate { ToggleTrayPopup(slots.FirstOrDefault(x => x.Kind == "tray")); } });
                items.Add(new GlassMenu.Entry { Text = "极速搜索 (Ctrl + K)", OnClick = delegate { onAction("search", ""); } });
                items.Add(new GlassMenu.Entry { Text = "3D 棱镜格子 (Ctrl + M)", OnClick = delegate { onAction("matrix", ""); } });
                items.Add(GlassMenu.Sep());
                items.Add(new GlassMenu.Entry { Text = "隐藏 Windows 原生任务栏", Badge = hideNativeTaskbar ? "check" : "", OnClick = delegate { onAction("toggleHideTaskbar", hideNativeTaskbar ? "0" : "1"); } });
                items.Add(new GlassMenu.Entry { Text = "自动隐藏左侧栏（移到左边缘滑出）", Badge = autoHide ? "check" : "", OnClick = delegate { onAction("toggleAutoHide", autoHide ? "0" : "1"); } });
                items.Add(GlassMenu.Sep());
                items.Add(new GlassMenu.Entry { Text = "个性化设置", OnClick = delegate { onAction("settings", ""); } });
                items.Add(new GlassMenu.Entry { Text = "暂隐并恢复原桌面", OnClick = delegate { onAction("hideDesk", ""); } });
                items.Add(new GlassMenu.Entry { Text = "退出澄屿桌面", Badge = "close", Danger = true, OnClick = delegate { onAction("quit", ""); } });
            }
            ShowGlassMenu(title, sub, items, new Point(Math.Max(screenPt.X, dockBounds.Left + railWidth + 6), screenPt.Y));
        }

        void ShowGlassMenu(string title, string sub, List<GlassMenu.Entry> items, Point screenPt)
        {
            if (activeMenu != null && !activeMenu.IsDisposed) { activeMenu.Dismiss(); activeMenu = null; }
            var menu = new GlassMenu(title, sub, items, darkTheme, dpiScale);
            activeMenu = menu;
            popupDepth++;
            menu.FormClosed += delegate {
                if (activeMenu == menu) activeMenu = null;
                popupDepth = Math.Max(0, popupDepth - 1);
                leaveTick = Environment.TickCount;
                menu.Dispose();
            };
            menu.ShowAt(screenPt);
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            string p = files[0];
            if (!Library.Local(p)) return;
            string name = Path.GetFileNameWithoutExtension(p);
            onAction("pin", name + "\t" + p);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            edgeTimer.Stop();
            animTimer.Stop();
            if (!directClose && !e.Cancel)
            {
                TaskbarHost.RestoreAll();
                onAction("quit", "");
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (activeTray != null && !activeTray.IsDisposed) { activeTray.Dismiss(); activeTray = null; }
            if (activeMenu != null && !activeMenu.IsDisposed) { activeMenu.Dismiss(); activeMenu = null; }
            edgeTimer.Stop(); edgeTimer.Dispose();
            animTimer.Stop(); animTimer.Dispose();
            clockTimer.Stop(); clockTimer.Dispose();
            tip.Dispose();
            TaskbarHost.UnregisterAppBar();
            lock (iconBitmaps)
            {
                foreach (var b in iconBitmaps.Values) b.Dispose();
                iconBitmaps.Clear();
            }
            base.OnFormClosed(e);
        }
    }
}
