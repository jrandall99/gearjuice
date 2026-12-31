// ASUS ROG and TUF wireless mice and keyboards. One request each, answered by a report that starts the same way:
//   mouse     00 12 07 -> 00 12 07 00 00 LL .. CC     level at 5, charging at 10
//   keyboard  00 12 01 -> 00 12 01 00 00 00 LL .. CC  level at 6, charging at 9
// On the receivers made to take any mouse or keyboard the first byte is a channel number, 03 for the mouse.
// FF AA instead of a reply means asleep. Some mice say so after a few idle seconds, so it is treated like silence.
using System;
using System.Collections.Generic;

static partial class Models
{
    static void Asus(List<Model> l)
    {
        Action<string, Kind, int, int, int, int, Reader> add = (n, kind, cable, dongle, mi, page, read) => l.Add(new Model
        {
            Key = "0b05-" + (dongle == 0 ? cable : dongle).ToString("x4"), Name = "ASUS " + n, Named = true, Kind = kind, Vid = 0x0B05, Cable = cable, Dongle = dongle, Mi = mi, Page = page, Read = read
        });
        Reader percent = (k, via) => AsusMouse(k, via, 0, false), quarters = (k, via) => AsusMouse(k, via, 0, true);
        Action<string, int, int> mouse = (n, c, d) => add(n, Kind.Mouse, c, d, 0, 0xFF01, percent), old = (n, c, d) => add(n, Kind.Mouse, c, d, 0, 0xFF01, quarters);
        mouse("ROG Harpe Ace Aim Lab", 0x1A92, 0x1A94); mouse("ROG Harpe Ace Extreme", 0x1B67, 0); mouse("ROG Harpe Ace Mini", 0x1B63, 0); mouse("ROG Harpe II Ace", 0x1C69, 0);
        mouse("ROG Keris II Ace", 0x1B16, 0); mouse("ROG Keris II Origin", 0x1C0C, 0); mouse("ROG Keris Wireless AimPoint", 0x1A66, 0x1A68);
        mouse("ROG Gladius III Wireless", 0x197D, 0x197F); mouse("ROG Gladius III Wireless AimPoint", 0x1A70, 0x1A72); mouse("ROG Gladius III Wireless AimPoint EVA-02", 0x1B0A, 0x1B0C);
        mouse("ROG Chakram X", 0x1A18, 0x1A1A); mouse("ROG Spatha X", 0x1977, 0x1979); mouse("TUF Gaming M4 Wireless", 0, 0x19F4);
        old("ROG Chakram", 0x18E3, 0x18E5); old("ROG Keris Wireless", 0x195E, 0x1960); old("ROG Keris Wireless EVA", 0x1A57, 0x1A59);
        old("ROG Pugio II", 0x1906, 0x1908); old("ROG Strix Impact II Wireless", 0x1947, 0x1949);

        Action<string, int, int, int> keyboard = (n, c, d, at) => add(n, Kind.Keyboard, c, d, 1, 0xFF00, (k, via) => AsusKeyboard(k, via, at));
        keyboard("ROG Azoth", 0x1A83, 0x1A85, 6); keyboard("ROG Azoth Extreme", 0x1B3F, 0, 6); keyboard("ROG Azoth X", 0x1C24, 0x1C25, 6);
        keyboard("ROG Strix Scope II 96 Wireless", 0x1AAE, 0, 6); keyboard("ROG Strix Scope II 96 RX Wireless", 0x1B78, 0, 6);
        keyboard("ROG Falchion", 0x193C, 0x193E, 11); keyboard("ROG Falchion RX Low Profile", 0x1B04, 0, 11);

        // Any recent ROG mouse can be behind these. A keyboard on the first one is not read, as where its level is depends on the model.
        foreach (var r in new[] { Tuple.Create(0x1ACE, "ASUS ROG mouse"), Tuple.Create(0x1AD0, "ASUS ROG 8K mouse") })
            l.Add(new Model { Key = "0b05-" + r.Item1.ToString("x4"), Name = r.Item2, Named = true, Shared = true, Kind = Kind.Mouse, Vid = 0x0B05, Dongle = r.Item1, Mi = 2, Page = 0xFF01, Read = (k, via) => AsusMouse(k, via, 3, false) });
    }

    static byte[] AsusAsk(HidLink k, byte channel, byte what) { return k.Ask(new byte[] { channel, 0x12, what }, 3, 300, b => b.Length > 11 && b[0] == channel && b[1] == 0x12 && b[2] == what); }

    static Reading AsusMouse(HidLink k, string via, byte channel, bool quarters)
    {
        var r = AsusAsk(k, channel, 7);
        if (r == null) return null;
        var level = AsusLevel(quarters ? r[5] * 25 : r[5], r[10] != 0, via);
        if (level != null) level.Estimated = quarters; // older mice only know quarters
        return level;
    }

    static Reading AsusKeyboard(HidLink k, string via, int at)
    {
        var r = AsusAsk(k, 0, 1);
        return r == null ? null : AsusLevel(r[at], r[9] == 1, via);
    }

    // 0 is what a receiver says for something asleep, not an empty battery.
    static Reading AsusLevel(int pct, bool charging, string via) { return pct == 0 ? null : Reading.Of(pct, charging, false, via); }
}
