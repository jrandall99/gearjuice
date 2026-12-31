// Works out what is connected and how to read each battery.
// Only read requests are sent, and only to devices whose brand or model is known to understand them.
// Anything else is listed as found but unreadable, and is never sent a guess.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

enum Kind { Mouse, Keyboard, Headset, Controller, Other }

class Reading
{
    public int Percent;
    public string Label; // set when the device only gives a rough level
    public bool Charging, Full, Estimated;
    public string Via;
    public DateTime At = DateTime.Now;

    public string Text { get { return Label ?? (Estimated ? "about " : "") + Percent + "%"; } }

    // The dongle answered and said that nothing is switched on behind it.
    public static readonly Reading Off = new Reading { Percent = -1 };

    public static Reading Of(int pct, bool charging, bool full, string via)
    {
        if (pct < 0 || pct > 100) return null;
        return new Reading { Percent = pct, Charging = charging && !full, Full = full, Via = via };
    }
}

class Found
{
    public string Key, Name;
    public Kind Kind;
    public Reading R;       // null when it did not answer
    public bool Off;        // the dongle said the device is off, rather than staying silent
    public bool Readable = true;
}

static class Detect
{
    public static List<HidInfo> LastHid = new List<HidInfo>();
    static DateTime listed;
    static volatile bool changed = true;

    // Call when something is plugged in or out. The device list is only rebuilt then, or every 10 minutes as a safety net.
    public static void Changed() { changed = true; LogitechHidpp.Rescan(); }

    // With `only`, asks just those devices and leaves everything else alone.
    public static List<Found> All(ICollection<string> only = null)
    {
        if (changed || DateTime.Now - listed > TimeSpan.FromMinutes(10)) { changed = false; LastHid = Hid.All(); listed = DateTime.Now; }
        var hid = LastHid;
        var claimed = new HashSet<int>();
        var res = new List<Found>();
        Action<Func<IEnumerable<Found>>> run = f => { try { foreach (var x in f()) Merge(res, x); } catch (Exception) { } };
        run(() => Models.Read(hid, claimed, only));
        if (Wants(only, "hidpp-")) run(() => LogitechHidpp.Read(hid, claimed, only));
        if (Wants(only, "razer-")) run(() => Razer.Read(hid, claimed, only));
        if (Wants(only, "ps-")) run(() => PlayStation.Read(hid, claimed, only));
        if (Wants(only, "xbox-")) run(() => Xbox.Read());
        if (Wants(only, "bt-")) run(() => Bluetooth.Read());
        if (only == null) run(() => Unreadable(hid, claimed));
        else res.RemoveAll(f => !only.Contains(f.Key));
        return res;
    }

    static bool Wants(ICollection<string> only, string prefix) { return only == null || only.Any(k => k.StartsWith(prefix)); }

    // The same device can show up twice, such as on its cable and its dongle, or over Bluetooth and HID. Keep whichever answered first.
    static void Merge(List<Found> all, Found x)
    {
        var same = all.Find(a => a.Key == x.Key || (a.Readable && x.Readable && a.Name.Equals(x.Name, StringComparison.OrdinalIgnoreCase)));
        if (same == null) all.Add(x);
        else if (same.R == null) { same.R = x.R; same.Off |= x.Off; }
    }

    public static int Id(HidInfo d) { return d.Vid << 16 | d.Pid; }

    public static Kind Guess(string name, IEnumerable<HidInfo> parts)
    {
        string n = (name ?? "").ToLowerInvariant();
        if (Regex.IsMatch(n, "headset|headphone|earbud|buds|airpods|arctis|cloud|hands-free|audio")) return Kind.Headset;
        if (Regex.IsMatch(n, "controller|gamepad|dualsense|dualshock|xbox")) return Kind.Controller;
        if (Regex.IsMatch(n, "keyboard|keys")) return Kind.Keyboard;
        if (Regex.IsMatch(n, "mouse|trackball")) return Kind.Mouse;
        if (parts != null)
        {
            // Keyboards often include a mouse channel and the reverse. The first interface is normally the real one.
            var main = parts.Where(p => p.Page == 1 && (p.Usage == 2 || p.Usage == 6)).OrderBy(p => p.Mi).FirstOrDefault();
            if (main != null) return main.Usage == 2 ? Kind.Mouse : Kind.Keyboard;
        }
        return Kind.Other;
    }

