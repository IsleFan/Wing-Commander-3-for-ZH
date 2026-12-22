using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class Launcher
{
    static readonly string[] Commands = {
        "航行|A|自動導航／獲准後自動降落","航行|N|導航地圖","航行|J|跳躍",
        "航行|= / −|加速／減速","航行|Backspace|完全停止","航行|\\|全速",
        "航行|Tab|按住後燃，放開解除","航行|~|持續後燃，再按解除（不用 Shift）",
        "航行|Caps Lock|按住側滑，放開解除","航行|/|自動側滑，再按解除",
        "航行|方向鍵|俯仰與轉向","航行|Insert / Delete|向左／向右翻滾","航行|Shift|按住加快轉向",
        "戰鬥|Space|發射機砲","戰鬥|Enter|發射飛彈","戰鬥|T|切換目標","戰鬥|L|鎖定目標",
        "戰鬥|Y|鎖定最近敵機並匹配航速","戰鬥|G|切換機砲","戰鬥|F|全砲齊射",
        "戰鬥|M|切換飛彈","戰鬥|E|投放誘餌","戰鬥|Ctrl + C|隱形（支援的機型）",
        "戰鬥|Ctrl + E|彈射逃生","戰鬥|Ctrl + A|切換自動追蹤","戰鬥|Ctrl + S|切換智慧瞄準",
        "通訊|C|通訊頻道，依畫面數字選擇對象與指令","通訊|Alt + B|僚機分散攻擊",
        "通訊|Alt + F|僚機重新編隊","通訊|Alt + D|要求僚機回報","通訊|Alt + H|請求掩護",
        "通訊|Alt + A|命令僚機攻擊目前目標","通訊|Alt + T|挑釁敵人",
        "儀表|S|護盾","儀表|D|損傷","儀表|W|武器","儀表|P|能源分配","儀表|0|切換顯示器",
        "儀表|F1 / F2 / F3|前方／左側／右側視角","儀表|F4|後方砲塔","儀表|F5|追尾鏡頭",
        "其他|Alt + O|飛行選項","其他|Alt + P|暫停","其他|Alt + X|離開遊戲，Y 確認、N 取消",
        "其他|Alt + M|音樂開關","其他|Ctrl + M|音效開關","其他|Alt + ↑ / ↓|音樂音量",
        "其他|Ctrl + ↑ / ↓|音效音量","其他|Ctrl + W|摧毀目標（需啟用 Mitchell）",
        "其他|Ctrl + Alt + W|摧毀範圍內敵機（需啟用 Mitchell）"
    };

    void Manual()
    {
        var query = new TextBox {AccessibleName="搜尋按鍵或操作"};
        query.SetBounds(0,81,333,32);
        extra.Controls.Add(query);
        var category = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, AccessibleName="操作類別" };
        category.Items.AddRange(new[] {"所有快捷鍵","航行","戰鬥","通訊","儀表","其他"});
        category.SetBounds(345,80,212,32);
        category.SelectedIndex=0;
        extra.Controls.Add(category);
        var table = new ListView {View=View.Details, FullRowSelect=true, HeaderStyle=ColumnHeaderStyle.Nonclickable,
            MultiSelect=false, BackColor=Rail, ForeColor=Color.White, BorderStyle=BorderStyle.None};
        table.Columns.Add("按鍵",160);
        table.Columns.Add("功能",373);
        table.SetBounds(0,254,558,181);
        extra.Controls.Add(table);
        Action render = delegate {
            table.BeginUpdate();
            table.Items.Clear();
            string filter = query.Text.Trim();
            foreach (var row in Commands)
            {
                var fields = row.Split('|');
                if (category.SelectedIndex>0 && category.Text!=fields[0]) continue;
                if (row.IndexOf(filter,StringComparison.OrdinalIgnoreCase)<0) continue;
                table.Items.Add(new ListViewItem(new[] {fields[1],fields[2]}));
            }
            if (table.Items.Count==0) table.Items.Add("找不到操作");
            table.EndUpdate();
        };
        query.TextChanged += delegate { render(); };
        category.SelectedIndexChanged += delegate { render(); };
        int y = 121;
        foreach (string row in new[] {"~ 0 − = Backspace Tab Caps_Lock /", "W E T Y P A S D F G L", "C M N J Space Enter"})
        {
            int x=0;
            foreach (string key in row.Split(' '))
            {
                string label = key.Replace('_',' ');
                int w = key.Length>1 ? (key.Length>6 ? 109 : 80) : 40;
                var button=ActionButton(extra,label,x,y,w,34);
                button.ForeColor=Aqua;
                button.Click += delegate { category.SelectedIndex=0; query.Text=label; };
                x += w+5;
            }
            y+=41;
        }
        Command("清除篩選",393,203,164,delegate { query.Clear(); category.SelectedIndex=0; });
        Info("點選上方按鍵或輸入關鍵字查詢。讀檔後按「返回」回到艦上。\r\n若無中文字幕，請在遊戲內開啟字幕並選英文。",442,55);
        render();
    }

    void Gallery()
    {
        var movies = Installation.Library(game);
        Info("劇情短片  /  " + movies.Count + " 段  ·  " +
            (new FlightSettings(game).SourceMovies ? "原始母帶版" : "母帶升頻版"),74,33,true);
        Info("依影片編號或中文台詞搜尋。清單包含未經歷的分支與結局。",110,30);
        var search = new TextBox { AccessibleName="搜尋影片編號或中文台詞" };
        search.SetBounds(0,155,557,30);
        extra.Controls.Add(search);
        var results = new ListBox { BackColor=Rail,ForeColor=Color.White,BorderStyle=BorderStyle.None,
            IntegralHeight=false, AccessibleName="中文字幕影片" };
        results.SetBounds(0,199,558,223);
        extra.Controls.Add(results);
        var count = Caption(extra,"",0,446,270,44,15,Muted);
        Action playClip = delegate {
            var clip = results.SelectedItem as Clip;
            if (clip == null) return;
            using (var screen = new Cinema(clip)) screen.ShowDialog(this);
        };
        var button=Command("播放選定影片",335,447,223,playClip,true);
        results.DoubleClick += delegate { RunTool(playClip); };
        results.SelectedIndexChanged += delegate {button.Enabled=results.SelectedIndex>=0;};
        Action filter = delegate {
            string key=search.Text.Trim();
            results.BeginUpdate();
            results.Items.Clear();
            foreach (var movie in movies)
                if (movie.Match(key)) results.Items.Add(movie);
            button.Enabled=results.Items.Count>0;
            if (button.Enabled) results.SelectedIndex=0;
            results.EndUpdate();
            count.Text="找到 " + results.Items.Count + " 段影片";
        };
        search.TextChanged += delegate { filter(); };
        filter();
    }
}

internal static partial class Installation
{
    internal static List<Clip> Library(string game)
    {
        CheckInstalled(game);
        foreach (string file in new[] {"libvlc.dll","libvlccore.dll"}) Verify(game,file,Original[file]);
        var clips = new List<Clip>();
        bool source = UseSource(game);
        foreach (string path in Patch.Keys.Where(n => n.EndsWith(".en.srt")).OrderBy(n=>n))
        {
            var clip = new Clip(game,source ? SourceFolder + "/" + path.Substring(Upscaled.Length) : path);
            if (File.Exists(clip.Movie) && File.Exists(clip.Subtitles)) clips.Add(clip);
        }
        return clips;
    }
}
