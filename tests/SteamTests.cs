// Compile with src/Steam.cs in the same assembly using Framework64 v4.0.30319 csc.
using System;
using System.IO;
using System.Linq;
using System.Text;
using Chengyu;

class SteamTests
{
    static void Write(string path, string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, value, Encoding.UTF8);
    }

    static void Manifest(string folder, string id, string name, int flags)
    {
        Write(Path.Combine(folder, "steamapps", "appmanifest_" + id + ".acf"),
            "\"AppState\" { \"AppId\" \"" + id + "\" \"StateFlags\" \"" + flags +
            "\" \"name\" \"" + name + "\" \"Nested\" { \"name\" \"ignore\" } }");
    }

    static void Main()
    {
        string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "steam_test_" + Guid.NewGuid().ToString("N")));
        try
        {
            string other = Path.Combine(root, "My Games"), old = Path.Combine(root, "Old");
            Write(Path.Combine(root, "steamapps", "libraryfolders.vdf"),
                "// Current and legacy folders\r\n\"LibraryFolders\" { \"1\" { \"path\" \"" +
                other.Replace("\\", "\\\\") + "\" } \"2\" \"" + old.Replace("\\", "\\\\") + "\" }");
            Manifest(root, "12", "My \\\"Game\\\"", 4);
            Manifest(root, "34", "Partial", 2);
            Manifest(root, "228980", "Redistributables", 4);
            Manifest(other, "56", "\u6e38\u620f", 6);
            Manifest(old, "78", "No Cover", 4);
            Manifest(old, "90", "Old Cover", 4);
            Write(Path.Combine(root, "steamapps", "appmanifest_123.acf"), "AppState { appid 123 name incomplete");
            Write(Path.Combine(root, "steamapps", "appmanifest_111.acf"), "AppState { appid 222 name invalid }");
            string cache = Path.Combine(root, "appcache", "librarycache");
            Write(Path.Combine(cache, "12", "library_600x900.jpg"), "stub");
            Write(Path.Combine(cache, "56", "hash", "library_capsule_schinese.jpg"), "stub");
            Write(Path.Combine(cache, "56", "library_600x900.jpg"), "stub");
            Write(Path.Combine(cache, "78", "header.jpg"), "stub");
            Write(Path.Combine(cache, "90_library_600x900.jpg"), "stub");
            var entries = Steam.Scan(new[] { null, root, root + "\\" }).ToDictionary(e => e["id"]);
            if (entries.Count != 4 || entries["steam12"]["name"] != "My \"Game\"" ||
                entries["steam12"]["kind"] != "game" || entries["steam12"]["path"] != "steam://rungameid/12" ||
                !File.Exists(entries["steam12"]["cover"]) || entries["steam56"]["name"] != "\u6e38\u620f" ||
                !entries["steam56"]["cover"].EndsWith("capsule_schinese.jpg") ||
                entries["steam78"]["cover"] != "" || !File.Exists(entries["steam90"]["cover"]))
                throw new Exception("Steam discovery regression");
            Console.WriteLine("Steam fixtures passed.");
            var live = Steam.Games();
            Console.WriteLine("Local entries: {0}. Local covers: {1}.", live.Count, live.Count(e => File.Exists(e["cover"])));
        }
        finally
        {
            if (Path.GetDirectoryName(root) == AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')
                && Path.GetFileName(root).StartsWith("steam_test_") && Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