    static IEnumerable<Found> Unreadable(List<HidInfo> hid, HashSet<int> claimed)
    {
        foreach (var g in hid.Where(d => !claimed.Contains(Id(d))).GroupBy(Id))
        {
            bool input = g.Any(d => d.Page == 1 && (d.Usage == 2 || d.Usage == 6 || d.Usage == 5 || d.Usage == 4));
            string name = g.Select(d => d.Product).FirstOrDefault(p => p != "") ?? "Unnamed device";
            // Skips motherboard lighting, USB audio and the like.
            if (!input && !Regex.IsMatch(name, "wireless|headset|headphone|receiver|dongle|2\\.4", RegexOptions.IgnoreCase)) continue;
            if (g.First().Is(0x046D, 0xC231) || g.First().Is(0x046D, 0xC232)) continue; // G HUB's pretend devices
            yield return new Found { Key = "hid-" + g.Key.ToString("x8"), Name = name, Kind = Guess(name, g), Readable = false };
        }
    }
}

// Devices that need their own request. Each entry is a group of USB IDs that all speak the same way.
static class Models
{
    delegate Reading Reader(HidLink link, string via);

    class Model
    {
        public string Key, Name; public Kind Kind; public int Vid, Cable, Dongle, Mi = -1, Page; public Reader Read;
        public Predicate<byte[]> Event; // packets the device sends by itself when it is switched on or off
    }

    static readonly List<Model> list = Build();

