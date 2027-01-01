// Everything the user can choose, and what is remembered about each device. Kept in HKCU\Software\GearJuice.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

static class Settings
{
    public static string AppKey = @"Software\GearJuice"; // tests point this somewhere else
    public static string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // The app used to be called Battery Tray. The first time it runs under its new name, it takes over what was chosen there.
    public static string OldKey = @"Software\BatteryTray"; const string OldName = "BatteryTray";
    public static void Adopt(bool fromStore)
    {
        using (var now = Registry.CurrentUser.OpenSubKey(AppKey)) if (now != null) return;
        using (var old = Registry.CurrentUser.OpenSubKey(OldKey))
        {
            if (old == null) return;
            using (var now = Registry.CurrentUser.CreateSubKey(AppKey))
            {
                Copy(old, now);
                if (fromStore) { now.DeleteValue("Startup", false); now.DeleteValue("SeenIconTip", false); return; } // starting with Windows and finding the icons work differently there
            }
        }
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            if (k != null && k.GetValue(OldName) != null) { k.SetValue("GearJuice", Command); k.DeleteValue(OldName, false); }
    }

    static void Copy(RegistryKey from, RegistryKey to)
    {
        foreach (var n in from.GetValueNames()) to.SetValue(n, from.GetValue(n), from.GetValueKind(n));
        foreach (var n in from.GetSubKeyNames()) using (var a = from.OpenSubKey(n)) using (var b = to.CreateSubKey(n)) Copy(a, b);
    }

    // Whole numbers, with their starting values and allowed ranges.
    static readonly Dictionary<string, int[]> numbers = new Dictionary<string, int[]>
    {
        { "Theme", new[] { 0, 0, 2 } },          // match Windows, light, dark
        { "IconStyle", new[] { 0, 0, 1 } },      // device shapes, number only
        { "Percent", new[] { 0, 0, 1 } },
        { "Shapes", new[] { 0, 0, 1 } },         // solid, outline
        { "TaskbarShow", new[] { 0, 0, 2 } },    // icons by the clock, strip, both
        { "StripStyle", new[] { 0, 0, 3 } }, { "StripBack", new[] { 1, 0, 1 } }, { "StripSign", new[] { 1, 0, 1 } }, { "StripTime", new[] { 0, 0, 1 } }, { "StripBar", new[] { 0, 0, 1 } }, { "StripMic", new[] { 0, 0, 1 } },
        { "Overlay", new[] { 0, 0, 2 } }, { "OverlayCorner", new[] { 1, 0, 3 } }, { "OverlayKey", new[] { 0, 0, 1 } }, // off, when low, always
        { "AlertAgain", new[] { 1, 0, 1 } }, { "AlertHour", new[] { 1, 0, 1 } }, { "AlertFull", new[] { 0, 0, 1 } },
        { "StripX", new[] { int.MinValue, int.MinValue, int.MaxValue } }, { "StripSide", new[] { 0, 0, 3 } }, // where it was dragged to, else the side it chose (see Room)
        { "HistoryRange", new[] { 0, 0, 2 } },   // a day, a week, a month
        { "LowAt", new[] { 30, 5, 60 } }, { "CriticalAt", new[] { 15, 1, 50 } },
        { "WhenOff", new[] { 0, 0, 1 } },        // hide the icon, keep it in grey
        { "Alerts", new[] { 0, 0, 1 } }, { "SeenIconTip", new[] { 0, 0, 1 } }, { "SeenCloseTip", new[] { 0, 0, 1 } },
        { "Speed", new[] { 1, 0, 2 } },          // quick, normal, gentle
        { "Widget", new[] { 0, 0, 1 } }, { "WidgetLayer", new[] { 0, 0, 1 } }, // on the desktop, above other windows
        { "WidgetSize", new[] { 1, 0, 2 } }, { "WidgetLayout", new[] { 0, 0, 4 } }, // list, compact, icon, ring, small
        { "WidgetOpacity", new[] { 92, 20, 100 } }, { "WidgetNames", new[] { 1, 0, 1 } }, { "WidgetLocked", new[] { 0, 0, 1 } }, { "WidgetTime", new[] { 1, 0, 1 } },
        { "WidgetX", new[] { int.MinValue, int.MinValue, int.MaxValue } }, { "WidgetY", new[] { int.MinValue, int.MinValue, int.MaxValue } }
    };

