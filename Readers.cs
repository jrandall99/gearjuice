// Works out what is connected and how to read each battery.
// Only read requests are sent, and only to brands or models known to understand them.
// Anything else is listed as found but unreadable, and is never sent anything.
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
    public bool Unknown; // charging, but the device does not say how full it is
    public DateTime At = DateTime.UtcNow;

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
    public int Usb;         // USB ID of the device or its dongle, 0 if it has none
}

static class Detect
{
    public static List<HidInfo> LastHid = new List<HidInfo>();
    static DateTime listed;
    static volatile bool changed = true;

    // Call when something is plugged in or out, or the user asks for a refresh. The device list is only rebuilt then, or every 10 minutes as a safety net.
    public static void Changed() { changed = true; }

    // With `only`, asks just those devices and leaves everything else alone.
    public static List<Found> All(ICollection<string> only = null)
    {
        bool fresh = changed; changed = false;
        if (fresh) { LogitechHidpp.Rescan(); Razer.Rescan(); }
        if (fresh || Older(listed, 10)) { LastHid = Hid.All(); listed = DateTime.UtcNow; }
        var hid = LastHid;
        var claimed = new HashSet<int>();
        var res = new List<Found>();
        Action<Func<IEnumerable<Found>>> run = f => { try { foreach (var x in f()) Merge(res, x); } catch (Exception) { } };
        run(() => Models.Read(hid, claimed, only));
        if (Wants(only, "hidpp-")) run(() => LogitechHidpp.Read(hid, claimed, only));
        if (Wants(only, "razer-")) run(() => Razer.Read(hid, claimed, only));
        if (Wants(only, "page-")) run(() => PageMice.Read(hid, claimed, only));
        if (Wants(only, "shark-")) run(() => AttackShark.Read(hid, claimed, only));
        if (Wants(only, "ps-")) run(() => PlayStation.Read(hid, claimed, only));
        if (Wants(only, "switch-")) run(() => Nintendo.Read(hid, claimed, only));
        if (Wants(only, "xbox-")) run(() => Xbox.Read());
        if (Wants(only, "bt-")) run(() => Bluetooth.Read());
        if (only == null) run(() => Unreadable(hid, claimed));
        else res.RemoveAll(f => !only.Contains(f.Key));
        return res;
    }

    // Also true if the clock was put back, so nothing waits for it to catch up.
    public static bool Older(DateTime t, int minutes) { return (DateTime.UtcNow - t).Duration() > TimeSpan.FromMinutes(minutes); }

    static bool Wants(ICollection<string> only, string prefix) { return only == null || only.Any(k => k.StartsWith(prefix)); }

    // The same device can show up twice, such as on its cable and its dongle, or over Bluetooth and HID. Keep whichever answered first.
    static void Merge(List<Found> all, Found x)
    {
        var same = all.Find(a => a.Key == x.Key || (a.Readable && x.Readable && a.Name.Equals(x.Name, StringComparison.OrdinalIgnoreCase)));
        if (same == null) all.Add(x);
        else if (same.R == null) { same.R = x.R; same.Off |= x.Off; if (x.R != null) same.Usb = x.Usb; }
    }

    public static int Id(HidInfo d) { return d.Vid << 16 | d.Pid; }

    public static Kind Guess(string name, IEnumerable<HidInfo> parts)
    {
        string n = (name ?? "").ToLowerInvariant();
        if (Regex.IsMatch(n, "headset|headphone|earbud|buds|airpods|arctis|cloud|hands-free|audio|\\b(wh|wf)-|bose|jabra|soundcore|beats|sennheiser|jbl")) return Kind.Headset;
        if (Regex.IsMatch(n, "controller|gamepad|dualsense|dualshock|xbox")) return Kind.Controller;
        if (Regex.IsMatch(n, "keyboard|keys")) return Kind.Keyboard;
        if (Regex.IsMatch(n, "mouse|trackball|mx master|mx anywhere")) return Kind.Mouse;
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
            yield return new Found { Key = "hid-" + g.Key.ToString("x8"), Name = name, Kind = Guess(name, g), Readable = false, Usb = g.Key };
        }
    }
}

// Devices that need their own request. Each entry is a group of USB IDs that all speak the same way.
static partial class Models
{
    delegate Reading Reader(HidLink link, string via);

