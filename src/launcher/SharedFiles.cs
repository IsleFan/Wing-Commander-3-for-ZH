using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static partial class Installation
{
    // A hard link is another name for the same bytes. Never link anything
    // we patch, configure, rename on update, or write to during gameplay.
    const string SharedIndex = ".wc3-zh-shared-v1";
    internal static bool Lightweight(string game)
    {
        return File.Exists(Path.Combine(game, SharedIndex));
    }

    static bool SharedAsset(string name)
    {
        return (name.EndsWith(".TRE", StringComparison.OrdinalIgnoreCase) && !name.Contains("/")) ||
               (name.StartsWith(Upscaled, StringComparison.Ordinal) && name.EndsWith(".mp4", StringComparison.Ordinal));
    }

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateHardLink(string newName, string existingName, IntPtr security);

    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetFileTime(SafeFileHandle file, IntPtr created, IntPtr accessed, out long written);

    // NTFS directory entries for other links can retain stale size/timestamps.
    // Use the file handle so an in-place change via the store path is visible.
    static string Stamp(FileStream file)
    {
        long written;
        if (!GetFileTime(file.SafeFileHandle, IntPtr.Zero, IntPtr.Zero, out written))
            throw new IOException("無法檢查共用檔案：" + file.Name);
        return file.Length + "\t" + written;
    }

    static void LinkAsset(string source, string folder, string name, string hash, List<string> index)
    {
        string dest = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        if ((File.GetAttributes(source) & (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) != 0)
            throw new IOException("來源是唯讀檔案或連結，請改用完整獨立安裝。\r\n" + source);
        if (!CreateHardLink(dest, source, IntPtr.Zero))
        {
            int code = Marshal.GetLastWin32Error();
            throw new IOException("無法建立硬連結（Windows " + code + "）。請用「另建中文副本」選擇與原版相同的 NTFS 磁碟，或改用完整獨立安裝。\r\n" + source);
        }
        // Do not call Copy or change the attributes of a linked file.
        using (var file = File.OpenRead(dest))
        {
            Verify(folder, name, hash);
            index.Add(name + "\t" + Stamp(file));
        }
    }

    static void SaveIndex(string folder, List<string> index)
    {
        if (index.Count > 0) File.WriteAllLines(Path.Combine(folder, SharedIndex), index);
    }

    // Measure only the new staging tree, before the game can add saves or logs.
    // These are logical file lengths, not a volume-wide free space delta.
    internal sealed class InstallSize
    {
        internal readonly long Shared, Added;

        internal InstallSize(string folder, List<string> links)
        {
            var linked = new HashSet<string>(links.Select(row =>
                Path.GetFullPath(Path.Combine(folder,row.Split('\t')[0]))),StringComparer.OrdinalIgnoreCase);
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*",SearchOption.AllDirectories))
            {
                if (linked.Contains(file.FullName)) Shared += file.Length;
                else Added += file.Length;
            }
        }

        static string Format(long bytes)
        {
            return bytes >= 1000000000 ? (bytes / 1e9).ToString("0.00") + " GB"
                : (bytes / 1e6).ToString(bytes < 10000000 ? "0.0" : "0") + " MB";
        }

        public override string ToString()
        {
            return (Shared > 0 ? "共用 " + Format(Shared) + "，" : "") + "新增檔案約 " + Format(Added);
        }
    }

    // A store update may replace its directory entry (our verified data stays
    // valid) or edit the underlying file. Only rehash files whose stamp changed.
    // Keep save management accessible even if shared data is damaged.
    static void CheckShared(string folder, bool source)
    {
        string path = Path.Combine(folder, SharedIndex);
        if (!File.Exists(path)) return;
        var stamps = new Dictionary<string,string>();
        foreach (string line in File.ReadLines(path))
        {
            int split = line.IndexOf('\t');
            if (split < 1 || stamps.ContainsKey(line.Substring(0,split)))
                throw new InvalidDataException("輕量安裝清單損毀，請備份進度並另建副本。");
            stamps.Add(line.Substring(0,split), line.Substring(split+1));
        }
        var assets = source
            ? SourceFiles.Where(f => f.Output.EndsWith(".mp4")).Select(f => new KeyValuePair<string,string>(f.Output,f.Hash))
            : Original.Where(item => SharedAsset(item.Key));
        foreach (var item in assets)
        {
            string expected;
            if (!stamps.TryGetValue(item.Key,out expected))
                throw new InvalidDataException("輕量安裝清單不完整，請備份進度並另建副本。");
            try
            {
                using (var file = File.OpenRead(Path.Combine(folder,item.Key)))
                    if (Stamp(file) != expected) Verify(folder,item.Key,item.Value);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)) throw;
                throw new IOException("共用檔案無法讀取或版本不符。請先備份存檔，確認原版後另建副本。" +
                    (source ? "也可以先切回母帶升頻版。" : "") + "\r\n" + ex.Message, ex);
            }
        }
    }
}
