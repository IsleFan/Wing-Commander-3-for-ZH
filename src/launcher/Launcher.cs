using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class Launcher : Form
{
    // Keep all sizes available so WinForms can pick a separate small caption icon.
    internal static readonly Icon AppIcon = new Icon(
        typeof(Launcher).Assembly.GetManifestResourceStream("WC3-ZH.ico"), SystemInformation.IconSize);
    static readonly Color Ink = Color.FromArgb(12, 24, 36);
    static readonly Color Rail = Color.FromArgb(17, 34, 49);
    static readonly Color Surface = Color.FromArgb(25, 46, 62);
    static readonly Color Aqua = Color.FromArgb(111, 235, 215);
    static readonly Color Muted = Color.FromArgb(178, 199, 212);
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "wc3w_en");
    string game;
    readonly Panel play = new Panel(), files = new Panel();
    readonly Button home, sources, settings, guide, quit, primary, secondary, browse, refresh, install, details;
    readonly Label section, note, shortcuts, fileNote, status, location, empty;
    readonly ComboBox list = new ComboBox();
    readonly CheckBox import = new CheckBox(), mitchell = new CheckBox();
    readonly RadioButton light = new RadioButton { Text = "輕量安裝（推薦）", Checked = true };
    readonly RadioButton full = new RadioButton { Text = "完整獨立安裝" };
    readonly Label installMode, installResult;
    readonly ListBox choices = new ListBox();
    GameSources found;
    FileInfo[] saves;
    bool busy, scanning;

    Label Caption(Control parent, string text, int x, int y, int w, int h, float size, Color color)
    {
        var label = new Label { Text = text, Font = new Font(Font.FontFamily, size, GraphicsUnit.Pixel),
            ForeColor = color, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
        label.SetBounds(x,y,w,h);
        parent.Controls.Add(label);
        return label;
    }

    Button ActionButton(Control parent, string text, int x, int y, int w, int h, bool accent = false)
    {
        var button = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = accent ? Aqua : Surface,
            ForeColor = accent ? Ink : Color.White, Cursor = Cursors.Hand,
            Font = new Font(Font.FontFamily, 16, accent ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel) };
        button.FlatAppearance.BorderSize = 0;
        button.SetBounds(x,y,w,h);
        parent.Controls.Add(button);
        return button;
    }

    Button Nav(string name, int y)
    {
        var button = ActionButton(this,name,12,y,166,35);
        button.BackColor = Rail;
        button.FlatAppearance.MouseOverBackColor = Surface;
        button.Paint += (s,e) => {
            if (!button.Enabled)
            {
                PaintDisabled(button,e.Graphics);
                return;
            }
            if (button.ForeColor == Aqua)
                using (var mark = new SolidBrush(Aqua)) e.Graphics.FillRectangle(mark,0,0,3,button.Height);
        };
        return button;
    }

    static void PaintDisabled(Button button,Graphics graphics)
    {
        graphics.Clear(Rail);
        TextRenderer.DrawText(graphics,button.Text,button.Font,button.ClientRectangle,
            Color.FromArgb(115,143,159),TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    void Page(Panel panel, string title)
    {
        panel.SetBounds(222,26,560,432);
        Controls.Add(panel);
        Caption(panel,title,0,0,360,48,29,Color.White);
        var line = new Panel { BackColor = Color.FromArgb(54,86,102) };
        line.SetBounds(0,62,560,1);
        panel.Controls.Add(line);
    }

    void SelectPage(Panel page, Button activeButton = null)
    {
        extra.Visible = page == extra;
        play.Visible = page == play;
        files.Visible = page == files;
        foreach (var nav in Controls.OfType<Button>())
        {
            bool active = nav == (activeButton ?? (page == play ? home : page == files ? sources : guide));
            nav.ForeColor = active ? Aqua : Muted;
            nav.BackColor = active ? Surface : Rail;
        }
        AcceptButton = page == play ? (primary.Enabled ? primary : secondary) : null;
        if (page == files && found == null && !scanning) Search(null);
    }

    internal Launcher(string directory)
    {
        Icon = AppIcon;
        defaultGame = game = directory;
        Text = "銀河飛將 III  ｜  正體中文版";
        Font = new Font("Microsoft JhengHei UI",16,GraphicsUnit.Pixel);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Ink;
        ForeColor = Color.White;
        ClientSize = new Size(814,548);
        DoubleBuffered = true;
        Paint += (s,e) => {
            using (var brush = new SolidBrush(Rail)) e.Graphics.FillRectangle(brush,0,0,home.Right+home.Left,ClientSize.Height);
        };
        Caption(this,"WING COMMANDER",22,12,150,20,13,Aqua).BackColor = Rail;
        Caption(this,"銀河飛將 III",20,34,166,34,25,Color.White).BackColor = Rail;
        Caption(this,"正體中文版   /   " + VersionNumber,22,70,155,22,14,Muted).BackColor = Rail;
        home = Nav("開始遊戲",106);
        sources = Nav("遊戲檔案",182);
        settings = Nav("飛行設定",266);
        guide = Nav("操作說明",350);
        quit = Nav("離開啟動器",498);
        BuildTools();
        home.Click += delegate { SelectPage(play); };
        sources.Click += delegate { SelectPage(files); };
        guide.Click += delegate { ShowTool(guide,Manual); };
        quit.Click += delegate { Close(); };
        settings.Click += delegate {
            try
            {
                Installation.CheckInstalled(game);
                using (var dialog = new FlightDialog(new FlightSettings(game))) dialog.ShowDialog(this);
            }
            catch (Exception ex) { MessageBox.Show(this,ex.Message,"無法開啟設定"); }
        };

        Page(play,"開始遊戲");
        Caption(play,"中文副本已就緒",380,8,180,32,15,Aqua).TextAlign = ContentAlignment.MiddleRight;
        section = Caption(play,"",0,86,550,28,17,Muted);
        list.DropDownStyle = ComboBoxStyle.DropDownList;
        list.SetBounds(2,128,556,32);
        list.MaxDropDownItems = 8;
        list.AccessibleName = "值勤紀錄";
        play.Controls.Add(list);
        note = Caption(play,"",0,164,560,44,15,Muted);
        mitchell.Text = "啟用 Mitchell 密技（僅限本次）";
        mitchell.SetBounds(2,252,550,32);
        play.Controls.Add(mitchell);
        shortcuts = Caption(play,"Ctrl + W  摧毀目標       Ctrl + Alt + W  摧毀範圍內的敵機",0,286,560,30,15,Muted);
        installResult = Caption(play,"",0,322,560,50,16,Aqua);
        mitchell.CheckedChanged += delegate { shortcuts.ForeColor = mitchell.Checked ? Aqua : Muted; };
        primary = ActionButton(play,"繼續遊戲",0,380,338,50,true);
        secondary = ActionButton(play,"開始新遊戲",352,380,208,50);
        list.SelectedIndexChanged += delegate {
            bool older = list.SelectedIndex > 0;
            primary.Text = older ? "讀取選定紀錄" : "繼續遊戲";
            note.Text = older ? "將載入選定的進度與呼號，其他紀錄會保留。"
                              : "已選取最近儲存的進度。讀取後，按「返回」離開值勤紀錄。";
        };
        primary.Click += delegate { if (list.SelectedIndex >= 0) StartGame(saves[list.SelectedIndex]); };
        secondary.Click += delegate { StartGame(null); };

        Page(files,"遊戲檔案");
        status = Caption(files,"",360,8,200,32,15,Aqua);
        status.TextAlign = ContentAlignment.MiddleRight;
        fileNote = Caption(files,"",0,72,560,40,15,Muted);
        choices.SetBounds(0,120,560,144);
        choices.AccessibleName = "原版遊戲來源";
        choices.BackColor = Ink;
        choices.BorderStyle = BorderStyle.None;
        choices.IntegralHeight = false;
        choices.ItemHeight = 72;
        choices.DrawMode = DrawMode.OwnerDrawFixed;
        choices.DrawItem += DrawSource;
        choices.SelectedIndexChanged += delegate {
            var source = choices.SelectedItem as GameSource;
            install.Enabled = source != null && !scanning;
            UpdateInstallHint();
        };
        files.Controls.Add(choices);
        empty = Caption(files,"",0,120,560,140,16,Muted);
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.BackColor = Rail;
        empty.Visible = false;
        browse = ActionButton(files,"手動選擇資料夾",0,274,202,40);
        refresh = ActionButton(files,"重新搜尋",212,274,150,40);
        details = ActionButton(files,"查看搜尋位置",372,274,188,40);
        refresh.Click += delegate {
            var selected = choices.SelectedItem as GameSource;
            Search(selected == null ? null : selected.Folder);
        };
        browse.Click += delegate {
            using (var picker = new FolderBrowserDialog { Description = "選擇遊戲安裝目錄或其中的 Kilrathi_Saga 資料夾",
                                                         ShowNewFolderButton = false })
                if (picker.ShowDialog(this) == DialogResult.OK) Search(picker.SelectedPath,true);
        };
        details.Click += delegate { ShowPaths(); };
        installMode = Caption(files,"安裝方式",0,319,110,32,16,Aqua);
        light.SetBounds(118,319,218,32);
        full.SetBounds(344,319,212,32);
        files.Controls.Add(light);
        files.Controls.Add(full);
        import.Text = "匯入原版遊戲進度（保留原版存檔）";
        import.SetBounds(2,351,555,30);
        import.Checked = true;
        files.Controls.Add(import);
        install = ActionButton(files,"",322,386,238,50,true);
        install.Enabled = false;
        install.Click += delegate { Install(); };
        location = Caption(files,"",0,384,318,54,15,Muted);
        light.CheckedChanged += delegate { UpdateInstallHint(); };
        UpdateInstallHint();

        files.Height = play.Height = 494;
        var switchCopy = ActionButton(files,"切換中文副本",0,451,186,40);
        switchCopy.Click += delegate { RunTool(SelectCopy); };
        var localCopy = ActionButton(files,"使用預設副本",196,451,174,40);
        localCopy.Click += delegate { RunTool(() => UseCopy(defaultGame)); };
        var another = ActionButton(files,"另建中文副本",380,451,180,40);
        another.Click += delegate { RunTool(AnotherCopy); };
        activeCopy = Caption(play,"",0,452,560,36,14,Muted);

        FormClosing += (s,e) => { if (busy) e.Cancel = true; };
        string remembered = ReadPreference("copy");
        if (remembered != null && Directory.Exists(remembered)) game = remembered;
        if (Directory.Exists(game))
        {
            try { LoadSaves(); }
            catch (Exception ex) { status.Text = "請檢查副本版本"; startupError = ex.Message; }
        }
        if (saves == null)
        {
            SetReady(false);
            Shown += delegate { if (startupError == null) SelectPage(files); else ShowTool(updates,Updates); };
            play.Visible = false;
            AcceptButton = null;
        }
    }

    bool NeedsLocation(GameSource source)
    {
        return source != null && light.Checked && !String.Equals(Path.GetPathRoot(source.Folder),
            Path.GetPathRoot(defaultGame),StringComparison.OrdinalIgnoreCase);
    }

    void UpdateInstallHint()
    {
        if (saves != null) return;
        var source = choices.SelectedItem as GameSource;
        string prefix = source == null || source.Store == GameSources.Manual ? "" : "從 " + source.Store + " ";
        install.Text = prefix + (light.Checked ? "建立輕量安裝" : "建立完整獨立安裝");
        location.Text = !light.Checked ? "獨立複製遊戲與影片，請預留 7 GB。\r\n原始母帶版另需 6 GB。"
            : NeedsLocation(source)
            ? "啟動器與原版位於不同磁碟。\r\n按建立後，請在原版磁碟選擇位置。"
            : "共用資料與影片，請預留 100 MB。\r\n限同一 NTFS 磁碟，請勿改寫共用檔。";
    }

    void DrawSource(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= choices.Items.Count) return;
        var item = (GameSource)choices.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        var r = e.Bounds;
        r.Height -= 4;
        using (var bg = new SolidBrush(selected ? Surface : Rail)) e.Graphics.FillRectangle(bg,r);
        if (selected)
            using (var mark = new SolidBrush(Aqua)) e.Graphics.FillRectangle(mark,r.Left,r.Top,3,r.Height);
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(e.Graphics,item.Store,e.Font,new Rectangle(12,r.Top+5,100,28),
                              selected ? Aqua : Color.White,flags);
        TextRenderer.DrawText(e.Graphics,item.Summary,e.Font,new Rectangle(120,r.Top+5,r.Width-132,28),
                              Muted,flags | TextFormatFlags.Right);
        TextRenderer.DrawText(e.Graphics,item.Folder,fileNote.Font,new Rectangle(12,r.Top+33,r.Width-24,28),
                              Muted,flags | TextFormatFlags.PathEllipsis);
        e.DrawFocusRectangle();
    }

    async void Search(string path, bool manual = false)
    {
        if (busy || scanning) return;
        if (!manual && path == null) path = ReadPreference("source");
        scanning = true;
        refresh.Enabled = browse.Enabled = details.Enabled = install.Enabled = choices.Enabled = false;
        status.Text = "搜尋中…";
        if (choices.Items.Count == 0)
        {
            choices.Visible = false;
            empty.Visible = true;
            empty.Text = "正在搜尋 GOG 和 Steam 的遊戲資料夾…";
        }
        try
        {
            if (!manual) found = await Task.Run(() => GameSources.Scan(roaming,found,ReadPreference("source")));
            else
            {
                var source = await Task.Run(() => found.Add(GameSources.Manual,path));
                path = source.Folder;
                Remember("source",path);
            }
            if (IsDisposed) return;
            choices.Items.Clear();
            foreach (var source in found.Items) choices.Items.Add(source);
            int selected = found.Items.FindIndex(s => String.Equals(s.Folder,path,StringComparison.OrdinalIgnoreCase));
            if (choices.Items.Count > 0) choices.SelectedIndex = Math.Max(0,selected);
        }
        catch (Exception ex)
        {
            if (!IsDisposed) MessageBox.Show(this,ex.Message,"無法讀取遊戲檔案",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        finally
        {
            scanning = false;
            if (!IsDisposed)
            {
                int count = choices.Items.Count;
                status.Text = count == 0 ? "未找到原版" : "找到 " + count + " 份原版";
                fileNote.Text = count == 0 ? "請手動選擇 30 週年版的遊戲資料夾，或安裝後重新搜尋。"
                    : saves == null ? "選擇原版來源與安裝方式。中文版的設定和存檔會分開保存。"
                                    : "以下是原版的位置。啟動遊戲時仍會使用現有中文副本。";
                if (found == null) found = new GameSources(roaming);
                choices.Visible = count > 0;
                empty.Visible = count == 0;
                empty.Text = "請選擇包含 Kilrathi_Saga 的遊戲資料夾。\r\n目前支援 GOG 和 Steam 的 Windows 30 週年版。";
                refresh.Enabled = browse.Enabled = details.Enabled = true;
                choices.Enabled = count > 0;
                install.Enabled = choices.SelectedIndex >= 0;
            }
        }
    }

    void ShowPaths()
    {
        using (var dialog = new Form { Text = "搜尋位置", Icon = AppIcon, StartPosition = FormStartPosition.CenterParent,
                                      ClientSize = new Size(630,340), MinimizeBox = false })
        {
            var paths = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, Font = Font,
                ScrollBars = ScrollBars.Vertical, BackColor = Ink, ForeColor = Color.White, BorderStyle = BorderStyle.None };
            paths.Text = (saves == null ? "" : "使用中的中文副本\r\n" + game + "\r\n\r\n") +
                         String.Join("\r\n\r\n",found.Log);
            paths.Select(0,0);
            dialog.BackColor = Ink;
            dialog.Padding = new Padding(18);
            dialog.Controls.Add(paths);
            dialog.ShowDialog(this);
        }
    }

    static string Title(byte[] index, FileInfo save)
    {
        int number = Int32.Parse(Path.GetFileNameWithoutExtension(save.Name));
        string fallback = String.Format("第 {0} 欄", number + 1);
        int pos = 24 + 30 * number;
        if (pos + 30 > index.Length || BitConverter.ToInt32(index, pos) != number) return fallback;
        var name = System.Text.Encoding.GetEncoding(1252).GetString(index, pos + 8, 21).Split('\0')[0].Trim();
        return name.Length == 0 || name.Any(Char.IsControl) ? fallback : name;
    }

    void LoadSaves()
    {
        Installation.CheckInstalled(game);
        saves = Installation.Saves(game).ToArray();
        string path = Path.Combine(game, "WSG_NDX.WSG");
        var index = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
        list.Items.Clear();
        primary.BackColor = Aqua;
        secondary.BackColor = Surface;
        secondary.ForeColor = Color.White;
        foreach (var save in saves)
            list.Items.Add(String.Format("{0:yyyy/MM/dd  HH:mm}      {1}", save.LastWriteTime, Title(index, save)));
        list.Enabled = primary.Enabled = saves.Length > 0;
        section.Text = "值勤紀錄  /  " + saves.Length + " 筆存檔";
        if (saves.Length > 0) list.SelectedIndex = 0;
        else
        {
            primary.BackColor = Surface;
            secondary.BackColor = Aqua;
            secondary.ForeColor = Ink;
            note.Text = "目前沒有可讀取的紀錄。請先開始新遊戲，再到主終端機儲存。";
        }
        SetReady(true);
        string type = Installation.Lightweight(game) ? "輕量安裝" : "完整獨立安裝";
        installResult.Text = "";
        activeCopy.Text = type + "　" + game;
        startupError = null;
        import.Visible = install.Visible = false;
        installMode.Text = "另建方式";
        location.SetBounds(0,353,560,86);
        location.Text = "目前副本  /  " + type + "  /  " + saves.Length + " 筆存檔\r\n" + game;
        if (found != null) fileNote.Text = "以下是原版的位置。啟動遊戲時仍會使用現有中文副本。";
        SelectPage(play);
    }

    // ShowDialog blocks input to the launcher without disabling the progress text.
    internal void CopyWithProgress(string subject, Action<Action<int>> copy, bool shared = false)
    {
        string operation = shared ? "正在建立連結及驗證檔案" : "複製中";
        using (var dialog = new Form {
            Text = "銀河飛將 III  ｜  " + operation, StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, ControlBox = false, ShowInTaskbar = false,
            ClientSize = new Size(464,144), Font = Font, BackColor = Ink })
        {
            Caption(dialog,shared ? operation : subject + operation,24,16,316,38,22,Color.White);
            var percent = Caption(dialog,"0%",340,16,100,38,22,Aqua);
            percent.TextAlign = ContentAlignment.MiddleRight;
            var bar = new ProgressBar { AccessibleName = shared ? "連結及驗證進度" : "複製進度", Style = ProgressBarStyle.Continuous };
            bar.SetBounds(24,65,416,16);
            dialog.Controls.Add(bar);
            Caption(dialog,shared ? subject + "與原版共用，驗證時會讀取檔案，不會重複儲存。" :
                "正在複製並驗證檔案，完成後會自動關閉此視窗。",24,93,416,30,15,Muted);
            Action<int> report = n => dialog.Invoke(new Action(() => {
                percent.Text = n + "%";
                bar.Value = n;
            }));
            Task work = null;
            dialog.FormClosing += (s,e) => e.Cancel = work == null || !work.IsCompleted;
            dialog.Shown += delegate {
                work = Task.Run(() => copy(report));
                work.ContinueWith(t => dialog.Close(),TaskScheduler.FromCurrentSynchronizationContext());
            };
            busy = true;
            try { dialog.ShowDialog(this); }
            finally { busy = false; }
            // The task is complete. Propagate any copy failure to the caller.
            work.GetAwaiter().GetResult();
        }
    }

    void Install(string destination = null)
    {
        var selected = choices.SelectedItem as GameSource;
        if (busy || scanning || (saves != null && destination == null) || selected == null) return;
        if (destination == null && NeedsLocation(selected))
        {
            RunTool(AnotherCopy);
            return;
        }
        destination = destination ?? defaultGame;
        string patch = PatchSource();
        bool withSaves = import.Checked;
        bool shared = light.Checked;
        try
        {
            Installation.Idle();
            Installation.InstallSize size = null;
            CopyWithProgress("大型資料與影片",progress => size = Installation.Install(selected.Folder,patch,
                destination,roaming,withSaves,progress,shared),shared);
            UseCopy(destination);
            installResult.Text = (shared ? "輕量安裝完成" : "完整獨立安裝完成") + "　" + size;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,ex.Message,"無法建立副本",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }

    async void StartGame(FileInfo save)
    {
        if (busy) return;
        try
        {
            Installation.Idle();
            Installation.CheckInstalled(game);
            var stores = Installation.Platform.Stores.Where(s => Installation.Platform.Enabled(game,s)).ToArray();
            Installation.SaveSet before = null;
            if (stores.Length != 0)
            {
                try { before = new Installation.SaveSet(game); }
                catch (Exception ex)
                {
                    MessageBox.Show(this,"本次暫停自動複製，仍可遊玩。\r\n"+ex.Message,"存檔管理");
                }
            }
            using (var process = Process.Start(new ProcessStartInfo(Path.Combine(game, Installation.Exe), Installation.Arguments(save, mitchell.Checked,Installation.UseSource(game)))
                { WorkingDirectory = game, UseShellExecute = false }))
            {
                if (before != null)
                {
                    busy = true;
                    Hide();
                    string report;
                    try { report = await Task.Run(() => AfterGame(process,before,stores,roaming,()=>GameSources.Scan(roaming,null))); }
                    catch (Exception ex) { report = "自動複製未完成。\r\n"+ex.Message; }
                    finally { busy = false; }
                    if (report.Length > 0) MessageBox.Show(report,"存檔管理");
                }
            }
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "無法啟動遊戲", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try { Application.Run(new Launcher(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Installation.Folder))); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "銀河飛將 III", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

internal sealed class FlightDialog : Form
{
    readonly Color accent = Color.FromArgb(111, 235, 215);
    readonly Color muted = Color.FromArgb(178, 199, 212);
    readonly Panel preview = new Panel();
    readonly TrackBar opacity, mouseZone, stickZone, range, sensitivity;
    readonly CheckBox invert;

    Label Caption(string text, int x, int y, int w, int h, float size, Color color)
    {
        var label = new Label { Text = text, Font = new Font(Font.FontFamily, size, GraphicsUnit.Pixel),
            ForeColor = color, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        label.SetBounds(x, y, w, h);
        Controls.Add(label);
        return label;
    }

    TrackBar Slider(string title, int y, int min, int max, int value, string unit)
    {
        var label = Caption(title, 30, y, 155, 34, 16, Color.White);
        var number = Caption(value + unit, 480, y, 58, 34, 17, accent);
        number.TextAlign = ContentAlignment.MiddleRight;
        var slider = new TrackBar { Minimum = min, Maximum = max, Value = value,
            AccessibleName = title, LargeChange = max == 10 ? 1 : 5, AutoSize = false,
            TickStyle = TickStyle.None, BackColor = BackColor };
        slider.SetBounds(185, y + 5, 294, 28);
        slider.ValueChanged += delegate { number.Text = slider.Value + unit; };
        slider.EnabledChanged += delegate {
            var dim = Color.FromArgb(114,137,153);
            label.ForeColor = slider.Enabled ? Color.White : dim;
            number.ForeColor = slider.Enabled ? accent : dim;
        };
        Controls.Add(slider);
        return slider;
    }

    CheckBox Toggle(string title, int x, bool value)
    {
        var toggle = new CheckBox { Text = title, Checked = value };
        toggle.SetBounds(x, 478, 235, 34);
        Controls.Add(toggle);
        return toggle;
    }

    Button Command(string title, int x, bool primary)
    {
        var button = new Button { Text = title, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            ForeColor = primary ? BackColor : Color.White,
            BackColor = primary ? accent : Color.FromArgb(25,46,62) };
        button.FlatAppearance.BorderSize = 0;
        button.SetBounds(x, 529, 156, 44);
        Controls.Add(button);
        return button;
    }

    internal FlightDialog(FlightSettings state)
    {
        Icon = Launcher.AppIcon;
        Text = "銀河飛將 III  ｜  飛行設定";
        ClientSize = new Size(566, 600);
        Font = new Font("Microsoft JhengHei UI", 16, GraphicsUnit.Pixel);
        BackColor = Color.FromArgb(12,24,36);
        ForeColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Caption("操控裝置",30,15,155,35,20,accent);
        var device = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "操控裝置" };
        device.Items.AddRange(FlightSettings.Devices);
        device.SetBounds(185,19,351,32);
        Controls.Add(device);
        device.Enabled = state.Device >= 0;
        if (!device.Enabled) device.Items.Add("沿用遊戲設定");
        device.SelectedIndex = device.Enabled ? state.Device : FlightSettings.Devices.Length;
        Caption(device.Enabled ? "與飛行中的 Alt＋O 同步。手把按鍵與控制軸可在「校正搖桿」調整。"
            : "無法辨識操控設定。請在飛行中按 Alt＋O 選擇操控方式並儲存。",30,51,510,30,14,muted);
        opacity = Slider("通話底色不透明度",155,0,100,state.Opacity,"%");
        preview.SetBounds(30,87,506,60);
        preview.Paint += PaintRadio;
        Controls.Add(preview);
        opacity.ValueChanged += delegate { preview.Invalidate(); };
        Caption("滑鼠控制模式",30,206,155,35,20,accent);
        var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "滑鼠控制模式" };
        mode.Items.AddRange(new[] {"傳統（依游標位置轉向）", "相對移動（FPS）"});
        mode.SetBounds(185,210,351,32);
        Controls.Add(mode);
        var hint = Caption("",30,246,510,49,14,muted);
        sensitivity = Slider("相對移動靈敏度",300,25,200,state.Sensitivity,"%");
        mouseZone = Slider("滑鼠死區",343,0,10,state.Mouse,"");
        range = Slider("滑鼠轉向行程",386,10,100,state.Range,"%");
        stickZone = Slider("搖桿死區",429,0,10,state.Stick,"");
        mode.SelectedIndexChanged += delegate {
            bool relative = mode.SelectedIndex == 1;
            sensitivity.Enabled = relative;
            mouseZone.Enabled = range.Enabled = !relative;
            hint.Text = relative
                ? "移動滑鼠才轉向，停手即停止輸入。快速移動仍受戰機轉速限制。\r\n只使用靈敏度，保留傳統模式的死區與行程設定。"
                : "滑鼠離中心越遠，轉向越快。回到中心才停止轉向。\r\n行程越短越靈敏。死區設為 0 仍可能需要移動幾個像素。";
        };
        mode.SelectedIndex = state.Relative ? 1 : 0;
        invert = Toggle("反轉滑鼠 Y 軸",31,state.Invert);
        Caption("全螢幕與輸入法請到「遊戲設定」",272,478,268,34,14,muted);
        Command("還原預設值",30,false).Click += delegate {
            opacity.Value = 55;
            mouseZone.Value = stickZone.Value = 2;
            range.Value = 100;
            mode.SelectedIndex = 0;
            sensitivity.Value = 100;
            invert.Checked = false;
        };
        var cancel = Command("取消",205,false);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        var apply = Command("套用設定",380,true);
        AcceptButton = apply;
        apply.Click += delegate {
            state.Opacity = opacity.Value;
            state.Mouse = mouseZone.Value;
            state.Stick = stickZone.Value;
            state.Range = range.Value;
            state.Relative = mode.SelectedIndex == 1;
            state.Sensitivity = sensitivity.Value;
            state.Invert = invert.Checked;
            if (device.Enabled) state.Device = device.SelectedIndex;
            try { state.Save(); DialogResult = DialogResult.OK; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "無法儲存設定"); }
        };
    }

    void PaintRadio(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        var bounds = preview.ClientRectangle;
        using (var sky = new System.Drawing.Drawing2D.LinearGradientBrush(bounds,
            Color.FromArgb(17,36,69), Color.FromArgb(98,142,160), 15f))
            g.FillRectangle(sky, bounds);
        var stars = new Random(3);
        for (int i=0; i<95; ++i) {
            int size = i%7 == 0 ? 2 : 1;
            g.FillRectangle(Brushes.White, stars.Next(bounds.Width), stars.Next(bounds.Height), size, size);
        }
        int cy = bounds.Height / 2, cx = bounds.Width / 2;
        using (var plate = new SolidBrush(Color.FromArgb((opacity.Value*255+50)/100,7,19,33)))
            g.FillRectangle(plate, cx-188, cy-22, 376, 44);
        const string message = "勝利號：上校，准許降落。";
        using (var face = new Font(Font.FontFamily, 21, GraphicsUnit.Pixel))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            for (int dx = -1; dx <= 1; ++dx)
                for (int dy = -1; dy <= 1; ++dy)
                    g.DrawString(message,face,Brushes.Black,cx+dx,cy+dy,format);
            g.DrawString(message,face,Brushes.White,cx,cy,format);
        }
    }
}
