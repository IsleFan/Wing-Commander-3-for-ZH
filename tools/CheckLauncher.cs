// Exercise the same installation code as the GUI. Only write to a new scratch folder.
using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Platform = Installation.Platform;
using SaveSet = Installation.SaveSet;

static class CheckLauncher
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Reject(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        catch (InvalidDataException) { return; }
        throw new Exception("Expected refusal");
    }

    static void CheckCopyProgress(Launcher home)
    {
        home.CopyWithProgress("原始母帶影片", report => {
            report(88);
            home.Invoke(new Action(() => {
                var dialog = home.OwnedForms.Single(f=>f.Visible && f.Modal);
                var labels = dialog.Controls.OfType<Label>().Where(l=>l.Enabled && l.Visible).ToArray();
                Require(labels.Any(l=>l.Text=="原始母帶影片複製中" && l.ForeColor==Color.White)
                        && labels.Any(l=>l.Text=="88%") &&
                        dialog.Controls.OfType<ProgressBar>().Single().Value==88,"Copy progress visibility");
                dialog.Close();
                Require(dialog.Visible,"Closing during copy");
            }));
            report(100);
        });
        home.CopyWithProgress("大型資料與影片", report => {
            report(50);
            home.Invoke(new Action(() => {
                var dialog = home.OwnedForms.Single(f=>f.Visible && f.Modal);
                var labels = dialog.Controls.OfType<Label>().Where(l=>l.Visible).ToArray();
                Require(labels.Any(l=>l.Text=="正在建立連結及驗證檔案") &&
                        labels.Any(l=>l.Text.Contains("不會重複儲存")) &&
                        !labels.Any(l=>l.Text.Contains("複製")), "Shared progress wording");
            }));
        }, true);
        Reject(()=>home.CopyWithProgress("遊戲與影片",report=>{ throw new IOException("test"); }));
        Require(home.Enabled && !home.OwnedForms.Any(f=>f.Visible),"Restore launcher after copy failure");
    }

    // DrawToBitmap can paint siblings in reverse order. Check the actual
    // click target on an off-screen window, including the edges of the button.
    static void CheckSettingsButton(string game)
    {
        foreach (float scale in new[] { 1f, 1.5f, 2f })
        using (var home = new Launcher(game))
        {
            home.ShowInTaskbar = false;
            home.StartPosition = FormStartPosition.Manual;
            home.Location = new Point(-10000, -10000);
            home.Scale(new SizeF(scale, scale));
            home.Show();
            var button = home.Controls.OfType<Button>().Single(b => b.Text == "飛行設定");
            Require(button.Visible && button.Enabled && home.ClientRectangle.Contains(button.Bounds),
                    "Flight settings button unavailable");
            foreach (int x in new[] { button.Left+2, button.Left+button.Width/2, button.Right-2 })
            foreach (int y in new[] { button.Top+2, button.Top+button.Height/2, button.Bottom-2 })
                Require(home.GetChildAtPoint(new Point(x,y)) == button, "Flight settings button obscured");
            home.Controls.OfType<Button>().Single(b => b.Text=="遊戲設定").PerformClick();
            var movies = home.Controls.OfType<Panel>().Where(p=>p.Visible)
                .SelectMany(p=>p.Controls.OfType<ComboBox>()).Single(c=>c.AccessibleName=="影片版本");
            Require(movies.Items.Count==2 && movies.SelectedIndex==0 && movies.Visible,"Movie selector");
            var checks = home.Controls.OfType<Panel>().Where(p=>p.Visible)
                .SelectMany(p=>p.Controls.OfType<CheckBox>()).ToArray();
            var full = checks.Single(c=>c.Text.Contains("全螢幕"));
            var ime = checks.Single(c=>c.Text.Contains("輸入法"));
            Require(full.Checked != new FlightSettings(game).Windowed && ime.Checked, "Startup options");
            if (scale == 1f)
            {
                CheckCopyProgress(home);
                full.Checked = true;
                ime.Checked = false;
                full.Parent.Controls.OfType<Button>().Single(b=>b.Text=="套用設定").PerformClick();
                var result = new FlightSettings(game);
                Require(!result.Windowed && !result.DisableIme,"Apply fullscreen and IME opt-out");
                result.SaveGame(0,true,true,true,true,true);
            }
        }
    }

    static void CheckSources(string scratch, string source, string roaming)
    {
        var sources = new GameSources(roaming);
        var item = sources.Add(GameSources.Manual,Directory.GetParent(source).FullName);
        Require(item == sources.Add(GameSources.Manual,source + "\\") && sources.Items.Count == 1,
                "Store root and game directory must be one choice");
        var steam = Directory.CreateDirectory(Path.Combine(scratch,"Steam","steamapps"));
        var library = Directory.CreateDirectory(Path.Combine(scratch,"另一座遊戲庫"));
        var apps = Directory.CreateDirectory(Path.Combine(library.FullName,"steamapps"));
        File.WriteAllText(Path.Combine(steam.FullName,"libraryfolders.vdf"),
            "\"path\"  \"" + library.FullName.Replace("\\","\\\\") + "\"\r\n\"2008740\"  \"123456789\"");
        File.WriteAllText(Path.Combine(apps.FullName,"appmanifest_2008740.acf"),"\"installdir\"\t\"Wing Commander III\"");
        var root = Path.Combine(apps.FullName,"common","Wing Commander III",Installation.Folder);
        Directory.CreateDirectory(root);
        var scan = new GameSources(roaming);
        scan.Steam(steam.Parent.FullName);
        Require(scan.Items.Count == 0 && scan.Log.Count == 2 && scan.Log[1].Contains(root),
                "Ignore incomplete installs and numeric VDF app entries");
        foreach (string file in new[] { Installation.Exe, "wc3w_en.ini", "wc3en.dll" })
            File.Copy(Path.Combine(source,file), Path.Combine(root,file));
        var movies = Directory.CreateDirectory(Path.Combine(root,"Master_FMVs_Upscaled"));
        File.WriteAllText(Path.Combine(movies.FullName,"sc_001a.mp4"),"fixture");
        scan = new GameSources(roaming);
        scan.Steam(steam.Parent.FullName);
        Require(scan.Items.Single().Folder == root, "Second Steam library");
    }

    static void CheckDevice(string game)
    {
        string file = Path.Combine(game,"SFOSAVED.DAT");
        var original = File.ReadAllBytes(file);
        var state = new FlightSettings(game);
        Require(state.Device>=0,"Read original device");
        foreach (int device in new[] { 2,0,1 })
        {
            state.Device = device;
            state.Save();
            var bytes = File.ReadAllBytes(file);
            Require(new FlightSettings(game).Device==device && bytes[device*4]==1 &&
                bytes.Take(20).Sum(x=>(int)x)==1 && bytes.Skip(20).SequenceEqual(original.Skip(20)),
                "Alt+O device round-trip");
        }
        var legacy = File.ReadAllBytes(file);
        legacy[4]=0;
        legacy[16]=1;
        File.WriteAllBytes(file,legacy);
        state.Device=0;
        Reject(state.Save);
        state = new FlightSettings(game);
        state.Save();
        Require(state.Device==2 && File.ReadAllBytes(file).SequenceEqual(legacy),"Preserve legacy joystick");
        foreach (var invalid in new[] {new byte[143],new byte[144],Enumerable.Repeat((byte)1,144).ToArray()})
        {
            File.WriteAllBytes(file,invalid);
            state = new FlightSettings(game);
            Require(state.Device==-1,"Unsupported device");
            state.Save();
            state.Device=1;
            Reject(state.Save);
            Require(File.ReadAllBytes(file).SequenceEqual(invalid),"Unrecognized file changed");
        }
        File.WriteAllBytes(file,original);
    }

    static void CheckP12(string game,string patch,string scratch)
    {
        CheckDevice(game);
        var options = new FlightSettings(game);
        using (var dialog = new FlightDialog(options))
        {
            var mode = dialog.Controls.OfType<ComboBox>().Single(c=>c.AccessibleName=="滑鼠控制模式");
            var device = dialog.Controls.OfType<ComboBox>().Single(c=>c.AccessibleName=="操控裝置");
            Require(device.SelectedIndex==options.Device && device.Enabled,"Device selector");
            var sliders = dialog.Controls.OfType<TrackBar>().ToDictionary(c=>c.AccessibleName);
            mode.SelectedIndex = 1;
            Require(sliders["相對移動靈敏度"].Enabled && !sliders["滑鼠死區"].Enabled &&
                    !sliders["滑鼠轉向行程"].Enabled && sliders["搖桿死區"].Enabled, "Relative mode controls");
            mode.SelectedIndex = 0;
            Require(!sliders["相對移動靈敏度"].Enabled && sliders["滑鼠死區"].Enabled &&
                    sliders["滑鼠轉向行程"].Enabled, "Traditional mode controls");
        }
        options.Relative = true;
        options.Sensitivity = 75;
        options.Save();
        options.SaveGame(2,true,false,true,false,true);
        var read = new FlightSettings(game);
        Require(read.Relative && read.Sensitivity == 75 && read.Range == options.Range &&
                read.Mouse == options.Mouse, "Preserve the traditional mouse settings");
        read.Relative = false;
        read.Save();
        var classic = new FlightSettings(game);
        Require(!classic.Relative && classic.Sensitivity == 75, "Revert to traditional control");
        Require(read.Transit==2 && read.Windowed && read.DisableIme && !read.MainOption("ENABLE_LINEAR_UPSCALING_GUI") &&
                read.MainOption("ENABLE_LINEAR_UPSCALING_COCKPIT_HUD") && !read.MainOption("ENABLE_MUSIC_ENHANCEMENTS"),
                "Game settings");
        var ini=File.ReadAllBytes(Path.Combine(game,"wc3w_en_ingame.ini"));
        Require(Installation.Changes(game,patch).Length==0,"Same kit");
        var dll=Path.Combine(game,"wc3en.dll");
        File.WriteAllText(dll,"previous");
        var old=Installation.Upgrade(game,patch);
        Require(File.ReadAllText(Path.Combine(old,"wc3en.dll"))=="previous" &&
                Installation.Changes(game,patch).Length==0 &&
                ini.SequenceEqual(File.ReadAllBytes(Path.Combine(game,"wc3w_en_ingame.ini"))),"Upgrade");
        var clips = Installation.Library(game);
        Require(clips.Count==370,"Movie count");
        foreach (var clip in clips) using (var screen = new Cinema(clip))
            if (clip.ToString()=="sc_001a")
                Require(screen.At(0)=="" && screen.At(126500).Contains("帝國") && clip.Match("帝國"),"SRT and search");
        if (Installation.Saves(patch).Any() && File.Exists(Path.Combine(patch,"WSG_NDX.WSG")))
        {
            // The store may have more slots than the fixture's index. Keep the
            // two sets separate inside this test's private scratch directory.
            Require(game==Path.Combine(scratch,Installation.Folder),"Scratch copy only");
            string imported = Directory.CreateDirectory(Path.Combine(scratch,"imported")).FullName;
            foreach (var save in Installation.Saves(game)) File.Move(save.FullName,Path.Combine(imported,save.Name));
            foreach (var save in Installation.Saves(patch)) File.Copy(save.FullName,Path.Combine(game,save.Name),true);
            var index = Path.Combine(game,"WSG_NDX.WSG");
            File.Copy(Path.Combine(patch,"WSG_NDX.WSG"),index,true);
            var zip=Installation.Backup(game);
            var newest=Installation.Saves(game).First();
            var data=File.ReadAllBytes(newest.FullName);
            File.Delete(newest.FullName);
            Require(!Installation.Restore(game,zip,n=>false) && !File.Exists(newest.FullName),"Cancel restore");
            var bad = Path.Combine(scratch,"bad.zip");
            using (var z=ZipFile.Open(bad,ZipArchiveMode.Create)) z.CreateEntryFromFile(index,"../WSG_NDX.WSG");
            Reject(()=>Installation.Restore(game,bad,n=>true));
            Require(Installation.Restore(game,zip,n=>true) && data.SequenceEqual(File.ReadAllBytes(newest.FullName))
                    && Installation.Saves(game).First().Name==newest.Name,"ZIP restore");
        }
        Console.WriteLine("OK: P12 game settings, upgrade, gallery, save snapshots");
    }

    static void CheckPlatform(string source,string game,string scratch,bool redirected)
    {
        // Only fixtures under scratch are eligible as transfer destinations.
        string store = redirected ? "GOG" : "Steam";
        string copy = Directory.CreateDirectory(Path.Combine(scratch,"中文測試")).FullName;
        Directory.CreateDirectory(Path.Combine(copy,@"zh-TW\fonts"));
        Directory.CreateDirectory(Path.Combine(copy,"License_Files"));
        File.WriteAllText(Path.Combine(copy,@"License_Files\wc3enh-MIT.txt"),"fixture");
        foreach (string name in new[] { Installation.Exe, "wc3w_en.ini", "wc3en.dll" })
            File.Copy(Path.Combine(game,name),Path.Combine(copy,name));
        string root = Directory.CreateDirectory(Path.Combine(scratch,"原版測試")).FullName;
        foreach (string name in new[] { Installation.Exe, "wc3w_en.ini", "wc3en.dll" })
            File.Copy(Path.Combine(source,name),Path.Combine(root,name));
        Directory.CreateDirectory(Path.Combine(root,"Master_FMVs_Upscaled"));
        File.WriteAllText(Path.Combine(root,@"Master_FMVs_Upscaled\sc_001a.mp4"),"fixture");
        var profile = Path.Combine(scratch,"跨平台存檔");
        var sources = new GameSources(profile);
        sources.Add(store,root);
        var platform = new Platform(copy,store,sources,profile);
        string target = redirected ? profile : root;
        Require(platform.Target == target && !Platform.Enabled(copy,store),"Target and opt-in");
        Reject(()=>platform.Transfer(true,s=>true));

        // Minimal FORM/INFO/PLYR container and a v6 index, even with no player saves installed.
        var slot = new byte[60];
        var index = new byte[3054];
        var ascii = System.Text.Encoding.ASCII;
        foreach (var data in new[] {slot,index})
        {
            ascii.GetBytes("FORM").CopyTo(data,0);
            BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(data.Length-8)).CopyTo(data,4);
            ascii.GetBytes("SAVEINFO").CopyTo(data,8);
            data[19] = (byte)(data==index ? 4 : 8);
            data[20] = 6;
        }
        slot[24] = 1;
        ascii.GetBytes("PLYR").CopyTo(slot,28);
        slot[35] = 23;
        for (int i=0;i<101;i++) index[24+i*30]=(byte)i;
        index[32] = 65;
        const string first="00000000.WSG", last="00000099.WSG";
        var localSlot=Path.Combine(copy,first);
        var remoteSlot=Path.Combine(target,first);
        File.WriteAllBytes(localSlot,slot);
        File.WriteAllBytes(Path.Combine(copy,SaveSet.Index),index);
        File.WriteAllText(Path.Combine(copy,"00000100.WSG"),"mission");
        Require(platform.Transfer(true,s=>false)==null && !File.Exists(remoteSlot),"Cancel export");
        platform.Transfer(true,s=>true);
        var original = new SaveSet(target);
        Require(original.Stamp == new SaveSet(copy).Stamp && !File.Exists(Path.Combine(target,"00000100.WSG")),
            "Transfer only manual saves + index with dates");
        platform.Enable(s=>false);
        Require(!Platform.Enabled(copy,store),"Cancel opt-in");
        platform.Enable(s=>true);
        var before = new SaveSet(copy);
        Require(platform.Agreed(before,original),"Auto baseline");
        slot[24]=2;
        File.WriteAllBytes(localSlot,slot);
        File.SetLastWriteTimeUtc(localSlot,DateTime.UtcNow.AddMinutes(1));
        foreach (int code in new[] {1,0})
        using (var proc=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            Environment.GetEnvironmentVariable("ComSpec"),"/d /c exit "+code) { UseShellExecute=false, CreateNoWindow=true }))
        {
            var report=Launcher.AfterGame(proc,before,new[]{store},profile,()=>sources);
            Require(report.Length>0 && File.ReadAllBytes(remoteSlot)[24]==(code==0 ? 2 : 1),"Clean exit only");
        }
        string backup=Directory.GetFiles(Path.Combine(copy,"WC3-ZH-Backups"),store+"-*.zip").Single();
        using (var zip=ZipFile.OpenRead(backup)) Require(zip.Entries.Count==2,"Backup content");
        before = new SaveSet(copy);
        Require(platform.Agreed(before,new SaveSet(target)) && platform.Transfer(true,null,before)==null,"No changes");
        slot[24]=3;
        File.WriteAllBytes(remoteSlot,slot);
        File.SetLastWriteTimeUtc(remoteSlot,DateTime.UtcNow.AddDays(-1));
        Reject(()=>platform.Transfer(true,null,before));
        Reject(()=>platform.Enable(s=>true));
        File.SetLastWriteTimeUtc(remoteSlot,DateTime.UtcNow.AddDays(1));
        Require(platform.Transfer(true,s=>{Require(s.Contains("較新"),"Newer slot warning");return false;})==null,
            "Protect newer remote");
        Reject(()=>platform.Transfer(true,s=>{File.SetLastWriteTimeUtc(remoteSlot,DateTime.UtcNow);return true;}));
        File.WriteAllText(Path.Combine(target,"00000102.WSG"),"mission");
        platform.Transfer(false,s=>true);
        Require(File.ReadAllBytes(localSlot)[24]==3 && !File.Exists(Path.Combine(copy,"00000102.WSG")) &&
            platform.Agreed(new SaveSet(copy),new SaveSet(target)),"Import and rearm");
        index[32+99*30]=66;
        File.WriteAllBytes(Path.Combine(target,SaveSet.Index),index);
        Reject(()=>platform.Transfer(false,s=>true));
        File.WriteAllBytes(Path.Combine(target,last),slot);
        File.WriteAllText(remoteSlot,"invalid");
        Reject(()=>platform.Transfer(false,s=>true));
        File.WriteAllBytes(remoteSlot,slot);
        Require(platform.Transfer(true,s=>{Require(s.Contains("獨有"),"Missing slot warning");return false;})==null,
            "Confirm removal");
        platform.Transfer(true,s=>true);
        Require(!File.Exists(Path.Combine(target,last)) && File.Exists(Path.Combine(target,"00000102.WSG")),
            "Whole set replacement");
        Platform.Disable(copy,store);
        Reject(()=>platform.Transfer(true,null,new SaveSet(copy)));
        Require(Installation.Restore(copy,backup,n=>true) && new SaveSet(copy).Content==original.Content,
            "Recover pre-export ZIP");
        // Force a mid-swap failure on the last file and verify rollback.
        var previous = new SaveSet(target);
        using (File.Open(Path.Combine(target,SaveSet.Index),FileMode.Open,FileAccess.Read,FileShare.Read))
            Reject(()=>platform.Transfer(true,s=>true));
        Require(new SaveSet(target).Stamp==previous.Stamp && !Directory.GetDirectories(target,".wc3-*").Any(),
            "Locked index rollback");
        if (!File.Exists(Path.Combine(game,SaveSet.Index)))
        {
            Console.WriteLine("OK: P13 "+store+" fixture only, no local index");
            return;
        }
        var real = new SaveSet(game);
        if (real.Count > 0)
        {
            File.Delete(localSlot);
            foreach (var name in real.Names) File.Copy(Path.Combine(game,name),Path.Combine(copy,name),true);
            platform.Transfer(true,s=>true);
            Require(new SaveSet(target).Stamp==real.Stamp,"All slots exported");
            foreach (var name in real.Names) File.Delete(Path.Combine(copy,name));
            platform.Transfer(false,s=>true);
            Require(new SaveSet(copy).Stamp==real.Stamp,"All slots returned");
            Console.WriteLine("OK: {0} manual slots + index round trip",real.Count);
        }
        Console.WriteLine("OK: P13 "+store+" local export/import, timestamps, conflicts, cancellation, exit, recovery");
    }

    [STAThread]
    static int Main(string[] args)
    {
        try { Check(args); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static void CheckSourceMovies(string source,string game,string patch,string broken)
    {
        const string flag = @"/movies_path=Master_FMVs_Source\";
        string dest = Path.Combine(game,Installation.SourceFolder);
        Require(!Installation.UseSource(game) && Installation.Arguments(null,false,true)==flag,"Source CLI");
        Directory.CreateDirectory(Path.Combine(broken,Installation.SourceFolder));
        Reject(()=>Installation.InstallSource(game,broken,n=>{}));
        Require(!Directory.Exists(dest) && !Directory.GetDirectories(game,"*.tmp-*").Any(),"Source rollback");
        var original = Installation.Library(game);
        int percent = 0;
        var size = Installation.InstallSource(game,source,n=>percent=n);
        Require(size.Shared == (Installation.Lightweight(game) ? 5747137662L : 0L) &&
                size.Added + size.Shared == new DirectoryInfo(dest).EnumerateFiles("*",SearchOption.AllDirectories).Sum(f=>f.Length),
                "Source installation sizes");
        Require(percent==100 && !Installation.UseSource(game),"Import must not change settings");
        Reject(()=>Installation.InstallSource(game,source,n=>{}));
        new FlightSettings(game).SaveGame(2,true,false,true,false,true,true);
        Require(Installation.UseSource(game),"Source persisted");
        var clips = Installation.Library(game);
        Require(clips.Count==370 && clips.All(c=>c.Movie.Contains(Installation.SourceFolder) &&
                c.Subtitles.Contains(Installation.SourceFolder)) &&
                clips.Select(c=>c.Script).SequenceEqual(original.Select(c=>c.Script)),"Source gallery");
        foreach (string pair in new[] {"060de","081cd","095bc","186bc"})
        {
            string stem = "sc_"+pair.Substring(0,3);
            foreach (int i in new[] {3,4})
                Require(new FileInfo(Path.Combine(dest,stem+pair[i]+".mp4")).Length ==
                        new FileInfo(Path.Combine(source,Installation.SourceFolder,stem+pair[7-i]+".mp4")).Length,
                        "Source branch "+stem);
        }
        string sub = clips[0].Subtitles;
        File.WriteAllText(sub,"old");
        Installation.Upgrade(game,patch);
        Require(File.ReadAllText(sub)==original[0].Script,"Source subtitle upgrade");
        File.Delete(clips[0].Movie);
        Reject(()=>Installation.UseSource(game));
        new FlightSettings(game).SaveGame(2,true,false,true,false,true,false);
        Require(!Installation.UseSource(game) && Installation.Library(game).Count==370,"Switch back");
        Console.WriteLine("OK: Source movies, branch mapping, gallery, subtitles, rollback, switch back");
    }

    static void CheckLight(string source,string patch,string scratch,string roaming,string broken)
    {
        string game = Path.Combine(scratch,"輕量 安裝");
        string tre = Path.Combine(game,"INSTALL.TRE");
        string original = Path.Combine(source,"INSTALL.TRE");
        var before = File.ReadAllBytes(original);
        int progress = 0;
        Reject(()=>Installation.Install(broken,patch,game,roaming,false,n=>{},true));
        Require(!Directory.GetDirectories(scratch,"輕量*").Any(),"Failed link rollback");
        var size = Installation.Install(source,patch,game,roaming,false,n=>progress=n,true);
        Require(size.Shared == 6838108630L && size.Added > 0 && size.Added < 100000000 &&
                size.Shared + size.Added == new DirectoryInfo(game).EnumerateFiles("*",SearchOption.AllDirectories).Sum(f=>f.Length),
                "Light installation sizes");
        Require(progress==100 && Installation.Lightweight(game) && !Installation.Saves(game).Any(),
                "Light install, no imported saves");
        Require(!Installation.UseSource(game) && Installation.Library(game).Count==370,"Light gallery");
        // An exclusive open via the original name must also lock the shared name.
        using (File.Open(original,FileMode.Open,FileAccess.Read,FileShare.None))
            Reject(()=>File.ReadAllBytes(tre));
        CheckSourceMovies(source,game,patch,broken);
        // Replace only the scratch entry, never write to a shared file in place.
        File.Move(tre,tre+".hold");
        Reject(()=>Installation.UseSource(game));
        File.WriteAllText(tre,"damaged");
        Reject(()=>Installation.UseSource(game));
        Installation.CheckInstalled(game);
        File.Delete(tre);
        File.Move(tre+".hold",tre);
        Require(!Installation.UseSource(game),"Recover shared data");
        Directory.Delete(game,true);
        Require(File.ReadAllBytes(original).SequenceEqual(before) &&
                File.Exists(Path.Combine(source,Installation.SourceFolder,"sc_001a.mp4")),"Preserve original");
        Console.WriteLine("OK: lightweight TRE, both movie sets, damaged file guard, rollback and removal");
    }

    static void Check(string[] args)
    {
        Application.EnableVisualStyles();
        string source = args[0], patch = args[1];
        string scratch = Path.Combine(args[2], "試裝 " + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(scratch, Installation.Folder);
        string roaming = Path.Combine(scratch, "roaming");
        Directory.CreateDirectory(roaming);
        try
        {
            const string ini = "wc3w_en_ingame.ini", config = "wc3w_en.ini";
            string original = File.ReadAllText(Path.Combine(source, config));
            bool redirected = original.Contains("UAC_AWARE=2");
            Console.WriteLine("Checking {0} (redirected={1})", source, redirected);
            var settings = File.ReadAllText(Path.Combine(source, ini));
            File.WriteAllText(Path.Combine(roaming, ini), settings + "\r\n;test profile\r\n");
            var sample = Installation.Saves(patch).FirstOrDefault();
            if (sample != null) File.Copy(sample.FullName, Path.Combine(roaming, "00000000.WSG"));
            CheckSources(scratch, source, roaming);
            var preview = Installation.PreviewSource(source,roaming);
            Reject(() => Installation.Install(patch, patch, game, roaming, true, n => {}));
            Reject(() => Installation.Install(source, roaming, game, roaming, true, n => {}));
            Require(!Directory.Exists(game), "Failed preflight left a copy");
            string broken = Path.Combine(scratch, "incomplete");
            Directory.CreateDirectory(broken);
            foreach (var file in new[] { config, "WC3W.EXE", "wc3en.dll" })
                File.Copy(Path.Combine(source, file), Path.Combine(broken, file));
            CheckLight(source,patch,scratch,roaming,broken);
            Reject(() => Installation.Install(broken, patch, game, roaming, true, n => {}));
            Require(!Directory.GetDirectories(scratch, "Kilrathi_Saga*").Any(), "Rollback failed");
            int progress = 0;
            var size = Installation.Install(source, patch, game, roaming, true, n => progress = n);
            Require(size.Shared == 0 && size.Added == new DirectoryInfo(game)
                    .EnumerateFiles("*",SearchOption.AllDirectories).Sum(f=>f.Length), "Full installation sizes");
            Require(progress == 100 && !Installation.Lightweight(game), "Full install");
            Installation.CheckInstalled(game);
            Require(preview.Select(f => f.Name).SequenceEqual(Installation.Saves(game).Select(f => f.Name)),
                    "Source preview must match imported saves");
            CheckSettingsButton(game);
            string player = File.ReadAllText(Path.Combine(game, ini));
            Require(player.Contains(";test profile") == redirected, "Profile selection");
            Require(player.Contains("ENABLE_SUBTITLES=1") && player.Contains("LANGUAGE_REF=0"), "Subtitles");
            Require(player.Contains(Regex.Match(settings, @"\[MOUSE\]\s+DEAD_ZONE=\d+").Value), "Mouse");
            Require(File.ReadAllText(Path.Combine(source, config)) == original &&
                    File.ReadAllText(Path.Combine(source, ini)) == settings, "Original changed");
            Require(Directory.GetFiles(Path.Combine(game, @"Master_FMVs_Upscaled\subtitles"), "*.en.srt")
                    .Length == 372, "Subtitle count including two orphaned originals");
            Require(!Directory.Exists(Path.Combine(game, "Master_FMVs_Source")), "Source videos");
            Reject(() => Installation.Install(source, patch, game, roaming, false, n => {}));
            Require(Installation.Arguments(null) == Installation.Movies, "New game");
            Require(Installation.Arguments(null, true) == "-mitchell " + Installation.Movies, "Mitchell new game");
            var options = new FlightSettings(game);
            Require(options.Opacity == 55, "Default opacity");
            options.Mouse = 0;
            options.Stick = 7;
            options.Range = 65;
            options.Invert = true;
            options.Opacity = 0;
            options.Save();
            var read = new FlightSettings(game);
            Require(read.Mouse == 0 && read.Stick == 7 && read.Range == 65 && read.Invert &&
                    read.Windowed && read.Opacity == 0, "Independent dead zones and transparent radio");
            read.Opacity = 100;
            read.Save();
            Require(new FlightSettings(game).Opacity == 100, "Solid radio");
            Require(File.ReadAllText(Path.Combine(game, ini)).Contains("ENABLE_SUBTITLES=1")
                    && File.ReadAllText(Path.Combine(source, ini)) == settings, "Preserve profile");
            if (sample != null)
            {
                if (redirected) Require(Installation.Saves(game).Any(f => f.Name == "00000000.WSG"), "Save import");
                var saves = Directory.CreateDirectory(Path.Combine(scratch, "slots")).FullName;
                File.Copy(sample.FullName, Path.Combine(saves, "00000102.WSG"));
                File.WriteAllBytes(Path.Combine(saves, "00000081.WSG"), new byte[0]);
                File.WriteAllBytes(Path.Combine(saves, "00000082.WSG"), File.ReadAllBytes(sample.FullName).Take(500).ToArray());
                Require(!Installation.Saves(saves).Any(), "Invalid or mission save");
                byte[] fixture = File.ReadAllBytes(sample.FullName);
                string last = Path.Combine(saves, "00000099.WSG");
                foreach (int disc in new[] { 0, 5, 257, 1, 3, 4, 2 })
                {
                    BitConverter.GetBytes(disc).CopyTo(fixture, 24);
                    File.WriteAllBytes(last, fixture);
                    if (disc < 1 || disc > 4)
                    {
                        Require(!Installation.Saves(saves).Any(), "Invalid disc");
                        Reject(() => Installation.Arguments(new FileInfo(last)));
                    }
                    else Require(Installation.Arguments(new FileInfo(last)) ==
                                 "-c" + disc + " -w99 " + Installation.Movies, "Save-specific disc");
                }
                BitConverter.GetBytes(1).CopyTo(fixture, 24);
                File.WriteAllBytes(Path.Combine(saves, "00000000.WSG"), fixture);
                File.SetLastWriteTimeUtc(Path.Combine(saves, "00000000.WSG"), DateTime.UtcNow.AddHours(1));
                var list = Installation.Saves(saves).ToArray();
                Require(Installation.Arguments(list[1], true) == "-mitchell -c2 -w99 " + Installation.Movies,
                        "Mitchell with older save");
                Require(Installation.Arguments(list[1],true,true)==@"-mitchell -c2 -w99 /movies_path=Master_FMVs_Source\",
                        "Source with Mitchell and save");
                Require(list.Length == 2 && Installation.Arguments(list[0]) == "-c1 -w0 " + Installation.Movies
                       && Installation.Arguments(list[1]) == "-c2 -w99 " + Installation.Movies, "Manual slots");
            }
            Reject(()=>Installation.Changes(source,patch));
            CheckP12(game,patch,scratch);
            CheckPlatform(source,game,scratch,redirected);
            CheckSourceMovies(source,game,patch,broken);
            Console.WriteLine("OK: version checks, rollback, private copy, settings, subtitles, save selection, re-install guard");
        }
        finally
        {
            Directory.Delete(scratch, true);
        }
    }
}
