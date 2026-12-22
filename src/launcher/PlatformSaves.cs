using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

internal static partial class Installation
{
    // Compare content separately from timestamps. Galaxy/Steam can restore a
    // different slot with an older date, or touch an otherwise identical file.
    internal sealed class SaveSet
    {
        internal const string Index = "WSG_NDX.WSG";
        internal readonly string Folder, Content, Stamp;
        internal readonly string[] Names;
        readonly Dictionary<string,string> hashes = new Dictionary<string,string>();
        readonly Dictionary<string,DateTime> dates = new Dictionary<string,DateTime>();

        internal int Count { get { return Names.Count(n => n != Index); } }
        internal string Summary
        {
            get { return Count == 0 ? "尚無手動存檔" : String.Format("{0} 筆　最近 {1:yyyy/MM/dd HH:mm}",
                Count, Names.Where(n => n != Index).Max(n => dates[n]).ToLocalTime()); }
        }

        internal SaveSet(string folder)
        {
            Folder = Path.GetFullPath(folder).TrimEnd('\\');
            if (File.Exists(Folder) || (Directory.Exists(Folder) &&
                (File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0))
                throw new IOException("請使用一般存檔資料夾。");
            Names = Directory.Exists(Folder) ? SaveNames(Folder).Select(n => n.ToUpperInvariant())
                .OrderBy(n => n,StringComparer.Ordinal).ToArray() : new string[0];
            if (Names.Length > 0 && !Names.Contains(Index))
                throw new InvalidDataException("缺少 WSG_NDX.WSG，請先確認存檔是否完整。");
            using (var sha = new SHA256Cng())
            foreach (string name in Names)
            {
                var file = new FileInfo(Path.Combine(Folder,name));
                if (file.Length > 1048576 || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("無法安全複製 " + name);
                byte[] data = File.ReadAllBytes(file.FullName);
                if (name == Index)
                {
                    ValidateIndex(data);
                    for (int i=0; i<100; ++i)
                    {
                        int offset = 24 + i*30;
                        if (BitConverter.ToInt32(data,offset) != i ||
                            (data[offset+8] != 0) != Names.Contains(i.ToString("D8")+".WSG"))
                            throw new InvalidDataException("第 " + (i+1) + " 欄與索引不符，請先確認存檔是否完整。");
                    }
                }
                else if (SaveDisc(data) == 0) throw new InvalidDataException("存檔格式不符 " + name);
                dates.Add(name,file.LastWriteTimeUtc);
                hashes.Add(name,Convert.ToBase64String(sha.ComputeHash(data)));
            }
            Content = String.Join("|",Names.Select(n => n+hashes[n]));
            Stamp = Content + "|" + String.Join("|",Names.Select(n => dates[n].Ticks));
        }

        internal int RemovedBy(SaveSet next)
        {
            return Names.Count(n => n != Index && !next.hashes.ContainsKey(n));
        }

        internal int NewerThan(SaveSet next)
        {
            return Names.Count(n => n != Index && next.hashes.ContainsKey(n) &&
                hashes[n] != next.hashes[n] && dates[n] > next.dates[n]);
        }

        internal void Stage(string stage)
        {
            Directory.CreateDirectory(stage);
            using (var sha = new SHA256Cng())
            foreach (var name in Names)
            {
                string temp = Path.Combine(stage,name+".tmp");
                Copy(Path.Combine(Folder,name),temp);
                using (var file = File.OpenRead(temp))
                    if (Convert.ToBase64String(sha.ComputeHash(file)) != hashes[name])
                        throw new IOException("複製期間存檔有變動，已取消。");
                File.SetLastWriteTimeUtc(temp,dates[name]);
            }
        }
    }

    internal sealed class Platform
    {
        internal static readonly string[] Stores = { "GOG", "Steam" };
        internal readonly string Store, Game, Target;
        readonly string original, roaming, preference;

        static string Preference(string game,string store)
        {
            if (!Stores.Contains(store)) throw new IOException("未知的平台。");
            return Path.Combine(game,"WC3-ZH-Backups","Auto-"+store+".txt");
        }

        internal static bool Enabled(string game,string store)
        {
            return File.Exists(Preference(game,store));
        }

        internal static void Disable(string game,string store)
        {
            if (Enabled(game,store)) File.Delete(Preference(game,store));
        }

        internal Platform(string game,string store,GameSources sources,string profile)
        {
            Store = store;
            Game = Path.GetFullPath(game).TrimEnd('\\');
            preference = Preference(Game,store);
            roaming = profile;
            var matches = sources.Items.Where(s => s.Store == store).ToArray();
            if (matches.Length != 1) throw new IOException(matches.Length == 0 ?
                "未偵測到可用的 30 週年原版。" : "偵測到多份原版，無法確定存檔位置。");
            original = matches[0].Folder;
            Target = Resolve();
            if (String.Equals(Game,Target,StringComparison.OrdinalIgnoreCase))
                throw new IOException("中文副本和原版的存檔位置重複。");
        }

        string Resolve()
        {
            Verify(original,Exe,Original[Exe]);
            Verify(original,"wc3en.dll",Original["wc3en.dll"]);
            // A redirected profile may not exist until the first original launch.
            string folder = Path.GetFullPath(SettingsFolder(original,roaming,true)).TrimEnd('\\');
            if (!String.Equals(folder,original,StringComparison.OrdinalIgnoreCase) &&
                SaveNames(original).Length != 0 && (!Directory.Exists(folder) || SaveNames(folder).Length == 0))
                throw new IOException("原版安裝目錄有存檔，但指定的使用者資料夾為空。請先確認原版讀取位置。");
            return folder;
        }

        // The preference is only a fingerprint. Never take a write path from it.
        string Pin(SaveSet local, SaveSet remote)
        {
            string data = String.Join("\n",Store,Game,original,Target,local.Stamp,remote.Stamp);
            using (var sha = new SHA256Cng())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(data)));
        }

