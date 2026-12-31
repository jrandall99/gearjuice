// Glorious, newer Lamzu, WLmouse and some Attack Shark mice. The brands differ but the chip maker's commands are the same.
// Both ways are a 64 byte feature report without a number, which Windows shows with a 00 in front:
//   request  00 00 00 02 02 00 83        ask the mouse for 2 bytes: page 0, item 83, its battery
//   reply    00 EE 00 02 02 00 83 CC LL  EE A1 done, A4 no mouse there, anything else not ready yet. CC charging, LL percent
using System;
using System.Collections.Generic;
using System.Linq;

static class PageMice
{
    class Mouse { public string Key, Name; public int Vid, Cable; public int[] Dongles; }

    static readonly List<Mouse> list = Build();
    static readonly int[] waits = { 50, 60, 80, 120 }; // the dongle passes the question on over the air
    static Func<HidInfo, byte[], Predicate<byte[]>, byte[]> send = (d, q, done) => Hid.FeatureExchange(d, q, waits, done); // replaceable for tests

    static List<Mouse> Build()
    {
        var l = new List<Mouse>(); string brand = ""; int vid = 0;
        Action<string, int, int[]> add = (n, cable, dongles) => l.Add(new Mouse { Key = "page-" + vid.ToString("x4") + "-" + (dongles.Length > 0 ? dongles[0] : cable).ToString("x4"), Name = brand + " " + n, Vid = vid, Cable = cable, Dongles = dongles });
        Action<string, int, int> one = (n, cable, dongle) => add(n, cable, new[] { dongle });

        brand = "Glorious"; vid = 0x258A;
        one("Model O Wireless", 0x2011, 0x2022); one("Model O- Wireless", 0x2013, 0x2024); one("Model D Wireless", 0x2012, 0x2023); one("Model D- Wireless", 0x2014, 0x2025);
        one("Model O Pro Wireless", 0x2015, 0x2027); one("Series One Pro Wireless", 0x2018, 0x2031); one("Model O 2 Pro", 0x2019, 0x2033); one("Model D 2 Pro", 0x201A, 0x2034);
        one("Model O 2 Pro 4K/8K", 0x201B, 0x2035); one("Model D 2 Pro 4K/8K", 0x201C, 0x2036); one("Series 2 Pro", 0x201D, 0x2039);

        brand = "LAMZU"; vid = 0x37B0;
        add("Maya", 0x0011, new[] { 0x0013, 0x0015 }); add("Inca", 0x0009, new[] { 0x000F, 0x0010 }); add("Paro", 0x0007, new[] { 0x000D, 0x000E }); add("Thorn", 0x0017, new[] { 0x0019, 0x001B });
        one("Atlantis OG Champion", 0x0025, 0x0027); add("Atlantis Mini", 0x0028, new[] { 0x002B, 0x002A });
        one("mouse", 0, 0x0001); one("mouse (1K)", 0, 0x0003); // sold with several models
        vid = 0x373E; add("Maya X", 0x001C, new[] { 0x001D, 0x001E });

        brand = "WLmouse"; vid = 0x36A7;
        one("Beast X", 0xA884, 0xA883); one("Beast X Pro", 0xA871, 0xA870); one("Beast X Mini", 0xA886, 0xA885); one("Beast X Mini Pro", 0xA869, 0xA868); one("Beast X Max", 0xA881, 0xA880); one("Sword X", 0xA879, 0xA878);

        brand = "Attack Shark"; vid = 0x373E;
        one("R5 Ultra", 0x0046, 0x0047); one("R6", 0x0021, 0x0022); one("R8", 0x003A, 0x003B);
        return l;
    }

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        foreach (var m in list)
        {
            if (only != null && !only.Contains(m.Key)) continue;
            Found f = null;
            foreach (int pid in new[] { m.Cable }.Concat(m.Dongles))
            {
                if (pid == 0 || f != null && f.R != null) continue;
                var d = hid.FirstOrDefault(x => x.Is(m.Vid, pid) && x.Mi == 2 && x.Page >= 0xFF00 && x.Feature == 65);
                if (d == null) continue;
                claimed.Add(Detect.Id(d));
                if (f == null) f = new Found { Key = m.Key, Name = m.Name, Kind = Kind.Mouse, Usb = Detect.Id(d) };
                f.R = Ask(d, pid == m.Cable, ref f.Off);
                if (f.R != null) { f.Usb = Detect.Id(d); f.Off = false; }
            }
            if (f != null) yield return f;
        }
    }

    static Reading Ask(HidInfo d, bool cable, ref bool off)
    {
        var q = new byte[65]; q[3] = 2; q[4] = 2; q[6] = 0x83;
        bool gone = false;
        // Some dongles answer 0 for a mouse that is off, and some say it before the mouse has replied, so 0 is waited out.
        var r = send(d, q, b =>
        {
            if (b.Length < 9 || b[3] != 2 || b[5] != 0 || b[6] != 0x83) return false;
            gone = b[1] == 0xA4;
            return b[1] == 0xA1 && b[4] == 2 && (b[8] > 0 || b[7] == 1);
        });
        off |= gone;
        // Not every model fills in the charging byte, but one on its cable is always taking power.
        return r == null ? null : Reading.Of(r[8], r[7] == 1 || cable && r[7] == 0 && r[8] < 100, r[7] == 2 || cable && r[7] == 0 && r[8] == 100, cable ? "cable" : "wireless");
    }
}
