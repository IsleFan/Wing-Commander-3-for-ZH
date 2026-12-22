using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed class Clip
{
    internal readonly string Folder, Movie, Subtitles;
    string script;
    internal Clip(string game, string path)
    {
        Folder = game;
        Subtitles = Path.Combine(game,path);
        Movie = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Subtitles)),Path.GetFileName(path).Replace(".en.srt",".mp4"));
    }
    internal string Script { get { return script ?? (script = File.ReadAllText(Subtitles,Encoding.UTF8)); } }
    internal bool Match(string key)
    {
        return Path.GetFileName(Movie).IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0 ||
               Script.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0;
    }
    public override string ToString() { return Path.GetFileNameWithoutExtension(Movie); }
}

// Use the game's 32-bit libVLC. A separate caption row avoids system subtitle
// font and encoding differences, including after a seek.
internal sealed class Cinema : Form
{
    const string VLC = "libvlc.dll";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadLibraryEx(string path,IntPtr file,int flags);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr library);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libvlc_new(int n,IntPtr args);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_release(IntPtr vlc);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libvlc_media_new_path(IntPtr vlc,byte[] path);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_add_option(IntPtr m,string option);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_release(IntPtr m);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libvlc_media_player_new_from_media(IntPtr m);
    // The game's stripped-down VLC ships only the vmem video output.
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint Format(ref IntPtr user,IntPtr chroma,ref uint w,ref uint h,out uint pitch,out uint lines);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr LockFrame(IntPtr user,IntPtr planes);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void DisplayFrame(IntPtr user,IntPtr picture);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_video_set_format_callbacks(IntPtr p,Format format,IntPtr cleanup);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_video_set_callbacks(IntPtr p,LockFrame acquire,IntPtr unlock,DisplayFrame display,IntPtr user);
    [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")] static extern void CopyMemory(IntPtr to,IntPtr from,UIntPtr n);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern int libvlc_media_player_play(IntPtr p);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_set_pause(IntPtr p,int paused);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern long libvlc_media_player_get_time(IntPtr p);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern long libvlc_media_player_get_length(IntPtr p);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern int libvlc_media_player_get_state(IntPtr p);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_set_time(IntPtr p,long ms);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_stop(IntPtr p);
    [DllImport(VLC,CallingConvention=CallingConvention.Cdecl)] static extern void libvlc_media_player_release(IntPtr p);
    IntPtr library, instance, player;
    readonly Timer timer = new Timer {Interval=40};
    readonly PictureBox image = new PictureBox {Dock=DockStyle.Fill,BackColor=Color.Black};
    readonly object frameLock = new object();
    readonly Format format;
    readonly LockFrame acquire;
    readonly DisplayFrame display;
    // VLC can request 1090 lines for 1080p content, rounded to 1120 below.
    const int Capacity = 1920*1120*4;
    IntPtr memory, back, front;
    int width,height,stride;
    bool available;
    internal int Frames {get; private set;}
    readonly Label caption = new Label {Dock=DockStyle.Bottom,Height=85,TextAlign=ContentAlignment.MiddleCenter,
        Font=new Font("Microsoft JhengHei UI",20,GraphicsUnit.Pixel),UseMnemonic=false};
    readonly TrackBar position = new TrackBar {Dock=DockStyle.Fill,TickStyle=TickStyle.None,Maximum=1000};
    readonly Button pause = new Button {Dock=DockStyle.Left,Width=90,Text="暫停",FlatStyle=FlatStyle.Flat};
    readonly Label time = new Label {Dock=DockStyle.Right,Width=144,TextAlign=ContentAlignment.MiddleCenter};
    readonly Clip clip;
    readonly Cue[] cues;
    bool dragging, paused;
    struct Cue { public long start,end; public string text; }
    static long Ms(string s) { return (long)TimeSpan.Parse(s.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture).TotalMilliseconds; }
    internal Cinema(Clip item)
    {
        Icon = Launcher.AppIcon;
        clip=item;
        format=Prepare;
        acquire=delegate(IntPtr user,IntPtr planes){ Marshal.WriteIntPtr(planes,back);return IntPtr.Zero; };
        display=delegate {
            lock(frameLock) {
                CopyMemory(front,back,(UIntPtr)(stride*height));
                available=true;
                Frames++;
            }
        };
        image.Paint+=PaintFrame;
        cues=Regex.Split(item.Script.Trim(),@"\r?\n\s*\r?\n").Select(block=>{
            var lines=block.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            var span=lines[1].Split(new[]{" --> "},StringSplitOptions.None);
            return new Cue{start=Ms(span[0]),end=Ms(span[1]),text=String.Join(" ",lines.Skip(2))};
        }).ToArray();
        Text="影片鑑賞室  /  "+item+"　　Esc 返回";
        StartPosition=FormStartPosition.CenterParent;
        MinimumSize=new Size(630,430);
        ClientSize=new Size(960,675);
        BackColor=Color.FromArgb(12,24,36);
        ForeColor=Color.White;
        var bar=new Panel {Dock=DockStyle.Bottom,Height=42};
        bar.Controls.AddRange(new Control[]{position,pause,time});
        Controls.AddRange(new Control[]{image,caption,bar});
        KeyPreview=true;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape) Close();};
        Shown+=delegate {
            try { Start(); }
            catch(Exception ex){MessageBox.Show(this,ex.Message,"無法播放");Close();}
        };
        pause.Click+=delegate {
            if (player==IntPtr.Zero) return;
            paused=!paused;
            libvlc_media_player_set_pause(player,paused ? 1 : 0);
            pause.Text=paused ? "繼續" : "暫停";
        };
        position.MouseDown+=delegate {dragging=true;};
        position.MouseUp+=delegate {dragging=false;Seek();};
        position.Scroll+=delegate {if(!dragging) Seek();};
        timer.Tick+=delegate { UpdateFrame(); };
        FormClosing+=delegate { Stop(); };
    }

    internal string At(long ms) { return cues.FirstOrDefault(c=>ms>=c.start && ms<c.end).text ?? ""; }

    uint Prepare(ref IntPtr user,IntPtr chroma,ref uint w,ref uint h,out uint pitch,out uint lines)
    {
        lines=pitch=0;
        if(w==0 || h==0 || w>1920 || h>1120) return 0;
        Marshal.WriteInt32(chroma,0x41524742); // BGRA
        pitch=(w*4+31)&~31u;
        lines=(h+31)&~31u;
        lock(frameLock) { width=(int)w; height=(int)h; stride=(int)pitch; available=false; }
        return 1;
    }

    void PaintFrame(object sender,PaintEventArgs e)
    {
        lock(frameLock)
        {
            if (!available) return;
            float scale=Math.Min((float)image.Width/width,(float)image.Height/height);
            int w=(int)(width*scale),h=(int)(height*scale);
            using(var frame=new Bitmap(width,height,stride,PixelFormat.Format32bppRgb,front))
                e.Graphics.DrawImage(frame,(image.Width-w)/2,(image.Height-h)/2,w,h);
        }
    }

    void Start()
    {
        library=LoadLibraryEx(Path.Combine(clip.Folder,VLC),IntPtr.Zero,8);
        if (library==IntPtr.Zero) throw new IOException("無法載入副本的影片播放器。");
        instance=libvlc_new(0,IntPtr.Zero);
        if (instance==IntPtr.Zero) throw new IOException("無法初始化影片播放器。");
        var m=libvlc_media_new_path(instance,Encoding.UTF8.GetBytes(clip.Movie+"\0"));
        if(m==IntPtr.Zero) throw new IOException("無法開啟影片。");
        try {
            libvlc_media_add_option(m,":no-sub-autodetect-file");
            libvlc_media_add_option(m,":no-video-title-show");
            player=libvlc_media_player_new_from_media(m);
        } finally {libvlc_media_release(m);}
        if (player==IntPtr.Zero) throw new IOException("無法建立播放工作階段。");
        memory=Marshal.AllocHGlobal(Capacity*2+31);
        back=IntPtr.Add(memory,(-memory.ToInt32())&31);
        front=IntPtr.Add(back,Capacity);
        libvlc_video_set_callbacks(player,acquire,IntPtr.Zero,display,IntPtr.Zero);
        libvlc_video_set_format_callbacks(player,format,IntPtr.Zero);
        if (libvlc_media_player_play(player)!=0) throw new IOException("影片無法播放。");
        timer.Start();
    }
    void Seek()
    {
        if(player==IntPtr.Zero) return;
        long duration=libvlc_media_player_get_length(player);
        if(duration>0) libvlc_media_player_set_time(player,duration*position.Value/1000);
    }
    void UpdateFrame()
    {
        image.Invalidate();
        int state=libvlc_media_player_get_state(player);
        if (state==6 || state==7) {
            timer.Stop();
            if(state==7) MessageBox.Show(this,"影片解碼失敗。");
            Close(); return;
        }
        long ms=libvlc_media_player_get_time(player), duration=libvlc_media_player_get_length(player);
        caption.Text=At(ms);
        if (ms>=0 && duration>0)
        {
            if(!dragging) position.Value=(int)Math.Min(1000,ms*1000/duration);
            time.Text=String.Format("{0:mm\\:ss} / {1:mm\\:ss}",TimeSpan.FromMilliseconds(ms),TimeSpan.FromMilliseconds(duration));
        }
    }
    void Stop()
    {
        timer.Stop();
        if(player!=IntPtr.Zero) {libvlc_media_player_stop(player);libvlc_media_player_release(player);player=IntPtr.Zero;}
        if(instance!=IntPtr.Zero) {libvlc_release(instance);instance=IntPtr.Zero;}
        if(memory!=IntPtr.Zero) {available=false;Marshal.FreeHGlobal(memory);memory=IntPtr.Zero;}
        if(library!=IntPtr.Zero) {FreeLibrary(library);library=IntPtr.Zero;}
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) { Stop();timer.Dispose(); }
        base.Dispose(disposing);
    }
}
