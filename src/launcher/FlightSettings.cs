using System;
using System.IO;
using System.Runtime.InteropServices;

// Use the same section names and profile API as wc3enh. The two DEAD_ZONE
// entries belong to different devices. Never replace keys globally.
internal sealed class FlightSettings
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetPrivateProfileInt(string section, string name, int fallback, string path);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool WritePrivateProfileString(string section, string name, string value, string path);

    readonly string path;
    readonly string defaults;
    readonly string flightOptions;
    int savedDevice;
    internal static readonly string[] Devices = { "鍵盤", "滑鼠", "搖桿／手把" };
    internal int Device;
    internal int Opacity, Mouse, Stick, Range, Sensitivity;
    internal bool Invert, Windowed, Relative, DisableIme;

    // Alt+O stores 36 little-endian DWORDs. The first five are mutually
    // exclusive: keyboard, mouse, joystick, Thrustmaster, FS Pro.
    static int ReadDevice(byte[] data)
    {
        if (data.Length != 144) return -1;
        int selected = -1;
        for (int i=0; i<5; i++)
        {
            int value = BitConverter.ToInt32(data,i*4);
            if (value == 0) continue;
            if (value != 1 || selected >= 0) return -1;
            selected = Math.Min(i,2);
        }
        return selected;
    }

    int Read(string section, string name, int fallback, int low, int high)
    {
        int initial = GetPrivateProfileInt(section, name, fallback, defaults);
        return Math.Max(low, Math.Min(high, GetPrivateProfileInt(section, name, initial, path)));
    }

    internal FlightSettings(string game)
    {
        path = Path.GetFullPath(Path.Combine(game, "wc3w_en_ingame.ini"));
        defaults = Path.GetFullPath(Path.Combine(game, "wc3w_en.ini"));
        flightOptions = Path.Combine(game, "SFOSAVED.DAT");
        Device = savedDevice = File.Exists(flightOptions) ? ReadDevice(File.ReadAllBytes(flightOptions)) : -1;
        DisableIme = Read("WC3_ZH","DISABLE_IME",1,0,1) == 1;
        Opacity = Read("WC3_ZH", "RADIO_OPACITY", 55, 0, 100);
        Mouse = Read("MOUSE", "DEAD_ZONE", 2, 0, 10);
        Stick = Read("MAIN", "DEAD_ZONE", 2, 0, 10);
        Range = Read("MOUSE", "AXIS_LIMIT_PERCENTAGE", 100, 10, 100);
        Relative = Read("WC3_ZH", "RELATIVE_MOUSE", 0, 0, 1) == 1;
        Sensitivity = Read("WC3_ZH", "MOUSE_SENSITIVITY", 100, 25, 200);
        Invert = Read("MOUSE", "INVERT_Y_AXIS", 0, 0, 1) == 1;
        Windowed = Read("MAIN", "WINDOWED", 0, 0, 1) == 1;
    }

    static void Write(string file, string section, string key, int value)
    {
        if (!WritePrivateProfileString(section, key, value.ToString(), file) ||
            GetPrivateProfileInt(section, key, -1, file) != value)
            throw new IOException("無法寫入設定 " + section + " / " + key);
    }

    internal void Save()
    {
        Installation.Idle();
        if (Opacity < 0 || Opacity > 100 || Sensitivity < 25 || Sensitivity > 200 ||
            Mouse < 0 || Mouse > 10 ||
            Stick < 0 || Stick > 10 || Range < 10 || Range > 100)
            throw new InvalidDataException("飛行設定超出範圍。");
        string id = "." + Guid.NewGuid().ToString("N");
        string temp = path + id + ".ini", deviceTemp = flightOptions + id + ".tmp";
        try
        {
            File.Copy(path, temp);
            Write(temp, "WC3_ZH", "RADIO_OPACITY", Opacity);
            Write(temp, "WC3_ZH", "RELATIVE_MOUSE", Relative ? 1 : 0);
            Write(temp, "WC3_ZH", "MOUSE_SENSITIVITY", Sensitivity);
            Write(temp, "MOUSE", "DEAD_ZONE", Mouse);
            Write(temp, "MAIN", "DEAD_ZONE", Stick);
            Write(temp, "MOUSE", "AXIS_LIMIT_PERCENTAGE", Range);
            Write(temp, "MOUSE", "INVERT_Y_AXIS", Invert ? 1 : 0);
            if (Device == savedDevice) File.Replace(temp,path,null);
            else
            {
                byte[] data = File.ReadAllBytes(flightOptions);
                if (Device < 0 || Device >= Devices.Length || savedDevice < 0 || ReadDevice(data) != savedDevice)
                    throw new InvalidDataException("操控設定已變更或格式不符，請重新開啟飛行設定。");
                Array.Clear(data,0,20);
                data[Device*4] = 1;
                File.WriteAllBytes(deviceTemp,data);
                ReplacePair(deviceTemp,flightOptions,temp,path);
                savedDevice = Device;
            }
        }
        finally { File.Delete(temp); File.Delete(deviceTemp); }
    }

    static void ReplacePair(string a, string first, string b, string second)
    {
        string backup = a + ".bak";
        File.Replace(a,first,backup);
        try { File.Replace(b,second,null); }
        catch { File.Replace(backup,first,null); throw; }
        File.Delete(backup);
    }

    internal int Transit { get { return Read("WC3_ZH","TRANSIT",0,0,2); } }
    internal bool SourceMovies { get { return Read("WC3_ZH","SOURCE_FMVS",0,0,1)==1; } }
    internal bool MainOption(string key)
    {
        return GetPrivateProfileInt("MAIN",key,1,defaults) != 0;
    }

    internal void SaveGame(int transit, bool windowed, bool gui, bool cockpit, bool music, bool disableIme, bool sourceMovies=false)
    {
        Installation.Idle();
        if (transit < 0 || transit > 2) throw new InvalidDataException("請選擇轉場方式。");
        string id = "." + Guid.NewGuid().ToString("N");
        string a = defaults + id + ".ini", b = path + id + ".ini";
        try
        {
            File.Copy(defaults,a);
            File.Copy(path,b);
            Write(a,"MAIN","ENABLE_LINEAR_UPSCALING_GUI",gui ? 1 : 0);
            Write(a,"MAIN","ENABLE_LINEAR_UPSCALING_COCKPIT_HUD",cockpit ? 1 : 0);
            Write(a,"MAIN","ENABLE_MUSIC_ENHANCEMENTS",music ? 1 : 0);
            Write(b,"MAIN","WINDOWED",windowed ? 1 : 0);
            Write(b,"WC3_ZH","DISABLE_IME",disableIme ? 1 : 0);
            Write(b,"WC3_ZH","TRANSIT",transit);
            Write(b,"WC3_ZH","SOURCE_FMVS",sourceMovies ? 1 : 0);
            ReplacePair(a,defaults,b,path);
        }
        finally
        {
            if (File.Exists(a)) File.Delete(a);
            if (File.Exists(b)) File.Delete(b);
        }
    }
}