        internal bool Agreed(SaveSet local,SaveSet remote)
        {
            return Enabled(Game,Store) && File.ReadAllText(preference) == Pin(local,remote);
        }

        void Remember(SaveSet local,SaveSet remote)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(preference));
            string temp = preference + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp,Pin(local,remote));
                if (File.Exists(preference)) File.Replace(temp,preference,null);
                else File.Move(temp,preference);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        void Recheck(SaveSet local,SaveSet remote)
        {
            Idle();
            CheckCopy(Game);
            if (Resolve() != Target || new SaveSet(Game).Stamp != local.Stamp ||
                new SaveSet(Target).Stamp != remote.Stamp)
                throw new IOException("位置或存檔已變動，請重新確認。");
        }

        internal void Enable(Func<string,bool> confirm)
        {
            var local = new SaveSet(Game);
            var remote = new SaveSet(Target);
            if (remote.Count > 0 && remote.Content != local.Content)
                throw new IOException("兩邊進度不同。請先手動選擇複製方向，再啟用自動複製。");
            if (!confirm("往後有新進度並正常離開遊戲時，要自動複製到 " + Store +
                "？\r\n\r\n中文副本\r\n"+Game+"\r\n\r\n原版\r\n"+Target+
                "\r\n\r\n只會單向複製到本機。若原版進度改變，將暫停自動複製。")) return;
            Recheck(local,remote);
            Remember(local,remote);
        }

        // Manual operations require a preview. Automatic operations can only
        // export from a session that began at the last explicitly agreed state.
        internal string Transfer(bool export,Func<string,bool> confirm,SaveSet before = null)
        {
            Idle();
            CheckCopy(Game);
            bool auto = before != null;
            var local = new SaveSet(Game);
            var remote = new SaveSet(Target);
            var src = export ? local : remote;
            var dst = export ? remote : local;
            int removed = dst.RemovedBy(src), newer = dst.NewerThan(src);
            if (auto)
            {
                if (!export || !Agreed(before,remote) || removed != 0 || newer != 0)
                    throw new IOException("進度或路徑已變動，請到「存檔管理」手動確認方向。");
                if (before.Content == local.Content) return null;
            }
            if (src.Count == 0) throw new IOException("來源沒有手動存檔，已取消複製。");
            if (src.Content == dst.Content)
            {
                if (Enabled(Game,Store)) Remember(local,remote);
                return auto ? null : "兩邊進度相同，沒有覆寫存檔。";
            }
            string direction = export ? "中文副本 → "+Store : Store+" → 中文副本";
            if (!auto && !confirm(direction+"\r\n\r\n來源　"+src.Summary+"\r\n"+src.Folder+
                "\r\n\r\n目標　"+dst.Summary+"\r\n"+dst.Folder+
                "\r\n\r\n整組取代手動存檔和索引，目標原有進度會先備份。"+
                (newer>0 ? "\r\n注意！將覆寫 "+newer+" 筆較新的存檔。" : "")+
                (removed>0 ? "\r\n目標獨有的 "+removed+" 筆將移除。" : "")+
                "\r\n\r\n確定要繼續嗎？")) return null;

            string dir = Path.GetDirectoryName(preference);
            Directory.CreateDirectory(dir);
            // Two launcher instances using different Chinese copies may share
            // the same original. Lock the destination, not the backup folder.
            Recheck(local,remote);
            Directory.CreateDirectory(dst.Folder);
            using (var handle = new FileStream(Path.Combine(dst.Folder,".wc3-zh-transfer.tmp"),FileMode.CreateNew,
                FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose))
            {
                Recheck(local,remote);
                string id = Guid.NewGuid().ToString("N");
                string stage = Path.Combine(dst.Folder,".wc3-"+id);
                string backup = null;
                try
                {
                    // Steam also scans subfolders. Keep temporary and rollback
                    // files out of its *.WSG pattern, even during the swap.
                    src.Stage(stage);
                    if (dst.Count > 0)
                        backup = WriteBackup(dst.Folder,dst.Names,Path.Combine(dir,
                            (export ? Store : "ZH")+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id.Substring(0,8)+".zip"));
                    Recheck(local,remote);
                    if (auto && !Agreed(before,remote)) throw new IOException("自動複製設定已變動。");
                    var names = src.Names.Union(dst.Names).OrderBy(n => n,StringComparer.Ordinal);
                    Swap(dst.Folder,stage,names,stage+".old",".tmp");
                    if (Directory.Exists(stage+".old")) Directory.Delete(stage+".old",true);
                }
                finally { if (Directory.Exists(stage)) Directory.Delete(stage,true); }
                var result = new SaveSet(dst.Folder);
                if (result.Content != src.Content) throw new IOException("寫入後存檔內容不符，請檢查備份。");
                if (Enabled(Game,Store)) Remember(export ? local : result,export ? result : remote);
                return direction+"　已複製 "+src.Count+" 筆到本機。"+
                    (backup == null ? "" : "\r\n覆寫前備份　"+backup);
            }
        }
    }
}