    class Model
    {
        public string Key, Name; public Kind Kind; public int Vid, Cable, Dongle, Mi = -1, Page; public Reader Read;
        public Predicate<byte[]> Event; // packets the device sends by itself when it is switched on or off
        public int Size;    // exact length of its requests, where a neighbouring channel would otherwise look the same. 0 is any
        public bool Named;  // go by our name, as the USB one only describes the dongle
        public bool Shared; // the dongle takes several kinds of device and does not say which, so it is only listed once something answers
        public Func<HidLink, Model> Who;  // asks such a dongle which device just answered. Null when it does not say this time
        public Predicate<int[]> Paired;   // for a receiver that lists what is paired to it: whether to ask for this one. The list is null if it has none to give
    }

    static readonly List<Model> list = Build();
    static Func<HidInfo, HidLink> open = HidLink.Open; // replaceable for tests
    static Dictionary<string, Model> behind = new Dictionary<string, Model>(); // who last answered in each place of a shared dongle, so that it can also be reported as off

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
        hs(0x1038, "SteelSeries Arctis Nova 7", 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 0, 0xB0 }, b => b[4] == 0 ? Reading.Off : Reading.Of(b[3], b[4] <= 2, false, via)), new[] { 0x22A1, 0x227E, 0x2258, 0x229E, 0x22AD, 0x22A9, 0x22A5, 0x22A7, 0x2298 });
        hs(0x1038, "SteelSeries Arctis Nova 5 / 3 Wireless", 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 0, 0xB0 }, b => b[2] == 2 ? Reading.Off : Reading.Of(b[4], b[5] == 1, false, via)), new[] { 0x2232, 0x2253, 0x2269, 0x226D });
        hs(0x1038, "SteelSeries Arctis Nova Pro Wireless", 4, 0, (k, via) => Simple(k, via, new byte[] { 6, 0xB0 }, b => b.Length < 16 ? null : b[15] == 1 ? Reading.Off : Reading.Of(Scale(b[6], 0, 8), b[15] == 2, false, via)), new[] { 0x12E0, 0x12E5 });
        hs(0x1B1C, "Corsair wireless headset", 3, 0xFFC5, CorsairVoid, new[] { 0x1B27, 0x0A14, 0x0A16, 0x0A17, 0x0A1D, 0x0A1A, 0x1B2A, 0x1B23, 0x1B29, 0x0A55, 0x0A51, 0x0A52, 0x0A38, 0x0A4F, 0x0A2B, 0x0A75, 0x0A56 });
        hs(0x046D, "Logitech PRO X 2 LIGHTSPEED", 3, 0xFFA0, ProX2, new[] { 0x0AF7 });
        hs(0x03F0, "HyperX Cloud II Wireless", 0, 0xFF90, CloudII, new[] { 0x0696, 0x018B });
        hs(0x03F0, "HyperX Cloud III S Wireless", 3, 0x01C0, CloudIIIS, new[] { 0x02CC });
        hs(0x03F0, "HyperX Cloud Alpha Wireless", -1, 0, CloudAlpha, new[] { 0x098D });

        var x2 = l.Find(m => m.Key == "046d-0af7");
        x2.Cable = 0x0AF8; x2.Mi = -1; // on its charging cable the headset is a USB device of its own, with a different layout
        x2.Event = b => b[0] == 0x51 && b[1] == 5 && b[3] != 0xFF; // FF is only a refusal of someone's question

        // Newer HyperX gear shares one status request.
        l.Add(new Model { Key = "03f0-01b9", Name = "HyperX Alloy Rise 75 Wireless", Kind = Kind.Keyboard, Vid = 0x03F0, Cable = 0x0EB8, Dongle = 0x01B9, Mi = 2, Page = 0xFF90, Read = HyperX });
        l.Add(new Model { Key = "03f0-06bf", Name = "HyperX Pulsefire Saga Pro", Kind = Kind.Mouse, Vid = 0x03F0, Cable = 0x04BF, Dongle = 0x06BF, Page = 0xFF90, Read = HyperX });
        l.Add(new Model { Key = "03f0-08be", Name = "HyperX Cloud Alpha 2 Wireless", Kind = Kind.Headset, Vid = 0x03F0, Dongle = 0x08BE, Mi = 2, Page = 0xFF13, Read = HyperX });

        MoreSteelSeries(l); MoreHyperX(l); Corsair(l); Asus(l); Compx(l); RazerHeadsets(l); // each in its own file
        return l;
    }

    // Collections worth listening to, with the device they belong to and which packets matter.
    public static IEnumerable<Tuple<string, HidInfo, Predicate<byte[]>>> Events(List<HidInfo> hid)
    {
        return from m in list where m.Event != null from d in hid where d.Is(m.Vid, m.Dongle) && d.Page == m.Page select Tuple.Create(m.Key, d, m.Event);
    }

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        var lists = new Dictionary<string, int[]>();
        foreach (var m in list)
        {
            // A device behind a shared dongle goes by its own key once it is known, so its brand is enough to look there. The keys of the places themselves have a second dash.
            if (only != null && !only.Contains(m.Key) && (m.Who == null || !only.Any(k => k.StartsWith(m.Vid.ToString("x4") + "-") && k.LastIndexOf('-') == 4))) continue;
            Found f = null;
            foreach (int pid in new[] { m.Cable, m.Dongle })
            {
                if (pid == 0) continue;
                var parts = hid.Where(d => d.Is(m.Vid, pid) && (m.Paired == null || d.Mi == m.Mi && d.Page == m.Page && m.Paired(AsusPairs(d, hid, lists)))).ToList();
                if (parts.Count == 0) continue;
                if (!m.Shared) claimed.Add(m.Vid << 16 | pid);
                if (f == null)
                {
                    string own = parts.Select(d => d.Product).FirstOrDefault(p => p != "");
                    f = new Found { Key = m.Key, Name = !m.Named && own != null && own.Length > 5 ? own : m.Name, Kind = m.Kind, Usb = m.Vid << 16 | pid };
                }
                if (f.R != null) continue;
                foreach (var d in parts.Where(d => d.Out > 1 && (m.Mi < 0 || d.Mi == m.Mi) && (m.Page == 0 ? d.Page >= 0xFF00 : d.Page == m.Page) && (m.Size == 0 || d.Out == m.Size)))
                {
                    try { using (var link = open(d)) if (link != null) { var r = m.Read(link, pid == m.Cable ? "cable" : "wireless"); if (r == Reading.Off) f.Off = true; else f.R = r; if (f.R != null && m.Who != null) { var who = m.Who(link); if (who != null) behind[m.Key] = who; } } }
                    catch (Exception) { } // unplugged mid-read, asleep, access denied: all mean "no reading"
                    if (f.R != null) break;
                }
            }
            if (f == null || m.Shared && f.R == null && only == null) continue;
            Model known;
            if (m.Who != null && behind.TryGetValue(m.Key, out known)) { f.Key = known.Key; f.Name = known.Name; f.Kind = known.Kind; }
            if (f.R != null) f.Off = false;
            claimed.Add(f.Usb);
            yield return f;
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
        if (via == "cable")
        {
            // No dongle in between, so the headset is first asked where its battery feature (0104) is, then for the level.
            var at = k.Ask(new byte[] { 0x51, 5, 0, 0, 0x0A, 1, 4 }, 3, 300, b => b[0] == 0x51 && b[3] == 0 && b[4] == 0x0A);
            if (at == null || at[5] == 0) return null;
            var c = k.Ask(new byte[] { 0x51, 3, 0, at[5], 0x0A }, 3, 300, b => b[0] == 0x51 && b[3] == at[5] && b[4] == 0x0A);
            return c == null ? null : Reading.Of(c[5], c[7] == 1 || c[7] == 2, (c[7] == 1 || c[7] == 2) && c[5] == 100, via);
        }
        var r = k.Ask(new byte[] { 0x51, 8, 0, 3, 0x1A, 0, 3, 0, 4, 0x0A }, 5, 300, b => b[0] == 0x51 && (b[1] == 0x0B && b[8] == 4 || b[1] == 5 && b[3] == 0xFF && b[5] == 0x1A));
        return r == null ? null : r[1] == 5 ? Reading.Off : Reading.Of(r[10], r[12] == 2 && r[10] < 100, r[12] == 2 && r[10] == 100, via);
    }
}

