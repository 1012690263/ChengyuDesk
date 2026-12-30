using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Chengyu
{
    internal static class Library
    {
        static readonly string[] ImageExt = { ".png",".jpg",".jpeg",".webp",".gif",".bmp",".ico",".avif",".jfif" };
        static readonly string[] AudioExt = { ".mp3",".m4a",".wav",".flac",".aac",".ogg",".opus" };
        static readonly string[] VideoExt = { ".mp4",".webm",".m4v" };

        public static bool Local(string path)
        {
            return !String.IsNullOrEmpty(path) && Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") && path.IndexOf(':', 2) < 0;
        }
        public static bool Media(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return Local(path) && (ImageExt.Contains(ext) || AudioExt.Contains(ext) || VideoExt.Contains(ext) ||
                (String.Equals(Path.GetFileName(path), "TranscodedWallpaper", StringComparison.OrdinalIgnoreCase)
                && String.Equals(path, Shell.WallpaperPath(), StringComparison.OrdinalIgnoreCase)));
        }
        static readonly Dictionary<string, string> TargetCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Resolve .lnk shortcut target executable path (cached) so pinned rail shortcuts match live running windows cleanly.
        public static string ResolveTarget(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return "";
            lock (TargetCache)
            {
                string cached;
                if (TargetCache.TryGetValue(path, out cached)) return cached;
            }
            string resolved = "";
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            {
                object wsh = null, link = null;
                try
                {
                    wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    link = ((dynamic)wsh).CreateShortcut(path);
                    string target = (string)((dynamic)link).TargetPath;
                    if (Local(target)) resolved = target;
                }
                catch { }
                finally
                {
                    if (link != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(link);
                    if (wsh != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(wsh);
                }
            }
            else if (Local(path))
            {
                resolved = path;
            }
            lock (TargetCache) TargetCache[path] = resolved;
            return resolved;
        }

        public static Dictionary<string, string> ResolveTargets(IEnumerable<string> paths)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (paths == null) return map;
            foreach (var p in paths)
            {
                if (String.IsNullOrWhiteSpace(p) || map.ContainsKey(p)) continue;
                map[p] = ResolveTarget(p);
            }
            return map;
        }

        // A shortcut may have a personalised icon. Use its executable artwork when requested.
        public static string AppIcon(string path)
        {
            if(path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            {
                object wsh = null, link = null;
                try
                {
                    wsh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    link=((dynamic)wsh).CreateShortcut(path);
                    string target=(string)((dynamic)link).TargetPath;
                    if(Local(target) && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                    {
                        string art=Shell.IconData(target,96);
                        if(!String.IsNullOrEmpty(art))return art;
                    }
                }
                catch(Exception) { }
                finally
                {
                    if(link!=null) System.Runtime.InteropServices.Marshal.ReleaseComObject(link);
                    if(wsh!=null) System.Runtime.InteropServices.Marshal.ReleaseComObject(wsh);
                }
            }
            return Shell.IconData(path,96);
        }
        public static string Kind(string path)
        {
            if (Directory.Exists(path)) return "folder";
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ImageExt.Contains(ext)) return "image";
            if (AudioExt.Contains(ext)) return "audio";
            if (VideoExt.Contains(ext)) return "video";
            if (new[]{".lnk",".url",".exe",".appref-ms"}.Contains(ext)) return "app";
            if (new[]{".doc",".docx",".xls",".xlsx",".ppt",".pptx",".pdf",".txt",".md",".rtf",".csv",".epub"}.Contains(ext)) return "doc";
            return "file";
        }
        public static object Item(string path)
        {
            var kind = Kind(path);
            string name = kind == "app" ? Path.GetFileNameWithoutExtension(path) : Path.GetFileName(path);
            if (String.IsNullOrEmpty(name)) name = path;
            return new {name = Regex.Replace(name,@"( - 快捷方式| - Shortcut)$",""), path, kind};
        }
        static IEnumerable<string> Entries(string folder)
        {
            try
            {
                return new DirectoryInfo(folder).EnumerateFileSystemInfos()
                    .Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0
                        && !f.Name.StartsWith("~$") && !f.Name.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase))
                    .Take(1500).Select(f => f.FullName).ToArray();
            }
            catch { return new string[0]; }
        }
        public static object[] Folder(string path)
        {
            if (path == "@desktop") return Desktop();
            if (!Local(path) || !Directory.Exists(path)) throw new IOException("找不到文件夹，请确认路径仍然有效");
            return Entries(path).OrderBy(p => Path.GetFileName(p)).Select(Item).ToArray();
        }
        static int KindRank(string path)
        {
            string k = Kind(path);
            if (k == "app") return 0;
            if (k == "folder") return 1;
            if (k == "doc") return 2;
            return 3;
        }
        public static object[] Desktop()
        {
            return Shell.DesktopPaths().SelectMany(Entries).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(KindRank).ThenBy(p => Path.GetFileName(p), StringComparer.CurrentCultureIgnoreCase)
                .Select(Item).ToArray();
        }
        static readonly Regex NoiseApp = new Regex(
            @"uninstall|卸载|remove |setup|install|update|updater|helper|crash|redist|runtime|sdk|driver|vc\+\+|visual c\+\+|kb\d+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static void ScanRegistryApps(RegistryKey root, string subKey, Dictionary<string, string> paths)
        {
            try
            {
                using (var key = root.OpenSubKey(subKey, false))
                {
                    if (key == null) return;
                    foreach (string name in key.GetSubKeyNames())
                    {
                        try
                        {
                            using (var sub = key.OpenSubKey(name, false))
                            {
                                if (sub == null) continue;
                                var sys = sub.GetValue("SystemComponent");
                                if (sys != null && Convert.ToInt32(sys) == 1) continue;
                                string display = (sub.GetValue("DisplayName") as string ?? "").Trim();
                                if (display.Length == 0 || NoiseApp.IsMatch(display) || paths.ContainsKey(display)) continue;

                                string exe = "";
                                string iconVal = (sub.GetValue("DisplayIcon") as string ?? "").Trim();
                                if (iconVal.Length > 0)
                                {
                                    string clean = iconVal.Split(',')[0].Trim().Trim('"');
                                    if (Local(clean) && clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(clean) && !NoiseApp.IsMatch(Path.GetFileName(clean)))
                                        exe = clean;
                                }
                                if (exe.Length == 0)
                                {
                                    string loc = (sub.GetValue("InstallLocation") as string ?? "").Trim().Trim('"');
                                    if (Local(loc) && Directory.Exists(loc))
                                    {
                                        foreach (string f in Directory.EnumerateFiles(loc, "*.exe").Take(12))
                                        {
                                            string fn = Path.GetFileNameWithoutExtension(f);
                                            if (NoiseApp.IsMatch(fn)) continue;
                                            if (display.IndexOf(fn, StringComparison.OrdinalIgnoreCase) >= 0 || fn.IndexOf(display.Split(' ')[0], StringComparison.OrdinalIgnoreCase) >= 0)
                                            {
                                                exe = f; break;
                                            }
                                        }
                                    }
                                }
                                if (exe.Length > 0) paths[display] = exe;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        public static object[] Menu()
        {
            var queue = new Queue<string>();
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
                queue.Enqueue(Environment.GetFolderPath(f));
            int count = 0;
            while (queue.Count > 0 && ++count <= 600)
            {
                foreach (string path in Entries(queue.Dequeue()))
                {
                    try
                    {
                        if (Directory.Exists(path))
                        {
                            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0) queue.Enqueue(path);
                            continue;
                        }
                        var name = Path.GetFileNameWithoutExtension(path);
                        if (Path.GetExtension(path).ToLowerInvariant() != ".lnk" || NoiseApp.IsMatch(name)) continue;
                        paths[name] = path;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            // Also discover installed apps across ALL drives (C:, D:, E:, F:...) from Windows Uninstall Registry
            ScanRegistryApps(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", paths);
            ScanRegistryApps(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", paths);
            ScanRegistryApps(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", paths);
            return paths.OrderBy(kv => kv.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(kv => (object)new { name = Regex.Replace(kv.Key, @"( - 快捷方式| - Shortcut)$", ""), path = kv.Value, kind = "app" })
                .ToArray();
        }

        public static object[] Choose(IWin32Window owner, string type)
        {
            if (type == "folder")
            {
                using (var dlg = new FolderBrowserDialog { Description="选择要添加的文件夹", ShowNewFolderButton=false })
                    return dlg.ShowDialog(owner) == DialogResult.OK ? new[]{Item(dlg.SelectedPath)} : new object[0];
            }
            using (var dlg = new OpenFileDialog { RestoreDirectory=true, CheckFileExists=true, DereferenceLinks=false, Multiselect=type=="files"||type=="audio" })
            {
                var images = String.Join(";", ImageExt.Select(ext=>"*"+ext));
                var videos = String.Join(";", VideoExt.Select(ext=>"*"+ext));
                if (type=="image") dlg.Filter = "图片|" + images;
                else if (type=="wallpaper") dlg.Filter="图片或视频|" + images + ";" + videos;
                else if (type=="audio") dlg.Filter="音乐|" + String.Join(";", AudioExt.Select(ext=>"*"+ext));
                else dlg.Filter="所有文件|*.*";
                return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.FileNames.Where(Local).Select(Item).ToArray() : new object[0];
            }
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
        static string Downloads()
        {
            var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            IntPtr ptr;
            if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out ptr) != 0) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
            try { return System.Runtime.InteropServices.Marshal.PtrToStringUni(ptr); }
            finally { System.Runtime.InteropServices.Marshal.FreeCoTaskMem(ptr); }
        }
        public static Dictionary<string,string> Folders()
        {
            return new Dictionary<string,string>{
                {"desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)},
                {"docs",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)},
                {"pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)},
                {"music",Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)},
                {"download",Downloads()}
            };
        }

        // No command strings. Only explicit shell destinations and files selected by the user.
        public static void Open(string path, bool locate)
        {
            var sys = Environment.SystemDirectory;
            string args = "";
            switch (path)
            {
                case "@pc": path="shell:MyComputerFolder"; break;
                case "@bin": path="shell:RecycleBinFolder"; break;
                case "@settings": path="ms-settings:"; break;
                case "@calc": path=Path.Combine(sys,"calc.exe"); break;
                case "@notepad": path=Path.Combine(sys,"notepad.exe"); break;
                case "@task": path=Path.Combine(sys,"taskmgr.exe"); break;
                case "@snip": path="ms-screenclip:"; break;
                default:
                    if (!locate && Regex.IsMatch(path,@"^steam://rungameid/[0-9]+$")) break;
                    if (!Local(path) || (!File.Exists(path) && !Directory.Exists(path)))
                        throw new IOException("文件不存在或无法访问，请检查快捷方式");
                    if (locate)
                    {
                        args = "/select,\"" + Path.GetFullPath(path) + "\"";
                        path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    }
                    break;
            }
            var info = new ProcessStartInfo(path,args) {UseShellExecute=true};
            if (File.Exists(path)) info.WorkingDirectory=Path.GetDirectoryName(path);
            using (Process.Start(info)) { }
        }

        public static string SavePng(IWin32Window owner, string dataUrl)
        {
            if (String.IsNullOrEmpty(dataUrl)) return "";
            const string prefix = "data:image/png;base64,";
            if (!dataUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("仅支持导出 PNG 图片");
            byte[] bytes = Convert.FromBase64String(dataUrl.Substring(prefix.Length));
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "导出画板为 PNG 图片";
                dlg.Filter = "PNG 图片 (*.png)|*.png";
                dlg.DefaultExt = "png";
                dlg.AddExtension = true;
                dlg.FileName = "澄屿速写_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".png";
                dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (dlg.ShowDialog(owner) != DialogResult.OK) return "";
                File.WriteAllBytes(dlg.FileName, bytes);
                return dlg.FileName;
            }
        }
    }
}
