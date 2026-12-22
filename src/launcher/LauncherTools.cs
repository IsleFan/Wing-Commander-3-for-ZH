using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("銀河飛將 III 正體中文啟動器")]
[assembly: System.Reflection.AssemblyProduct("銀河飛將 III 正體中文版")]
[assembly: System.Reflection.AssemblyVersion(Launcher.VersionNumber + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(Launcher.VersionNumber + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(Launcher.VersionNumber)]

internal sealed partial class Launcher
{
    readonly Panel extra = new Panel();
    readonly string defaultGame;
    Button backups, options, gallery, updates;
    Label activeCopy;
    string startupError;
    internal const string VersionNumber = "1.0.0";
    const string VersionText = "Windows  ·  " + VersionNumber;

    string Preference(string key)
    {
        return Path.Combine(Path.GetDirectoryName(defaultGame),"WC3-ZH."+key+".txt");
    }

    string ReadPreference(string key)
    {
        string path = Preference(key);
        if (!File.Exists(path)) return null;
        string value = File.ReadAllText(path).Trim();
        return Path.IsPathRooted(value) && Directory.Exists(value) ? value : null;
    }

    void Remember(string key, string value)
    {
        File.WriteAllText(Preference(key),Path.GetFullPath(value),Encoding.UTF8);
    }

    string PatchSource()
    {
        string patch = Path.Combine(root,"Patch");
        return Directory.Exists(patch) ? patch : defaultGame;
    }

    void RunTool(Action action)
    {
        if (busy) return;
        try { action(); }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"銀河飛將 III",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }

    void ShowTool(Button button, Action build)
    {
        RunTool(delegate {
            SelectPage(extra,button);
            extra.SuspendLayout();
            try
            {
                while (extra.Controls.Count > 0) extra.Controls[0].Dispose();
                Caption(extra,button.Text,0,0,350,48,29,Color.White);
                Caption(extra,VersionText,350,8,210,32,14,Aqua).TextAlign = ContentAlignment.MiddleRight;
                var line = new Panel { BackColor = Color.FromArgb(54,86,102) };
                line.SetBounds(0,62,560,1);
                extra.Controls.Add(line);
                build();
            }
            finally { extra.ResumeLayout(); }
        });
    }

    Button Tool(string name, int y, Action action)
    {
        var button = Nav(name,y);
        button.Click += delegate { ShowTool(button,action); };
        return button;
    }

    void BuildTools()
    {
        extra.SetBounds(222,26,560,498);
        extra.Visible = false;
        Controls.Add(extra);
        backups = Tool("存檔管理",144,Backups);
        options = Tool("遊戲設定",228,Options);
        gallery = Tool("影片鑑賞室",312,Gallery);
        Tool("疑難排解",396,Diagnostics);
        updates = Tool("更新與關於",434,Updates);
    }

    void SetReady(bool ready)
    {
        home.Enabled = settings.Enabled = backups.Enabled = gallery.Enabled = options.Enabled = ready;
    }

    Button Command(string title, int x, int y, int width, Action action, bool accent = false)
    {
        var b = ActionButton(extra,title,x,y,width,42,accent);
        b.Click += delegate { RunTool(action); };
        return b;
    }

    Label Info(string text, int y, int h, bool heading = false)
    {
        return Caption(extra,text,0,y,560,h,heading ? 18 : 15,heading ? Aqua : Muted);
    }

    bool Confirm(string message)
    {
        return MessageBox.Show(this,message,"請確認",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                               MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    string Pick(string description)
    {
        using (var picker = new FolderBrowserDialog { Description = description, ShowNewFolderButton = false })
        {
            if (picker.ShowDialog(this) != DialogResult.OK) return null;
            string nested = Path.Combine(picker.SelectedPath,Installation.Folder);
            return Directory.Exists(nested) ? nested : picker.SelectedPath;
        }
    }

    void UseCopy(string path)
    {
        Installation.CheckInstalled(path);
        string previous = game;
        try
        {
            game = path;
            LoadSaves();
        }
        catch { game = previous; throw; }
        mitchell.Checked = false;
        Remember("copy",path);
    }

    void SelectCopy()
    {
        string path = Pick("選擇已建立的中文副本，可直接指定 Kilrathi_Saga。");
        if (path != null) UseCopy(path);
    }

    void AnotherCopy()
    {
        if (scanning || busy) return;
        var source = choices.SelectedItem as GameSource;
        if (source == null) throw new IOException("請先在上方選取原版來源。");
        string mode = light.Checked ? "輕量安裝" : "完整獨立安裝";
        string hint = light.Checked ? "請在原版所在的 NTFS 磁碟選擇新副本的上層資料夾，預留 100 MB。\r\n" + source.Folder
                                    : "選擇新副本的上層資料夾，請預留 7 GB。";
        using (var folder = new FolderBrowserDialog { Description = hint })
        {
            if (folder.ShowDialog(this) != DialogResult.OK) return;
            var destination = Path.Combine(folder.SelectedPath,Installation.Folder);
            if (destination.StartsWith(game.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
                throw new IOException("請選擇目前副本以外的位置。");
            if (!Confirm(mode + "\r\n從 " + source.Folder + "\r\n建立副本並切換至\r\n" + destination +
                         (light.Checked ? "\r\n\r\n資料檔與影片共用，請勿改寫 TRE 或 MP4。" : "") +
                         "\r\n現有副本會保留。")) return;
            if (saves != null) import.Checked = Confirm("匯入這份原版的遊戲進度？原版存檔會保留。");
            Install(destination);
        }
    }

    void Backups()
    {
        string dir = Path.Combine(game,"WC3-ZH-Backups");
        Info("目前有 " + Installation.Saves(game).Count() + " 筆手動存檔",78,32,true).Width=350;
        Command("平台存檔同步",380,74,180,()=>ShowTool(backups,PlatformPage),true);
        Info(game,118,35);
        Info("備份會將所有手動存檔和名稱索引存成一個 ZIP，保留各欄的儲存時間。\r\n匯出可將進度帶到另一台電腦。",160,58);
        Command("立即備份",0,228,173,delegate {
            string file = Installation.Backup(game);
            MessageBox.Show(this,"已備份至\r\n"+file,"存檔管理");
        },true);
        Command("匯出 ZIP",185,228,173,delegate {
            using (var save = new SaveFileDialog { Filter="存檔備份|*.zip", FileName=DateTime.Now.ToString("'WC3-'yyyyMMdd-HHmmss")+".zip" })
                if (save.ShowDialog(this)==DialogResult.OK)
                    MessageBox.Show(this,"已匯出至\r\n"+Installation.Backup(game,save.FileName));
        });
        Command("開啟備份資料夾",370,228,190,delegate {
            Directory.CreateDirectory(dir);
            Process.Start("explorer.exe","\""+dir+"\"");
        });
        Info("還原與匯入",305,36,true);
        Info("整組還原會取代目前所有手動存檔。確認後會先備份現有進度。\r\n遊戲設定、控制器與原版存檔都會保留。",343,60);
        Action<bool> restore = local => {
            using (var open = new OpenFileDialog { Filter="存檔備份|*.zip", InitialDirectory=local ? dir : "",
                                                   Title=local ? "還原備份" : "匯入其他副本的存檔" })
                if (open.ShowDialog(this)==DialogResult.OK &&
                    Installation.Restore(game,open.FileName,count => Confirm("以這 " + count +
                        " 筆存檔取代現有進度？\r\n" + open.FileName + "\r\n\r\n目標\r\n" + game)))
                {
                    LoadSaves();
                    MessageBox.Show(this,"已還原，請在值勤紀錄確認存檔。");
                }
        };
        Command("還原本機備份",0,422,215,() => restore(true));
        Command("匯入存檔 ZIP",227,422,215,() => restore(false));
    }

    CheckBox Toggle(string text,int y,bool value)
    {
        var c = new CheckBox {Text=text,Checked=value};
        c.SetBounds(0,y,550,33);
        extra.Controls.Add(c);
        return c;
    }

    void Options()
    {
        var state = new FlightSettings(game);
        bool shared = Installation.Lightweight(game);
        Caption(extra,"影片版本",0,75,140,32,17,Aqua);
        var films = new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="影片版本"};
        films.Items.AddRange(new[] {"母帶升頻版（Upscaled，預設）","原始母帶版（Source）"});
        films.SetBounds(148,76,410,32);
        films.SelectedIndex = state.SourceMovies ? 1 : 0;
        extra.Controls.Add(films);
        Caption(extra,"艦內轉場動畫",0,119,140,32,17,Aqua);
        var mode = new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="艦內轉場動畫"};
        mode.Items.AddRange(new[] {"沿用遊戲設定","播放時可按滑鼠左鍵略過","自動略過艦內轉場"});
        mode.SetBounds(148,120,410,32);
        mode.SelectedIndex = state.Transit;
        extra.Controls.Add(mode);
        var hint = Info("",157,56);
        Action explain = delegate {
            hint.Text = (films.SelectedIndex==1 && !Directory.Exists(Path.Combine(game,Installation.SourceFolder))
                         ? shared ? "輕量安裝會連結同一磁碟的原始母帶影片，字幕獨立保存。"
                                  : "首次套用原始母帶版會從原版複製影片，請預留 6 GB。"
                         : "影片版本同時套用於遊戲與影片鑑賞室。") +
                        "\r\n左鍵略過需先在艦上終端機「控制設定」開啟艦內轉場動畫。";
        };
        films.SelectedIndexChanged += delegate { explain(); };
        explain();
        Info("啟動、顯示與聲音",218,34,true);
        var fullscreen = Toggle("啟動時使用全螢幕（遊戲中按 Alt＋Enter 切換）",255,!state.Windowed);
        var ime = Toggle("只在遊戲視窗停用輸入法，避免攔截按鍵",291,state.DisableIme);
        var gui = Toggle("平滑放大艦內介面",327,state.MainOption("ENABLE_LINEAR_UPSCALING_GUI"));
        var hud = Toggle("平滑放大座艙與儀表",363,state.MainOption("ENABLE_LINEAR_UPSCALING_COCKPIT_HUD"));
        var music = Toggle("使用增強版音樂播放（libVLC）",399,state.MainOption("ENABLE_MUSIC_ENHANCEMENTS"));
        Command("取消",182,446,170,() => SelectPage(play));
        Command("套用設定",366,446,194,delegate {
            bool source = films.SelectedIndex==1;
            try
            {
                if (source && !Directory.Exists(Path.Combine(game,Installation.SourceFolder)))
                {
                    var selected = choices.SelectedItem as GameSource;
                    string path = selected == null ? ReadPreference("source") : selected.Folder;
                    Func<string,bool> usable = p => p != null && Directory.Exists(Path.Combine(p,Installation.SourceFolder))
                        && (!shared || String.Equals(Path.GetPathRoot(p),Path.GetPathRoot(game),StringComparison.OrdinalIgnoreCase));
                    if (!usable(path))
                    {
                        var match = GameSources.Scan(roaming,found).Items.FirstOrDefault(
                            item => usable(item.Folder));
                        path = match == null ? Pick("請選擇含原始母帶影片的 GOG 或 Steam 30 週年版資料夾。") : match.Folder;
                    }
                    string prompt = shared ? "與下列原版共用原始母帶影片？請勿改寫共用的 MP4。"
                                           : "從下列原版複製原始母帶影片？請預留 6 GB 空間。";
                    if (path == null || !Confirm(prompt+"\r\n\r\n"+path)) return;
                    Installation.InstallSize size = null;
                    CopyWithProgress("原始母帶影片",progress => size = Installation.InstallSource(game,path,progress),shared);
                    installResult.Text = "原始母帶匯入完成　" + size;
                    explain();
                }
                if (source) Installation.CheckSource(game);
                state.SaveGame(mode.SelectedIndex,!fullscreen.Checked,gui.Checked,hud.Checked,music.Checked,ime.Checked,source);
                SelectPage(play);
            }
            catch (Exception ex) { MessageBox.Show(this,ex.Message,"遊戲設定",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        },true);
    }

    void Diagnostics()
    {
        Info("本機診斷",77,32,true);
        Info("只會在本機產生報告。報告包含版本、畫面大小、設定值和日誌末段，\r\n不含存檔內容。分享前請確認沒有個人資訊。",115,58);
        var text = new TextBox {ReadOnly=true, Multiline=true, ScrollBars=ScrollBars.Vertical,
                                BackColor=Rail,ForeColor=Muted,BorderStyle=BorderStyle.FixedSingle};
        text.SetBounds(0,184,558,233);
        extra.Controls.Add(text);
        string log = Path.Combine(game,"wc3w_en.log");
        var report = new StringBuilder(VersionText).AppendLine().AppendLine(Environment.OSVersion.ToString())
            .AppendLine("桌面 " + Screen.FromControl(this).Bounds.Size);
        if (saves != null)
        {
            var state = new FlightSettings(game);
            report.AppendLine("手動存檔 " + saves.Length + " 筆　視窗模式 " + state.Windowed)
                .AppendLine("操控裝置 " + (state.Device < 0 ? "未知" : FlightSettings.Devices[state.Device])
                    + "　停用輸入法 " + state.DisableIme)
                .AppendLine("轉場 " + state.Transit + "　搖桿死區 " + state.Stick)
                .AppendLine(state.Relative ? "滑鼠相對移動　靈敏度 " + state.Sensitivity + "%"
                    : "滑鼠傳統搖桿　死區 " + state.Mouse + "　行程 " + state.Range + "%");
        }
        if (startupError != null) report.AppendLine(startupError);
        if (File.Exists(log))
        {
            var lines = File.ReadLines(log).Where(s => !String.IsNullOrWhiteSpace(s) && s.Trim()!=".").ToList();
            foreach (var line in lines.Skip(Math.Max(0,lines.Count-60))) report.AppendLine(line);
        }
        else report.AppendLine("尚未產生遊戲日誌。");
        text.Text = report.ToString().Replace(game,"[中文副本]").Replace(root,"[啟動器]")
            .Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"[使用者]");
        Command("開啟原始日誌",0,443,200,() => Process.Start("notepad.exe","\""+log+"\"")).Enabled=File.Exists(log);
        Command("匯出診斷報告",352,443,208,delegate {
            using (var save = new SaveFileDialog { Filter="文字檔|*.txt", FileName="WC3-ZH-diagnostics.txt" })
                if (save.ShowDialog(this)==DialogResult.OK) File.WriteAllText(save.FileName,text.Text,Encoding.UTF8);
        },true);
    }

    void Updates()
    {
        Info("中文化套件更新",76,32,true);
        Info("請從新版套件開啟啟動器，再選擇要更新的中文副本。\r\n只比對本機套件，不連線。更新前會保留舊檔，存檔與設定不變。",111,56);
        var statusText = Info(startupError ?? (saves == null ? "可選擇另一份已安裝的中文副本。" : game),170,70);
        string target = game;
        var apply = Command("套用並切換",366,250,194,delegate {
            if (!Confirm("確認以這個版本的中文化更新下列副本？\r\n" + target +
                "\r\n\r\n請先確認使用的是較新套件，以免降版。")) return;
            string previous = Installation.Upgrade(target,PatchSource());
            UseCopy(target);
            MessageBox.Show(this,previous == null ? "已是相同版本。" : "更新完成。舊檔保留在\r\n"+previous);
        },true);
        apply.Enabled = false;
        Action check = delegate {
            apply.Enabled = false;
            int count = Installation.Changes(target,PatchSource()).Length;
            statusText.Text = target + "\r\n" + (count==0 ? "與本機套件相同。" : count+" 個中文化檔案有版本差異。");
            apply.Enabled = count>0;
        };
        Command("選擇舊副本",0,250,166,delegate {
            string path = Pick("選擇已安裝的中文副本");
            if (path != null) { target = path; check(); }
        });
        Command("檢查更新",177,250,177,check).Enabled=Directory.Exists(game);
        Info("關於《銀河飛將 III》正體中文化",316,34,true);
        Info("玩家社群中文化計畫  ·  Wing Commander III: Heart of the Tiger\r\n支援 30 週年版，可切換母帶升頻版與原始母帶版影片。\r\n使用 wc3enh、粉圓體與 Fusion Pixel。遊戲與影片由玩家自行提供。",356,80);
        Command("字型授權",0,448,168,() => Process.Start("explorer.exe","\""+Path.Combine(PatchSource(),@"zh-TW\fonts")+"\""));
        Command("wc3enh 授權",180,448,182,() => Process.Start("notepad.exe","\""+Path.Combine(PatchSource(),@"License_Files\wc3enh-MIT.txt")+"\""));
    }
}
