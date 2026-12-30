using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Chengyu
{
    // Modern 32-bit per-pixel ARGB rounded frosted-glass popup menu matching Chengyu Desk's
    // Light (Sakura Crystal) and Dark (Obsidian Prism) themes, replacing legacy WinForms ContextMenuStrip.
    internal sealed class GlassMenu : Form
    {
        internal sealed class Entry
        {
            public string Text;
            public string Sub;
            public string Badge; // "check", "active", "min", "win", "plus", "close", ""
            public bool Separator;
            public bool Danger;
            public Action OnClick;
            public Action OnCloseRow; // optional per-row quick close (X) button
            internal Rectangle Bounds;
            internal Rectangle CloseBounds;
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

        readonly List<Entry> entries;
        readonly string headerTitle;
        readonly string headerSub;
        readonly bool dark;
        readonly float dpi;
        readonly int shadowPad;
        Rectangle cardRect;
        int hoverIdx = -1;
        bool hoverClose;
        bool trackingLeave;
        bool closed;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
                return cp;
            }
        }

        public GlassMenu(string title, string sub, List<Entry> items, bool darkTheme, float dpiScale)
        {
            headerTitle = title ?? "";
            headerSub = sub ?? "";
            entries = items ?? new List<Entry>();
            dark = darkTheme;
            dpi = Math.Max(1f, dpiScale);
            shadowPad = (int)Math.Round(12 * dpi);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            ComputeLayout();
        }

        public static Entry Sep() { return new Entry { Separator = true }; }

        void ComputeLayout()
        {
            int padX = (int)Math.Round(7 * dpi);
            int padY = (int)Math.Round(7 * dpi);
            int rowH = (int)Math.Round(34 * dpi);
            int sepH = (int)Math.Round(10 * dpi);
            int headH = headerTitle.Length > 0 ? (int)Math.Round(34 * dpi) : 0;

            int maxTextW = (int)Math.Round(170 * dpi);
            using (var tmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(tmp))
            using (var f = new Font("Microsoft YaHei UI", 12.5f * dpi, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fb = new Font("Microsoft YaHei UI", 12.5f * dpi, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                if (headerTitle.Length > 0)
                    maxTextW = Math.Max(maxTextW, (int)Math.Ceiling(g.MeasureString(headerTitle + "  " + headerSub, fb).Width));
                foreach (var e in entries)
                {
                    if (e.Separator) continue;
                    int tw = (int)Math.Ceiling(g.MeasureString(e.Text ?? "", f).Width);
                    if (e.OnCloseRow != null) tw += (int)Math.Round(28 * dpi);
                    maxTextW = Math.Max(maxTextW, tw);
                }
            }

            int cardW = Math.Min((int)Math.Round(340 * dpi), maxTextW + (int)Math.Round(52 * dpi));
            int y = shadowPad + padY;
            if (headH > 0) y += headH;

            int closeSz = (int)Math.Round(22 * dpi);
            foreach (var e in entries)
            {
                if (e.Separator)
                {
                    e.Bounds = new Rectangle(shadowPad + padX, y, cardW - padX * 2, sepH);
                    y += sepH;
                }
                else
                {
                    int h = String.IsNullOrEmpty(e.Sub) ? rowH : (int)Math.Round(42 * dpi);
                    e.Bounds = new Rectangle(shadowPad + padX, y, cardW - padX * 2, h);
                    if (e.OnCloseRow != null)
                        e.CloseBounds = new Rectangle(e.Bounds.Right - closeSz - (int)Math.Round(6 * dpi), y + (h - closeSz) / 2, closeSz, closeSz);
                    y += h;
                }
            }

            int cardH = (y - shadowPad) + padY;
            cardRect = new Rectangle(shadowPad, shadowPad, cardW, cardH);
            Size = new Size(cardW + shadowPad * 2, cardH + shadowPad * 2);
        }

        public void ShowAt(Point anchor)
        {
            var area = Screen.FromPoint(anchor).Bounds;
            int x = anchor.X - shadowPad;
            int y = anchor.Y - shadowPad;
            if (x + Width > area.Right - 4) x = area.Right - Width - 4;
            if (x < area.Left - shadowPad + 4) x = area.Left - shadowPad + 4;
            if (y + Height > area.Bottom - 4) y = area.Bottom - Height - 4;
            if (y < area.Top - shadowPad + 4) y = area.Top - shadowPad + 4;
            Location = new Point(x, y);
            Show();
            Render();
            SetForegroundWindow(Handle);
            Activate();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Dismiss();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { Dismiss(); return; }
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                int dir = e.KeyCode == Keys.Down ? 1 : -1;
                for (int step = 0; step < entries.Count; step++)
                {
                    hoverIdx = (hoverIdx + dir + entries.Count) % entries.Count;
                    if (!entries[hoverIdx].Separator) break;
                }
                hoverClose = false;
                Render();
            }
            else if (e.KeyCode == Keys.Enter && hoverIdx >= 0 && hoverIdx < entries.Count && !entries[hoverIdx].Separator)
            {
                var act = entries[hoverIdx].OnClick;
                Dismiss();
                if (act != null) act();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02A3) // WM_MOUSELEAVE
            {
                trackingLeave = false;
                if (hoverIdx != -1) { hoverIdx = -1; hoverClose = false; Render(); }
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
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Separator) continue;
                if (entries[i].Bounds.Contains(e.Location))
                {
                    idx = i;
                    onClose = entries[i].OnCloseRow != null && entries[i].CloseBounds.Contains(e.Location);
                    break;
                }
            }
            if (idx != hoverIdx || onClose != hoverClose)
            {
                hoverIdx = idx;
                hoverClose = onClose;
                Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
                Render();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < entries.Count; i++)
            {
                var item = entries[i];
                if (item.Separator || !item.Bounds.Contains(e.Location)) continue;
                Action act = (item.OnCloseRow != null && item.CloseBounds.Contains(e.Location))
                    ? item.OnCloseRow
                    : item.OnClick;
                Dismiss();
                if (act != null) act();
                return;
            }
        }

        public void Dismiss()
        {
            if (closed) return;
            closed = true;
            if (!IsDisposed) Close();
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
            int rad = (int)Math.Round(14 * dpi);
            using (var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    // Soft layered ambient drop shadow
                    for (int s = 4; s >= 1; s--)
                    {
                        int spread = (int)Math.Round(s * 2.4f * dpi);
                        int dy = (int)Math.Round(s * 1.1f * dpi);
                        var sr = new Rectangle(cardRect.X - spread / 2, cardRect.Y + dy - spread / 3, cardRect.Width + spread, cardRect.Height + spread);
                        using (var sp = RoundedRect(sr, rad + spread / 3))
                        using (var sb = new SolidBrush(Color.FromArgb(dark ? 26 : 15, 10, 14, 28)))
                            g.FillPath(sb, sp);
                    }

                    // Frosted crystal card fill matching Chengyu theme
                    Color bgTop = dark ? Color.FromArgb(244, 30, 32, 48) : Color.FromArgb(244, 253, 251, 255);
                    Color bgBot = dark ? Color.FromArgb(244, 20, 22, 36) : Color.FromArgb(242, 244, 247, 254);
                    using (var cp = RoundedRect(cardRect, rad))
                    using (var cbr = new LinearGradientBrush(cardRect, bgTop, bgBot, 135f))
                        g.FillPath(cbr, cp);

                    // Prismatic rim bevel
                    using (var cp = RoundedRect(cardRect, rad))
                    using (var rimBrush = new LinearGradientBrush(cardRect,
                        dark ? Color.FromArgb(115, 136, 224, 255) : Color.FromArgb(225, 255, 255, 255),
                        dark ? Color.FromArgb(95, 206, 148, 255) : Color.FromArgb(145, 198, 206, 232), 135f))
                    using (var rimPen = new Pen(rimBrush, 1.1f))
                        g.DrawPath(rimPen, cp);

                    Color ink = dark ? Color.FromArgb(244, 245, 252) : Color.FromArgb(38, 37, 50);
                    Color muted = dark ? Color.FromArgb(168, 174, 198) : Color.FromArgb(110, 112, 128);
                    Color accent = dark ? Color.FromArgb(255, 177, 206) : Color.FromArgb(155, 70, 101);
                    Color danger = dark ? Color.FromArgb(255, 124, 140) : Color.FromArgb(214, 58, 78);
                    Color lineCol = dark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(28, 38, 37, 50);
                    Color hoverBg = dark ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(26, 155, 70, 101);
                    Color dangerHoverBg = dark ? Color.FromArgb(46, 230, 68, 86) : Color.FromArgb(26, 214, 58, 78);

                    // Optional header
                    if (headerTitle.Length > 0)
                    {
                        int hy = cardRect.Y + (int)Math.Round(7 * dpi);
                        int hh = (int)Math.Round(30 * dpi);
                        var hr = new Rectangle(cardRect.X + (int)Math.Round(13 * dpi), hy, cardRect.Width - (int)Math.Round(26 * dpi), hh);
                        using (var fb = new Font("Microsoft YaHei UI", 12f * dpi, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var br = new SolidBrush(ink))
                        using (var sf = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                            g.DrawString(headerTitle, fb, br, hr, sf);
                        if (headerSub.Length > 0)
                        {
                            using (var fs = new Font("Microsoft YaHei UI", 10.5f * dpi, FontStyle.Bold, GraphicsUnit.Pixel))
                            using (var br = new SolidBrush(accent))
                            using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                                g.DrawString(headerSub, fs, br, hr, sf);
                        }
                        using (var lp = new Pen(lineCol, 1f))
                            g.DrawLine(lp, cardRect.X + (int)Math.Round(12 * dpi), hy + hh + (int)Math.Round(2 * dpi), cardRect.Right - (int)Math.Round(12 * dpi), hy + hh + (int)Math.Round(2 * dpi));
                    }

                    using (var fText = new Font("Microsoft YaHei UI", 12.5f * dpi, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var fSub = new Font("Microsoft YaHei UI", 10f * dpi, FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        for (int i = 0; i < entries.Count; i++)
                        {
                            var item = entries[i];
                            if (item.Separator)
                            {
                                int sy = item.Bounds.Y + item.Bounds.Height / 2;
                                using (var lp = new Pen(lineCol, 1f))
                                    g.DrawLine(lp, item.Bounds.X + (int)Math.Round(6 * dpi), sy, item.Bounds.Right - (int)Math.Round(6 * dpi), sy);
                                continue;
                            }

                            bool hot = i == hoverIdx;
                            if (hot)
                            {
                                using (var hp = RoundedRect(item.Bounds, (int)Math.Round(9 * dpi)))
                                using (var hbr = new SolidBrush(item.Danger ? dangerHoverBg : hoverBg))
                                    g.FillPath(hbr, hp);
                            }

                            Color fg = item.Danger ? (hot ? danger : Color.FromArgb(225, danger)) : ink;
                            int icoX = item.Bounds.X + (int)Math.Round(12 * dpi);
                            int icoY = item.Bounds.Y + item.Bounds.Height / 2;
                            DrawBadge(g, item.Badge, icoX, icoY, accent, fg, muted);

                            int textLeft = item.Bounds.X + (int)Math.Round(28 * dpi);
                            int textRight = item.OnCloseRow != null ? item.CloseBounds.X - (int)Math.Round(4 * dpi) : item.Bounds.Right - (int)Math.Round(10 * dpi);
                            var tr = new Rectangle(textLeft, item.Bounds.Y, Math.Max(20, textRight - textLeft), item.Bounds.Height);
                            using (var tbr = new SolidBrush(fg))
                            using (var sf = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = String.IsNullOrEmpty(item.Sub) ? StringAlignment.Center : StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter })
                            {
                                if (String.IsNullOrEmpty(item.Sub))
                                {
                                    g.DrawString(item.Text ?? "", fText, tbr, tr, sf);
                                }
                                else
                                {
                                    var tr1 = new Rectangle(tr.X, tr.Y + (int)Math.Round(5 * dpi), tr.Width, (int)Math.Round(18 * dpi));
                                    var tr2 = new Rectangle(tr.X, tr.Y + (int)Math.Round(23 * dpi), tr.Width, (int)Math.Round(14 * dpi));
                                    g.DrawString(item.Text ?? "", fText, tbr, tr1, sf);
                                    using (var sbr = new SolidBrush(muted))
                                        g.DrawString(item.Sub, fSub, sbr, tr2, sf);
                                }
                            }

                            if (item.OnCloseRow != null)
                            {
                                bool xHot = hot && hoverClose;
                                if (xHot)
                                {
                                    using (var xp = RoundedRect(item.CloseBounds, (int)Math.Round(6 * dpi)))
                                    using (var xbr = new SolidBrush(dangerHoverBg))
                                        g.FillPath(xbr, xp);
                                }
                                int cx = item.CloseBounds.X + item.CloseBounds.Width / 2;
                                int cy = item.CloseBounds.Y + item.CloseBounds.Height / 2;
                                float r = 3.5f * dpi;
                                using (var pen = new Pen(xHot ? danger : Color.FromArgb(hot ? 190 : 105, muted), 1.4f * dpi) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                {
                                    g.DrawLine(pen, cx - r, cy - r, cx + r, cy + r);
                                    g.DrawLine(pen, cx + r, cy - r, cx - r, cy + r);
                                }
                            }
                        }
                    }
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

        void DrawBadge(Graphics g, string badge, int cx, int cy, Color accent, Color fg, Color muted)
        {
            if (String.IsNullOrEmpty(badge)) return;
            float d = dpi;
            if (badge == "check")
            {
                using (var pen = new Pen(accent, 1.8f * d) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new PointF(cx - 4.2f * d, cy), new PointF(cx - 1.2f * d, cy + 3.2f * d), new PointF(cx + 4.4f * d, cy - 3.2f * d) });
            }
            else if (badge == "active")
            {
                using (var br = new SolidBrush(accent))
                    g.FillEllipse(br, cx - 3.5f * d, cy - 3.5f * d, 7 * d, 7 * d);
            }
            else if (badge == "min")
            {
                using (var pen = new Pen(muted, 1.5f * d))
                    g.DrawEllipse(pen, cx - 3.2f * d, cy - 3.2f * d, 6.4f * d, 6.4f * d);
            }
            else if (badge == "win")
            {
                using (var br = new SolidBrush(Color.FromArgb(140, fg)))
                    g.FillEllipse(br, cx - 2.6f * d, cy - 2.6f * d, 5.2f * d, 5.2f * d);
            }
            else if (badge == "plus")
            {
                using (var pen = new Pen(accent, 1.6f * d) { StartCap = LineCap.Round })
                {
                    g.DrawLine(pen, cx - 4 * d, cy, cx + 4 * d, cy);
                    g.DrawLine(pen, cx, cy - 4 * d, cx, cy + 4 * d);
                }
            }
            else if (badge == "close")
            {
                using (var pen = new Pen(fg, 1.5f * d) { StartCap = LineCap.Round })
                {
                    g.DrawLine(pen, cx - 3.4f * d, cy - 3.4f * d, cx + 3.4f * d, cy + 3.4f * d);
                    g.DrawLine(pen, cx + 3.4f * d, cy - 3.4f * d, cx - 3.4f * d, cy + 3.4f * d);
                }
            }
        }
    }
}
