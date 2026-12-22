using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal static partial class Installation
{
    internal const string SourceFolder = "Master_FMVs_Source";
    const string Upscaled = "Master_FMVs_Upscaled/";
    const string Marker = ".wc3-zh-source-v1";
    sealed class SourceFile
    {
        internal string Input, Output, Hash;
        internal long Size;
    }
    static readonly List<SourceFile> SourceFiles = new List<SourceFile>();

    internal static InstallSize InstallSource(string game, string original, Action<int> progress)
    {
        Idle();
        CheckInstalled(game);
        string dest = Path.Combine(game,SourceFolder);
        if (Directory.Exists(dest)) throw new IOException("已有原始母帶資料夾，未覆寫任何檔案。");
        string input = Path.Combine(original,SourceFolder);
        if (!Directory.Exists(input) || SourceFiles.Count == 0)
            throw new IOException("找不到原始母帶影片，請確認已安裝完整的 30 週年版。\r\n" + input);
        string stage = dest + ".tmp-" + Guid.NewGuid().ToString("N");
        long total = SourceFiles.Sum(f => f.Size), done = 0;
        int last = -1;
        bool lightweight = Lightweight(game);
        var links = new List<string>();
        InstallSize size;
        Directory.CreateDirectory(stage);
        try
        {
            foreach (var file in SourceFiles)
            {
                string key = Upscaled + file.Output, zh;
                bool translated = Patch.TryGetValue(key,out zh);
                string from = translated ? Path.Combine(game,key) : Path.Combine(input,file.Input);
                if (lightweight && !translated && SharedAsset(key))
                    LinkAsset(from,stage,file.Output,file.Hash,links);
                else
                {
                    Copy(from,Path.Combine(stage,file.Output));
                    Verify(stage,file.Output,translated ? zh : file.Hash);
                }
                done += file.Size;
                int percent = (int)(done * 99 / total);
                if (percent != last) progress(last = percent);
            }
            SaveIndex(stage,links);
            File.WriteAllText(Path.Combine(stage,Marker),"1");
            size = new InstallSize(stage,links);
            Idle();
            Directory.Move(stage,dest);
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage,true); }
        progress(100);
        return size;
    }

    internal static bool UseSource(string game)
    {
        CheckShared(game,false);
        if (!new FlightSettings(game).SourceMovies) return false;
        CheckSource(game);
        return true;
    }

    internal static void CheckSource(string game)
    {
        string folder = Path.Combine(game,SourceFolder);
        if (!File.Exists(Path.Combine(folder,Marker)) || SourceFiles.Count == 0)
            throw new IOException("找不到已驗證的原始母帶副本。請在「遊戲設定」重新匯入或切回升頻版。");
        CheckShared(folder,true);
        foreach (var file in SourceFiles)
        {
            var item = new FileInfo(Path.Combine(folder,file.Output));
            if (!item.Exists || (file.Output.EndsWith(".mp4") && item.Length != file.Size))
                throw new IOException("原始母帶副本不完整，請先切回升頻版。\r\n" + item.FullName);
        }
    }
}
