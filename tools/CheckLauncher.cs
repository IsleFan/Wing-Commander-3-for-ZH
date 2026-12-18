// Exercise the same installation code as the GUI. Only write to a new scratch folder.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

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

    [STAThread]
    static void Main(string[] args)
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
            Reject(() => Installation.Install(broken, patch, game, roaming, true, n => {}));
            Require(!Directory.GetDirectories(scratch, "Kilrathi_Saga*").Any(), "Rollback failed");
            int progress = 0;
            Installation.Install(source, patch, game, roaming, true, n => progress = n);
            Require(progress == 100, "Progress");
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
            options.Invert = options.Windowed = true;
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
                Require(list.Length == 2 && Installation.Arguments(list[0]) == "-c1 -w0 " + Installation.Movies
                       && Installation.Arguments(list[1]) == "-c2 -w99 " + Installation.Movies, "Manual slots");
            }
            Console.WriteLine("OK: version checks, rollback, private copy, settings, subtitles, save selection, re-install guard");
        }
        finally
        {
            Directory.Delete(scratch, true);
        }
    }
}