    // Colours. "auto" means black or white to suit the taskbar.
    static readonly Dictionary<string, string> colours = new Dictionary<string, string>
    {
        { "Accent", "#FF7A00" }, { "NormalColour", "auto" }, { "ChargingColour", "#4ADE80" }, { "LowColour", "#FFBE46" }, { "CriticalColour", "#FF6B6B" }
    };

    static readonly Dictionary<string, object> cache = new Dictionary<string, object>();
    public static event Action Changed;

    static object Raw(string name)
    {
        object v;
        if (cache.TryGetValue(name, out v)) return v;
        using (var k = Registry.CurrentUser.OpenSubKey(AppKey)) v = k == null ? null : k.GetValue(name);
        return cache[name] = v;
    }

    public static int Get(string name)
    {
        var d = numbers[name]; object v = Raw(name);
        return v is int ? Math.Max(d[1], Math.Min(d[2], (int)v)) : d[0];
    }

    public static bool On(string name) { return Get(name) == 1; }

    public static string Text(string name)
    {
        string v = Raw(name) as string; Color c;
        return v != null && (v == "auto" && colours[name] == "auto" || TryParse(v, out c)) ? v : colours[name];
    }

    public static Color Colour(string name)
    {
        Color c; return TryParse(Text(name), out c) ? c : Color.White;
    }

    public static string Default(string colour) { return colours[colour]; }

    static bool TryParse(string s, out Color c)
    {
        int n; c = Color.Empty;
        if (s == null || s.Length != 7 || s[0] != '#' || !int.TryParse(s.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n)) return false;
        c = Color.FromArgb(255, Color.FromArgb(n)); return true;
    }

    public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

    public static void Set(string name, object value) { Save(name, value); if (Changed != null) Changed(); }

    // Saves without telling the rest of the app, for things only the caller cares about.
    public static void Save(string name, object value)
    {
        cache[name] = value;
        using (var k = Registry.CurrentUser.CreateSubKey(AppKey)) k.SetValue(name, value);
    }

    public static bool WindowsUsesLight(string which) // "SystemUsesLightTheme" is the taskbar, "AppsUseLightTheme" is windows
    {
        object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", which, 0);
        return v is int && (int)v == 1;
    }

    public static bool DarkWindow { get { int t = Get("Theme"); return t == 2 || t == 0 && !WindowsUsesLight("AppsUseLightTheme"); } }

    public static bool Startup
    {
        get
        {
            if (Store.Installed) return Store.Startup;
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("GearJuice") != null;
        }
        set
        {
            if (Store.Installed) { Store.Startup = value; return; }
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (value) k.SetValue("GearJuice", Command); else k.DeleteValue("GearJuice", false);
        }
    }

    // If the app was moved, startup would silently point at nothing.
    public static void RepairStartup()
    {
        if (Store.Installed) return;
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) if (k == null || k.GetValue("GearJuice") == null || k.GetValue("GearJuice") as string == Command) return;
        Startup = true;
    }

    static string Command { get { return "\"" + Application.ExecutablePath + "\" --startup"; } }

    // True the very first time the app runs. Turns startup on once only, so a later choice to turn it off is left alone.
    public static bool FirstRun()
    {
        using (var app = Registry.CurrentUser.CreateSubKey(AppKey))
        {
            if (app.GetValue("Startup") != null) return false;
            app.SetValue("Startup", 1);
            try { Startup = true; } catch (Exception) { } // some work PCs block this

            return true;
        }
    }
}

// What is remembered about each device between runs.
static class DeviceStore
{
    static string Root { get { return Settings.AppKey + @"\Devices"; } }

    public static List<Device> All()
    {
        var res = new List<Device>();
        using (var all = Registry.CurrentUser.CreateSubKey(Root))
            foreach (var key in all.GetSubKeyNames())
                using (var k = all.OpenSubKey(key))
                {
                    string name = k.GetValue("Name") as string;
                    if (name == null || !(k.GetValue("Slot") is int)) continue; // saved by an older version: filled in when next seen
                    res.Add(Read(k, key, name, (Kind)Int(k, "Kind", (int)Kind.Other)));
                }
        return res;
    }

    static int Int(RegistryKey k, string name, int otherwise) { object v = k.GetValue(name); return v is int ? (int)v : otherwise; }

