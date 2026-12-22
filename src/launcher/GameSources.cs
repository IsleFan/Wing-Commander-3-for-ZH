using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed class GameSource
{
    internal readonly string Store, Folder, Summary;
    internal GameSource(string store, string folder, FileInfo[] saves)
    {
        Store = store;
        Folder = folder;
        Summary = saves.Length == 0 ? "沒有手動存檔" :
            String.Format("{0} 筆存檔    最近儲存  {1:yyyy/MM/dd  HH:mm}", saves.Length, saves[0].LastWriteTime);
    }

    public override string ToString() { return Store + "  " + Summary + "  " + Folder; }
}

// Limit automatic discovery to this game's store records and the configured
// Steam libraries. Never walk a drive or launch a store program.
internal sealed class GameSources
{
    internal const string Manual = "手動選擇";
    internal readonly List<GameSource> Items = new List<GameSource>();
    internal readonly List<string> Log = new List<string>();
    readonly HashSet<string> libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly string roaming;
    internal GameSources(string profile) { roaming = profile; }

    internal GameSource Add(string store, string root)
    {
        string path = Path.GetFullPath(root).TrimEnd('\\');
        if (Directory.Exists(Path.Combine(path, Installation.Folder)))
            path = Path.Combine(path, Installation.Folder);
        var known = Items.FirstOrDefault(s => String.Equals(s.Folder, path, StringComparison.OrdinalIgnoreCase));
        if (known != null) return known;
        var item = new GameSource(store, path, Installation.PreviewSource(path, roaming));
        Items.Add(item);
        Log.Add(store + "  ·  已找到原版\r\n" + path);
        return item;
    }

    // A stale or inaccessible library must not hide a usable copy elsewhere.
    void TryLocation(string location, Action read)
    {
        try { read(); }
        catch (Exception ex)
        {
            if (!(ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException ||
                  ex is System.Security.SecurityException || ex is ArgumentException || ex is NotSupportedException))
                throw;
            Log.Add(location + "\r\n" + ex.Message);
        }
    }

    void SteamLibrary(string library)
    {
        TryLocation(library, delegate {
            string apps = Path.Combine(Path.GetFullPath(library), "steamapps");
            if (!libraries.Add(apps)) return;
            string manifest = Path.Combine(apps, "appmanifest_2008740.acf");
            if (!File.Exists(manifest))
            {
                Log.Add("Steam  ·  找不到遊戲安裝紀錄\r\n" + manifest);
                return;
            }
            var name = Regex.Match(File.ReadAllText(manifest), "(?im)^\\s*\"installdir\"\\s*\"([^\"\\\\/\\r\\n]+)\"");
            if (!name.Success || name.Groups[1].Value == ".." || name.Groups[1].Value.Contains(":"))
                throw new InvalidDataException("無法讀取 Steam 遊戲目錄。");
            Add("Steam", Path.Combine(apps, "common", name.Groups[1].Value));
        });
    }

    internal void Steam(string root)
    {
        if (libraries.Contains(Path.Combine(Path.GetFullPath(root), "steamapps"))) return;
        SteamLibrary(root);
        string file = Path.Combine(root, @"steamapps\libraryfolders.vdf");
        TryLocation(file, delegate {
            // Current "path" entries and older numbered path entries.
            foreach (string line in File.ReadLines(file))
            {
                var row = Regex.Match(line, "^\\s*\"(?:path|[0-9]+)\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                // Nested app IDs also have numeric keys, but their values are byte counts.
                if (row.Success && Regex.IsMatch(row.Groups[1].Value, @"^[A-Za-z]:[\\/]"))
                    SteamLibrary(row.Groups[1].Value.Replace(@"\\", @"\"));
            }
        });
    }

    void RegistryPath(RegistryHive hive, RegistryView view, string key, string field, Action<string> visit)
    {
        TryLocation(key, delegate {
            using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
            using (var entry = baseKey.OpenSubKey(key))
            {
                string path = entry == null ? null : entry.GetValue(field) as string;
                if (!String.IsNullOrWhiteSpace(path)) visit(path);
            }
        });
    }

    internal static GameSources Scan(string roaming, GameSources previous, string remembered = null)
    {
        var result = new GameSources(roaming);
        Action<string> gog = path => result.Add("GOG", path);
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            result.RegistryPath(RegistryHive.LocalMachine, view, @"SOFTWARE\GOG.com\Games\1784225157", "path", gog);
            result.RegistryPath(RegistryHive.LocalMachine, view,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\1784225157_is1", "InstallLocation", gog);
        }
        if (result.Log.Count == 0) result.Log.Add("GOG  ·  找不到 30 週年版的安裝紀錄");
        int beforeSteam = result.Log.Count;
        result.RegistryPath(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", "SteamPath", result.Steam);
        result.RegistryPath(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Valve\Steam", "InstallPath", result.Steam);
        if (result.Log.Count == beforeSteam) result.Log.Add("Steam  ·  找不到遊戲庫");
        if (remembered != null) result.TryLocation(remembered, () => result.Add(Manual,remembered));
        if (previous != null)
            foreach (var item in previous.Items.Where(s => s.Store == Manual))
                result.TryLocation(item.Folder, () => result.Add(Manual,item.Folder));
        return result;
    }
}
