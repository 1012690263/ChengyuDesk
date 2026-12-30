using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Chengyu
{
    internal static class Shell
    {
        public static string[] DesktopPaths()
        {
            var result = new List<string>();
            foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
            {
                string path = Environment.GetFolderPath(folder);
                if (Directory.Exists(path) && (result.Count == 0 || !string.Equals(result[0], path, StringComparison.OrdinalIgnoreCase)))
                    result.Add(path);
            }
            return result.ToArray();
        }

        public static string WallpaperPath()
        {
            var path = new StringBuilder(32768);
            if (SystemParametersInfo(0x0073, path.Capacity, path, 0) && File.Exists(path.ToString()))
                return path.ToString();
            string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                        @"Microsoft\Windows\Themes\TranscodedWallpaper");
            if (File.Exists(cache)) return cache;
            string original = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                                           @"Web\Wallpaper\Windows\img0.jpg");
            return File.Exists(original) ? original : "";
        }

        private static readonly object StatsLock = new object();
        private static ulong lastIdle, lastTotal;
        private static int lastCpu = -1;

        public static object Stats()
        {
            int cpu = -1, memory = -1, disk = -1, battery = -1;
            double totalGB = -1, freeGB = -1;
            lock (StatsLock)
            {
                ulong idle, kernel, user;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    // Kernel time includes idle time. Retain the last value across rapid UI refreshes.
                    ulong total = kernel + user;
                    if (lastTotal == 0 || total < lastTotal || idle < lastIdle)
                    {
                        lastIdle = idle;
                        lastTotal = total;
                        lastCpu = -1;
                    }
                    else if (total - lastTotal >= 1000000UL * (ulong)Environment.ProcessorCount)
                    {
                        lastCpu = Math.Max(0, (int)Math.Round(100.0 - 100.0 * (idle - lastIdle) / (total - lastTotal)));
                        lastIdle = idle;
                        lastTotal = total;
                    }
                    cpu = lastCpu;
                }
            }
            var mem = new MemoryStatus { size = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (GlobalMemoryStatusEx(ref mem)) memory = (int)mem.load;
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                long total = drive.TotalSize, free = drive.TotalFreeSpace;
                if (total > 0)
                {
                    disk = (int)Math.Round(100.0 * (total - free) / total);
                    totalGB = Math.Round(total / 1073741824.0, 1);
                    freeGB = Math.Round(free / 1073741824.0, 1);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            PowerStatus power;
            if (GetSystemPowerStatus(out power) && (power.flags & 128) == 0 && power.percent <= 100)
                battery = power.percent;
            return new { cpu, memory, disk, totalGB, freeGB, battery };
        }

        private const int MaxEntries = 256, MaxChars = 6 * 1024 * 1024;
        private static readonly object IconComLock = new object();
        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<string> IconOrder = new Queue<string>();
        private static int iconChars;

        // Resolve the original shell item, including the icon set on a .lnk or .url shortcut.
        // Serializes shared SHGetImageList COM RCW access to prevent concurrent ReleaseComObject races.
        public static string IconData(string path, int size)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            size = Math.Max(16, Math.Min(256, size));
            try
            {
                // Steam Internet shortcuts often receive a generic browser icon from SHGetFileInfo.
                if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                {
                    var field = new StringBuilder(4096);
                    GetPrivateProfileString("InternetShortcut", "IconFile", "", field, field.Capacity, path);
                    string local = Environment.ExpandEnvironmentVariables(field.ToString().Trim().Trim('"'));
                    if (local.Length > 3 && local[1] == ':' && (local[2] == '\\' || local[2] == '/') &&
                        local.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && File.Exists(local))
                    {
                        string custom = IconData(local, size);
                        if (custom.Length > 0) return custom;
                    }
                }
                string key = path + "|" + size + "|" + File.GetLastWriteTimeUtc(path).Ticks;
                string value;
                lock (Icons)
                    if (Icons.TryGetValue(key, out value)) return value;

                Bitmap icon = null;
                lock (IconComLock)
                {
                    var info = new FileInfoNative();
                    const uint SHGFI_SYSICONINDEX = 0x4000;
                    if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), SHGFI_SYSICONINDEX) != IntPtr.Zero)
                        icon = LoadIcon(info.iconIndex, size);
                    if (icon == null && File.Exists(path))
                    {
                        try
                        {
                            using (Icon fallback = Icon.ExtractAssociatedIcon(path))
                            {
                                if (fallback != null)
                                {
                                    using (Bitmap bmp = fallback.ToBitmap())
                                        icon = FitIcon(bmp, AlphaBounds(bmp), size);
                                }
                            }
                        }
                        catch { }
                    }
                }
                using (icon)
                {
                    if (icon == null) return "";
                    using (var buffer = new MemoryStream())
                    {
                        icon.Save(buffer, ImageFormat.Png);
                        value = "data:image/png;base64," + Convert.ToBase64String(buffer.GetBuffer(), 0, (int)buffer.Length);
                    }
                }
                lock (Icons)
                {
                    if (!Icons.ContainsKey(key))
                    {
                        while (Icons.Count >= MaxEntries || iconChars + value.Length > MaxChars)
                        {
                            string old = IconOrder.Dequeue();
                            iconChars -= Icons[old].Length;
                            Icons.Remove(old);
                        }
                        Icons.Add(key, value);
                        IconOrder.Enqueue(key);
                        iconChars += value.Length;
                    }
                }
                return value;
            }
            catch (Exception) { return ""; } // A missing icon should never block the other launchers.
        }

        private static Bitmap LoadIcon(int index, int size)
        {
            // Some Windows icon providers return a 32px icon in a 256px transparent tile.
            // Try smaller lists for a better source and trim excessive transparent padding.
            const int Jumbo = 4, ExtraLarge = 2, Large = 0;
            int[] lists = size > 48 ? new[] { Jumbo, ExtraLarge, Large } : new[] { ExtraLarge, Large };
            Bitmap best = null;
            int bestSpan = 0;
            foreach (int list in lists)
            {
                using (Bitmap source = ImageListBitmap(list, index))
                {
                    if (source == null) continue;
                    Rectangle bounds = AlphaBounds(source);
                    int span = Math.Max(bounds.Width, bounds.Height);
                    if (span <= bestSpan) continue;
                    if (best != null) best.Dispose();
                    best = FitIcon(source, bounds, size);
                    bestSpan = span;
                    if (span >= size * 0.8 || span >= source.Width * 0.6) break;
                }
            }
            return best;
        }

        private static Bitmap ImageListBitmap(int list, int index)
        {
            IImageList images = null;
            IntPtr handle = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IImageList).GUID;
                if (SHGetImageList(list, ref iid, out images) != 0 || images == null) return null;
                if (images.GetIcon(index, 1, out handle) != 0 || handle == IntPtr.Zero) return null;
                using (Icon icon = Icon.FromHandle(handle)) return icon.ToBitmap();
            }
            finally
            {
                if (handle != IntPtr.Zero) DestroyIcon(handle);
                if (images != null) Marshal.ReleaseComObject(images);
            }
        }

        private static Rectangle AlphaBounds(Bitmap image)
        {
            int w = image.Width, h = image.Height, x0 = w, y0 = h, x1 = -1, y1 = -1;
            var bits = image.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[w * 4];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(bits.Scan0, y * bits.Stride), row, 0, row.Length);
                    for (int x = 0; x < w; x++)
                    {
                        if (row[x * 4 + 3] < 8) continue;
                        x0 = Math.Min(x0, x);
                        x1 = Math.Max(x1, x);
                        y0 = Math.Min(y0, y);
                        y1 = Math.Max(y1, y);
                    }
                }
            }
            finally { image.UnlockBits(bits); }
            return x1 < x0 ? Rectangle.Empty : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        private static Bitmap FitIcon(Bitmap source, Rectangle bounds, int size)
        {
            int span = Math.Max(bounds.Width, bounds.Height);
            if (span >= source.Width * 0.6) bounds = new Rectangle(0, 0, source.Width, source.Height);
            else span = (int)Math.Ceiling(span * 1.07);
            double scale = (double)size / Math.Max(span, Math.Max(bounds.Width, bounds.Height));
            int w = Math.Max(1, (int)Math.Round(bounds.Width * scale));
            int h = Math.Max(1, (int)Math.Round(bounds.Height * scale));
            var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(result))
            using (var attributes = new ImageAttributes())
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(source, new Rectangle((size - w) / 2, (size - h) / 2, w, h),
                            bounds.X, bounds.Y, bounds.Width, bounds.Height, GraphicsUnit.Pixel, attributes);
            }
            return result;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint size, load;
            public ulong totalPhysical, availablePhysical, totalPage, availablePage, totalVirtual, availableVirtual, extended;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct PowerStatus
        {
            public byte ac, flags, percent, saver;
            public uint life, fullLife;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileInfoNative
        {
            public IntPtr icon;
            public int iconIndex;
            public uint attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type;
        }

        [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            // Methods preceding GetIcon in the native IImageList vtable.
            void Add();
            void ReplaceIcon();
            void SetOverlayImage();
            void Replace();
            void AddMasked();
            void Draw();
            void Remove();
            [PreserveSig] int GetIcon(int index, uint flags, out IntPtr icon);
        }
        [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);
        [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus power);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetPrivateProfileString(string section, string key, string fallback, StringBuilder value, int size, string path);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SystemParametersInfo(uint action, int chars, StringBuilder path, uint flags);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref FileInfoNative info, uint size, uint flags);
        [DllImport("shell32.dll")]
        private static extern int SHGetImageList(int list, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IImageList images);
    }
}