    static Device Read(RegistryKey k, string key, string name, Kind kind)
    {
        var d = new Device { Key = key, Model = name, Kind = kind, Slot = Int(k, "Slot", 0), Show = Int(k, "Show", 1) == 1, Usb = Int(k, "Usb", 0), Pinned = k.GetValue("Pinned") as string == Application.ExecutablePath, Alias = k.GetValue("Alias") as string };
        DateTime at; int pct = Int(k, "LastPercent", -1);
        if (pct >= 0 && pct <= 100 && DateTime.TryParseExact(k.GetValue("LastAt") as string, "s", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out at))
            d.Last = new Reading { Percent = pct, At = at, Label = k.GetValue("LastLabel") as string, Via = "" };
        return d;
    }

    // Windows remembers icons by number, so each device keeps the number it was first given.
    public static Device Add(Found f)
    {
        using (var app = Registry.CurrentUser.CreateSubKey(Settings.AppKey))
        using (var all = app.CreateSubKey("Devices"))
        using (var k = all.CreateSubKey(f.Key))
        {
            if (!(k.GetValue("Slot") is int))
            {
                int next = Int(app, "NextSlot", 0);
                foreach (var n in all.GetSubKeyNames()) using (var o = all.OpenSubKey(n)) next = Math.Max(next, Int(o, "Slot", 0) + 1);
                next = Math.Max(1, next);
                k.SetValue("Slot", next); app.SetValue("NextSlot", next + 1);
            }
            k.DeleteValue("Forgotten", false);
            k.SetValue("Name", f.Name); k.SetValue("Kind", (int)f.Kind);
            return Read(k, f.Key, f.Name, f.Kind);
        }
    }

    static void Set(Device d, string name, object value)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(Root + "\\" + d.Key)) if (value == null) k.DeleteValue(name, false); else k.SetValue(name, value);
    }

    public static void SaveShow(Device d) { Set(d, "Show", d.Show ? 1 : 0); }
    public static void SaveUsb(Device d) { Set(d, "Usb", d.Usb); }
    public static void SaveAlias(Device d) { Set(d, "Alias", d.Alias); }
    public static void SaveModel(Device d) { Set(d, "Name", d.Model); Set(d, "Kind", (int)d.Kind); }

    public static void SaveLast(Device d)
    {
        Set(d, "LastPercent", d.Last.Percent); Set(d, "LastLabel", d.Last.Label); Set(d, "LastAt", d.Last.At.ToString("s", CultureInfo.InvariantCulture));
    }

    // Leaves a marker, so a device that is still plugged in but off does not come straight back.
    public static void Forget(Device d) { Registry.CurrentUser.DeleteSubKeyTree(Root + "\\" + d.Key, false); Set(d, "Forgotten", 1); }

    public static HashSet<string> Forgotten()
    {
        using (var all = Registry.CurrentUser.CreateSubKey(Root))
            return new HashSet<string>(all.GetSubKeyNames().Where(n => { using (var k = all.OpenSubKey(n)) return Int(k, "Forgotten", 0) == 1; }));
    }

    // Windows writes some folders as an ID, such as {6D80...}\App\App.exe for Program Files.
    static string Expand(string path)
    {
        if (path == null) return "";
        foreach (var f in new[] { Tuple.Create("{6D809377-6AF0-444B-8957-A3773F02200E}", Environment.SpecialFolder.ProgramFiles), Tuple.Create("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", Environment.SpecialFolder.ProgramFilesX86) })
            if (path.StartsWith(f.Item1, StringComparison.OrdinalIgnoreCase)) return Environment.GetFolderPath(f.Item2) + path.Substring(f.Item1.Length);
        return path;
    }

    // Moves a new icon out of the hidden overflow, once for each place the app is run from, so later choices in Windows settings are left alone.
    public static void Pin(Device d)
    {
        if (d.Pinned || Store.Installed) return; // Windows keeps Store apps away from this setting, so the window explains it instead
        using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
        {
            if (root == null) return;
            foreach (var id in root.GetSubKeyNames())
                using (var k = root.OpenSubKey(id, true))
                {
                    if (k == null || Int(k, "UID", -1) != d.Slot || !string.Equals(Expand(k.GetValue("ExecutablePath") as string), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                    k.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                    d.Pinned = true; Set(d, "Pinned", Application.ExecutablePath);
                    return;
                }
        }
    }
}