    static List<Model> Build()
    {
        var l = new List<Model>();
        // SteelSeries mice: cable, dongle.
        Action<string, int, int> ss = (n, c, d) => l.Add(new Model { Key = "1038-" + d.ToString("x4"), Name = "SteelSeries " + n, Kind = Kind.Mouse, Vid = 0x1038, Cable = c, Dongle = d, Mi = 3, Read = SteelMouse });
        ss("Aerox 3 Wireless", 0x183A, 0x1838); ss("Aerox 3 Wireless", 0x187A, 0x1878);
        ss("Aerox 5 Wireless", 0x1854, 0x1852); ss("Aerox 5 Wireless", 0x185E, 0x185C); ss("Aerox 5 Wireless", 0x1862, 0x1860);
        ss("Aerox 9 Wireless", 0x185A, 0x1858); ss("Aerox 9 Wireless", 0x1876, 0x1874);
        ss("Prime Wireless", 0x1842, 0x1840); ss("Prime Mini Wireless", 0x184A, 0x1848);
        l.Add(new Model { Key = "1038-1726", Name = "SteelSeries Rival 650 Wireless", Kind = Kind.Mouse, Vid = 0x1038, Cable = 0x172B, Dongle = 0x1726, Mi = 0, Read = SteelRival });
        l.Add(new Model { Key = "1038-1830", Name = "SteelSeries Rival 3 Wireless", Kind = Kind.Mouse, Vid = 0x1038, Dongle = 0x1830, Mi = 3, Read = SteelRival });
        l.Add(new Model { Key = "1038-1872", Name = "SteelSeries Rival 3 Wireless Gen 2", Kind = Kind.Mouse, Vid = 0x1038, Dongle = 0x1872, Mi = 3, Read = SteelRival });

        // Headsets: brand, name, interface, usage page (0 is any), reader, USB IDs.
        Action<int, string, int, int, Reader, int[]> hs = (v, n, mi, page, r, pids) =>
        {
            foreach (int p in pids) l.Add(new Model { Key = v.ToString("x4") + "-" + p.ToString("x4"), Name = n, Kind = Kind.Headset, Vid = v, Dongle = p, Mi = mi, Page = page, Read = r });
        };
        hs(0x1038, "SteelSeries Arctis 1 / 7X / 7P", 3, 0xFF43, (k, via) => Simple(k, via, new byte[] { 6, 0x12 }, b => b[2] == 1 ? Reading.Off : Reading.Of(b[3], false, false, via)), new[] { 0x12B3, 0x12B6, 0x12D7, 0x12D5 });
        hs(0x1038, "SteelSeries Arctis 7 / Pro", 5, 0xFF43, (k, via) => Simple(k, via, new byte[] { 6, 0x18 }, b => Reading.Of(b[2], false, false, via)), new[] { 0x1260, 0x12AD, 0x1252, 0x1280 });
        hs(0x1038, "SteelSeries Arctis 9", 0, 0, (k, via) => Simple(k, via, new byte[] { 0, 0x20 }, b => Reading.Of(Scale(b[4], 0x64, 0x9A), b[5] == 1, false, via)), new[] { 0x12C2, 0x12C4 });
        hs(0x1038, "SteelSeries Arctis 7+", 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 0, 0xB0 }, b => b[2] == 1 ? Reading.Off : Reading.Of(Scale(b[3], 0, 4), b[4] == 1, false, via)), new[] { 0x220E, 0x2212, 0x2216, 0x2236 });
        hs(0x1038, "SteelSeries Arctis Nova 7", 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 0, 0xB0 }, b => b[4] == 0 ? Reading.Off : Reading.Of(Scale(b[3], 0, 4), b[4] <= 2, false, via)), new[] { 0x2202, 0x2206, 0x220A, 0x223A, 0x227A, 0x22A4 });
        hs(0x1038, "SteelSeries Arctis Nova 7", 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 0, 0xB0 }, b => b[4] == 0 ? Reading.Off : Reading.Of(b[3], b[4] <= 2, false, via)), new[] { 0x22A1, 0x227E, 0x2258, 0x229E, 0x22AD, 0x22A9, 0x22A5, 0x22A7 });
        hs(0x1038, "SteelSeries Arctis Nova 5 / 3 Wireless", 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 0, 0xB0 }, b => b[2] == 2 ? Reading.Off : Reading.Of(b[4], b[5] == 1, false, via)), new[] { 0x2232, 0x2253, 0x2269, 0x226D });
        hs(0x1038, "SteelSeries Arctis Nova Pro Wireless", 4, 0, (k, via) => Simple(k, via, new byte[] { 6, 0xB0 }, b => b.Length < 16 ? null : b[15] == 1 ? Reading.Off : Reading.Of(Scale(b[6], 0, 8), b[15] == 2, false, via)), new[] { 0x12E0, 0x12E5 });
        hs(0x1B1C, "Corsair wireless headset", 3, 0xFFC5, CorsairVoid, new[] { 0x1B27, 0x0A14, 0x0A16, 0x0A17, 0x0A1D, 0x0A1A, 0x1B2A, 0x1B23, 0x1B29, 0x0A55, 0x0A51, 0x0A52, 0x0A38, 0x0A4F, 0x0A2B, 0x0A75, 0x0A56 });
        hs(0x046D, "Logitech PRO X 2 LIGHTSPEED", 3, 0xFFA0, ProX2, new[] { 0x0AF7 });
        hs(0x03F0, "HyperX Cloud II Wireless", 0, 0xFF90, CloudII, new[] { 0x0696, 0x018B });
        hs(0x03F0, "HyperX Cloud III S Wireless", 3, 0x01C0, CloudIIIS, new[] { 0x02CC });
        hs(0x03F0, "HyperX Cloud Alpha Wireless", -1, 0, CloudAlpha, new[] { 0x098D });

        l.Find(m => m.Key == "046d-0af7").Event = b => b[0] == 0x51 && b[1] == 5 && b[3] != 0xFF; // FF is only a refusal of someone's question

        // Newer HyperX gear shares one status request.
        l.Add(new Model { Key = "03f0-01b9", Name = "HyperX Alloy Rise 75 Wireless", Kind = Kind.Keyboard, Vid = 0x03F0, Cable = 0x0EB8, Dongle = 0x01B9, Mi = 2, Page = 0xFF90, Read = HyperX });
        l.Add(new Model { Key = "03f0-06bf", Name = "HyperX Pulsefire Saga Pro", Kind = Kind.Mouse, Vid = 0x03F0, Cable = 0x04BF, Dongle = 0x06BF, Page = 0xFF90, Read = HyperX });
        l.Add(new Model { Key = "03f0-08be", Name = "HyperX Cloud Alpha 2 Wireless", Kind = Kind.Headset, Vid = 0x03F0, Dongle = 0x08BE, Mi = 2, Page = 0xFF13, Read = HyperX });
        return l;
    }

    // Collections worth listening to, with the device they belong to and which packets matter.
    public static IEnumerable<Tuple<string, HidInfo, Predicate<byte[]>>> Events(List<HidInfo> hid)
    {
        return from m in list where m.Event != null from d in hid where d.Is(m.Vid, m.Dongle) && d.Page == m.Page select Tuple.Create(m.Key, d, m.Event);
    }

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        foreach (var m in list)
        {
            if (only != null && !only.Contains(m.Key)) continue;
            Found f = null;
            foreach (int pid in new[] { m.Cable, m.Dongle })
            {
                if (pid == 0) continue;
                var parts = hid.Where(d => d.Is(m.Vid, pid)).ToList();
                if (parts.Count == 0) continue;
                claimed.Add(m.Vid << 16 | pid);
                if (f == null)
                {
                    string own = parts.Select(d => d.Product).FirstOrDefault(p => p != "");
                    f = new Found { Key = m.Key, Name = own != null && own.Length > 5 ? own : m.Name, Kind = m.Kind };
                }
                if (f.R != null) continue;
                foreach (var d in parts.Where(d => d.Out > 1 && (m.Mi < 0 || d.Mi == m.Mi) && (m.Page == 0 ? d.Page >= 0xFF00 : d.Page == m.Page)))
                {
                    try { using (var link = HidLink.Open(d)) if (link != null) { var r = m.Read(link, pid == m.Cable ? "cable" : "wireless"); if (r == Reading.Off) f.Off = true; else f.R = r; } }
                    catch (Exception) { } // unplugged mid-read, asleep, access denied: all mean "no reading"
                    if (f.R != null) break;
                }
            }
            if (f != null) { if (f.R != null) f.Off = false; yield return f; }
        }
    }

    static int Scale(int v, int min, int max) { return Math.Max(0, Math.Min(100, (v - min) * 100 / (max - min))); }

    // Replies that start with the same two bytes as the request.
    static Reading Simple(HidLink k, string via, byte[] cmd, Func<byte[], Reading> parse)
    {
        var r = k.Ask(cmd, 4, 300, b => b[0] == cmd[0] && b[1] == cmd[1]);
        return r == null ? null : parse(r);
    }

    // Level byte: top bit is charging, the rest is (percent / 5) + 1. These mice only report 5% steps.
    // SteelSeries GG polls the dongle about 90 times a second and its replies can overwrite ours, so this one needs more tries.
    static Reading SteelMouse(HidLink k, string via)
    {
        byte cmd = via == "cable" ? (byte)0x92 : (byte)0xD2;
        // 40 FF is the dongle saying that no mouse is linked. Another program's questions get that answer too, so it is only believed once ours have failed.
        bool away = false;
        var ask = new byte[] { 0, cmd };
        Predicate<byte[]> mine = b => { if (b[1] == 0x40 && b[2] == 0xFF) away = true; return b[1] == cmd; };
        var r = k.Ask(ask, 6, 100, mine);
        if (r == null && !away) r = k.Ask(ask, 14, 100, mine);
        if (r == null) return away ? Reading.Off : null;
        int pct = ((r[2] & 0x7F) - 1) * 5; bool c = (r[2] & 0x80) != 0;
        return Reading.Of(pct, c, c && pct == 100, via);
    }

    static Reading SteelRival(HidLink k, string via)
    {
        var r = k.Ask(new byte[] { 0, 0xAA, 1 }, 4, 200, b => b[1] > 0 && b[1] <= 100 && b[3] <= 1);
        return r == null ? null : Reading.Of(r[1], r[3] == 1, false, via);
    }

    // 51 02 percent state(0 battery, 1 charging, 2 full) temperature 0 millivolts. No voltage means nothing is behind the dongle.
    static Reading HyperX(HidLink k, string via)
    {
        var r = k.Ask(new byte[] { 0x50, 2 }, 5, 300, b => b[0] == 0x51 && b[1] == 2);
        if (r == null) return null;
        if (r[6] == 0 && r[7] == 0) return Reading.Off;
        return Reading.Of(r[2], r[3] == 1, r[3] == 2, via);
    }

    static Reading CloudII(HidLink k, string via)
    {
        Func<byte, byte[]> ask = c => k.Ask(new byte[] { 6, 0xFF, 0xBB, c }, 3, 400, b => b[0] == 6 && b[1] == 0xFF && b[2] == 0xBB && b[3] == c);
        var level = ask(2); if (level == null) return null;
        var charge = ask(3);
        return Reading.Of(level[7], charge != null && charge[4] == 1, false, via);
    }

    static Reading CloudIIIS(HidLink k, string via)
    {
        Func<byte, byte[]> ask = c => k.Ask(new byte[] { 0x0C, 2, 3, 1, 0, c }, 3, 400, b => b[0] == 0x0C && b[3] == 1 && b[5] == c);
        var on = ask(2); if (on == null) return null; if (on[6] != 2) return Reading.Off;
        var level = ask(6); if (level == null) return null;
        var charge = ask(0x48);
        return Reading.Of(level[6], charge != null && charge[6] == 1, false, via);
    }

    static Reading CloudAlpha(HidLink k, string via)
    {
        Func<byte, byte[]> ask = c => k.Ask(new byte[] { 0x21, 0xBB, c }, 3, 400, b => b[0] == 0x21 && b[1] == 0xBB && b[2] == c);
        var on = ask(3); if (on == null) return null; if (on[3] == 1) return Reading.Off;
        var charge = ask(0x0C); var level = ask(0x0B);
        return level == null ? null : Reading.Of(level[3], charge != null && charge[3] == 1, false, via);
    }

    static Reading CorsairVoid(HidLink k, string via)
    {
        var r = k.Ask(new byte[] { 0xC9, 0x64 }, 4, 300, b => b[0] == 0x64);
        if (r == null) return null;
        if (r[4] == 0) return Reading.Off;
        return Reading.Of(r[2] & 0x7F, r[4] == 4, r[4] == 5, via); // top bit of the level is the microphone position
    }

    // A 51 03 acknowledgement arrives first, then 51 0B with percent at byte 10 and state at byte 12 (2 is charging).
    // When the headset is off the dongle refuses at once with 51 05 00 FF.
    static Reading ProX2(HidLink k, string via)
    {
        var r = k.Ask(new byte[] { 0x51, 8, 0, 3, 0x1A, 0, 3, 0, 4, 0x0A }, 5, 300, b => b[0] == 0x51 && (b[1] == 0x0B && b[8] == 4 || b[1] == 5 && b[3] == 0xFF && b[5] == 0x1A));
        return r == null ? null : r[1] == 5 ? Reading.Off : Reading.Of(r[10], r[12] == 2 && r[10] < 100, r[12] == 2 && r[10] == 100, via);
    }
}

