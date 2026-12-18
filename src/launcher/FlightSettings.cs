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
    internal int Opacity, Mouse, Stick, Range;
    internal bool Invert, Windowed;

    int Read(string section, string name, int fallback, int low, int high)
    {
        int initial = GetPrivateProfileInt(section, name, fallback, defaults);
        return Math.Max(low, Math.Min(high, GetPrivateProfileInt(section, name, initial, path)));
    }

    internal FlightSettings(string game)
    {
        path = Path.GetFullPath(Path.Combine(game, "wc3w_en_ingame.ini"));
        defaults = Path.GetFullPath(Path.Combine(game, "wc3w_en.ini"));
        Opacity = Read("WC3_ZH", "RADIO_OPACITY", 55, 0, 100);
        Mouse = Read("MOUSE", "DEAD_ZONE", 2, 0, 10);
        Stick = Read("MAIN", "DEAD_ZONE", 2, 0, 10);
        Range = Read("MOUSE", "AXIS_LIMIT_PERCENTAGE", 100, 10, 100);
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
        if (Opacity < 0 || Opacity > 100 || Mouse < 0 || Mouse > 10 ||
            Stick < 0 || Stick > 10 || Range < 10 || Range > 100)
            throw new InvalidDataException("飛行設定超出範圍。");
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".ini";
        try
        {
            File.Copy(path, temp);
            Write(temp, "WC3_ZH", "RADIO_OPACITY", Opacity);
            Write(temp, "MOUSE", "DEAD_ZONE", Mouse);
            Write(temp, "MAIN", "DEAD_ZONE", Stick);
            Write(temp, "MOUSE", "AXIS_LIMIT_PERCENTAGE", Range);
            Write(temp, "MOUSE", "INVERT_Y_AXIS", Invert ? 1 : 0);
            Write(temp, "MAIN", "WINDOWED", Windowed ? 1 : 0);
            File.Replace(temp, path, null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
