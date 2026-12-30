using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Chengyu
{
    internal static class Steam
    {
        public static List<Dictionary<string, string>> Games()
        {
            var roots = new List<string>();
            foreach (var key in new[] {
                @"HKEY_CURRENT_USER\Software\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam" })
            {
                try
                {
                    roots.Add(Registry.GetValue(key, key.StartsWith("HKEY_CURRENT_USER") ?
                        "SteamPath" : "InstallPath", null) as string);
                }
                catch (UnauthorizedAccessException) { }
                catch (System.Security.SecurityException) { }
                catch (IOException) { }
            }
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            return Scan(roots);
        }

        public static string FindWallpaperEngineExe()
        {
            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in new[] {
                @"HKEY_CURRENT_USER\Software\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam" })
            {
                try
                {
                    AddFolder(roots, Registry.GetValue(key, key.StartsWith("HKEY_CURRENT_USER") ?
                        "SteamPath" : "InstallPath", null) as string);
                }
                catch { }
            }
            AddFolder(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            var libraries = new HashSet<string>(roots, StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                foreach (string sub in new[] { "steamapps", "config" })
                {
                    var data = Read(Path.Combine(root, sub, "libraryfolders.vdf"));
                    var folders = Get(data, "libraryfolders") as Dictionary<string, object>;
                    if (folders == null) continue;
                    foreach (var pair in folders)
                    {
                        if (!Regex.IsMatch(pair.Key, @"^[0-9]+$")) continue;
                        AddFolder(libraries, pair.Value as string ??
                            Get(pair.Value as Dictionary<string, object>, "path") as string);
                    }
                }
            }
            foreach (string lib in libraries)
            {
                string dir = Path.Combine(lib, "steamapps", "common", "wallpaper_engine");
                foreach (string exe in new[] { "wallpaper64.exe", "wallpaper32.exe", "launcher.exe" })
                {
                    string full = Path.Combine(dir, exe);
                    if (File.Exists(full)) return full;
                }
            }
            return "";
        }

        // Steam stores all cover art under the client root, including games on other drives.
        internal static List<Dictionary<string, string>> Scan(IEnumerable<string> candidates)
        {
            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in candidates) AddFolder(roots, path);
            var libraries = new HashSet<string>(roots, StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                foreach (string sub in new[] { "steamapps", "config" })
                {
                    var data = Read(Path.Combine(root, sub, "libraryfolders.vdf"));
                    var folders = Get(data, "libraryfolders") as Dictionary<string, object>;
                    if (folders == null) continue;
                    foreach (var pair in folders)
                    {
                        if (!Regex.IsMatch(pair.Key, @"^[0-9]+$")) continue;
                        // Legacy clients use "1" "D:\\Games" instead of a nested object.
                        AddFolder(libraries, pair.Value as string ??
                            Get(pair.Value as Dictionary<string, object>, "path") as string);
                    }
                }
            }
            var games = new Dictionary<string, Dictionary<string, string>>();
            foreach (string root in libraries)
            {
                foreach (string file in Files(Path.Combine(root, "steamapps"), "appmanifest_*.acf"))
                {
                    var app = Get(Read(file), "AppState") as Dictionary<string, object>;
                    string id = Get(app, "appid") as string, name = Get(app, "name") as string;
                    int flags;
                    if (string.IsNullOrWhiteSpace(name) || !Regex.IsMatch(id ?? "", @"^[1-9][0-9]{0,9}\z") ||
                        !string.Equals(Path.GetFileName(file), "appmanifest_" + id + ".acf", StringComparison.OrdinalIgnoreCase)
                        || id == "228980" || id == "1007" || games.ContainsKey(id)) continue;
                    if (int.TryParse(Get(app, "StateFlags") as string, out flags) && (flags & 4) == 0) continue;
                    games[id] = new Dictionary<string, string> {
                        { "name", name.Trim() }, { "path", "steam://rungameid/" + id },
                        { "cover", Cover(roots, id) }, { "kind", "game" }, { "id", "steam" + id }
                    };
                }
            }
            return games.Values.OrderBy(g => g["name"], StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static void AddFolder(HashSet<string> paths, string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Regex.IsMatch(path, @"^[a-zA-Z]:[\\/]")) return;
            if (Directory.Exists(path)) paths.Add(Path.GetFullPath(path).TrimEnd('\\') + "\\");
        }

        static string[] Files(string folder, string pattern)
        {
            try { return Directory.GetFiles(folder, pattern); }
            catch (IOException) { return new string[0]; }
            catch (UnauthorizedAccessException) { return new string[0]; }
        }

        static readonly Regex Portrait = new Regex(
            @"^library_(?:capsule|600x900)(?:_[a-z0-9_-]+)?\.(?:png|jpe?g|webp)$", RegexOptions.IgnoreCase);

        static string Cover(IEnumerable<string> roots, string id)
        {
            foreach (string root in roots)
            {
                string cache = Path.Combine(root, "appcache", "librarycache");
                string folder = Path.Combine(cache, id);
                var matches = new List<string>();
                if (Directory.Exists(folder))
                {
                    string[] subdirs;
                    try { subdirs = Directory.GetDirectories(folder); }
                    catch (IOException) { subdirs = new string[0]; }
                    catch (UnauthorizedAccessException) { subdirs = new string[0]; }
                    foreach (var sub in new[] { folder }.Concat(subdirs))
                        matches.AddRange(Files(sub, "library_*").Where(f => Portrait.IsMatch(Path.GetFileName(f))));
                }
                if (matches.Count == 0)
                    matches.AddRange(Files(cache, id + "_library_*").Where(f =>
                        Portrait.IsMatch(Path.GetFileName(f).Substring(id.Length + 1))));
                if (matches.Count > 0)
                    return matches.OrderByDescending(p => p.IndexOf("_schinese.", StringComparison.OrdinalIgnoreCase) >= 0)
                        .ThenByDescending(File.GetLastWriteTimeUtc).First();
            }
            return "";
        }

        // Read the text KeyValues dialect used by both .vdf and .acf. Ignore truncated files
        // while Steam is updating them, and never follow directives to read additional files.
        static readonly Regex Tokens = new Regex(@"//[^\r\n]*|""(?:\\.|[^""\\])*""|[{}]|[^\s{}""]+");
        static Dictionary<string, object> Read(string file)
        {
            try
            {
                using (var stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    if (stream.Length > 8 * 1024 * 1024) return null;
                    var tokens = Tokens.Matches(reader.ReadToEnd()).Cast<Match>().Select(m => m.Value)
                        .Where(t => !t.StartsWith("//", StringComparison.Ordinal));
                    using (var cursor = tokens.GetEnumerator()) return Block(cursor, 0);
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (FormatException) { return null; }
        }

        static Dictionary<string, object> Block(IEnumerator<string> tokens, int depth)
        {
            if (depth > 32) throw new FormatException();
            var map = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            while (tokens.MoveNext())
            {
                if (tokens.Current == "}" && depth > 0) return map;
                string key = Unquote(tokens.Current);
                if (!tokens.MoveNext() || tokens.Current == "}") throw new FormatException();
                map[key] = tokens.Current == "{" ? (object)Block(tokens, depth + 1) : Unquote(tokens.Current);
            }
            if (depth > 0) throw new FormatException();
            return map;
        }

        static string Unquote(string s)
        {
            return s[0] == '"' ? s.Substring(1, s.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\") : s;
        }

        static object Get(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value : null;
        }
    }
}
