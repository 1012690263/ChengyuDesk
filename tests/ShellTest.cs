using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Chengyu
{
    internal static class ShellTest
    {
        private static void CheckIcon(string path, int size, bool required)
        {
            string data = Shell.IconData(path, size);
            if (data == "" && !required)
            {
                Console.WriteLine("{0} has no icon", Path.GetExtension(path));
                return;
            }
            const string prefix = "data:image/png;base64,";
            if (!data.StartsWith(prefix)) throw new Exception("Icon extraction failed");
            if (data != Shell.IconData(path, size)) throw new Exception("Icon not cached");
            using (var stream = new MemoryStream(Convert.FromBase64String(data.Substring(prefix.Length))))
            using (var image = new Bitmap(stream))
            {
                if (image.Width != size || image.Height != size) throw new Exception("Unexpected icon size");
                int clear = 0, visible = 0, blended = 0;
                for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    byte alpha = image.GetPixel(x, y).A;
                    if (alpha == 0) clear++;
                    else if (alpha == 255) visible++;
                    else blended++;
                }
                Console.WriteLine("{0} {1}px clear {2} visible {3} blended {4}", Path.GetExtension(path), size, clear, visible, blended);
                if (visible + blended < size * size / 10) throw new Exception("Tiny icon");
                if (required && clear == 0) throw new Exception("Missing transparency");
            }
        }

        public static void Main()
        {
            Console.WriteLine(Shell.Stats());
            var paths = Shell.DesktopPaths();
            if (paths.Length == 0 || paths.Distinct().Count() != paths.Length || !paths.All(Directory.Exists))
                throw new Exception("Check desktop paths");
            Console.WriteLine("{0} desktop roots, wallpaper exists {1}", paths.Length, File.Exists(Shell.WallpaperPath()));
            CheckIcon(Environment.SystemDirectory, 96, true);
            CheckIcon(Path.Combine(Environment.SystemDirectory, "notepad.exe"), 128, true);
            var shortcuts = paths.SelectMany(path => Directory.EnumerateFiles(path, "*.lnk")).Take(5)
                .Concat(paths.SelectMany(path => Directory.EnumerateFiles(path, "*.url")).Take(1));
            Parallel.ForEach(shortcuts, file => CheckIcon(file, 96, false));
            Thread.Sleep(300);
            Console.WriteLine(Shell.Stats());
        }
    }
}
