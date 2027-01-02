using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Chengyu
{
    // Modern 32-bit per-pixel ARGB frosted-glass System Tray Overflow grid flyout matching Chengyu Desk's
    // Light (Sakura Crystal) and Dark (Obsidian Prism) themes. Lets users see, restore, and cleanly quit
    // background apps minimized to the Windows system tray even while the native taskbar is hidden.
    internal sealed class TrayPopup : Form
    {
        sealed class Cell
        {
            public SystemTray.TrayApp App;
            public Bitmap Icon;
            public Rectangle Rect;
            public Rectangle CloseRect;
        }

        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int WS_EX_TOPMOST = 0x00000008;
        const byte AC_SRC_OVER = 0;
        const byte AC_SRC_ALPHA = 1;
        const int ULW_ALPHA = 2;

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
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT tme);

        [StructLayout(LayoutKind.Sequential)]
        struct TRACKMOUSEEVENT { public int cbSize; public uint dwFlags; public IntPtr hwndTrack; public uint dwHoverTime; }

        readonly bool dark;
        readonly float dpi;
        readonly int shadowPad;
        readonly Action onPeekNativeTaskbar;
        readonly Action<string> onStatusToast;
        readonly List<Cell> cells = new List<Cell>();

        Rectangle cardRect;
        Rectangle refreshRect;
        Rectangle nativeBtnRect;
        Point anchorPoint;
        int hoverCell = -1;
        bool hoverClose;
        bool hoverRefresh;
        bool hoverNative;
        bool trackingLeave;
        bool closed;
        bool subMenuOpen;
        bool busyLoading;
        string footerOverride = "";

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
                return cp;
            }
        }

        public TrayPopup(bool darkTheme, float dpiScale, Action peekNativeTaskbar, Action<string> statusToast)
        {
            dark = darkTheme;
            dpi = Math.Max(1f, dpiScale);
            shadowPad = (int)Math.Round(12 * dpi);
            onPeekNativeTaskbar = peekNativeTaskbar;
            onStatusToast = statusToast;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
        }

        public void ShowAt(Point anchor)
        {
            anchorPoint = anchor;
            LoadItemsSync();
            Show();
            Render();
            SetForegroundWindow(Handle);
            Activate();
        }

        void ClearCells()
        {
            foreach (var c in cells)
            {
                if (c.Icon != null) { c.Icon.Dispose(); c.Icon = null; }
            }
            cells.Clear();
        }

        static Bitmap AdaptIconForTheme(Bitmap src, bool darkTheme)
        {
            if (src == null) return null;
            int tone = SystemTray.DetectMonochromeTone(src);
            if ((!darkTheme && tone != 1) || (darkTheme && tone != -1)) return src;
            // Symmetrical auto-contrast: white monochrome glyphs -> deep slate on Light glass;
            // black monochrome glyphs (e.g. Snipaste) -> luminous crisp white on Dark glass.
            var tinted = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            for (int y = 0; y < src.Height; y++)
            {
                for (int x = 0; x < src.Width; x++)
                {
                    Color c = src.GetPixel(x, y);
                    if (c.A == 0) continue;
                    int lum = (299 * c.R + 587 * c.G + 114 * c.B) / 1000;
                    if (!darkTheme)
                    {
                        int inv = 255 - lum;
                        tinted.SetPixel(x, y, Color.FromArgb(c.A, Math.Min(255, 40 + inv / 4), Math.Min(255, 39 + inv / 4), Math.Min(255, 56 + inv / 4)));
                    }
                    else
                    {
                        int lift = Math.Min(255, 228 + lum / 4);
                        tinted.SetPixel(x, y, Color.FromArgb(c.A, lift, lift, Math.Min(255, lift + 6)));
                    }
                }
            }
            src.Dispose();
            return tinted;
        }

        void LoadItemsSync()
        {
            ClearCells();
            hoverCell = -1;
            hoverClose = false;
            var apps = SystemTray.ListLive();
            int icoPx = Math.Max(24, (int)Math.Round(26 * dpi));
            foreach (var app in apps)
            {
                cells.Add(new Cell
                {
                    App = app,
                    Icon = AdaptIconForTheme(SystemTray.LoadIconBitmap(app, icoPx), dark)
                });
            }
            ComputeLayoutAndPlace();
        }

        void ReloadAsync(string statusMsg)
        {
            if (busyLoading || IsDisposed) return;
            busyLoading = true;
            if (!String.IsNullOrEmpty(statusMsg)) footerOverride = statusMsg;
            Render();
            Task.Run(() => {
                var apps = SystemTray.ListLive();
                int icoPx = Math.Max(24, (int)Math.Round(26 * dpi));
                var next = new List<Cell>(apps.Count);
                foreach (var app in apps)
                {
                    next.Add(new Cell { App = app, Icon = AdaptIconForTheme(SystemTray.LoadIconBitmap(app, icoPx), dark) });
                }
                if (IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(new Action(delegate {
                            if (IsDisposed) { foreach (var c in next) if (c.Icon != null) c.Icon.Dispose(); return; }
                            ClearCells();
                            cells.AddRange(next);
                            hoverCell = -1;
                            hoverClose = false;
                            busyLoading = false;
                            ComputeLayoutAndPlace();
                            Render();
                        }));
                    }
                    catch { foreach (var c in next) if (c.Icon != null) c.Icon.Dispose(); }
                }
                else
                {
                    foreach (var c in next) if (c.Icon != null) c.Icon.Dispose();
                }
            });
        }

        void ComputeLayoutAndPlace()
        {
            int cols = cells.Count > 12 ? 5 : 4;
            int rows = Math.Max(1, (int)Math.Ceiling(Math.Max(1, cells.Count) / (double)cols));
            int padX = (int)Math.Round(12 * dpi);
            int padTop = (int)Math.Round(10 * dpi);
            int headH = (int)Math.Round(34 * dpi);
            int gap = (int)Math.Round(8 * dpi);
            int tileSz = (int)Math.Round(54 * dpi);
            int footH = (int)Math.Round(30 * dpi);
            int gridW = cols * tileSz + (cols - 1) * gap;
            int cardW = Math.Max((int)Math.Round(268 * dpi), gridW + padX * 2);
            int gridH = cells.Count == 0 ? (int)Math.Round(66 * dpi) : rows * tileSz + (rows - 1) * gap;
            int cardH = padTop + headH + (int)Math.Round(8 * dpi) + gridH + (int)Math.Round(10 * dpi) + footH + (int)Math.Round(8 * dpi);

            cardRect = new Rectangle(shadowPad, shadowPad, cardW, cardH);

            int btnH = (int)Math.Round(24 * dpi);
            int btnY = cardRect.Y + padTop + (headH - btnH) / 2;
            int nativeW = (int)Math.Round(80 * dpi);
            nativeBtnRect = new Rectangle(cardRect.Right - padX - nativeW, btnY, nativeW, btnH);
            refreshRect = new Rectangle(nativeBtnRect.X - btnH - (int)Math.Round(6 * dpi), btnY, btnH, btnH);

            int gridLeft = cardRect.X + (cardW - gridW) / 2;
            int gridTop = cardRect.Y + padTop + headH + (int)Math.Round(8 * dpi);
            int closeSz = (int)Math.Round(16 * dpi);
            for (int i = 0; i < cells.Count; i++)
            {
                int r = i / cols, c = i % cols;
                int tx = gridLeft + c * (tileSz + gap);
                int ty = gridTop + r * (tileSz + gap);
                cells[i].Rect = new Rectangle(tx, ty, tileSz, tileSz);
                cells[i].CloseRect = new Rectangle(tx + tileSz - closeSz - (int)Math.Round(2 * dpi), ty + (int)Math.Round(2 * dpi), closeSz, closeSz);
            }

            Size = new Size(cardW + shadowPad * 2, cardH + shadowPad * 2);

            // Anchor bottom-aligned beside left floating taskbar so it never clips off-screen
            var area = Screen.FromPoint(anchorPoint).Bounds;
            int x = anchorPoint.X - shadowPad;
            int y = anchorPoint.Y - cardH - shadowPad;
            if (x + Width > area.Right - 4) x = area.Right - Width - 4;
            if (x < area.Left - shadowPad + 4) x = area.Left - shadowPad + 4;
            if (y < area.Top - shadowPad + 4) y = area.Top - shadowPad + 4;
            if (y + Height > area.Bottom - 4) y = area.Bottom - Height - 4;
            Location = new Point(x, y);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!subMenuOpen) Dismiss();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Dismiss();
            else if (e.KeyCode == Keys.F5) ReloadAsync("正在刷新后台托盘…");
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02A3) // WM_MOUSELEAVE
            {
                trackingLeave = false;
                if (hoverCell != -1 || hoverClose || hoverRefresh || hoverNative)
                {
                    hoverCell = -1; hoverClose = false; hoverRefresh = false; hoverNative = false;
                    Render();
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!trackingLeave)
            {
                var tme = new TRACKMOUSEEVENT { cbSize = Marshal.SizeOf(typeof(TRACKMOUSEEVENT)), dwFlags = 2, hwndTrack = Handle };
                trackingLeave = TrackMouseEvent(ref tme);
            }
            int idx = -1;
            bool onClose = false;
            bool onRef = refreshRect.Contains(e.Location);
            bool onNat = nativeBtnRect.Contains(e.Location);
            if (!onRef && !onNat)
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    if (cells[i].Rect.Contains(e.Location))
                    {
                        idx = i;
                        onClose = cells[i].CloseRect.Contains(e.Location);
                        break;
                    }
                }
            }
            if (idx != hoverCell || onClose != hoverClose || onRef != hoverRefresh || onNat != hoverNative)
            {
                hoverCell = idx;
                hoverClose = onClose;
                hoverRefresh = onRef;
                hoverNative = onNat;
                if (idx >= 0) footerOverride = "";
                Cursor = (idx >= 0 || onRef || onNat) ? Cursors.Hand : Cursors.Default;
                Render();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                if (refreshRect.Contains(e.Location))
                {
                    ReloadAsync("已刷新后台托盘列表");
                    return;
                }
                if (nativeBtnRect.Contains(e.Location))
                {
                    Dismiss();
                    if (onPeekNativeTaskbar != null) onPeekNativeTaskbar();
                    return;
                }
                for (int i = 0; i < cells.Count; i++)
                {
                    if (!cells[i].Rect.Contains(e.Location)) continue;
                    var app = cells[i].App;
                    if (cells[i].CloseRect.Contains(e.Location))
                    {
                        QuitCellApp(app, true);
                        return;
                    }
                    Dismiss();
                    Task.Run(() => SystemTray.Activate(app.Pid, app.ExePath, app.ExeName));
                    return;
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    if (!cells[i].Rect.Contains(e.Location)) continue;
                    ShowCellContextMenu(cells[i].App, PointToScreen(e.Location));
                    return;
                }
            }
        }

        void QuitCellApp(SystemTray.TrayApp app, bool forceFallback)
        {
            if (app == null) return;
            footerOverride = "正在退出「" + app.Name + "」…";
            Render();
            Task.Run(() => {
                bool ok = SystemTray.QuitApp(app.Pid, app.ExeName, forceFallback);
                string msg = ok ? ("已退出后台应用「" + app.Name + "」") : ("无法结束「" + app.Name + "」（可能需要管理员权限）");
                if (IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(new Action(delegate {
                            if (onStatusToast != null) onStatusToast(msg);
                            if (!IsDisposed) ReloadAsync(msg);
                        }));
                    }
                    catch { }
                }
            });
        }

        void ShowCellContextMenu(SystemTray.TrayApp app, Point screenPt)
        {
            subMenuOpen = true;
            var items = new List<GlassMenu.Entry>
            {
                new GlassMenu.Entry
                {
                    Text = "打开 / 唤出主界面",
                    Badge = "active",
                    OnClick = delegate {
                        Dismiss();
                        Task.Run(() => SystemTray.Activate(app.Pid, app.ExePath, app.ExeName));
                    }
                }
            };
            if (!String.IsNullOrEmpty(app.ExePath))
            {
                items.Add(new GlassMenu.Entry
                {
                    Text = "在文件夹中定位程序",
                    OnClick = delegate {
                        Dismiss();
                        SystemTray.RevealInExplorer(app.ExePath);
                    }
                });
            }
            items.Add(GlassMenu.Sep());
            items.Add(new GlassMenu.Entry
            {
                Text = "优雅关闭窗口",
                Badge = "min",
                OnClick = delegate { QuitCellApp(app, false); }
            });
            items.Add(new GlassMenu.Entry
            {
                Text = "彻底退出后台进程",
                Badge = "close",
                Danger = true,
                OnClick = delegate { QuitCellApp(app, true); }
            });

            var menu = new GlassMenu(app.Name, app.ExeName, items, dark, dpi);
            menu.FormClosed += delegate {
                subMenuOpen = false;
                menu.Dispose();
                if (!IsDisposed && Visible)
                {
                    SetForegroundWindow(Handle);
                    Activate();
                }
            };
            menu.ShowAt(screenPt);
        }

        public void Dismiss()
        {
            if (closed) return;
            closed = true;
            if (!IsDisposed) Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ClearCells();
            base.OnFormClosed(e);
        }

        static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = Math.Max(2, radius * 2);
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        void Render()
        {
            if (!IsHandleCreated || IsDisposed || Width <= 0 || Height <= 0) return;
            int rad = (int)Math.Round(16 * dpi);
            using (var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    // Soft ambient drop shadow
                    for (int s = 4; s >= 1; s--)
                    {
                        int spread = (int)Math.Round(s * 2.5f * dpi);
                        int dy = (int)Math.Round(s * 1.1f * dpi);
                        var sr = new Rectangle(cardRect.X - spread / 2, cardRect.Y + dy - spread / 3, cardRect.Width + spread, cardRect.Height + spread);
                        using (var sp = RoundedRect(sr, rad + spread / 3))
                        using (var sb = new SolidBrush(Color.FromArgb(dark ? 28 : 16, 10, 14, 28)))
                            g.FillPath(sb, sp);
                    }

                    // Frosted glass card surface
                    Color bgTop = dark ? Color.FromArgb(244, 30, 32, 48) : Color.FromArgb(245, 253, 251, 255);
                    Color bgBot = dark ? Color.FromArgb(244, 20, 22, 36) : Color.FromArgb(242, 243, 247, 254);
                    using (var cp = RoundedRect(cardRect, rad))
                    using (var cbr = new LinearGradientBrush(cardRect, bgTop, bgBot, 135f))
                        g.FillPath(cbr, cp);

                    // Prismatic bevel border
                    using (var cp = RoundedRect(cardRect, rad))
                    using (var rimBrush = new LinearGradientBrush(cardRect,
                        dark ? Color.FromArgb(120, 136, 224, 255) : Color.FromArgb(230, 255, 255, 255),
                        dark ? Color.FromArgb(100, 206, 148, 255) : Color.FromArgb(150, 198, 206, 232), 135f))
                    using (var rimPen = new Pen(rimBrush, 1.15f))
                        g.DrawPath(rimPen, cp);

                    Color ink = dark ? Color.FromArgb(244, 245, 252) : Color.FromArgb(38, 37, 50);
                    Color muted = dark ? Color.FromArgb(166, 172, 196) : Color.FromArgb(110, 112, 130);
                    Color accent = dark ? Color.FromArgb(255, 177, 206) : Color.FromArgb(155, 70, 101);
                    Color danger = dark ? Color.FromArgb(255, 112, 128) : Color.FromArgb(218, 56, 76);
                    Color lineCol = dark ? Color.FromArgb(36, 255, 255, 255) : Color.FromArgb(26, 38, 37, 50);
                    Color tileBg = dark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(125, 255, 255, 255);
                    Color tileHover = dark ? Color.FromArgb(44, 255, 255, 255) : Color.FromArgb(225, 255, 255, 255);
                    Color pillBg = dark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(22, 38, 37, 50);
                    Color pillHot = dark ? Color.FromArgb(52, 255, 255, 255) : Color.FromArgb(36, 155, 70, 101);

                    // Header title + live count pill
                    int padX = (int)Math.Round(12 * dpi);
                    int headY = cardRect.Y + (int)Math.Round(10 * dpi);
                    int headH = (int)Math.Round(34 * dpi);
                    using (var fHead = new Font("Microsoft YaHei UI", 12.5f * dpi, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var fSmall = new Font("Microsoft YaHei UI", 10.5f * dpi, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var brInk = new SolidBrush(ink))
                    using (var brAcc = new SolidBrush(accent))
                    using (var sfL = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center })
                    {
                        var hr = new Rectangle(cardRect.X + padX, headY, (int)Math.Round(130 * dpi), headH);
                        g.DrawString("后台托盘", fHead, brInk, hr, sfL);
                        var cntRect = new Rectangle(cardRect.X + padX + (int)Math.Round(62 * dpi), headY + (int)Math.Round(8 * dpi), (int)Math.Round(36 * dpi), (int)Math.Round(18 * dpi));
                        using (var cp = RoundedRect(cntRect, (int)Math.Round(9 * dpi)))
                        using (var pbr = new SolidBrush(dark ? Color.FromArgb(44, 255, 177, 206) : Color.FromArgb(24, 155, 70, 101)))
                            g.FillPath(pbr, cp);
                        using (var sfC = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString(cells.Count + " 项", fSmall, brAcc, cntRect, sfC);
                    }

                    // Header Refresh button
                    using (var rp = RoundedRect(refreshRect, (int)Math.Round(8 * dpi)))
                    using (var rbr = new SolidBrush(hoverRefresh ? pillHot : pillBg))
                        g.FillPath(rbr, rp);
                    {
                        int rcx = refreshRect.X + refreshRect.Width / 2;
                        int rcy = refreshRect.Y + refreshRect.Height / 2;
                        float rr = 5.2f * dpi;
                        using (var pen = new Pen(hoverRefresh ? accent : ink, 1.5f * dpi) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawArc(pen, rcx - rr, rcy - rr, rr * 2, rr * 2, -60, 290);
                            g.DrawLines(pen, new[] { new PointF(rcx + rr * 0.2f, rcy - rr * 1.1f), new PointF(rcx + rr * 0.95f, rcy - rr * 0.85f), new PointF(rcx + rr * 0.6f, rcy - rr * 0.1f) });
                        }
                    }

                    // Header "原生托盘 ↗" button
                    using (var np = RoundedRect(nativeBtnRect, (int)Math.Round(8 * dpi)))
                    using (var nbr = new SolidBrush(hoverNative ? pillHot : pillBg))
                        g.FillPath(nbr, np);
                    using (var fBtn = new Font("Microsoft YaHei UI", 10.5f * dpi, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var br = new SolidBrush(hoverNative ? accent : ink))
                    using (var sfC = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString("原生栏 ↗", fBtn, br, nativeBtnRect, sfC);

                    using (var lp = new Pen(lineCol, 1f))
                        g.DrawLine(lp, cardRect.X + padX, headY + headH + 1, cardRect.Right - padX, headY + headH + 1);

                    // Tray icon grid (or empty state)
                    if (cells.Count == 0)
                    {
                        using (var fEmpty = new Font("Microsoft YaHei UI", 12f * dpi, FontStyle.Regular, GraphicsUnit.Pixel))
                        using (var br = new SolidBrush(muted))
                        using (var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString("暂无隐藏到后台托盘的应用", fEmpty, br, new Rectangle(cardRect.X + padX, headY + headH + (int)Math.Round(8 * dpi), cardRect.Width - padX * 2, (int)Math.Round(62 * dpi)), sfC);
                    }
                    else
                    {
                        int tileRad = (int)Math.Round(12 * dpi);
                        for (int i = 0; i < cells.Count; i++)
                        {
                            var cell = cells[i];
                            bool hot = i == hoverCell;
                            using (var tp = RoundedRect(cell.Rect, tileRad))
                            using (var tbr = new SolidBrush(hot ? tileHover : tileBg))
                                g.FillPath(tbr, tp);

                            if (hot)
                            {
                                using (var tp = RoundedRect(cell.Rect, tileRad))
                                using (var tpen = new Pen(dark ? Color.FromArgb(115, 255, 177, 206) : Color.FromArgb(110, 155, 70, 101), 1.15f))
                                    g.DrawPath(tpen, tp);
                            }

                            int icoSz = Math.Max(22, (int)Math.Round((hot ? 27 : 25) * dpi));
                            var ir = new Rectangle(cell.Rect.X + (cell.Rect.Width - icoSz) / 2, cell.Rect.Y + (cell.Rect.Height - icoSz) / 2, icoSz, icoSz);
                            if (cell.Icon != null)
                            {
                                g.DrawImage(cell.Icon, ir);
                            }
                            else
                            {
                                using (var ip = RoundedRect(ir, (int)Math.Round(7 * dpi)))
                                using (var ibr = new LinearGradientBrush(ir, Color.FromArgb(79, 198, 255), Color.FromArgb(50, 104, 233), 135f))
                                    g.FillPath(ibr, ip);
                                string ch = !String.IsNullOrEmpty(cell.App.Name) ? cell.App.Name.Substring(0, 1).ToUpperInvariant() : "?";
                                using (var fCh = new Font("Segoe UI", 11.5f * dpi, FontStyle.Bold, GraphicsUnit.Pixel))
                                using (var wbr = new SolidBrush(Color.White))
                                using (var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                                    g.DrawString(ch, fCh, wbr, ir, sfC);
                            }

                            // Hover one-click close badge (X) in top-right corner
                            if (hot)
                            {
                                bool xHot = hoverClose;
                                using (var cbr = new SolidBrush(xHot ? danger : Color.FromArgb(dark ? 185 : 165, dark ? 52 : 72, dark ? 54 : 76, dark ? 74 : 96)))
                                    g.FillEllipse(cbr, cell.CloseRect);
                                int xcx = cell.CloseRect.X + cell.CloseRect.Width / 2;
                                int xcy = cell.CloseRect.Y + cell.CloseRect.Height / 2;
                                float xr = 3.0f * dpi;
                                using (var xpen = new Pen(Color.White, 1.45f * dpi) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                {
                                    g.DrawLine(xpen, xcx - xr, xcy - xr, xcx + xr, xcy + xr);
                                    g.DrawLine(xpen, xcx + xr, xcy - xr, xcx - xr, xcy + xr);
                                }
                            }
                        }
                    }

                    // Bottom dynamic status / hovered app name footer
                    int footTop = cardRect.Bottom - (int)Math.Round(34 * dpi);
                    using (var lp = new Pen(lineCol, 1f))
                        g.DrawLine(lp, cardRect.X + padX, footTop, cardRect.Right - padX, footTop);

                    string footText;
                    Color footCol = muted;
                    if (!String.IsNullOrEmpty(footerOverride))
                    {
                        footText = footerOverride;
                        footCol = accent;
                    }
                    else if (hoverCell >= 0 && hoverCell < cells.Count)
                    {
                        var app = cells[hoverCell].App;
                        if (hoverClose)
                        {
                            footText = "点击彻底退出「" + app.Name + "」后台进程";
                            footCol = danger;
                        }
                        else
                        {
                            footText = app.Name + " · 左键唤出 / 右键菜单 / × 退出";
                            footCol = ink;
                        }
                    }
                    else if (hoverNative)
                    {
                        footText = "临时显示 Windows 原生任务栏与系统托盘";
                        footCol = ink;
                    }
                    else
                    {
                        footText = "左键唤出界面 · 右键菜单 · 点 × 退出后台";
                    }

                    using (var fFoot = new Font("Microsoft YaHei UI", 11f * dpi, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var br = new SolidBrush(footCol))
                    using (var sf = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                        g.DrawString(footText, fFoot, br, new Rectangle(cardRect.X + padX, footTop + (int)Math.Round(2 * dpi), cardRect.Width - padX * 2, (int)Math.Round(28 * dpi)), sf);
                }

                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
                try
                {
                    hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                    oldBmp = SelectObject(memDc, hBmp);
                    var dst = new POINT { X = Left, Y = Top };
                    var size = new SIZE { cx = Width, cy = Height };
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
    }
}
