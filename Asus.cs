// ASUS ROG and TUF wireless mice and keyboards. One request each, answered by a report that starts the same way:
//   mouse     00 12 07 -> 00 12 07 00 00 LL .. CC     level at 5, charging at 10
//   keyboard  00 12 01 -> 00 12 01 00 00 00 LL .. CC  level at 6, charging at 9
// On the receivers made to take any mouse or keyboard the first byte is a channel number, 03 for the mouse and 02 for the keyboard.
// The Omni receiver also lists what is paired to it, whether it is on or not, with 4 bytes for each and a product number of 0 at the end:
//   01 A0 00 -> 01 A0 00 NN 00 PP PP CH ..    PP the product number with the low byte first, CH its channel
// FF AA instead of a reply means asleep. Some mice say so after a few idle seconds, so it is treated like silence.
using System;
using System.Collections.Generic;
using System.Linq;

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

        Action<string, int, int, int> keyboard = (n, c, d, at) => add(n, Kind.Keyboard, c, d, 1, 0xFF00, (k, via) => AsusKeyboard(k, via, 0, at));
        keyboard("ROG Azoth", 0x1A83, 0x1A85, 6); keyboard("ROG Azoth Extreme", 0x1B3F, 0, 6); keyboard("ROG Azoth X", 0x1C24, 0x1C25, 6);
        keyboard("ROG Strix Scope II 96 Wireless", 0x1AAE, 0, 6); keyboard("ROG Strix Scope II 96 RX Wireless", 0x1B78, 0, 6);
        keyboard("ROG Falchion", 0x193C, 0x193E, 11); keyboard("ROG Falchion RX Low Profile", 0x1B04, 0, 11);

        // Behind the Omni receiver, by the numbers its list has for them. A device that is known on its cable keeps that key, so it stays one device on either.
        var mice = new HashSet<int>();
        Action<string, Kind, int, int[]> omni = (n, kind, at, ids) =>
        {
            var own = l.Find(m => m.Vid == 0x0B05 && m.Name == "ASUS " + n); bool isMouse = kind == Kind.Mouse;
            if (isMouse) mice.UnionWith(ids);
            l.Add(new Model
            {
                Key = own != null ? own.Key : "0b05-" + ids[0].ToString("x4"), Name = "ASUS " + n, Named = true, Shared = true, Kind = kind, Vid = 0x0B05, Dongle = 0x1ACE, Mi = 2, Page = isMouse ? 0xFF01 : 0xFF00,
                Paired = there => there != null && there.Any(p => ids.Contains(p & 0xFFFF)), Read = (k, via) => isMouse ? AsusMouse(k, via, 3, false) : AsusKeyboard(k, via, 2, at)
            });
        };
        Action<string, int[]> omniMouse = (n, ids) => omni(n, Kind.Mouse, 0, ids);
        omniMouse("ROG Harpe Ace Aim Lab", new[] { 0x1A94 }); omniMouse("ROG Harpe Ace Extreme", new[] { 0x1B68, 0x1B69 }); omniMouse("ROG Harpe Ace Mini", new[] { 0x1B65 });
        omniMouse("ROG Keris II Ace", new[] { 0x1B18, 0x1B1A }); omniMouse("ROG Keris II Origin", new[] { 0x1C0E }); omniMouse("ROG Keris II Origin KJP", new[] { 0x1D4E });
        omniMouse("ROG Keris Wireless AimPoint", new[] { 0x1A68, 0x1A6A }); omniMouse("ROG Gladius III Wireless AimPoint", new[] { 0x1A72 }); omniMouse("ROG Strix Impact III Wireless", new[] { 0x1AD7 });
        Action<string, int, int> omniKeyboard = (n, id, at) => omni(n, Kind.Keyboard, at, new[] { id });
        omniKeyboard("ROG Azoth", 0x1A85, 6); omniKeyboard("ROG Azoth Extreme", 0x1B42, 6); omniKeyboard("ROG Azoth Extreme SE", 0x1CF1, 6);
        omniKeyboard("ROG Strix Scope II 96 Wireless", 0x1AB0, 6); omniKeyboard("ROG Strix Scope II 96 RX Wireless", 0x1B7A, 6); omniKeyboard("ROG Strix Morph 96 Wireless", 0x1CEA, 6);
        omniKeyboard("ROG Falchion RX Low Profile", 0x1B06, 11);

        // Any other recent ROG mouse, all of which answer alike. An unknown keyboard is not read, as where its level is depends on the model.
        Action<int, string, Predicate<int[]>> other = (dongle, n, paired) => l.Add(new Model { Key = "0b05-" + dongle.ToString("x4"), Name = n, Named = true, Shared = true, Kind = Kind.Mouse, Vid = 0x0B05, Dongle = dongle, Mi = 2, Page = 0xFF01, Paired = paired, Read = (k, via) => AsusMouse(k, via, 3, false) });
        other(0x1ACE, "ASUS ROG mouse", there => there == null || there.Length == 0 || !there.Any(p => mice.Contains(p & 0xFFFF)) && there.Any(p => p >> 16 != 2)); other(0x1AD0, "ASUS ROG 8K mouse", null);
    }

    static Dictionary<string, int[]> pairs = new Dictionary<string, int[]>(); // what each receiver last said, for when it is busy or refuses

    // What is paired to the receiver that this collection is part of, each with its channel above the product number, or null if it will not say. `asked` is what was already found in this round.
    static int[] AsusPairs(HidInfo part, List<HidInfo> hid, Dictionary<string, int[]> asked)
    {
        // The parts of one receiver share the middle of their path, which tells two receivers apart: ..#8&2a1b3c&0&0001#..
        Func<HidInfo, string> receiver = d => { var p = d.Path.Split('#'); return p.Length < 3 || p[2].LastIndexOf('&') < 0 ? d.Path : p[2].Substring(0, p[2].LastIndexOf('&')); };
        string id = receiver(part); int[] there;
        if (asked.TryGetValue(id, out there)) return there;
        pairs.TryGetValue(id, out there);
        var list = hid.Find(d => d.Is(part.Vid, part.Pid) && d.Mi == 2 && d.Page == 0xFF02 && d.Out > 1 && receiver(d) == id);
        try
        {
            using (var k = list == null ? null : open(list))
            {
                var r = k == null ? null : k.Ask(new byte[] { 1, 0xA0, 0 }, 3, 300, b => b.Length > 8 && b[0] == 1 && (b[1] == 0xA0 && b[2] == 0 || b[1] == 0xFF && b[2] == 0xAA));
                if (r != null && r[1] == 0xA0) pairs[id] = there = Enumerable.Range(0, (r.Length - 5) / 4).Select(i => r[5 + i * 4] | r[6 + i * 4] << 8 | r[7 + i * 4] << 16).TakeWhile(p => (p & 0xFFFF) != 0).ToArray();
            }
        }
        catch (Exception) { } // unplugged or in use: go by what it last said
        return asked[id] = there;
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

    static Reading AsusKeyboard(HidLink k, string via, byte channel, int at)
    {
        var r = AsusAsk(k, channel, 1);
        return r == null ? null : AsusLevel(r[at], r[9] == 1, via);
    }

    // 0 is what a receiver says for something asleep, not an empty battery.
    static Reading AsusLevel(int pct, bool charging, string via) { return pct == 0 ? null : Reading.Of(pct, charging, false, via); }
}