// Logitech's own HID++ language. Devices describe themselves, so no model list is needed.
static class LogitechHidpp
{
    class Dev { public string Name; public Kind Kind; public int Feature; public byte Index; }
    static readonly Dictionary<string, Dev> known = new Dictionary<string, Dev>();
    static readonly Dictionary<string, DateTime> lastScan = new Dictionary<string, DateTime>();
    const byte Me = 0x0B; // marks our requests so replies meant for G HUB are ignored

    public static void Rescan() { lock (lastScan) lastScan.Clear(); }

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        var res = new List<Found>();
        foreach (var d in hid.Where(x => x.Vid == 0x046D && x.Out == 20 && x.In == 20 && (x.Page == 0xFF00 || x.Page == 0xFF43) && !claimed.Contains(Detect.Id(x))).ToList())
        {
            bool receiver = (d.Pid & 0xFF00) == 0xC500;
            int[] slots = !receiver ? new[] { 0xFF } : d.Pid == 0xC52B || d.Pid == 0xC532 || d.Pid == 0xC548 ? new[] { 1, 2, 3, 4, 5, 6 } : new[] { 1, 2 };
            bool scan;
            lock (lastScan)
            {
                DateTime t; scan = !lastScan.TryGetValue(d.Path, out t) || DateTime.Now - t > TimeSpan.FromMinutes(5);
                if (scan) lastScan[d.Path] = DateTime.Now;
            }
            try
            {
                using (var link = HidLink.Open(d))
                {
                    if (link == null) continue;
                    foreach (int s in slots)
                    {
                        string id = d.Path + "|" + s; Dev dev;
                        if (!known.TryGetValue(id, out dev))
                        {
                            if (!scan) continue;
                            dev = Identify(link, (byte)s, d); if (dev == null) continue;
                            known[id] = dev;
                        }
                        claimed.Add(Detect.Id(d));
                        string key = "hidpp-" + dev.Name.ToLowerInvariant().Replace('\\', ' ');
                        if (only != null && !only.Contains(key)) continue;
                        res.Add(new Found { Key = key, Name = dev.Name, Kind = dev.Kind, R = Battery(link, (byte)s, dev, receiver) });
                    }
                }
            }
            catch (Exception) { }
        }
        return res;
    }

    static byte[] Call(HidLink k, byte dev, byte index, int fn, params byte[] args)
    {
        byte f = (byte)(fn << 4 | Me);
        var cmd = new byte[20]; cmd[0] = 0x11; cmd[1] = dev; cmd[2] = index; cmd[3] = f;
        Array.Copy(args, 0, cmd, 4, args.Length);
        return k.Ask(cmd, 2, 200, b => b[0] == 0x11 && b[1] == dev && b[2] == index && b[3] == f);
    }

    static byte Find(HidLink k, byte dev, int feature)
    {
        var r = Call(k, dev, 0, 0, (byte)(feature >> 8), (byte)feature);
        return r == null ? (byte)0 : r[4];
    }

    static Dev Identify(HidLink k, byte s, HidInfo d)
    {
        if (Call(k, s, 0, 1, 0, 0, 0xAA) == null) return null; // nothing awake in this slot
        var dev = new Dev { Name = "", Kind = Kind.Other };
        foreach (int f in new[] { 0x1004, 0x1000, 0x1001, 0x1F20 })
        {
            dev.Index = Find(k, s, f);
            if (dev.Index != 0) { dev.Feature = f; break; }
        }
        if (dev.Feature == 0) return null; // wired, or no battery to report
        byte n = Find(k, s, 5);
        if (n != 0)
        {
            var c = Call(k, s, n, 0); int len = c == null ? 0 : c[4];
            var sb = new StringBuilder();
            while (sb.Length < len) { var part = Call(k, s, n, 1, (byte)sb.Length); if (part == null) break; sb.Append(Encoding.ASCII.GetString(part, 4, Math.Min(16, len - sb.Length))); }
            dev.Name = sb.ToString().Trim('\0', ' ');
            var t = Call(k, s, n, 2);
            if (t != null) dev.Kind = t[4] == 0 || t[4] == 2 ? Kind.Keyboard : t[4] >= 3 && t[4] <= 5 ? Kind.Mouse : t[4] == 8 ? Kind.Headset : Kind.Other;
        }
        if (dev.Name == "") dev.Name = d.Product != "" ? d.Product : "Logitech device";
        if (dev.Kind == Kind.Other) dev.Kind = dev.Feature == 0x1F20 ? Kind.Headset : Detect.Guess(dev.Name, null);
        return dev;
    }

    static Reading Battery(HidLink k, byte s, Dev dev, bool receiver)
    {
        string via = receiver ? "wireless" : "direct";
        var r = Call(k, s, dev.Index, dev.Feature == 0x1004 ? 1 : 0);
        if (r == null) return null;
        int a = r[4], b = r[5], c = r[6];
        if (dev.Feature == 0x1004)
        {
            if (a > 0) return Reading.Of(a, c == 1 || c == 2, c == 3, via);
            string l = (b & 8) != 0 ? "Full" : (b & 4) != 0 ? "Good" : (b & 2) != 0 ? "Low" : (b & 1) != 0 ? "Empty" : null;
            return l == null ? null : new Reading { Label = l, Percent = l == "Full" ? 100 : l == "Good" ? 60 : l == "Low" ? 20 : 5, Charging = c == 1 || c == 2, Full = c == 3, Via = via };
        }
        if (dev.Feature == 0x1000) return a == 0 ? null : Reading.Of(a, c == 1 || c == 2 || c == 4, c == 3, via);
        int mv = a << 8 | b;
        if (mv < 2500 || mv > 5000) return null;
        bool charging = dev.Feature == 0x1001 ? (c & 0x80) != 0 : (c & 2) != 0;
        var e = Reading.Of(FromVoltage(mv), charging, false, via); e.Estimated = true;
        return e;
    }

    // Typical lithium battery curve, for devices that only report a voltage.
    static int FromVoltage(int mv)
    {
        int[] v = { 3300, 3600, 3700, 3760, 3820, 3920, 4020, 4110, 4190 }, p = { 0, 8, 22, 38, 52, 68, 82, 92, 100 };
        if (mv <= v[0]) return 0;
        for (int i = 1; i < v.Length; i++) if (mv <= v[i]) return p[i - 1] + (p[i] - p[i - 1]) * (mv - v[i - 1]) / (v[i] - v[i - 1]);
        return 100;
    }
}

