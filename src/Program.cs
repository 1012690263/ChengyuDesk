using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("澄屿桌面")]
[assembly: AssemblyDescription("3D 棱镜曲面桌面、全局媒体联动与自由画布")]
[assembly: AssemblyProduct("澄屿桌面")]
[assembly: AssemblyVersion("4.0.0.0")]

namespace Chengyu
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Action restoreAll = delegate { DesktopHost.RestoreSystemIcons(); TaskbarHost.RestoreAll(); };
            AppDomain.CurrentDomain.ProcessExit += delegate { restoreAll(); };
            AppDomain.CurrentDomain.UnhandledException += delegate { restoreAll(); };
            Application.ApplicationExit += delegate { restoreAll(); };
            SystemEvents.SessionEnding += delegate { restoreAll(); };
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Chengyu.Desktop.Start" + Desk.ProfileSuffix, out first))
            {
                if (!first) { signal.Set(); return; }
                using (var window = new Desk())
                {
                    var listener = ThreadPool.RegisterWaitForSingleObject(signal, delegate(object o, bool timeout) {
                        if (window.IsHandleCreated && !window.IsDisposed)
                            window.BeginInvoke(new Action(window.BringUp));
                    }, null, Timeout.Infinite, false);
                    try { Application.Run(window); }
                    finally
                    {
                        listener.Unregister(null);
                        restoreAll();
                    }
                }
            }
        }
    }

    internal partial class Desk : Form
    {
        internal static string ProfileSuffix = "";
        readonly WebView2 view = new WebView2();
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChengyuDesk" + ProfileSuffix);
        readonly NotifyIcon tray = new NotifyIcon();
        readonly SemaphoreSlim iconSlots = new SemaphoreSlim(5);
        readonly ToolStripMenuItem trayModeItem = new ToolStripMenuItem();
        readonly ToolStripMenuItem trayHideIconsItem = new ToolStripMenuItem("隐藏原系统桌面图标");
        readonly ToolStripMenuItem trayHideTaskbarItem = new ToolStripMenuItem("隐藏 Windows 原生任务栏");
        readonly ToolStripMenuItem trayAutoHideRailItem = new ToolStripMenuItem("自动隐藏左侧任务栏（左边缘滑出）");
        readonly System.Windows.Forms.Timer sleepTimer = new System.Windows.Forms.Timer { Interval = 2500 };
        readonly System.Windows.Forms.Timer winDebounce = new System.Windows.Forms.Timer { Interval = 140 };
        TaskbarRail rail;
        bool full = true, embedded = true, hideSystemIcons = true, floatingRail = true, hideSystemTaskbar = true, railAutoHide, railDarkTheme, autoSleep = true, sleeping, transparentBackdrop, hotkey, initialized, closing;
        List<TaskbarRail.PinSpec> railPins = new List<TaskbarRail.PinSpec>();
        string lastWifiSsid = "网络";
        int lastWifiSpeed = -1, lastBatteryPct = -1;
        bool lastWifiOnline = true, lastCharging;
        string display = "";
        int dialogDepth;
        const int ToggleId = 0x3283;
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                if (ProfileSuffix == "")
                {
                    // WS_EX_NOREDIRECTIONBITMAP eliminates the opaque GDI backing surface so WebView2's
                    // DirectComposition swapchain composites with true 60fps per-pixel alpha both when
                    // embedded as a WS_CHILD inside Progman (over Wallpaper Engine) and in windowed mode.
                    cp.ExStyle |= 0x00200000;
                    if (embedded)
                    {
                        cp.ExStyle |= 0x00000080;  // WS_EX_TOOLWINDOW
                        cp.ExStyle &= ~0x00040000; // clear WS_EX_APPWINDOW
                    }
                }
                return cp;
            }
        }

        public Desk()
        {
            Text = "澄屿桌面";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            if (ProfileSuffix == ".Tests") Opacity = 0;
            BackColor = Color.FromArgb(24, 28, 42);
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Bounds = area;
            MinimumSize = new Size(Math.Min(area.Width, 820), Math.Min(area.Height, 550));
            view.DefaultBackgroundColor = ProfileSuffix == "" ? Color.Transparent : BackColor;
            view.Dock = DockStyle.Fill;
            Controls.Add(view);
            tray.Icon = Icon;
            tray.Text = "澄屿桌面";
            var menu = new ContextMenuStrip();
            menu.Items.Add("显示澄屿桌面", null, (s, e) => ShowDesktop());
            trayModeItem.Text = "切换为独立小窗口";
            trayModeItem.Click += (s, e) => SetMode(!full, display);
            menu.Items.Add(trayModeItem);
            trayHideIconsItem.CheckOnClick = true;
            trayHideIconsItem.Checked = hideSystemIcons;
            trayHideIconsItem.Click += (s, e) => SetHideSystemIcons(trayHideIconsItem.Checked);
            menu.Items.Add(trayHideIconsItem);
            trayHideTaskbarItem.CheckOnClick = true;
            trayHideTaskbarItem.Checked = hideSystemTaskbar;
            trayHideTaskbarItem.Click += (s, e) => HandleRailAction("toggleHideTaskbar", trayHideTaskbarItem.Checked ? "1" : "0");
            menu.Items.Add(trayHideTaskbarItem);
            trayAutoHideRailItem.CheckOnClick = true;
            trayAutoHideRailItem.Checked = railAutoHide;
            trayAutoHideRailItem.Click += (s, e) => HandleRailAction("toggleAutoHide", trayAutoHideRailItem.Checked ? "1" : "0");
            menu.Items.Add(trayAutoHideRailItem);
            menu.Items.Add("个性化设置", null, (s, e) => { ShowDesktop(); Send(new { evt = "settings" }); });
            menu.Items.Add("暂隐并恢复原桌面", null, (s, e) => HideDesk());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出澄屿桌面", null, (s, e) => QuitApp());
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowDesktop(); };
            Shown += async delegate {
                if (ProfileSuffix == "" && full) ApplyDesktopEmbedding(true);
                await StartView();
            };
            Activated += delegate {
                if (initialized) Send(new { evt = "focus" });
                if (ProfileSuffix == "" && embedded && dialogDepth == 0) DesktopHost.PinAboveWallpaper(Handle);
            };
            Deactivate += delegate {
                if (ProfileSuffix == "" && full && Visible && dialogDepth == 0 && initialized) LowerDesk();
            };
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
            SystemEvents.UserPreferenceChanged += PreferencesChanged;
            sleepTimer.Tick += delegate {
                if (!initialized || ProfileSuffix != "" || !Visible) return;
                if (embedded && dialogDepth == 0 && !DesktopHost.IsAttachedChild(Handle))
                    DesktopHost.Attach(Handle, CurrentWorkArea());
                bool busy = autoSleep && SystemExt.IsFullscreenBusy(Handle);
                if (rail != null && !rail.IsDisposed) rail.SetFullscreenYield(busy);
                if (busy != sleeping)
                {
                    sleeping = busy;
                    Send(new { evt = "sleep", value = sleeping });
                }
            };
            if (ProfileSuffix == "") sleepTimer.Start();
            winDebounce.Tick += delegate {
                winDebounce.Stop();
                if (initialized && !IsDisposed && Visible && !sleeping)
                {
                    Send(new { evt = "windows" });
                    RefreshRailWindowsAsync();
                }
            };
        }

        Screen CurrentScreen()
        {
            return Screen.AllScreens.FirstOrDefault(s => s.DeviceName == display) ?? Screen.PrimaryScreen;
        }

        Rectangle CurrentWorkArea()
        {
            var screen = CurrentScreen();
            if (embedded && hideSystemTaskbar) return screen.Bounds;
            var wa = screen.WorkingArea;
            return new Rectangle(screen.Bounds.Left, wa.Top, screen.Bounds.Width, wa.Height);
        }

        void RefreshRailWindowsAsync()
        {
            if (rail == null || rail.IsDisposed || !rail.Visible) return;
            Task.Run(() => WindowsList.List()).ContinueWith(t => {
                if (t.IsFaulted || IsDisposed || rail == null || rail.IsDisposed) return;
                try { BeginInvoke(new Action(delegate { if (rail != null && !rail.IsDisposed) rail.UpdateWindows(t.Result); })); }
                catch { }
            });
        }

        void ApplyFloatingRailState()
        {
            if (closing || IsDisposed || ProfileSuffix != "") return;
            bool shouldShow = embedded && Visible && floatingRail;
            trayHideTaskbarItem.Checked = hideSystemTaskbar;
            trayAutoHideRailItem.Checked = railAutoHide;

            if (shouldShow)
            {
                if (rail == null || rail.IsDisposed)
                {
                    rail = new TaskbarRail(HandleRailAction);
                    rail.Show();
                }
                else if (!rail.Visible)
                {
                    rail.Show();
                }
                rail.Configure(CurrentScreen(), railDarkTheme, railAutoHide, hideSystemTaskbar, railPins);
                rail.SetSystemStatus(lastWifiSsid, lastWifiSpeed, lastWifiOnline, lastBatteryPct, lastCharging);
                RefreshRailWindowsAsync();
            }
            else
            {
                if (rail != null && !rail.IsDisposed && rail.Visible) rail.Hide();
                TaskbarHost.UnregisterAppBar();
                if (!embedded || !Visible || !hideSystemTaskbar)
                    TaskbarHost.RestoreNativeTaskbar();
                else
                    TaskbarHost.SetNativeTaskbarHidden(true);
            }

            if (embedded && IsHandleCreated && DesktopHost.IsAttachedChild(Handle))
                DesktopHost.PositionInHost(Handle, CurrentWorkArea());

            if (initialized)
            {
                Send(new
                {
                    evt = "railState",
                    active = shouldShow,
                    floatingRail,
                    hideSystemTaskbar,
                    railAutoHide
                });
            }
        }

        void HandleRailAction(string action, string arg)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(delegate { HandleRailAction(action, arg); })); return; }
            switch (action)
            {
                case "showDesktop": ShowDesktop(); break;
                case "search": ShowDesktop(); Send(new { evt = "railAction", action = "search" }); break;
                case "matrix": ShowDesktop(); Send(new { evt = "railAction", action = "matrix" }); break;
                case "add": ShowDesktop(); Send(new { evt = "railAction", action = "add" }); break;
                case "layout": ShowDesktop(); Send(new { evt = "railAction", action = "layout" }); break;
                case "settings": ShowDesktop(); Send(new { evt = "settings" }); break;
                case "wifi": ShowDesktop(); Send(new { evt = "railAction", action = "wifi" }); break;
                case "calendar": ShowDesktop(); Send(new { evt = "railAction", action = "calendar" }); break;
                case "pin": Send(new { evt = "railAction", action = "pin", arg }); break;
                case "unpin": Send(new { evt = "railAction", action = "unpin", arg }); break;
                case "pollWindows":
                    Task.Delay(180).ContinueWith(_ => {
                        if (!IsDisposed) try { BeginInvoke(new Action(delegate { Send(new { evt = "windows" }); RefreshRailWindowsAsync(); })); } catch { }
                    });
                    break;
                case "toggleHideTaskbar":
                    hideSystemTaskbar = arg == "1";
                    ApplyFloatingRailState();
                    break;
                case "toggleAutoHide":
                    railAutoHide = arg == "1";
                    ApplyFloatingRailState();
                    break;
                case "peekNativeTaskbar":
                    TaskbarHost.PeekNativeTaskbar(12000);
                    Send(new { evt = "toast", text = "已临时显示 Windows 原生任务栏与系统托盘（12 秒后自动恢复隐藏）" });
                    break;
                case "toast":
                    if (!String.IsNullOrEmpty(arg)) Send(new { evt = "toast", text = arg });
                    break;
                case "hideDesk": HideDesk(); break;
                case "quit": if (!closing && !IsDisposed) BeginInvoke(new Action(QuitApp)); break;
            }
        }

        void QuitApp()
        {
            if (closing) return;
            closing = true;
            sleepTimer.Stop();
            winDebounce.Stop();
            WindowsList.StopWatcher();
            if (ProfileSuffix == "")
            {
                if (rail != null && !rail.IsDisposed)
                {
                    rail.AllowDirectClose();
                    rail.Hide();
                    rail.Close();
                    rail.Dispose();
                    rail = null;
                }
                TaskbarHost.RestoreAll();
                DesktopHost.RestoreSystemIcons();
                Hide();
                if (IsHandleCreated) DesktopHost.Detach(Handle);
            }
            Close();
            Application.Exit();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (transparentBackdrop)
            {
                e.Graphics.Clear(Color.Black);
                return;
            }
            base.OnPaintBackground(e);
        }

        void SetTransparentBackdrop(bool enable)
        {
            transparentBackdrop = enable;
            BackColor = enable ? Color.Black : Color.FromArgb(24, 28, 42);
            view.BackColor = BackColor;
            try { view.DefaultBackgroundColor = enable ? Color.Transparent : BackColor; }
            catch { }
            if (IsHandleCreated)
            {
                if (!DesktopHost.IsAttachedChild(Handle))
                    DesktopHost.SetTransparentFrame(Handle, enable);
                Invalidate(true);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            hotkey = ProfileSuffix == "" && RegisterHotKey(Handle, ToggleId, 0x4003, (uint)Keys.Space);
            if (ProfileSuffix == "" && full) ApplyDesktopEmbedding(true);
            if (transparentBackdrop) DesktopHost.SetTransparentFrame(Handle, true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!e.Cancel)
            {
                closing = true;
                sleepTimer.Stop();
                winDebounce.Stop();
                WindowsList.StopWatcher();
                if (ProfileSuffix == "")
                {
                    if (rail != null && !rail.IsDisposed)
                    {
                        rail.AllowDirectClose();
                        rail.Close();
                        rail.Dispose();
                        rail = null;
                    }
                    TaskbarHost.RestoreAll();
                    DesktopHost.RestoreSystemIcons();
                    Hide();
                    if (IsHandleCreated) DesktopHost.Detach(Handle);
                }
            }
            base.OnFormClosing(e);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (hotkey) UnregisterHotKey(Handle, ToggleId);
            if (ProfileSuffix == "") DesktopHost.Detach(Handle);
            else DesktopHost.RestoreSystemIcons();
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            // Keep embedded desktop pinned in the right Z-order:
            // - When attached as WS_CHILD of Progman: stay at HWND_TOP inside Progman (above Wallpaper Engine).
            // - When falling back to top-level owner mode: stay at HWND_BOTTOM (below normal app windows).
            if (m.Msg == 0x0046 && ProfileSuffix == "" && embedded && dialogDepth == 0)
            {
                var wp = (DesktopHost.WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(DesktopHost.WINDOWPOS));
                wp.hwndInsertAfter = DesktopHost.IsAttachedChild(Handle) ? DesktopHost.HWND_TOP : DesktopHost.HWND_BOTTOM;
                wp.flags &= ~0x0004u; // apply Z-order
                Marshal.StructureToPtr(wp, m.LParam, false);
            }
            if (m.Msg == 0x312 && m.WParam.ToInt32() == ToggleId)
            {
                if (dialogDepth == 0)
                {
                    if (!Visible) BringUp();
                    else if (embedded && WindowsList.HasUnminimized()) ShowDesktop();
                    else HideDesk();
                }
                return;
            }
            // Prevent Win+M / minimize commands from collapsing the embedded desktop layer.
            if (m.Msg == 0x112 && (m.WParam.ToInt64() & 0xfff0L) == 0xf020L && ProfileSuffix == "")
            {
                if (embedded) return;
                HideDesk();
                return;
            }
            base.WndProc(ref m);
        }

        void ApplyDesktopEmbedding(bool enable)
        {
            if (ProfileSuffix != "") return;
            embedded = enable;
            ShowInTaskbar = !enable;
            trayModeItem.Text = enable ? "切换为独立小窗口" : "切回桌面嵌入模式";
            if (!IsHandleCreated) return;
            if (enable)
            {
                DesktopHost.Attach(Handle, CurrentWorkArea());
                DesktopHost.SetSystemIconsHidden(hideSystemIcons && Visible);
            }
            else
            {
                DesktopHost.Detach(Handle);
            }
            ApplyFloatingRailState();
            if (transparentBackdrop && !DesktopHost.IsAttachedChild(Handle))
                DesktopHost.SetTransparentFrame(Handle, true);
        }

        void SetHideSystemIcons(bool hide)
        {
            hideSystemIcons = hide;
            trayHideIconsItem.Checked = hide;
            if (ProfileSuffix == "" && embedded && Visible)
                DesktopHost.SetSystemIconsHidden(hide);
            else if (!hide)
                DesktopHost.RestoreSystemIcons();
            if (initialized) Send(new { evt = "desktop", embedded, hideSystemIcons });
        }

        void DisplayChanged(object sender, EventArgs e)
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(delegate { SetMode(full, display); }));
        }

        void PreferencesChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.Desktop && IsHandleCreated && initialized)
                BeginInvoke(new Action(delegate {
                    if (full) SetMode(true, display);
                    Send(new { evt = "wallpaper", path = Shell.WallpaperPath() });
                }));
        }

        void LowerDesk()
        {
            if (DesktopHost.IsAttachedChild(Handle)) return;
            SetWindowPos(Handle, DesktopHost.HWND_BOTTOM, 0, 0, 0, 0, 0x13);
        }

        public void ShowDesktop()
        {
            if (dialogDepth != 0) return;
            if (!Visible) BringUp();
            if (ProfileSuffix == "" && embedded)
            {
                DesktopHost.EnsureAttached(Handle, CurrentWorkArea());
                if (WindowsList.HasUnminimized()) DesktopHost.MinimizeOtherWindows();
                DesktopHost.FocusHost(Handle);
                view.Focus();
            }
            else
            {
                BringUp();
            }
        }

        T RunModalDialog<T>(Func<IWin32Window, T> body)
        {
            dialogDepth++;
            Form helper = null;
            try
            {
                if (ProfileSuffix == "" && embedded)
                {
                    helper = new Form
                    {
                        FormBorderStyle = FormBorderStyle.None,
                        ShowInTaskbar = false,
                        StartPosition = FormStartPosition.CenterScreen,
                        Size = new Size(1, 1),
                        Opacity = 0,
                        TopMost = true
                    };
                    helper.Show();
                    helper.Activate();
                    return body(helper);
                }
                return body(this);
            }
            finally
            {
                if (helper != null) { helper.Close(); helper.Dispose(); }
                dialogDepth--;
                if (ProfileSuffix == "" && embedded) DesktopHost.PinAboveWallpaper(Handle);
                view.Focus();
            }
        }

        public void BringUp()
        {
            if (closing || IsDisposed || dialogDepth != 0) return;
            Show();
            WindowState = FormWindowState.Normal;
            if (ProfileSuffix == "" && embedded)
            {
                DesktopHost.Attach(Handle, CurrentWorkArea());
                DesktopHost.SetSystemIconsHidden(hideSystemIcons);
                ApplyFloatingRailState();
                DesktopHost.FocusHost(Handle);
                view.Focus();
            }
            else
            {
                BringToFront();
                SetForegroundWindow(Handle);
                Activate();
                view.Focus();
            }
            Send(new { evt = "visible", value = true });
        }

        void HideDesk()
        {
            if (dialogDepth != 0) return;
            Send(new { evt = "visible", value = false });
            DesktopHost.RestoreSystemIcons();
            if (rail != null && !rail.IsDisposed && rail.Visible) rail.Hide();
            TaskbarHost.RestoreAll();
            Hide();
        }

        void SetMode(bool fill, string device)
        {
            var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == device) ?? Screen.FromControl(this);
            var rect = screen.WorkingArea;
            display = screen.DeviceName;
            full = fill;
            if (fill)
            {
                if (ProfileSuffix == "")
                {
                    ApplyDesktopEmbedding(true);
                    if (!DesktopHost.IsAttachedChild(Handle)) Bounds = rect;
                }
                else
                {
                    Bounds = rect;
                }
            }
            else
            {
                if (ProfileSuffix == "") ApplyDesktopEmbedding(false);
                var w = Math.Min(rect.Width, Math.Max(MinimumSize.Width, (int)(rect.Width * .792)));
                var h = Math.Min(rect.Height, Math.Max(MinimumSize.Height, (int)(rect.Height * .807)));
                Bounds = new Rectangle(rect.X + (rect.Width - w) / 2, rect.Y + (rect.Height - h) / 2, w, h);
                BringToFront();
                Activate();
            }
            Send(new { evt = "mode", full, embedded = ProfileSuffix == "" && embedded, hideSystemIcons, display });
        }

        object Screens()
        {
            return Screen.AllScreens.Select((s, i) => new { id = s.DeviceName, label = "显示器 " + (i + 1) + (s.Primary ? "（主屏）" : "") + " · " + s.Bounds.Width + " × " + s.Bounds.Height }).ToArray();
        }

        async Task StartView()
        {
            try
            {
                Directory.CreateDirectory(profile);
                Shell.Stats();
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(profile, "WebView"));
                if (IsDisposed) return;
                await view.EnsureCoreWebView2Async(env);
                var core = view.CoreWebView2;
                var opt = core.Settings;
                opt.AreDefaultContextMenusEnabled = false;
                opt.AreDevToolsEnabled = false;
                opt.AreBrowserAcceleratorKeysEnabled = false;
                opt.IsStatusBarEnabled = false;
                opt.IsZoomControlEnabled = false;
                opt.IsPinchZoomEnabled = false;
                opt.IsSwipeNavigationEnabled = false;
                opt.AreHostObjectsAllowed = false;
                view.AllowExternalDrop = true;
                core.NewWindowRequested += (s, e) => e.Handled = true;
                core.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
                core.DownloadStarting += (s, e) => e.Cancel = true;
                core.NavigationStarting += (s, e) => { if (e.Uri != "https://chengyu.local/") e.Cancel = true; };
                MediaServer.Attach(core);
                core.WebMessageReceived += OnMessage;
                core.NavigationCompleted += (s, e) => {
                    if (e.IsSuccess) { initialized = true; OnReady(); }
                    else Fail("无法加载本地桌面资源。" + e.WebErrorStatus);
                };
                tray.Visible = ProfileSuffix == "";
                if (hotkey) tray.Text = "澄屿桌面 4.0 · 已嵌入桌面 (Win+D 显示 / Ctrl+Alt+空格 切换)";
                if (ProfileSuffix == "" && embedded)
                {
                    tray.ShowBalloonTip(2600, "澄屿桌面 4.0 已嵌入系统桌面", "支持 Wallpaper Engine 动态壁纸透明叠加；Win + D 查看桌面；Ctrl + Alt + 空格 切换原桌面。", ToolTipIcon.None);
                }
                if (ProfileSuffix == "")
                {
                    WindowsList.StartWatcher(delegate {
                        if (IsHandleCreated && !IsDisposed && initialized)
                        {
                            try { BeginInvoke(new Action(delegate { if (!IsDisposed) { winDebounce.Stop(); winDebounce.Start(); } })); }
                            catch { }
                        }
                    });
                }
                core.Navigate("https://chengyu.local/");
            }
            catch (Exception ex) { Fail("请检查 Microsoft Edge WebView2 运行时是否已安装，并将程序与配套的 DLL 放在同一目录。\n" + ex.Message); }
        }

        partial void OnReady();

        void Fail(string text)
        {
            DesktopHost.RestoreSystemIcons();
            if (ProfileSuffix == "") MessageBox.Show(text, "澄屿桌面", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else File.WriteAllText(Path.Combine(Application.StartupPath, "failure.txt"), text);
            Close();
        }

        void Send(object result)
        {
            if (IsDisposed || view.IsDisposed || view.CoreWebView2 == null) return;
            view.CoreWebView2.PostWebMessageAsJson(json.Serialize(result));
        }

        async void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != "https://chengyu.local/") return;
            int id = 0;
            try
            {
                var msg = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
                id = Convert.ToInt32(msg["id"]);
                string action = (string)msg["action"];
                string arg = msg.ContainsKey("arg") ? msg["arg"] as string ?? "" : "";
                object data = null;
                switch (action)
                {
                    case "init":
                        var desktop = await Task.Run(() => Library.Desktop());
                        var liveWallpaper = await Task.Run(() => DesktopHost.DetectLiveWallpaper());
                        data = new { desktop, folders = Library.Folders(), wallpaper = Shell.WallpaperPath(), liveWallpaper, screens = Screens(), hotkey, full, embedded = ProfileSuffix == "" && embedded, hideSystemIcons, autoStart = SystemExt.GetAutoStart(), autoSleep, display = Screen.FromControl(this).DeviceName };
                        break;
                    case "liveWallpaper":
                        data = await Task.Run(() => DesktopHost.DetectLiveWallpaper());
                        break;
                    case "transparent":
                        SetTransparentBackdrop(arg == "1");
                        data = transparentBackdrop;
                        break;
                    case "wpPointer":
                        var wp = arg.Split(':');
                        int btns = wp.Length > 1 && wp[1] == "1" ? 1 : 0;
                        DesktopHost.ForwardWallpaperPointer(wp[0], btns);
                        break;
                    case "launchWE":
                        data = DesktopHost.LaunchWallpaperEngine();
                        break;
                    case "mode": SetMode(arg != "window", arg == "window" || arg == "full" ? display : arg); break;
                    case "hideIcons": SetHideSystemIcons(arg == "1"); break;
                    case "autoStart": data = SystemExt.SetAutoStart(arg == "1", ProfileSuffix == ""); break;
                    case "autoSleep":
                        autoSleep = arg != "0";
                        if (!autoSleep && sleeping) { sleeping = false; Send(new { evt = "sleep", value = false }); }
                        data = autoSleep;
                        break;
                    case "bin": data = await Task.Run(() => SystemExt.QueryRecycleBin()); break;
                    case "emptyBin":
                        await Task.Yield();
                        data = SystemExt.EmptyRecycleBin(Handle);
                        break;
                    case "smtc": data = await MediaControl.ReadAsync(); break;
                    case "smtcControl": data = await MediaControl.ControlAsync(arg); break;
                    case "smtcSelect": MediaControl.SelectSource(arg); data = await MediaControl.ReadAsync(); break;
                    case "wifiDetails": data = await Connections.GetWifiDetailsAsync(); break;
                    case "wifiConnect": data = await Task.Run(() => Connections.ConnectWifi(arg)); break;
                    case "wifiDisconnect": data = await Task.Run(() => Connections.DisconnectWifi()); break;
                    case "btDetails": data = await Connections.GetBluetoothDetailsAsync(); break;
                    case "radioToggle":
                        var parts = arg.Split(':');
                        data = parts.Length == 2 && await Connections.ToggleRadioAsync(parts[0], parts[1] == "1");
                        break;
                    case "brightness":
                        int bVal;
                        data = int.TryParse(arg, out bVal) ? Connections.SetBrightness(bVal) : Connections.ReadBrightness();
                        break;
                    case "pasteClipboard":
                        await Task.Yield();
                        data = SystemExt.ReadClipboard(profile);
                        break;
                    case "copyText":
                        await Task.Yield();
                        data = SystemExt.CopyText(arg);
                        break;
                    case "openUrl":
                        await Task.Yield();
                        SystemExt.OpenUrl(arg);
                        break;
                    case "saveTheme":
                        await Task.Yield();
                        data = RunModalDialog(w => SystemExt.SaveTheme(w, arg));
                        break;
                    case "loadTheme":
                        await Task.Yield();
                        data = RunModalDialog(w => SystemExt.LoadTheme(w));
                        break;
                    case "screens": data = Screens(); break;
                    case "drag":
                        await Task.Yield();
                        if (!full && (Control.MouseButtons & MouseButtons.Left) != 0) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
                        break;
                    case "hide": HideDesk(); break;
                    case "quit": BeginInvoke(new Action(QuitApp)); break;
                    case "lower": LowerDesk(); break;
                    case "desktop": data = await Task.Run(() => Library.Desktop()); break;
                    case "apps": data = await Task.Run(() => Library.Menu()); break;
                    case "games": data = await Task.Run(() => Steam.Games()); break;
                    case "stats":
                        data = await Task.Run(() => Shell.Stats());
                        if (data != null && rail != null && !rail.IsDisposed)
                        {
                            try
                            {
                                var bt = data.GetType().GetProperty("battery").GetValue(data, null);
                                lastBatteryPct = Convert.ToInt32(bt);
                                rail.SetSystemStatus(lastWifiSsid, lastWifiSpeed, lastWifiOnline, lastBatteryPct, lastCharging);
                            }
                            catch { }
                        }
                        break;
                    case "windows":
                        var winList = await Task.Run(() => WindowsList.List());
                        data = winList;
                        if (rail != null && !rail.IsDisposed && rail.Visible) rail.UpdateWindows(winList);
                        break;
                    case "trayApps":
                        data = await Task.Run(() => SystemTray.ListForWeb());
                        break;
                    case "trayActivate":
                        {
                            var p = arg.Split('\t');
                            int tpid = 0; if (p.Length > 0) Int32.TryParse(p[0], out tpid);
                            string tpath = p.Length > 1 ? p[1] : "";
                            string texe = p.Length > 2 ? p[2] : "";
                            data = await Task.Run(() => SystemTray.Activate(tpid, tpath, texe));
                        }
                        break;
                    case "trayQuit":
                        {
                            var p = arg.Split('\t');
                            int tpid = 0; if (p.Length > 0) Int32.TryParse(p[0], out tpid);
                            string texe = p.Length > 1 ? p[1] : "";
                            bool force = p.Length > 2 && p[2] == "1";
                            data = await Task.Run(() => SystemTray.QuitApp(tpid, texe, force));
                        }
                        break;
                    case "trayReveal":
                        data = SystemTray.RevealInExplorer(arg);
                        break;
                    case "peekNativeTaskbar":
                        TaskbarHost.PeekNativeTaskbar(12000);
                        data = true;
                        break;
                    case "railConfig":
                        var rc = json.Deserialize<Dictionary<string, object>>(arg);
                        if (rc != null)
                        {
                            if (rc.ContainsKey("floatingRail")) floatingRail = Convert.ToBoolean(rc["floatingRail"]);
                            if (rc.ContainsKey("hideSystemTaskbar")) hideSystemTaskbar = Convert.ToBoolean(rc["hideSystemTaskbar"]);
                            if (rc.ContainsKey("railAutoHide")) railAutoHide = Convert.ToBoolean(rc["railAutoHide"]);
                            if (rc.ContainsKey("dark")) railDarkTheme = Convert.ToBoolean(rc["dark"]);
                            if (rc.ContainsKey("pins") && rc["pins"] is System.Collections.IEnumerable)
                            {
                                var parsedPins = new List<TaskbarRail.PinSpec>();
                                foreach (var itemObj in (System.Collections.IEnumerable)rc["pins"])
                                {
                                    var d = itemObj as Dictionary<string, object>;
                                    if (d == null) continue;
                                    parsedPins.Add(new TaskbarRail.PinSpec
                                    {
                                        Name = d.ContainsKey("name") ? Convert.ToString(d["name"]) : "",
                                        Path = d.ContainsKey("path") ? Convert.ToString(d["path"]) : "",
                                        Icon = d.ContainsKey("icon") ? Convert.ToString(d["icon"]) : "",
                                        Kind = d.ContainsKey("kind") ? Convert.ToString(d["kind"]) : ""
                                    });
                                }
                                railPins = parsedPins;
                            }
                        }
                        ApplyFloatingRailState();
                        data = new { active = ProfileSuffix == "" && embedded && Visible && floatingRail, floatingRail, hideSystemTaskbar, railAutoHide };
                        break;
                    case "focusWindow": await Task.Yield(); data = WindowsList.Focus(arg); break;
                    case "toggleWindow": await Task.Yield(); data = WindowsList.Toggle(arg); break;
                    case "minimizeWindow": await Task.Yield(); data = WindowsList.Minimize(arg); break;
                    case "closeWindow": await Task.Yield(); data = WindowsList.Close(arg); break;
                    case "winIcon": data = await Task.Run(() => WindowsList.WindowIconData(arg)); break;
                    case "resolveTargets":
                        var arr = json.Deserialize<string[]>(arg);
                        data = await Task.Run(() => Library.ResolveTargets(arr));
                        break;
                    case "connections":
                        data = await Task.Run(() => Connections.Read());
                        if (data != null && rail != null && !rail.IsDisposed)
                        {
                            try
                            {
                                var dt = data.GetType();
                                string adp = Convert.ToString(dt.GetProperty("adapter").GetValue(data, null));
                                string ss = Convert.ToString(dt.GetProperty("ssid").GetValue(data, null));
                                lastWifiSsid = !String.IsNullOrEmpty(ss) ? ss : adp;
                                lastWifiSpeed = Convert.ToInt32(dt.GetProperty("speed").GetValue(data, null));
                                lastWifiOnline = Convert.ToBoolean(dt.GetProperty("online").GetValue(data, null));
                                lastCharging = Convert.ToBoolean(dt.GetProperty("charging").GetValue(data, null));
                                rail.SetSystemStatus(lastWifiSsid, lastWifiSpeed, lastWifiOnline, lastBatteryPct, lastCharging);
                            }
                            catch { }
                        }
                        break;
                    case "device": await Task.Yield(); Connections.Action(arg); break;
                    case "folder": data = await Task.Run(() => Library.Folder(arg)); break;
                    case "appIcon": case "icon":
                        if (!Library.Local(arg)) break;
                        await iconSlots.WaitAsync();
                        try { data = await Task.Run(() => action == "appIcon" ? Library.AppIcon(arg) : Shell.IconData(arg, 96)); }
                        finally { iconSlots.Release(); }
                        break;
                    case "drop":
                        var paths = e.AdditionalObjects.OfType<CoreWebView2File>().Select(f => f.Path).Where(Library.Local).Take(300).ToArray();
                        data = await Task.Run(() => paths.Select(Library.Item).ToArray());
                        break;
                    case "pick":
                        await Task.Yield();
                        data = RunModalDialog(w => Library.Choose(w, arg));
                        break;
                    case "savePng":
                        await Task.Yield();
                        data = RunModalDialog(w => Library.SavePng(w, arg));
                        break;
                    case "open": case "locate":
                        await Task.Yield();
                        Library.Open(arg, action == "locate");
                        break;
                    default: throw new InvalidOperationException("不支持的操作");
                }
                Send(new { id, data });
            }
            catch (Exception error) { if (!IsDisposed) Send(new { id, error = error.Message }); }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            WindowsList.StopWatcher();
            winDebounce.Stop();
            winDebounce.Dispose();
            sleepTimer.Stop();
            sleepTimer.Dispose();
            if (rail != null && !rail.IsDisposed) { rail.Close(); rail.Dispose(); rail = null; }
            TaskbarHost.RestoreAll();
            DesktopHost.RestoreSystemIcons();
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            SystemEvents.UserPreferenceChanged -= PreferencesChanged;
            tray.Visible = false;
            tray.ContextMenuStrip.Dispose();
            tray.Dispose();
            base.OnFormClosed(e);
        }
    }
}
