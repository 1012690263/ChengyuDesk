using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Chengyu
{
    // Discovers live background/minimized-to-tray Windows applications (Win11 NotifyIconSettings +
    // hidden tray message window fallback) with exact authentic PNG icons (IconSnapshot / Shell fallback),
    // and supports restoring their UI, locating their executable, gracefully closing, or force-quitting.
    internal static class SystemTray
    {
        internal sealed class TrayApp
        {
            public string Key;
            public int Pid;
            public string Name;
            public string ExeName;
            public string ExePath;
            public byte[] IconPng;
            public IntPtr HiddenWindow;
        }

        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const int SW_SHOW = 5;
        const int SW_RESTORE = 9;
        const uint WM_CLOSE = 0x0010;
        const uint WM_GETICON = 0x007F;
        const int GCLP_HICON = -14;
        const int GCLP_HICONSM = -34;

        static readonly int SelfPid = Process.GetCurrentProcess().Id;

        static readonly Dictionary<string, string> FriendlyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "weixin", "微信" },
            { "wechat", "微信" },
            { "qq", "QQ" },
            { "tim", "TIM" },
            { "clash-verge", "Clash Verge" },
            { "clash for windows", "Clash for Windows" },
            { "flclash", "FlClash" },
            { "v2rayn", "v2rayN" },
            { "jianyingprotray", "剪映" },
            { "jianyingpro", "剪映" },
            { "capcut", "CapCut" },
            { "wallpaper64", "Wallpaper Engine" },
            { "wallpaper32", "Wallpaper Engine" },
            { "lively", "Lively Wallpaper" },
            { "translucenttb", "TranslucentTB" },
            { "rainmeter", "Rainmeter" },
            { "snipaste", "Snipaste" },
            { "pixpin", "PixPin" },
            { "everything", "Everything" },
            { "fdm", "Free Download Manager" },
            { "idm", "IDM 下载器" },
            { "idman", "IDM 下载器" },
            { "steam", "Steam" },
            { "epicgameslauncher", "Epic Games" },
            { "cloudmusic", "网易云音乐" },
            { "qqmusic", "QQ 音乐" },
            { "sodamusic", "汽水音乐" },
            { "spotify", "Spotify" },
            { "wpscloudsvr", "WPS 云服务" },
            { "wps", "WPS Office" },
            { "dingtalk", "钉钉" },
            { "feishu", "飞书" },
            { "lark", "飞书" },
            { "discord", "Discord" },
            { "telegram", "Telegram" },
            { "chatgpt", "ChatGPT / Codex" },
            { "nvdisplay.container", "NVIDIA 设置" },
            { "nvidia share", "NVIDIA Overlay" },
            { "nvcontainer", "NVIDIA 容器" },
            { "radeonsoftware", "AMD Radeon 设置" },
            { "securityhealthsystray", "Windows 安全中心" },
            { "onedrive", "OneDrive" },
            { "baidunetdisk", "百度网盘" },
            { "aliyundrive", "阿里云盘" },
            { "quarkclouddrive", "夸克网盘" },
            { "thunder", "迅雷" },
            { "qbittorrent", "qBittorrent" },
            { "powertoys", "PowerToys" },
            { "listary", "Listary" },
            { "utools", "uTools" },
            { "quicker", "Quicker" },
            { "obs64", "OBS Studio" },
            { "docker desktop", "Docker Desktop" },
            { "armourycrate.usersessionhelper", "Armoury Crate" },
            { "logioptionsplus_agent", "Logi Options+" },
            { "ghub_agent", "Logitech G HUB" },
            { "razer synapse 3", "Razer Synapse" },
            { "msiafterburner", "MSI Afterburner" },
            { "rtss", "RivaTuner" },
            { "hwinfo64", "HWiNFO64" },
            { "aida64", "AIDA64" }
        };

        static readonly HashSet<string> SkipStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "sihost", "shellexperiencehost", "startmenuexperiencehost",
            "searchhost", "textinputhost", "runtimebroker", "dwm", "csrss", "ctfmon",
            "conhost", "svchost", "taskhostw", "applicationframehost"
        };

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
        [DllImport("ole32.dll")]
        static extern void CoTaskMemFree(IntPtr pv);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr hProcess, int flags, StringBuilder exeName, ref int size);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int maxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int maxCount);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")]
        static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool ShowWindowAsync(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);

        static string ResolveKnownFolderPath(string raw)
        {
            if (String.IsNullOrEmpty(raw)) return "";
            if (!raw.StartsWith("{")) return raw;
            int end = raw.IndexOf('}');
            if (end < 36) return raw;
            Guid g;
            if (!Guid.TryParse(raw.Substring(0, end + 1), out g)) return raw;
            IntPtr ptr = IntPtr.Zero;
            if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out ptr) == 0 && ptr != IntPtr.Zero)
            {
                try
                {
                    string dir = Marshal.PtrToStringUni(ptr);
                    string rest = raw.Substring(end + 1).TrimStart('\\');
                    return Path.Combine(dir, rest);
                }
                finally { CoTaskMemFree(ptr); }
            }
            return raw;
        }

        static string QueryProcessPath(int pid)
        {
            if (pid <= 4) return "";
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(520);
                int len = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref len) ? sb.ToString(0, len) : "";
            }
            catch { return ""; }
            finally { CloseHandle(h); }
        }

        static string CleanDisplayName(string tip, string exePath, string stem)
        {
            string t = (tip ?? "").Trim();
            if (t.Length > 0)
            {
                int nl = t.IndexOfAny(new[] { '\r', '\n' });
                if (nl > 0) t = t.Substring(0, nl).Trim();
                if (t.Length > 0 && t.Length <= 36) return t;
            }
            string mapped;
            if (!String.IsNullOrEmpty(stem) && FriendlyNames.TryGetValue(stem, out mapped))
                return mapped;
            if (!String.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                try
                {
                    var vi = FileVersionInfo.GetVersionInfo(exePath);
                    string desc = !String.IsNullOrEmpty(vi.FileDescription) ? vi.FileDescription.Trim()
                        : (!String.IsNullOrEmpty(vi.ProductName) ? vi.ProductName.Trim() : "");
                    if (desc.Length > 0 && desc.Length <= 36 && !desc.StartsWith("Windows", StringComparison.OrdinalIgnoreCase))
                        return desc;
                    if (!String.IsNullOrEmpty(vi.ProductName) && vi.ProductName.Trim().Length > 0 && vi.ProductName.Trim().Length <= 36)
                        return vi.ProductName.Trim();
                }
                catch { }
            }
            return !String.IsNullOrEmpty(stem) ? stem : "后台应用";
        }

        static bool IsPng(byte[] bytes)
        {
            return bytes != null && bytes.Length > 24 &&
                   bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        }

        public static List<TrayApp> ListLive()
        {
            // Snapshot live processes with accessible full paths (using PROCESS_QUERY_LIMITED_INFORMATION)
            var byPath = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var byStem = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var pidPaths = new Dictionary<int, string>();
            var pidStems = new Dictionary<int, string>();

            Process[] procs;
            try { procs = Process.GetProcesses(); }
            catch { procs = new Process[0]; }

            foreach (var p in procs)
            {
                try
                {
                    int pid = p.Id;
                    if (pid <= 4 || pid == SelfPid) continue;
                    string stem = (p.ProcessName ?? "").Trim();
                    if (stem.Length == 0 || SkipStems.Contains(stem)) continue;
                    if (!byStem.ContainsKey(stem)) byStem[stem] = pid;
                    pidStems[pid] = stem;
                    string full = QueryProcessPath(pid);
                    if (full.Length > 0)
                    {
                        pidPaths[pid] = full;
                        if (!byPath.ContainsKey(full)) byPath[full] = pid;
                    }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }

            var found = new Dictionary<string, TrayApp>(StringComparer.OrdinalIgnoreCase);
            var scoreMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // Source 1: Windows 11 NotifyIconSettings (authoritative tray registry + exact PNG IconSnapshot)
            try
            {
                using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
                {
                    if (root != null)
                    {
                        foreach (string subName in root.GetSubKeyNames())
                        {
                            try
                            {
                                using (var sub = root.OpenSubKey(subName))
                                {
                                    if (sub == null) continue;
                                    string rawExe = sub.GetValue("ExecutablePath") as string;
                                    if (String.IsNullOrEmpty(rawExe)) continue;
                                    string resolved = ResolveKnownFolderPath(rawExe);
                                    string exeName = "";
                                    string stem = "";
                                    try
                                    {
                                        exeName = Path.GetFileName(resolved);
                                        stem = Path.GetFileNameWithoutExtension(resolved);
                                    }
                                    catch { continue; }
                                    if (String.IsNullOrEmpty(stem) || SkipStems.Contains(stem)) continue;

                                    int pid = 0;
                                    bool exactPath = byPath.TryGetValue(resolved, out pid);
                                    if (!exactPath && !byStem.TryGetValue(stem, out pid)) continue;
                                    if (pid == SelfPid) continue;

                                    string livePath = pidPaths.ContainsKey(pid) ? pidPaths[pid] : resolved;
                                    if (String.IsNullOrEmpty(livePath) || !File.Exists(livePath)) livePath = resolved;

                                    string tip = sub.GetValue("InitialTooltip") as string ?? "";
                                    byte[] snap = sub.GetValue("IconSnapshot") as byte[];
                                    if (!IsPng(snap)) snap = null;

                                    int score = (exactPath ? 8 : 0) + (snap != null ? 4 : 0) + (!String.IsNullOrEmpty(tip) ? 2 : 0) + (File.Exists(livePath) ? 1 : 0);
                                    string key = stem.ToLowerInvariant();
                                    int prevScore;
                                    if (!found.ContainsKey(key) || (scoreMap.TryGetValue(key, out prevScore) && score > prevScore))
                                    {
                                        // Preserve non-null snapshot or tooltip from a previous duplicate subkey if needed
                                        TrayApp prev = found.ContainsKey(key) ? found[key] : null;
                                        if (snap == null && prev != null) snap = prev.IconPng;
                                        string displayName = CleanDisplayName(tip, livePath, stem);
                                        if (String.IsNullOrEmpty(tip) && prev != null && !String.IsNullOrEmpty(prev.Name) && prev.Name != stem)
                                            displayName = prev.Name;

                                        found[key] = new TrayApp
                                        {
                                            Key = key,
                                            Pid = pid,
                                            Name = displayName,
                                            ExeName = String.IsNullOrEmpty(exeName) ? stem + ".exe" : exeName,
                                            ExePath = livePath,
                                            IconPng = snap
                                        };
                                        scoreMap[key] = score;
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }

            // Source 2: Hidden Tray Host Windows (catches brand-new tray apps or Win10 apps not yet in NotifyIconSettings)
            var clsBuf = new StringBuilder(128);
            var txtBuf = new StringBuilder(128);
            EnumWindows(delegate(IntPtr h, IntPtr l) {
                if (IsWindowVisible(h)) return true;
                clsBuf.Length = 0;
                GetClassName(h, clsBuf, clsBuf.Capacity);
                string cls = clsBuf.ToString();
                bool looksTray = cls.IndexOf("TrayIcon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 cls.IndexOf("NotifyIcon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 cls.Equals("TrayWindow", StringComparison.OrdinalIgnoreCase) ||
                                 cls.Equals("WPETrayWindow", StringComparison.OrdinalIgnoreCase) ||
                                 cls.Equals("RainmeterTrayClass", StringComparison.OrdinalIgnoreCase) ||
                                 cls.Equals("tray_icon_app", StringComparison.OrdinalIgnoreCase);
                if (!looksTray) return true;

                uint upid;
                GetWindowThreadProcessId(h, out upid);
                int pid = (int)upid;
                if (pid <= 4 || pid == SelfPid) return true;

                string stem = pidStems.ContainsKey(pid) ? pidStems[pid] : "";
                string path = pidPaths.ContainsKey(pid) ? pidPaths[pid] : "";
                if (String.IsNullOrEmpty(stem) && !String.IsNullOrEmpty(path))
                {
                    try { stem = Path.GetFileNameWithoutExtension(path); } catch { }
                }
                if (String.IsNullOrEmpty(stem) || SkipStems.Contains(stem)) return true;

                string key = stem.ToLowerInvariant();
                if (found.ContainsKey(key))
                {
                    if (found[key].HiddenWindow == IntPtr.Zero) found[key].HiddenWindow = h;
                    return true;
                }

                txtBuf.Length = 0;
                GetWindowText(h, txtBuf, txtBuf.Capacity);
                string title = txtBuf.ToString().Trim();
                if (title.IndexOf("TrayIconMessage", StringComparison.OrdinalIgnoreCase) >= 0) title = "";

                found[key] = new TrayApp
                {
                    Key = key,
                    Pid = pid,
                    Name = CleanDisplayName(title, path, stem),
                    ExeName = stem + ".exe",
                    ExePath = path,
                    HiddenWindow = h
                };
                return true;
            }, IntPtr.Zero);

            return found.Values
                .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static Bitmap LoadIconBitmap(TrayApp app, int size)
        {
            if (app == null) return null;
            // 1. Exact Windows 11 IconSnapshot PNG
            if (IsPng(app.IconPng))
            {
                try
                {
                    using (var ms = new MemoryStream(app.IconPng))
                    using (var img = Image.FromStream(ms))
                        return new Bitmap(img, new Size(size, size));
                }
                catch { }
            }
            // 2. Shell high-DPI icon from exe path
            if (!String.IsNullOrEmpty(app.ExePath) && File.Exists(app.ExePath))
            {
                try
                {
                    string dataUrl = Shell.IconData(app.ExePath, Math.Max(48, size));
                    if (!String.IsNullOrEmpty(dataUrl))
                    {
                        int comma = dataUrl.IndexOf(',');
                        if (comma > 0)
                        {
                            byte[] raw = Convert.FromBase64String(dataUrl.Substring(comma + 1));
                            using (var ms = new MemoryStream(raw))
                            using (var img = Image.FromStream(ms))
                                return new Bitmap(img, new Size(size, size));
                        }
                    }
                }
                catch { }
            }
            // 3. Window icon handle fallback
            if (app.HiddenWindow != IntPtr.Zero && IsWindow(app.HiddenWindow))
            {
                try
                {
                    IntPtr hIcon = IntPtr.Zero;
                    SendMessageTimeout(app.HiddenWindow, WM_GETICON, (IntPtr)1, IntPtr.Zero, 2, 100, out hIcon);
                    if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(app.HiddenWindow, GCLP_HICON);
                    if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(app.HiddenWindow, GCLP_HICONSM);
                    if (hIcon != IntPtr.Zero)
                    {
                        using (Icon ic = Icon.FromHandle(hIcon))
                        using (Bitmap raw = ic.ToBitmap())
                            return new Bitmap(raw, new Size(size, size));
                    }
                }
                catch { }
            }
            return null;
        }

        public static string IconDataUrl(TrayApp app)
        {
            if (app == null) return "";
            if (IsPng(app.IconPng))
                return "data:image/png;base64," + Convert.ToBase64String(app.IconPng);
            if (!String.IsNullOrEmpty(app.ExePath) && File.Exists(app.ExePath))
                return Shell.IconData(app.ExePath, 48);
            return "";
        }

        public static int DetectMonochromeTone(Bitmap bmp)
        {
            // Returns +1 for light/white monochrome glyphs, -1 for dark/black monochrome glyphs, 0 for color icons
            if (bmp == null) return 0;
            long count = 0, lumSum = 0, satSum = 0, colorPixels = 0;
            int stepX = Math.Max(1, bmp.Width / 24);
            int stepY = Math.Max(1, bmp.Height / 24);
            for (int y = 0; y < bmp.Height; y += stepY)
            {
                for (int x = 0; x < bmp.Width; x += stepX)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (c.A < 64) continue;
                    int max = Math.Max(c.R, Math.Max(c.G, c.B));
                    int min = Math.Min(c.R, Math.Min(c.G, c.B));
                    int sat = max - min;
                    if (sat > 48) colorPixels++;
                    lumSum += (299 * c.R + 587 * c.G + 114 * c.B) / 1000;
                    satSum += sat;
                    count++;
                }
            }
            if (count < 4) return 0;
            if (colorPixels * 100 / count >= 3) return 0;
            long avgLum = lumSum / count;
            long avgSat = satSum / count;
            if (avgSat > 26) return 0;
            if (avgLum >= 182) return 1;
            if (avgLum <= 55) return -1;
            return 0;
        }

        public static object[] ListForWeb()
        {
            var list = ListLive();
            var result = new List<object>(list.Count);
            foreach (var app in list)
            {
                int tone = 0;
                if (IsPng(app.IconPng))
                {
                    try
                    {
                        using (var ms = new MemoryStream(app.IconPng))
                        using (var bmp = new Bitmap(ms))
                            tone = DetectMonochromeTone(bmp);
                    }
                    catch { }
                }
                result.Add(new
                {
                    key = app.Key,
                    pid = app.Pid,
                    name = app.Name,
                    exe = app.ExeName,
                    path = app.ExePath,
                    icon = IconDataUrl(app),
                    mono = tone
                });
            }
            return result.ToArray();
        }

        static HashSet<int> MatchingPids(string exeName, int fallbackPid)
        {
            var pids = new HashSet<int>();
            if (fallbackPid > 4 && fallbackPid != SelfPid) pids.Add(fallbackPid);
            string stem = "";
            if (!String.IsNullOrEmpty(exeName))
            {
                try { stem = Path.GetFileNameWithoutExtension(exeName); } catch { stem = exeName; }
            }
            if (!String.IsNullOrEmpty(stem) && !SkipStems.Contains(stem))
            {
                try
                {
                    foreach (var p in Process.GetProcessesByName(stem))
                    {
                        try { if (p.Id > 4 && p.Id != SelfPid) pids.Add(p.Id); }
                        finally { try { p.Dispose(); } catch { } }
                    }
                }
                catch { }
            }
            return pids;
        }

        // Bring a tray app's UI back to the foreground:
        // 1) Restore/show any existing main window of the process;
        // 2) Otherwise trigger its built-in single-instance launcher (WeChat, Clash, Everything, Steam, etc.).
        public static bool Activate(int pid, string exePath, string exeName)
        {
            string stem = "";
            try { stem = Path.GetFileNameWithoutExtension(exeName ?? exePath ?? "").ToLowerInvariant(); } catch { }

            // Special system tray apps with dedicated UI entrypoints
            if (stem == "securityhealthsystray")
            {
                try { Process.Start(new ProcessStartInfo("windowsdefender:") { UseShellExecute = true }); return true; }
                catch { return false; }
            }

            var pids = MatchingPids(exeName, pid);
            IntPtr visibleTarget = IntPtr.Zero;
            IntPtr hiddenTarget = IntPtr.Zero;
            var clsBuf = new StringBuilder(128);
            var txtBuf = new StringBuilder(128);

            EnumWindows(delegate(IntPtr h, IntPtr l) {
                uint upid;
                GetWindowThreadProcessId(h, out upid);
                if (!pids.Contains((int)upid)) return true;

                clsBuf.Length = 0;
                GetClassName(h, clsBuf, clsBuf.Capacity);
                string cls = clsBuf.ToString();
                if (cls.IndexOf("Tray", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cls.IndexOf("NotifyIcon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cls.IndexOf("IME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cls.IndexOf("Tooltip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cls == "GDI+ Hook Window Class" || cls == "MSCTFIME UI")
                    return true;

                RECT rc;
                GetWindowRect(h, out rc);
                int w = rc.Right - rc.Left, ht = rc.Bottom - rc.Top;
                txtBuf.Length = 0;
                GetWindowText(h, txtBuf, txtBuf.Capacity);
                string title = txtBuf.ToString().Trim();

                if (IsWindowVisible(h) && (title.Length > 0 || (w > 180 && ht > 120)))
                {
                    visibleTarget = h;
                    return false;
                }
                if (hiddenTarget == IntPtr.Zero && title.Length > 0 && w >= 240 && ht >= 160)
                {
                    hiddenTarget = h;
                }
                return true;
            }, IntPtr.Zero);

            IntPtr target = visibleTarget != IntPtr.Zero ? visibleTarget : hiddenTarget;
            if (target != IntPtr.Zero)
            {
                if (!IsWindowVisible(target)) ShowWindowAsync(target, SW_SHOW);
                if (IsIconic(target)) ShowWindowAsync(target, SW_RESTORE);
                SetForegroundWindow(target);
                return true;
            }

            // JianyingProTray.exe -> launch sibling JianyingPro.exe to open editor
            if (stem == "jianyingprotray" && !String.IsNullOrEmpty(exePath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(exePath);
                    string mainExe = Path.Combine(dir, "JianyingPro.exe");
                    if (File.Exists(mainExe))
                    {
                        Process.Start(new ProcessStartInfo(mainExe) { UseShellExecute = true, WorkingDirectory = dir });
                        return true;
                    }
                }
                catch { }
            }

            // Skip relaunching headless system/driver daemon wrappers
            if (stem == "nvdisplay.container" || stem == "wpscloudsvr" || stem == "armourycrate.usersessionhelper")
                return false;

            if (!String.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exePath) });
                    return true;
                }
                catch { }
            }
            return false;
        }

        public static bool RevealInExplorer(string exePath)
        {
            if (String.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return false;
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + exePath + "\"") { UseShellExecute = true });
                return true;
            }
            catch { return false; }
        }

        // Graceful close (WM_CLOSE to process windows + CloseMainWindow).
        // When forceFallback is true, waits briefly and kills stubborn background tray processes that intercept WM_CLOSE.
        public static bool QuitApp(int pid, string exeName, bool forceFallback)
        {
            var pids = MatchingPids(exeName, pid);
            if (pids.Count == 0) return false;

            // Step 1: Try graceful WM_CLOSE so the app cleanly saves state & deletes its tray icon
            EnumWindows(delegate(IntPtr h, IntPtr l) {
                uint upid;
                GetWindowThreadProcessId(h, out upid);
                if (pids.Contains((int)upid)) PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);

            foreach (int id in pids)
            {
                try
                {
                    using (var p = Process.GetProcessById(id))
                        p.CloseMainWindow();
                }
                catch { }
            }

            if (!forceFallback) return true;

            // Wait up to 420ms for graceful exit
            long deadline = Environment.TickCount + 420;
            while (Environment.TickCount < deadline)
            {
                bool anyAlive = false;
                foreach (int id in pids)
                {
                    try { using (var p = Process.GetProcessById(id)) { if (!p.HasExited) anyAlive = true; } }
                    catch { }
                }
                if (!anyAlive) return true;
                Thread.Sleep(45);
            }

            // Step 2: Force terminate remaining stubborn background tray processes
            bool terminated = false;
            foreach (int id in pids)
            {
                try
                {
                    using (var p = Process.GetProcessById(id))
                    {
                        if (!p.HasExited)
                        {
                            p.Kill();
                            p.WaitForExit(600);
                            terminated = true;
                        }
                    }
                }
                catch { }
            }
            return terminated;
        }
    }
}
