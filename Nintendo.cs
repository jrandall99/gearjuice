// Nintendo Switch controllers. Like PlayStation pads they put their battery in the normal button stream, so this only listens.
// The full reports start 30, 31 or 21, then a counter, then the battery: the top 3 bits are the level from 0 to 4, the next is charging.
// Over Bluetooth a controller sends short reports without it until a game or Steam asks for the full ones. That is left to them.
using System;
using System.Collections.Generic;
using System.Linq;

static class Nintendo
{
    static Func<HidInfo, HidLink> open = HidLink.Open; // replaceable for tests

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        foreach (var d in hid.Where(x => x.Vid == 0x057E && x.Page == 1 && (x.Usage == 4 || x.Usage == 5)).ToList())
        {
            string name = d.Pid == 0x2009 ? "Switch Pro Controller" : d.Pid == 0x2006 ? "Joy-Con (L)" : d.Pid == 0x2007 ? "Joy-Con (R)" : null;
            if (name == null) continue;
            claimed.Add(Detect.Id(d));
            var f = new Found { Key = "switch-" + d.Pid.ToString("x4"), Name = name, Kind = Kind.Controller, Usb = Detect.Id(d) };
            if (only != null && !only.Contains(f.Key)) continue;
            try { using (var link = open(d)) if (link != null) link.Wait(300, b => (f.R = Parse(b, d.In == 64 ? "cable" : "Bluetooth")) != null); }
            catch (Exception) { }
            f.Readable = f.R != null; // silence can be the short reports, so it is not taken for a controller that is off
            yield return f;
        }
    }

    static Reading Parse(byte[] b, string via)
    {
        if (b.Length < 13 || b[0] != 0x30 && b[0] != 0x31 && b[0] != 0x21 || b[2] >> 5 > 4) return null;
        int level = b[2] >> 5; bool charging = (b[2] & 0x10) != 0;
        return new Reading { Label = new[] { "Empty", "Very low", "Low", "Medium", "Full" }[level], Percent = new[] { 5, 10, 25, 60, 100 }[level], Charging = charging && level < 4, Full = charging && level == 4, Via = via };
    }
}
