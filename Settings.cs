// Everything the user can choose, and what is remembered about each device. Kept in HKCU\Software\BatteryTray.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

static class Settings
{
    public static string AppKey = @"Software\BatteryTray"; // tests point this somewhere else
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Whole numbers, with their starting values and allowed ranges.
    static readonly Dictionary<string, int[]> numbers = new Dictionary<string, int[]>
    {
        { "Theme", new[] { 0, 0, 2 } },          // match Windows, light, dark
        { "IconStyle", new[] { 0, 0, 1 } },      // device shapes, number only
        { "Percent", new[] { 0, 0, 1 } },
        { "LowAt", new[] { 30, 5, 60 } }, { "CriticalAt", new[] { 15, 1, 50 } },
        { "WhenOff", new[] { 0, 0, 1 } },        // hide the icon, keep it in grey
        { "Alerts", new[] { 0, 0, 1 } },
        { "Speed", new[] { 1, 0, 2 } },          // quick, normal, gentle
        { "Widget", new[] { 0, 0, 1 } }, { "WidgetLayer", new[] { 0, 0, 1 } }, // on the desktop, above other windows
        { "WidgetSize", new[] { 1, 0, 2 } }, { "WidgetLayout", new[] { 0, 0, 1 } }, // list, row
        { "WidgetOpacity", new[] { 92, 20, 100 } }, { "WidgetNames", new[] { 1, 0, 1 } }, { "WidgetLocked", new[] { 0, 0, 1 } },
        { "WidgetX", new[] { int.MinValue, int.MinValue, int.MaxValue } }, { "WidgetY", new[] { int.MinValue, int.MinValue, int.MaxValue } }
    };

    // Colours. "auto" means black or white to suit the taskbar.
    static readonly Dictionary<string, string> colours = new Dictionary<string, string>
    {
        { "Accent", "#3A6BF0" }, { "NormalColour", "auto" }, { "ChargingColour", "#4ADE80" }, { "LowColour", "#FFBE46" }, { "CriticalColour", "#FF6B6B" }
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
        get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("BatteryTray") != null; }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (value) k.SetValue("BatteryTray", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("BatteryTray", false);
        }
    }

    // True the very first time the app runs. Turns startup on once only, so a later choice to turn it off is left alone.
    public static bool FirstRun()
    {
        using (var app = Registry.CurrentUser.CreateSubKey(AppKey))
        {
            if (app.GetValue("Startup") != null) return false;
            Startup = true; app.SetValue("Startup", 1);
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
        var d = new Device { Key = key, Model = name, Kind = kind, Slot = Int(k, "Slot", 0), Show = Int(k, "Show", 1) == 1, Pinned = k.GetValue("Pinned") is int, Alias = k.GetValue("Alias") as string };
        DateTime at; int pct = Int(k, "LastPercent", -1);
        if (pct >= 0 && pct <= 100 && DateTime.TryParseExact(k.GetValue("LastAt") as string, "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out at))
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
            k.SetValue("Name", f.Name); k.SetValue("Kind", (int)f.Kind);
            return Read(k, f.Key, f.Name, f.Kind);
        }
    }

    static void Set(Device d, string name, object value)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(Root + "\\" + d.Key)) if (value == null) k.DeleteValue(name, false); else k.SetValue(name, value);
    }

    public static void SaveShow(Device d) { Set(d, "Show", d.Show ? 1 : 0); }
    public static void SaveAlias(Device d) { Set(d, "Alias", d.Alias); }
    public static void SaveModel(Device d) { Set(d, "Name", d.Model); Set(d, "Kind", (int)d.Kind); }

    public static void SaveLast(Device d)
    {
        Set(d, "LastPercent", d.Last.Percent); Set(d, "LastLabel", d.Last.Label); Set(d, "LastAt", d.Last.At.ToString("s", CultureInfo.InvariantCulture));
    }

    public static void Forget(Device d) { Registry.CurrentUser.DeleteSubKeyTree(Root + "\\" + d.Key, false); }

    // Moves a new icon out of the hidden overflow, once, so later choices in Windows settings are left alone.
    public static void Pin(Device d)
    {
        if (d.Pinned) return;
        using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
        {
            if (root == null) return;
            foreach (var id in root.GetSubKeyNames())
                using (var k = root.OpenSubKey(id, true))
                {
                    if (k == null || Int(k, "UID", -1) != d.Slot || !string.Equals(k.GetValue("ExecutablePath") as string, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                    k.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                    d.Pinned = true; Set(d, "Pinned", 1);
                    return;
                }
        }
    }
}
