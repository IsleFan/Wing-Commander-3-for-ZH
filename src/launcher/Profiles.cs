using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

internal static partial class Installation
{
    internal static void Idle()
    {
        foreach (var p in Process.GetProcessesByName("WC3W"))
            using (p) throw new IOException("請先關閉遊戲，再進行這項操作。");
    }

    // Older translation kits have different DLL hashes. Never update a store install.
    internal static void CheckCopy(string game)
    {
        Verify(game, Exe, Original[Exe]);
        if (ReadMode(game) != 0 || !Directory.Exists(Path.Combine(game,@"zh-TW\fonts")) ||
            !File.Exists(Path.Combine(game,@"License_Files\wc3enh-MIT.txt")))
            throw new InvalidDataException("請選擇獨立的中文副本，原版資料夾不能用於這項操作。");
        try { Verify(game,"wc3en.dll",Original["wc3en.dll"]); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("偵測到原版程式，請另選中文副本。");
    }

    internal static string[] Changes(string game, string source)
    {
        CheckCopy(game);
        var changes = new List<string>();
        bool sourceMovies = File.Exists(Path.Combine(game,SourceFolder,Marker));
        foreach (var item in Patch)
        {
            Verify(source,item.Key,item.Value);
            try { Verify(game,item.Key,item.Value); }
            catch (InvalidDataException) { changes.Add(item.Key); }
            if (sourceMovies && item.Key.StartsWith(Upscaled))
            {
                string alt = SourceFolder + "/" + item.Key.Substring(Upscaled.Length);
                try { Verify(game,alt,item.Value); }
                catch (InvalidDataException) { changes.Add(alt); }
            }
        }
        return changes.ToArray();
    }

    // Staging and rollback stay on the target volume. Only known file names
    // from the embedded manifest or the flat save list reach this method.
    static void Swap(string game, string staged, IEnumerable<string> names, string backup, string suffix = "")
    {
        Idle();
        var moved = new List<string>();
        var installed = new List<string>();
        try
        {
            foreach (string name in names)
            {
                string old = Path.Combine(backup,name+suffix), target = Path.Combine(game,name);
                string next = Path.Combine(staged,name+suffix);
                if (File.Exists(target))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(old));
                    File.Move(target,old);
                    moved.Add(name);
                }
                if (!File.Exists(next)) continue;
                File.Move(next,target);
                installed.Add(name);
            }
        }
        catch
        {
            foreach (string name in installed) File.Move(Path.Combine(game,name),Path.Combine(staged,name+suffix));
            foreach (string name in moved) File.Move(Path.Combine(backup,name+suffix),Path.Combine(game,name));
            if (Directory.Exists(backup) && !Directory.EnumerateFileSystemEntries(backup).Any())
                Directory.Delete(backup);
            throw;
        }
    }

    internal static string Upgrade(string game, string source)
    {
        Idle();
        var names = Changes(game,source);
        if (names.Length == 0) return null;
        string backup = Path.Combine(game,"WC3-ZH-Backups","Patch-"+Guid.NewGuid().ToString("N"));
        string stage = backup + ".new";
        Directory.CreateDirectory(stage);
        try
        {
            foreach (string name in names)
            {
                string key = name.StartsWith(SourceFolder + "/") ? Upscaled + name.Substring(SourceFolder.Length+1) : name;
                Copy(Path.Combine(source,key),Path.Combine(stage,name));
                Verify(stage,name,Patch[key]);
            }
            Swap(game,stage,names,backup);
        }
        finally { Directory.Delete(stage,true); }
        return backup;
    }

    static readonly Regex Slot = new Regex(@"^(?:000000[0-9]{2}|WSG_NDX)\.WSG\z",RegexOptions.IgnoreCase);
    static string[] SaveNames(string game)
    {
        return Directory.GetFiles(game,"*.WSG").Select(Path.GetFileName).Where(n => Slot.IsMatch(n)).ToArray();
    }

    internal static string Backup(string game, string file = null)
    {
        Idle();
        CheckCopy(game);
        var names = SaveNames(game);
        if (names.Length == 0) throw new IOException("目前沒有可備份的存檔。");
        if (file == null)
        {
            string folder = Path.Combine(game,"WC3-ZH-Backups");
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder,DateTime.Now.ToString("'WC3-'yyyyMMdd-HHmmss-fff")+".zip");
        }
        return WriteBackup(game,names,file);
    }

    static string WriteBackup(string game, string[] names, string file)
    {
        if (!file.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)) throw new IOException("請選擇 ZIP 檔名。");
        string temp = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var zip = ZipFile.Open(temp,ZipArchiveMode.Create))
                foreach (string name in names)
                    zip.CreateEntryFromFile(Path.Combine(game,name),name);
            File.Move(temp,file);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        return file;
    }

    // A snapshot replaces the full set, including its index. Never mix a new
    // slot with another pilot's index. No archive-supplied paths are allowed.
    internal static bool Restore(string game, string file, Func<int,bool> confirm)
    {
        Idle();
        CheckCopy(game);
        string stage = Path.Combine(game,".saves-"+Guid.NewGuid().ToString("N"));
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Directory.CreateDirectory(stage);
        try
        {
            using (var zip = ZipFile.OpenRead(file))
            foreach (var entry in zip.Entries)
            {
                string name = entry.FullName.ToUpperInvariant();
                if (!Slot.IsMatch(name) || !names.Add(name) || entry.Length < 24 || entry.Length > 1048576)
                    throw new InvalidDataException("請選擇啟動器匯出的完整存檔 ZIP。");
                string target = Path.Combine(stage,name);
                using (var input = entry.Open())
                using (var output = File.Create(target))
                {
                    var block = new byte[8192];
                    int n;
                    while ((n = input.Read(block,0,block.Length)) > 0)
                    {
                        if (output.Length+n > entry.Length) throw new InvalidDataException("存檔大小異常。");
                        output.Write(block,0,n);
                    }
                    if (output.Length != entry.Length) throw new InvalidDataException("存檔不完整。");
                }
                File.SetLastWriteTimeUtc(target,entry.LastWriteTime.UtcDateTime);
            }
            const string index = "WSG_NDX.WSG";
            if (!names.Contains(index) || names.Count < 2 || Saves(stage).Count() != names.Count-1)
                throw new InvalidDataException("缺少索引、手動存檔或存檔格式不符。");
            ValidateIndex(File.ReadAllBytes(Path.Combine(stage,index)));
            if (!confirm(names.Count-1)) return false;
            var current = SaveNames(game);
            if (current.Length != 0) Backup(game);
            Swap(game,stage,names.Union(current,StringComparer.OrdinalIgnoreCase),stage+".previous");
            if (Directory.Exists(stage+".previous")) Directory.Delete(stage+".previous",true);
            return true;
        }
        finally { Directory.Delete(stage,true); }
    }

    static void ValidateIndex(byte[] data)
    {
        if (data.Length != 3054 || Encoding.ASCII.GetString(data,0,4)!="FORM" ||
            Length(data,0)!=data.Length-8 || Encoding.ASCII.GetString(data,8,8)!="SAVEINFO" ||
            Length(data,12)!=4 || BitConverter.ToInt32(data,20)!=6)
            throw new InvalidDataException("存檔索引格式不符。");
    }
}
