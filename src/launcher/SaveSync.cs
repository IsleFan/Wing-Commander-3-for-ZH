using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Platform = Installation.Platform;
using SaveSet = Installation.SaveSet;

internal sealed partial class Launcher
{
    const string CloudNotice = "本機複製完成後，請在平台用戶端確認雲端同步狀態。";

    void PlatformPage()
    {
        var sources = GameSources.Scan(roaming,null);
        SaveSet local = null;
        string status;
        try { local = new SaveSet(game); status = local.Summary; }
        catch (Exception ex) { status = ex.Message; }
        Info("中文副本　"+status,75,40,true).Width=408;
        Command("返回備份",420,74,140,()=>ShowTool(backups,Backups));
        Info(game,116,25);
        int y=152;
        foreach (string store in Platform.Stores)
        {
            PlatformRow(store,sources,local,y);
            y+=139;
        }
        Info("整組複製手動存檔與索引，覆寫前先備份。Steam 也可能同步 GOG 的存檔。\r\n"+CloudNotice,434,60);
    }

    void PlatformRow(string store,GameSources sources,SaveSet local,int y)
    {
        var line = new Panel { BackColor=Color.FromArgb(54,86,102) };
        line.SetBounds(0,y,560,1);
        extra.Controls.Add(line);
        var title = Info(store,y+9,30,true);
        var path = Info("",y+41,28);
        bool enabled = Platform.Enabled(game,store);
        var auto = Toggle("離開遊戲後自動複製",y+78,enabled);
        auto.SetBounds(332,y+76,228,42);
        auto.AutoCheck = false;
        Platform platform = null;
        try
        {
            platform = new Platform(game,store,sources,roaming);
            var remote = new SaveSet(platform.Target);
            path.Text = platform.Target;
            bool equal = local != null && local.Content == remote.Content;
            bool paused = enabled && (local == null || !platform.Agreed(local,remote));
            title.Text += "　"+remote.Summary+(paused ? "　自動複製暫停" :
                equal && local.Count>0 ? "　進度相同" : "");
            if (paused) title.ForeColor=Color.FromArgb(255,203,123);
            auto.Enabled = enabled || local != null;
            var send = Command("複製到 "+store,0,y+76,153,()=>CopySaves(platform,true));
            var receive = Command("從 "+store+" 匯入",164,y+76,153,()=>CopySaves(platform,false));
            send.Enabled = local != null && local.Count>0;
            receive.Enabled = local != null && remote.Count>0;
            foreach (var button in new[] {send,receive}.Where(b=>!b.Enabled))
                button.Paint += (s,e)=>PaintDisabled(button,e.Graphics);
        }
        catch (Exception ex)
        {
            path.Text = ex.Message;
            auto.Enabled = enabled;
            if (enabled) title.Text += "　自動複製暫停";
        }
        auto.Click += delegate { RunTool(delegate {
            if (enabled) Platform.Disable(game,store);
            else platform.Enable(Confirm);
            ShowTool(backups,PlatformPage);
        }); };
    }

    void CopySaves(Platform platform,bool export)
    {
        string message = platform.Transfer(export,Confirm);
        if (message != null)
        {
            if (!export) LoadSaves();
            MessageBox.Show(this,message+"\r\n\r\n"+CloudNotice,"存檔管理");
        }
        ShowTool(backups,PlatformPage);
    }

    internal static string AfterGame(Process process,SaveSet before,string[] stores,string roaming,Func<GameSources> scan)
    {
        process.WaitForExit();
        if (process.ExitCode != 0) return "遊戲未正常結束，本次略過自動複製。";
        string game = before.Folder;
        if (new SaveSet(game).Content == before.Content) return "";
        var sources = scan();
        var messages = new List<string>();
        foreach (string store in stores.Where(s=>Platform.Enabled(game,s)))
        {
            try
            {
                var platform = new Platform(game,store,sources,roaming);
                string message = platform.Transfer(true,null,before);
                if (message != null) messages.Add(message);
            }
            catch (Exception ex) { messages.Add(store+"　自動複製暫停。"+ex.Message); }
        }
        return messages.Count == 0 ? "" : String.Join("\r\n\r\n",messages)+"\r\n\r\n"+CloudNotice;
    }
}