// Logitech's own HID++ language. Devices describe themselves, so no model list is needed.
static class LogitechHidpp
{
    class Dev { public string Name; public Kind Kind; public int Feature; public byte Index; public string Key { get { return "hidpp-" + Name.ToLowerInvariant().Replace('\\', ' '); } } }
    static readonly Dev NoBattery = new Dev { Name = "" }; // answered, but is wired or has no battery to report
    static readonly Dictionary<string, Dev> known = new Dictionary<string, Dev>();
    static readonly Dictionary<string, DateTime> lastScan = new Dictionary<string, DateTime>();
    const byte Me = 0x0B; // marks our requests so replies meant for G HUB are ignored

    public static void Rescan() { lastScan.Clear(); known.Clear(); }

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        var res = new List<Found>();
        foreach (var d in hid.Where(x => x.Vid == 0x046D && x.Out == 20 && x.In == 20 && (x.Page == 0xFF00 || x.Page == 0xFF43) && !claimed.Contains(Detect.Id(x))).ToList())
        {
            bool receiver = (d.Pid & 0xFF00) == 0xC500;
            int[] slots = !receiver ? new[] { 0xFF } : d.Pid == 0xC52B || d.Pid == 0xC532 || d.Pid == 0xC548 ? new[] { 1, 2, 3, 4, 5, 6 } : new[] { 1, 2 };
            // Looks for new devices every round while none is known here, otherwise every 5 minutes. Also when asked for one that is not known yet.
            bool scan; DateTime t;
            if (only != null) scan = only.Any(k => k.StartsWith("hidpp-") && !known.Values.Any(v => v.Key == k));
            else
            {
                scan = !slots.Any(s => known.ContainsKey(d.Path + "|" + s)) || !lastScan.TryGetValue(d.Path, out t) || Detect.Older(t, 5);
                if (scan) lastScan[d.Path] = DateTime.UtcNow;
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
                        if (dev == NoBattery) continue;
                        claimed.Add(Detect.Id(d));
                        if (only != null && !only.Contains(dev.Key)) continue;
                        res.Add(new Found { Key = dev.Key, Name = dev.Name, Kind = dev.Kind, Usb = Detect.Id(d), R = Battery(link, (byte)s, dev, receiver) });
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

    // Where a feature is, 0 if the device does not have it, -1 if it did not answer.
    static int Find(HidLink k, byte dev, int feature)
    {
        var r = Call(k, dev, 0, 0, (byte)(feature >> 8), (byte)feature);
        return r == null ? -1 : r[4];
    }

    // Null if anything went unanswered, so that a lost packet never leaves a half read name behind.
    static Dev Identify(HidLink k, byte s, HidInfo d)
    {
        if (Call(k, s, 0, 1, 0, 0, 0xAA) == null) return null; // nothing awake in this slot
        var dev = new Dev { Name = "", Kind = Kind.Other };
        foreach (int f in new[] { 0x1004, 0x1000, 0x1001, 0x1F20 })
        {
            int at = Find(k, s, f); if (at < 0) return null;
            if (at > 0) { dev.Index = (byte)at; dev.Feature = f; break; }
        }
        if (dev.Feature == 0) return NoBattery;
        int found = Find(k, s, 5); if (found < 0) return null;
        if (found > 0)
        {
            byte n = (byte)found;
            var c = Call(k, s, n, 0); if (c == null) return null; int len = c[4];
            var sb = new StringBuilder();
            while (sb.Length < len) { var part = Call(k, s, n, 1, (byte)sb.Length); if (part == null) return null; sb.Append(Encoding.ASCII.GetString(part, 4, Math.Min(16, len - sb.Length))); }
            dev.Name = sb.ToString().Trim('\0', ' ');
            var t = Call(k, s, n, 2);
            if (t == null) return null;
            dev.Kind = t[4] == 0 || t[4] == 2 ? Kind.Keyboard : t[4] >= 3 && t[4] <= 5 ? Kind.Mouse : t[4] == 8 ? Kind.Headset : Kind.Other;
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
        if (dev.Feature == 0x1000)
        {
            // These only know their level on battery. While charging most of them say 0, and 3 means fully charged.
            bool power = c == 1 || c == 2 || c == 4;
            if (c == 3) return Reading.Of(100, false, true, via);
            if (a == 0) return power ? new Reading { Unknown = true, Charging = true, Via = via } : null;
            return Reading.Of(a, power, false, via);
        }
        int mv = a << 8 | b;
        if (mv < 2500 || mv > 5000) return null;
        bool charging = dev.Feature == 0x1001 ? (c & 0x80) != 0 : (c & 2) != 0;
        var e = Reading.Of(FromVoltage(mv), charging, false, via); e.Estimated = true;
        return e;
    }

    // Typical lithium battery curve, for devices that only report a voltage.
    public static int FromVoltage(int mv)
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
    static readonly int[] waits = { 40, 60, 100, 200 }; // some models need 400 ms in all

    // Replaceable for tests.
    static Func<HidInfo, byte[], Predicate<byte[]>, byte[]> send = (d, q, done) => Hid.FeatureExchange(d, q, waits, done);

    public static void Rescan() { refused.Clear(); }

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        foreach (var g in hid.Where(d => d.Vid == 0x1532).GroupBy(Detect.Id).ToList())
        {
            // Keyed by name, as the cable and the dongle have different IDs.
            string name = g.Select(d => d.Product).FirstOrDefault(p => p != "") ?? "Razer device", key = "razer-" + name.ToLowerInvariant().Replace('\\', ' ');
            if (only != null && !only.Contains(key)) continue;
            DateTime t; if (refused.TryGetValue(g.Key, out t) && !Detect.Older(t, 10)) continue;
            Reading r = null; byte ok; bool asleep = false; int status;
            var tx = works.TryGetValue(g.Key, out ok) ? new[] { ok } : new byte[] { 0x1F, 0x3F, 0x9F, 0xFF, 0x08 };
            foreach (var d in g.Where(x => x.Feature == 91))
            {
                foreach (byte id in tx)
                {
                    int level = Ask(d, id, 0x80, out status);
                    asleep |= status == 1 || status == 2 || status == 4; // busy, answered with nothing, or no reply from the device behind the dongle
                    if (level <= 0) continue;
                    works[g.Key] = id;
                    r = Reading.Of((int)Math.Round(level * 100 / 255.0), Ask(d, id, 0x84, out status) == 1, false, "wireless");
                    break;
                }
                if (r != null) break;
            }
            if (r == null && !works.ContainsKey(g.Key)) { if (!asleep) refused[g.Key] = DateTime.UtcNow; continue; }
            claimed.Add(g.Key);
            yield return new Found { Key = key, Name = name, Kind = Detect.Guess(name, g), Usb = g.Key, R = r };
        }
    }

    static int Ask(HidInfo d, byte transaction, byte command, out int status)
    {
        var q = new byte[91]; q[2] = transaction; q[6] = 2; q[7] = 7; q[8] = command;
        for (int i = 3; i < 89; i++) q[89] ^= q[i];
        // 0 and 1 mean it is still working on it, 2 is success, the rest are refusals. Other programs' answers are skipped.
        int last = 0;
        var r = send(d, q, b => { bool mine = b[2] == transaction && b[7] == 7 && b[8] == command; if (mine) last = b[1]; return mine && b[1] > 1; });
        status = last;
        return r != null && r[1] == 2 ? r[10] : -1;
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
            var f = new Found { Key = key, Name = five ? "PlayStation 5 controller" : "PlayStation 4 controller", Kind = Kind.Controller, Usb = Detect.Id(d) };
            bool usb = d.In == 64, basic = false;
            try
            {
                using (var link = HidLink.Open(d))
                {
                    if (link != null) link.Wait(500, b => { f.R = Parse(b, five, usb); basic |= !usb && b[0] == 1; return f.R != null; });
                }
            }
            catch (Exception) { }
            // Over Bluetooth, pads leave the battery out until a game or Steam switches them to the full report.
            if (f.R == null && basic) { f.Readable = false; f.Name += " over Bluetooth"; }
            yield return f;
        }
    }

    static Reading Parse(byte[] r, bool five, bool usb)
    {
        int at = five ? (usb ? 53 : 54) : (usb ? 30 : 32); byte id = usb ? (byte)1 : five ? (byte)0x31 : (byte)0x11;
        if (r[0] != id || r.Length <= at) return null;
        int level = Math.Min(10, r[at] & 15), state = r[at] >> 4; string via = usb ? "cable" : "Bluetooth";
        if (five) return Reading.Of(level * 10, state == 1, state == 2, via);
        bool plugged = (state & 1) != 0;
        return Reading.Of(level * 10, plugged && level < 10, plugged && level == 10, via);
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