// Razer mice and keyboards share one battery request. Only a transaction number differs, and a wrong one is simply refused.
static class Razer
{
    static readonly Dictionary<int, byte> works = new Dictionary<int, byte>();
    static readonly Dictionary<int, DateTime> refused = new Dictionary<int, DateTime>();

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        foreach (var g in hid.Where(d => d.Vid == 0x1532).GroupBy(Detect.Id).ToList())
        {
            string key = "razer-" + (g.Key & 0xFFFF).ToString("x4");
            if (only != null && !only.Contains(key)) continue;
            DateTime t; if (refused.TryGetValue(g.Key, out t) && DateTime.Now - t < TimeSpan.FromMinutes(10)) continue;
            Reading r = null; byte ok;
            var tx = works.TryGetValue(g.Key, out ok) ? new[] { ok } : new byte[] { 0x1F, 0x3F, 0xFF, 0x08 };
            foreach (var d in g.Where(x => x.Feature == 91))
            {
                foreach (byte id in tx)
                {
                    int level = Ask(d, id, 0x80); if (level <= 0) continue;
                    works[g.Key] = id;
                    r = Reading.Of((int)Math.Round(level * 100 / 255.0), Ask(d, id, 0x84) == 1, false, "wireless");
                    break;
                }
                if (r != null) break;
            }
            if (r == null && !works.ContainsKey(g.Key)) { refused[g.Key] = DateTime.Now; continue; }
            claimed.Add(g.Key);
            string name = g.Select(d => d.Product).FirstOrDefault(p => p != "") ?? "Razer device";
            yield return new Found { Key = key, Name = name, Kind = Detect.Guess(name, g), R = r };
        }
    }

    static int Ask(HidInfo d, byte transaction, byte command)
    {
        var q = new byte[91]; q[2] = transaction; q[6] = 2; q[7] = 7; q[8] = command;
        for (int i = 3; i < 89; i++) q[89] ^= q[i];
        for (int i = 0; i < 3; i++)
        {
            var r = Hid.FeatureExchange(d, q, 40);
            if (r == null) return -1;
            if (r[1] == 2 && r[7] == 7 && r[8] == command) return r[10];
            if (r[1] != 1) return -1; // 1 is "busy", anything else is a refusal
        }
        return -1;
    }
}

