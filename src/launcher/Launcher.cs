using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Launcher : Form
{
    static readonly Color Ink = Color.FromArgb(12, 24, 36);
    static readonly Color Rail = Color.FromArgb(17, 34, 49);
    static readonly Color Surface = Color.FromArgb(25, 46, 62);
    static readonly Color Aqua = Color.FromArgb(111, 235, 215);
    static readonly Color Muted = Color.FromArgb(178, 199, 212);
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "wc3w_en");
    readonly string game;
    readonly Panel play = new Panel(), files = new Panel(), help = new Panel();
    readonly Button home, sources, settings, guide, quit, primary, secondary, browse, refresh, install, details;
    readonly Label section, note, shortcuts, fileNote, status, location, empty;
    readonly ComboBox list = new ComboBox();
    readonly ProgressBar bar = new ProgressBar();
    readonly CheckBox import = new CheckBox(), mitchell = new CheckBox();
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
        var button = ActionButton(this,name,12,y,166,48);
        button.BackColor = Rail;
        button.FlatAppearance.MouseOverBackColor = Surface;
        button.Paint += (s,e) => {
            if (!button.Enabled)
            {
                e.Graphics.Clear(Rail);
                TextRenderer.DrawText(e.Graphics,button.Text,button.Font,button.ClientRectangle,
                    Color.FromArgb(115,143,159),TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            if (button.ForeColor == Aqua)
                using (var mark = new SolidBrush(Aqua)) e.Graphics.FillRectangle(mark,0,0,3,button.Height);
        };
        return button;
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

    void SelectPage(Panel page)
    {
        play.Visible = page == play;
        files.Visible = page == files;
        help.Visible = page == help;
        foreach (var nav in new[] { home, sources, guide })
        {
            bool active = nav == (page == play ? home : page == files ? sources : guide);
            nav.ForeColor = active ? Aqua : Muted;
            nav.BackColor = active ? Surface : Rail;
        }
        AcceptButton = page == play ? (primary.Enabled ? primary : secondary) : null;
        if (page == files && found == null && !scanning) Search(null);
    }

    internal Launcher(string directory)
    {
        game = directory;
        Text = "銀河飛將 III  ｜  正體中文版";
        Font = new Font("Microsoft JhengHei UI",16,GraphicsUnit.Pixel);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Ink;
        ForeColor = Color.White;
        ClientSize = new Size(814,484);
        DoubleBuffered = true;
        Paint += (s,e) => {
            using (var brush = new SolidBrush(Rail)) e.Graphics.FillRectangle(brush,0,0,home.Right+home.Left,ClientSize.Height);
        };
        Caption(this,"WING COMMANDER",22,32,150,20,13,Aqua).BackColor = Rail;
        Caption(this,"銀河飛將 III",20,54,166,38,25,Color.White).BackColor = Rail;
        Caption(this,"正體中文版   /   P11",22,96,155,22,14,Muted).BackColor = Rail;
        home = Nav("開始遊戲",150);
        sources = Nav("遊戲檔案",204);
        settings = Nav("飛行設定",258);
        guide = Nav("操作說明",312);
        quit = Nav("離開啟動器",410);
        home.Click += delegate { SelectPage(play); };
        sources.Click += delegate { SelectPage(files); };
        guide.Click += delegate { SelectPage(help); };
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
            install.Text = source == null || source.Store == GameSources.Manual ? "建立中文副本" : "從 " + source.Store + " 建立中文副本";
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
        import.Text = "複製原版存檔，保留原有進度";
        import.SetBounds(2,328,555,32);
        import.Checked = true;
        files.Controls.Add(import);
        install = ActionButton(files,"建立中文副本",322,380,238,50,true);
        install.Enabled = false;
        install.Click += delegate { Install(); };
        bar.SetBounds(0,397,560,16);
        bar.Visible = false;
        files.Controls.Add(bar);
        location = Caption(files,"請預留 7 GB 空間",0,380,310,50,15,Muted);

        Page(help,"操作說明");
        Caption(help,"01    遊戲檔案",0,84,550,30,18,Aqua);
        Caption(help,"選擇 GOG 或 Steam 的 30 週年版，建立獨立中文副本。\r\n找不到遊戲時，請手動選擇安裝目錄或 Kilrathi_Saga。",0,120,555,58,16,Muted);
        Caption(help,"02    讀取進度",0,198,550,30,18,Aqua);
        Caption(help,"在「開始遊戲」選擇存檔，進入值勤紀錄後按「返回」。\r\n遊戲內請開啟字幕，語言選英文。中文進度只存在副本內。",0,234,555,58,16,Muted);
        Caption(help,"03    艦內移動與飛行",0,312,550,30,18,Aqua);
        Caption(help,"在主終端機的「控制設定」→「其他設定」取消勾選「艦內轉場動畫」，\r\n即可略過電梯等移動動畫。在「飛行設定」可調整通話底色和操控死區。\r\n在艦上按 Alt + X，再按 Y 離開或 N 取消。",0,346,560,82,15,Muted);

        FormClosing += (s,e) => { if (busy) e.Cancel = true; };
        if (Directory.Exists(game)) LoadSaves();
        else
        {
            home.Enabled = settings.Enabled = false;
            Shown += delegate { SelectPage(files); };
            play.Visible = help.Visible = false;
            AcceptButton = null;
        }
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
            if (!manual) found = await Task.Run(() => GameSources.Scan(roaming,found));
            else
            {
                var source = await Task.Run(() => found.Add(GameSources.Manual,path));
                path = source.Folder;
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
                    : saves == null ? "請確認要複製的原版。原有遊戲和存檔都會保留。"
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
        using (var dialog = new Form { Text = "搜尋位置", StartPosition = FormStartPosition.CenterParent,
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
        home.Enabled = settings.Enabled = true;
        import.Visible = install.Visible = bar.Visible = false;
        location.SetBounds(0,333,560,96);
        location.Text = "使用中的中文副本  /  " + saves.Length + " 筆存檔\r\n" + game;
        if (found != null) fileNote.Text = "以下是原版的位置。啟動遊戲時仍會使用現有中文副本。";
        SelectPage(play);
    }

    async void Install()
    {
        var selected = choices.SelectedItem as GameSource;
        if (busy || scanning || saves != null || selected == null) return;
        busy = true;
        bool withSaves = import.Checked;
        sources.Enabled = guide.Enabled = quit.Enabled = choices.Enabled = false;
        browse.Enabled = refresh.Enabled = details.Enabled = import.Enabled = false;
        install.Visible = location.Visible = false;
        bar.Value = 0;
        bar.Visible = true;
        string previous = fileNote.Text;
        fileNote.Text = "正在核對並複製遊戲和高畫質影片，請稍候。";
        try
        {
            await Task.Run(() => Installation.Install(selected.Folder,Path.Combine(root,"Patch"),game,roaming,
                withSaves,n => Invoke(new Action(() => bar.Value = n))));
            LoadSaves();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,ex.Message,"無法建立副本",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            if (Directory.Exists(game)) { busy = false; Close(); return; }
            fileNote.Text = previous;
            install.Visible = true;
        }
        finally
        {
            busy = false;
            bar.Visible = false;
            location.Visible = sources.Enabled = guide.Enabled = quit.Enabled = choices.Enabled = true;
            browse.Enabled = refresh.Enabled = details.Enabled = import.Enabled = true;
        }
    }

    void StartGame(FileInfo save)
    {
        try
        {
            Installation.CheckInstalled(game);
            Process.Start(new ProcessStartInfo(Path.Combine(game, Installation.Exe), Installation.Arguments(save, mitchell.Checked))
                { WorkingDirectory = game, UseShellExecute = false });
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
    readonly TrackBar opacity, mouseZone, stickZone, range;
    readonly CheckBox invert, windowed;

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
        Caption(title, 30, y, 155, 34, 16, Color.White);
        var number = Caption(value + unit, 480, y, 58, 34, 17, accent);
        number.TextAlign = ContentAlignment.MiddleRight;
        var slider = new TrackBar { Minimum = min, Maximum = max, Value = value,
            AccessibleName = title, LargeChange = max == 10 ? 1 : 5, AutoSize = false,
            TickStyle = TickStyle.None, BackColor = BackColor };
        slider.SetBounds(185, y + 5, 294, 28);
        slider.ValueChanged += delegate { number.Text = slider.Value + unit; };
        Controls.Add(slider);
        return slider;
    }

    CheckBox Toggle(string title, int x, bool value)
    {
        var toggle = new CheckBox { Text = title, Checked = value };
        toggle.SetBounds(x, 409, 235, 34);
        Controls.Add(toggle);
        return toggle;
    }

    Button Command(string title, int x, bool primary)
    {
        var button = new Button { Text = title, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            ForeColor = primary ? BackColor : Color.White,
            BackColor = primary ? accent : Color.FromArgb(25,46,62) };
        button.FlatAppearance.BorderSize = 0;
        button.SetBounds(x, 468, 156, 44);
        Controls.Add(button);
        return button;
    }

    internal FlightDialog(FlightSettings state)
    {
        Text = "銀河飛將 III  ｜  飛行設定";
        ClientSize = new Size(566, 540);
        Font = new Font("Microsoft JhengHei UI", 16, GraphicsUnit.Pixel);
        BackColor = Color.FromArgb(12,24,36);
        ForeColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Caption("通話字幕",30,15,160,36,22,accent);
        Caption("底色預覽",410,18,126,30,14,muted).TextAlign = ContentAlignment.MiddleRight;
        opacity = Slider("背景不透明度",155,0,100,state.Opacity,"%");
        preview.SetBounds(30,59,506,88);
        preview.Paint += PaintRadio;
        Controls.Add(preview);
        opacity.ValueChanged += delegate { preview.Invalidate(); };
        Caption("飛行控制",30,206,300,35,22,accent);
        mouseZone = Slider("滑鼠死區",248,0,10,state.Mouse,"");
        stickZone = Slider("搖桿死區",291,0,10,state.Stick,"");
        range = Slider("滑鼠轉向行程",334,10,100,state.Range,"%");
        Caption("死區設為 0 可消除中央死區。行程越短，滑鼠移動越少就能轉到底。",30,371,512,28,14,muted);
        invert = Toggle("反轉滑鼠 Y 軸",31,state.Invert);
        windowed = Toggle("視窗模式",295,state.Windowed);
        Command("還原預設值",30,false).Click += delegate {
            opacity.Value = 55;
            mouseZone.Value = stickZone.Value = 2;
            range.Value = 100;
            invert.Checked = windowed.Checked = false;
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
            state.Invert = invert.Checked;
            state.Windowed = windowed.Checked;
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
        using (var plate = new SolidBrush(Color.FromArgb((opacity.Value*255+50)/100,7,19,33)))
            g.FillRectangle(plate, 65, 22, 376, 44);
        const string message = "勝利號：上校，准許降落。";
        using (var face = new Font(Font.FontFamily, 21, GraphicsUnit.Pixel))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            for (int dx = -1; dx <= 1; ++dx)
                for (int dy = -1; dy <= 1; ++dy)
                    g.DrawString(message,face,Brushes.Black,253+dx,44+dy,format);
            g.DrawString(message,face,Brushes.White,253,44,format);
        }
    }
}
