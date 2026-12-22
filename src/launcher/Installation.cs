using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

internal static partial class Installation
{
    internal const string Folder = "Kilrathi_Saga";
    internal const string Exe = "WC3W.EXE";
    internal const string Movies = @"/movies_path=Master_FMVs_Upscaled\";
    const string MainIni = "wc3w_en.ini", PlayerIni = "wc3w_en_ingame.ini";
    static readonly Dictionary<string, string> Original = new Dictionary<string, string>();
    static readonly Dictionary<string, string> Patch = new Dictionary<string, string>();

    static Installation()
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("files.tsv")))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                var row = line.Split('\t');
                if (row[0] == "source")
                {
                    SourceFiles.Add(new SourceFile { Input=row[1], Hash=row[2], Size=Int64.Parse(row[3]), Output=row[4] });
                    continue;
                }
                (row[0] == "game" ? Original : Patch).Add(row[1], row[2]);
            }
        }
    }

    static void Verify(string folder, string name, string digest)
    {
        string path = Path.Combine(folder, name);
        if (!File.Exists(path)) throw new FileNotFoundException("缺少檔案 " + path);
        if (digest == "-") return;
        using (var input = File.OpenRead(path))
        using (var sha = new SHA256Cng())
        {
            string actual = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
            if (!String.Equals(actual, digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("版本不符或檔案已修改，請確認 " + path);
        }
    }

    internal static void CheckInstalled(string game)
    {
        CheckCopy(game);
        Verify(game, "wc3en.dll", Patch["wc3en.dll"]);
        foreach (var item in Patch)
            if (item.Key.StartsWith("zh-TW/")) Verify(game, item.Key, item.Value);
    }

    static int Length(byte[] data, int pos)
    {
        return System.Net.IPAddress.NetworkToHostOrder(BitConverter.ToInt32(data, pos + 4));
    }

    // The 30th Anniversary Edition uses a big-endian FORM container with
    // little-endian player data. Only offer ordinary manual saves (00..99).
    // WC3W exits normally if a direct load starts with the wrong CD mounted.
    // The second little-endian DWORD in INFO selects the WC3.CON resource set.
    static int SaveDisc(FileInfo file)
    {
        file.Refresh();
        if (!file.Exists || !Regex.IsMatch(file.Name, @"^000000[0-9]{2}\.WSG$", RegexOptions.IgnoreCase)
            || file.Length > 1048576) return 0;
        return SaveDisc(File.ReadAllBytes(file.FullName));
    }

    static int SaveDisc(byte[] data)
    {
        if (data.Length < 28 || Encoding.ASCII.GetString(data, 0, 4) != "FORM" ||
            Length(data, 0) != data.Length - 8 || Encoding.ASCII.GetString(data, 8, 8) != "SAVEINFO" ||
            Length(data, 12) != 8 || BitConverter.ToInt32(data, 20) != 6) return 0;
        int disc = BitConverter.ToInt32(data, 24);
        if (disc < 1 || disc > 4) return 0;
        bool player = false;
        int pos = 12;
        while (pos + 8 <= data.Length)
        {
            var size = Length(data, pos);
            if (size < 0 || size > data.Length - pos - 8) return 0;
            if (size == 23 && Encoding.ASCII.GetString(data, pos, 4) == "PLYR") player = true;
            pos += 8 + size + size % 2;
        }
        return player && pos == data.Length ? disc : 0;
    }

    static IEnumerable<FileInfo> ManualSaves(IEnumerable<FileInfo> files)
    {
        return files
            .Where(f => SaveDisc(f) != 0)
            .OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.Name);
    }

    internal static IEnumerable<FileInfo> Saves(string game)
    {
        return ManualSaves(new DirectoryInfo(game).GetFiles("*.WSG"));
    }

    // Preview exactly the same slots that Preferences will import. A redirected
    // profile has priority even when both locations contain the same slot.
    static IEnumerable<FileInfo> ImportFiles(string game, string profile)
    {
        return new[] { profile, game }.Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(dir => new DirectoryInfo(dir).GetFiles("*.WSG"))
            .Where(f => Regex.IsMatch(f.Name, @"^(000000[0-9]{2}|WSG_NDX)\.WSG$", RegexOptions.IgnoreCase))
            .GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First());
    }

    internal static FileInfo[] PreviewSource(string game, string roaming)
    {
        Verify(game, Exe, Original[Exe]);
        Verify(game, "wc3en.dll", Original["wc3en.dll"]);
        if (!File.Exists(Path.Combine(game, @"Master_FMVs_Upscaled\sc_001a.mp4")))
            throw new InvalidDataException("找不到高畫質影片，請確認已完整安裝 30 週年版。");
        return ManualSaves(ImportFiles(game, SettingsFolder(game, roaming))).ToArray();
    }

    internal static string Arguments(FileInfo save, bool mitchell = false, bool sourceMovies = false)
    {
        string prefix = mitchell ? "-mitchell " : "";
        string movies = sourceMovies ? @"/movies_path=" + SourceFolder + @"\" : Movies;
        if (save == null) return prefix + movies;
        int disc = SaveDisc(save);
        if (disc == 0)
            throw new InvalidDataException("紀錄已變動，請重新開啟啟動器。");
        return prefix + "-c" + disc + " -w" + Int32.Parse(Path.GetFileNameWithoutExtension(save.Name)) + " " + movies;
    }

    // A one-byte encoding lets us change the ASCII settings without re-encoding comments.
    static readonly Encoding Bytes = Encoding.GetEncoding(28591);
    static Regex Key(string name)
    {
        return new Regex(@"(?im)^[ \t]*" + Regex.Escape(name) + @"[ \t]*=[ \t]*([0-9]+)[ \t]*(?:;[^\r\n]*)?(?=\r?$)");
    }

    static int ReadMode(string game)
    {
        var matches = Key("UAC_AWARE").Matches(File.ReadAllText(Path.Combine(game, MainIni), Bytes));
        if (matches.Count != 1 || !Regex.IsMatch(matches[0].Groups[1].Value, "^[012]$"))
            throw new InvalidDataException("無法確認原版存檔位置，請檢查 wc3w_en.ini 的 UAC_AWARE。");
        return Int32.Parse(matches[0].Groups[1].Value);
    }

    static void SetValue(ref string text, string name, int value)
    {
        var matches = Key(name).Matches(text);
        if (matches.Count > 1) throw new InvalidDataException("設定重複 " + name);
        if (matches.Count == 0)
        {
            var main = Regex.Match(text, @"(?im)^\[MAIN\]\r?\n");
            if (!main.Success) throw new InvalidDataException("缺少設定區段 [MAIN]");
            text = text.Insert(main.Index + main.Length, name + "=" + value + "\r\n");
            return;
        }
        var field = matches[0].Groups[1];
        text = text.Remove(field.Index, field.Length).Insert(field.Index, value.ToString());
    }

    static void Copy(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        File.Copy(source, destination, false);
        File.SetAttributes(destination, FileAttributes.Normal);
    }

    static string SettingsFolder(string game, string roaming, bool forWrite = false)
    {
        int mode = ReadMode(game);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        bool redirected = mode == 2 || (mode == 1 &&
            game.StartsWith(programFiles + "\\", StringComparison.OrdinalIgnoreCase));
        return redirected && (forWrite || Directory.Exists(roaming)) ? roaming : game;
    }

    static void Preferences(string game, string profile, string destination, bool importSaves)
    {
        foreach (string name in new[] { MainIni, PlayerIni })
        {
            string source = name == PlayerIni && File.Exists(Path.Combine(profile, name)) ? profile : game;
            string text = Bytes.GetString(File.ReadAllBytes(Path.Combine(source, name)));
            if (name == MainIni) SetValue(ref text, "UAC_AWARE", 0);
            SetValue(ref text, "ENABLE_SUBTITLES", 1);
            SetValue(ref text, "LANGUAGE_REF", 0);
            File.WriteAllBytes(Path.Combine(destination, name), Bytes.GetBytes(text));
        }
        string controllers = Path.Combine(profile, "controllers");
        if (Directory.Exists(controllers))
            foreach (var path in Directory.GetFiles(controllers, "*.joy"))
                Copy(path, Path.Combine(destination, "controllers", Path.GetFileName(path)));
        var presets = Path.Combine(destination, "controllers", "presets");
        if (Directory.GetFiles(presets, "045e0b13_*.joy").Length == 0)
            Copy(Path.Combine(presets, "045e0b12_XboxOne_Default.joy"),
                 Path.Combine(presets, "045e0b13_XboxBluetooth_Default.joy"));
        if (!importSaves) return;
        foreach (var file in ImportFiles(game, profile))
            Copy(file.FullName, Path.Combine(destination, file.Name));
    }

    internal static InstallSize Install(string game, string patch, string destination, string roaming,
                                 bool importSaves, Action<int> progress, bool lightweight = false)
    {
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("目標已存在，請保留舊副本並選用新的資料夾。");
        if (Path.GetFullPath(destination).StartsWith(Path.GetFullPath(game).TrimEnd('\\') + "\\",
                                                    StringComparison.OrdinalIgnoreCase))
            throw new IOException("請將啟動器移到遊戲目錄以外的資料夾。");
        Verify(game, Exe, Original[Exe]);
        Verify(game, "wc3en.dll", Original["wc3en.dll"]);
        string profile = SettingsFolder(game, roaming);
        foreach (var item in Patch) Verify(patch, item.Key, item.Value);
        InstallSize size;
        string work = destination + ".tmp-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(work);
        try
        {
            int done = 0;
            var links = new List<string>();
            foreach (var item in Original)
            {
                var name = item.Key;
                if (name == MainIni || name == PlayerIni || Patch.ContainsKey(name)) continue;
                string source = name == "SFOSAVED.DAT" && File.Exists(Path.Combine(profile, name)) ? profile : game;
                if (lightweight && SharedAsset(name))
                    LinkAsset(Path.Combine(source, name), work, name, item.Value, links);
                else
                {
                    Copy(Path.Combine(source, name), Path.Combine(work, name));
                    Verify(work, name, item.Value);
                }
                if (++done % 20 == 0) progress(done * 100 / Original.Count);
            }
            foreach (var item in Patch)
            {
                Copy(Path.Combine(patch, item.Key), Path.Combine(work, item.Key));
                Verify(work, item.Key, item.Value);
            }
            SaveIndex(work, links);
            Preferences(game, profile, work, importSaves);
            CheckInstalled(work);
            size = new InstallSize(work,links);
            Directory.Move(work, destination);
        }
        catch
        {
            // Only the unique directory created above belongs to this attempt.
            if (Directory.Exists(work)) Directory.Delete(work, true);
            throw;
        }
        progress(100);
        return size;
    }
}