// PlayStation pads include their battery in the normal button stream, so this only listens.
static class PlayStation
{
    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        foreach (var d in hid.Where(x => x.Vid == 0x054C && x.Page == 1 && x.Usage == 5).ToList())
        {
            bool five = d.Pid == 0x0CE6 || d.Pid == 0x0DF2, four = d.Pid == 0x05C4 || d.Pid == 0x09CC || d.Pid == 0x0BA0;
            if (!five && !four) continue;
            claimed.Add(Detect.Id(d));
            string key = "ps-" + d.Pid.ToString("x4");
            if (only != null && !only.Contains(key)) continue;
            var f = new Found { Key = key, Name = five ? "PlayStation 5 controller" : "PlayStation 4 controller", Kind = Kind.Controller };
            try
            {
                using (var link = HidLink.Open(d))
                {
                    bool usb = d.In == 64; int at = five ? (usb ? 53 : 54) : (usb ? 30 : 32); byte id = usb ? (byte)1 : five ? (byte)0x31 : (byte)0x11;
                    var r = link == null ? null : link.Wait(500, b => b[0] == id && b.Length > at);
                    if (r != null)
                    {
                        int level = Math.Min(10, r[at] & 15), state = r[at] >> 4;
                        if (five) f.R = Reading.Of(level * 10, state == 1, state == 2, usb ? "cable" : "Bluetooth");
                        else { bool plugged = (state & 1) != 0; f.R = Reading.Of(level * 10, plugged && level < 10, plugged && level == 10, usb ? "cable" : "Bluetooth"); }
                    }
                }
            }
            catch (Exception) { }
            yield return f;
        }
    }
}

