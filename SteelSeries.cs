// More SteelSeries gear. The rest is in Readers.cs, along with the requests these share.
using System;
using System.Collections.Generic;

static partial class Models
{
    static void MoreSteelSeries(List<Model> l)
    {
        Action<string, Kind, int, int, int, int, Reader> add = (n, kind, cable, dongle, mi, page, read) => l.Add(new Model
        {
            Key = "1038-" + dongle.ToString("x4"), Name = "SteelSeries " + n, Named = true, Kind = kind, Vid = 0x1038, Cable = cable, Dongle = dongle, Mi = mi, Page = page, Read = read
        });
        add("Aerox 3 Wireless Gen 2", Kind.Mouse, 0x1892, 0x1890, 3, 0, SteelGen2);
        add("Apex Pro TKL Wireless Gen 3", Kind.Keyboard, 0x1646, 0x1644, -1, 0xFFC0, SteelMouse); // the same request and level byte as the mice
        add("Arctis Nova Pro Wireless", Kind.Headset, 0, 0x225D, 4, 0, (k, via) => Simple(k, via, new byte[] { 6, 0xB0 }, b => b.Length < 16 ? null : b[15] == 1 ? Reading.Off : Reading.Of(Scale(b[6], 0, 8), b[15] == 2, false, via)));
        // Level at 6, power at 14 (1 is off), charging at 15. Off can also show as a level of 0.
        add("Arctis Nova Elite", Kind.Headset, 0, 0x2244, 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 1, 0xB0 }, b => b.Length < 16 ? null : b[14] == 1 || b[6] == 0 ? Reading.Off : Reading.Of(b[6], b[15] == 2, false, via)));
        add("Arctis GameBuds", Kind.Headset, 0, 0x230A, 3, 0xFFC0, (k, via) => Simple(k, via, new byte[] { 0, 0xB0 }, b => GameBuds(b, via)));
    }

    // Where each bud is comes at 4 and 5 (3 is out of the case), its level at 6 and 7. The emptier one counts, as it runs out first.
    static Reading GameBuds(byte[] b, string via)
    {
        if (b.Length < 8) return null;
        int lowest = 101;
        for (int i = 0; i < 2; i++) if (b[4 + i] == 3) lowest = Math.Min(lowest, b[6 + i]);
        return lowest == 101 ? Reading.Off : Reading.Of(lowest, false, false, via);
    }

    // The same questions as the older mice, but the reply is the state (0 battery, 1 charging, 2 full) and then the level itself.
    static Reading SteelGen2(HidLink k, string via)
    {
        byte cmd = via == "cable" ? (byte)0x92 : (byte)0xD2; bool away = false;
        var r = k.Ask(new byte[] { 0, cmd }, 8, 100, b => { if (b.Length > 3 && b[1] == 0x40 && b[2] == 0xFF) away = true; return b.Length > 3 && b[1] == cmd; });
        if (r == null) return away ? Reading.Off : null;
        // For about a minute after a cable goes in or out it does not know the level.
        if (r[3] == 0xFF && r[2] == 1) return new Reading { Unknown = true, Charging = true, Via = via };
        return Reading.Of(r[3], r[2] == 1, r[2] == 2, via);
    }
}