// Windows only gives four rough levels for Xbox pads.
static class Xbox
{
    [StructLayout(LayoutKind.Sequential)] struct Info { public byte Type, Level; }
    [DllImport("xinput1_4.dll")] static extern int XInputGetBatteryInformation(int user, byte dev, out Info i);

    public static IEnumerable<Found> Read()
    {
        for (int u = 0; u < 4; u++)
        {
            Info i;
            if (XInputGetBatteryInformation(u, 0, out i) != 0 || (i.Type != 2 && i.Type != 3) || i.Level > 3) continue;
            yield return new Found
            {
                Key = "xbox-" + (u + 1), Name = "Xbox controller" + (u == 0 ? "" : " " + (u + 1)), Kind = Kind.Controller,
                R = new Reading { Label = new[] { "Empty", "Low", "Medium", "Full" }[i.Level], Percent = new[] { 5, 25, 60, 100 }[i.Level], Via = "wireless" }
            };
        }
    }
}

// Whatever battery level Windows itself shows for connected Bluetooth devices.
static class Bluetooth
{
    [StructLayout(LayoutKind.Sequential)] struct Prop { public Guid g; public int id; public Prop(string s, int i) { g = new Guid(s); id = i; } }
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int len, string filter, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, char[] b, int len, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out int node, string id, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(int node, ref Prop k, out int type, byte[] b, ref int n, int flags);
    static Prop battery = new Prop("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2), connected = new Prop("83DA6326-97A6-4088-9453-A1923F573B29", 15), name = new Prop("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);

    static byte[] Get(int node, Prop k)
    {
        int n = 512, t; var b = new byte[n];
        if (CM_Get_DevNode_PropertyW(node, ref k, out t, b, ref n, 0) != 0 || n == 0) return null;
        Array.Resize(ref b, n); return b;
    }

    public static IEnumerable<Found> Read()
    {
        var found = new Dictionary<string, Found>(); var on = new HashSet<string>(); var names = new Dictionary<string, string>();
        foreach (var bus in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE", "BTHHFENUM" })
        {
            int len; if (CM_Get_Device_ID_List_SizeW(out len, bus, 0x101) != 0 || len < 2) continue; // one bus, present only
            var c = new char[len]; if (CM_Get_Device_ID_ListW(bus, c, len, 0x101) != 0) continue;
            foreach (var id in new string(c).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var m = Regex.Match(id, @"(?:DEV_|_|&)([0-9A-F]{12})(?![0-9A-F])", RegexOptions.IgnoreCase); int node;
                if (!m.Success || CM_Locate_DevNodeW(out node, id, 0) != 0) continue;
                string a = m.Groups[1].Value.ToUpperInvariant();
                var yes = Get(node, connected); if (yes != null && yes[0] != 0) on.Add(a);
                var s = Get(node, name); string text = s == null ? null : Encoding.Unicode.GetString(s).Trim('\0', ' ');
                if (text != null && id.IndexOf("\\DEV_", StringComparison.OrdinalIgnoreCase) > 0) names[a] = text;
                var level = Get(node, battery);
                if (level != null && level[0] <= 100) found[a] = new Found { Key = "bt-" + a, Name = text ?? "Bluetooth device", R = Reading.Of(level[0], false, false, "Bluetooth") };
            }
        }
        foreach (var f in found.Where(x => on.Contains(x.Key)))
        {
            string n; if (names.TryGetValue(f.Key, out n)) f.Value.Name = n;
            f.Value.Kind = Detect.Guess(f.Value.Name, null);
            yield return f.Value;
        }
    }
}
