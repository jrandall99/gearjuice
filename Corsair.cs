// Corsair's newer wireless mice, keyboards and headsets. They keep numbered properties, and a property can only be read here, never set:
//   request  00 TT 02 PP                  TT 08 the device on this USB port, 08 + n the one linked in place n of a dongle
//   reply    00 SS 02 EE VV VV VV VV      SS is n, EE 0 when it went well, then the value with the low byte first
// Headsets number their reports, so theirs start 02 and 01 instead of 00. Property 0F is the level in tenths of a percent,
// 10 is the power state, 12 is the product number the device has on its own cable, and 36 is which places of a dongle are linked.
using System;
using System.Collections.Generic;
using System.Linq;

static partial class Models
{
    static void Corsair(List<Model> l)
    {
        const int page = 0xFF42;
        Action<string, Kind, int, int> own = (n, kind, cable, dongle) => l.Add(new Model
        {
            Key = "1b1c-" + (dongle == 0 ? cable : dongle).ToString("x4"), Name = "Corsair " + n, Named = true, Kind = kind, Vid = 0x1B1C,
            Cable = cable, Dongle = dongle, Mi = 1, Page = page, Read = (k, via) => Bragi(k, via, 1, 0, 0)
        });
        own("Dark Core RGB Pro SE", Kind.Mouse, 0x1B7E, 0x1B7F); own("Dark Core RGB Pro", Kind.Mouse, 0x1B80, 0x1B81);
        own("Ironclaw RGB Wireless", Kind.Mouse, 0x1B4C, 0x1B66); own("Harpoon RGB Wireless", Kind.Mouse, 0x1B5E, 0x1B65);
        own("Katar Pro Wireless", Kind.Mouse, 0, 0x1B94);
        own("K57 RGB Wireless", Kind.Keyboard, 0x1B6E, 0x1B62); own("K65 Plus Wireless", Kind.Keyboard, 0x2B10, 0x2B07);
        // These share a dongle that takes any Corsair device, so only their own cable says which one it is.
        own("Sabre RGB Pro Wireless", Kind.Mouse, 0x1B98, 0); own("M65 RGB Ultra Wireless", Kind.Mouse, 0x1BB5, 0);
        own("M75 Wireless", Kind.Mouse, 0x1BF1, 0); own("M75 Air", Kind.Mouse, 0x1BF2, 0); own("Nightsabre Wireless", Kind.Mouse, 0x1BB8, 0);
        own("Darkstar Wireless", Kind.Mouse, 0x1BB2, 0); own("Scimitar RGB Elite Wireless", Kind.Mouse, 0x1BDB, 0);
        own("K100 Air Wireless", Kind.Keyboard, 0x1BAB, 0); own("K70 Pro Mini Wireless", Kind.Keyboard, 0x1BB6, 0); own("K70 Core TKL Wireless", Kind.Keyboard, 0x2B02, 0);

        // What a device on a shared dongle can turn out to be. It keeps the key it has on its cable, so it stays one device on either.
        var ids = l.Where(m => m.Vid == 0x1B1C && m.Page == page && m.Mi == 1 && m.Cable != 0).ToDictionary(m => m.Cable);
        ids[0x1BD6] = ids[0x1BB5]; ids[0x2B08] = ids[0x1BF1]; ids[0x1BD3] = ids[0x1BB6]; ids[0x2B11] = ids[0x2B23] = ids[0x2B10];
        Action<string, Kind, int> also = (n, kind, id) => ids[id] = new Model { Key = "1b1c-" + id.ToString("x4"), Name = "Corsair " + n, Kind = kind };
        also("Ironclaw Wireless SE", Kind.Mouse, 0x2B32); also("Harpoon V2 Wireless", Kind.Mouse, 0x2B2E); also("Scimitar Elite Wireless SE", Kind.Mouse, 0x2B22);
        also("M55 Wireless", Kind.Mouse, 0x1BFB); also("MAKR 75", Kind.Keyboard, 0x2B04);

        foreach (int pid in new[] { 0x1BA6, 0x1BDC, 0x2B00 })
            for (int n = 1; n <= 3; n++)
            {
                int place = n; Model any = null;
                l.Add(any = new Model
                {
                    Key = "1b1c-" + pid.ToString("x4") + "-" + n, Name = "Corsair wireless device" + (n == 1 ? "" : " " + n), Named = true, Shared = true, Kind = Kind.Other,
                    Vid = 0x1B1C, Dongle = pid, Mi = 1, Page = page, Read = (k, via) => Bragi(k, via, place, 0, 0), Who = k => BragiWho(k, 8 + place, ids, any)
                });
            }

        Action<string, int, int> headset = (n, cable, dongle) => l.Add(new Model
        {
            Key = "1b1c-" + dongle.ToString("x4"), Name = "Corsair " + n, Named = true, Kind = Kind.Headset, Vid = 0x1B1C, Cable = cable, Dongle = dongle, Mi = 3, Page = page,
            Read = (k, via) => Bragi(k, via, 1, 2, 1)
        });
        headset("Virtuoso RGB Wireless XT", 0x0A62, 0x0A64); headset("Virtuoso RGB Wireless SE", 0x0A3D, 0x0A3E); headset("Virtuoso RGB Wireless SE", 0x0A3F, 0x0A40);
        headset("Virtuoso RGB Wireless", 0x0A41, 0x0A42); headset("Virtuoso RGB Wireless", 0x0A43, 0x0A44);
        headset("HS80 RGB Wireless", 0x0A69, 0x0A6B); headset("HS80 RGB Wireless", 0, 0x0A73);
    }

    // The value of a property, -1 for silence or -2 when the device says it has no such property.
    static int BragiGet(HidLink k, int to, byte what, byte asks, byte answers)
    {
        var r = k.Ask(new byte[] { asks, (byte)to, 2, what }, 2, 300, b => b.Length > 7 && b[0] == answers && b[2] == 2 && (b[1] == (to & 7) || b[1] == to));
        return r == null ? -1 : r[3] != 0 ? -2 : r[4] | r[5] << 8 | r[6] << 16;
    }

    // A known product number is far above any level or power state, so one is enough. An unknown one has to come twice.
    static Model BragiWho(HidLink k, int target, Dictionary<int, Model> ids, Model unknown)
    {
        for (int i = 0, last = -1; i < 3; i++)
        {
            Model m; int id = BragiGet(k, target, 0x12, 0, 0);
            if (id == -1) return null;
            if (id == -2) return unknown;
            if (ids.TryGetValue(id, out m)) return m;
            if (id > 1000 && id == last) return unknown;
            last = id;
        }
        return null;
    }

    static Reading Bragi(HidLink k, string via, int place, byte asks, byte answers)
    {
        // Replies do not say which property they are about, and iCUE's questions are answered here too. So a level only counts
        // when two in a row agree, and below 1% it is taken for something else, as power states and linked places are small numbers.
        Func<int, byte, int> get = (to, what) => BragiGet(k, to, what, asks, answers);
        Func<int, int> level = to =>
        {
            for (int i = 0, last = -1; i < 4; i++)
            {
                int now = get(to, 0x0F);
                if (now < 0) return -1;
                if (now < 10 || now > 1000) continue; // also what a device says while it is waking up
                if (last >= 0 && Math.Abs(now - last) <= 10) return now;
                last = now;
            }
            return -1;
        };
        bool cable = via == "cable"; int target = cable ? 8 : 8 + place, linked = cable ? -1 : get(8, 0x36);
        bool empty = linked >= 0 && (linked >> place & 1) == 0;
        if (empty && place > 1) return Reading.Off; // the first place is asked anyway, as not every dongle has been seen to list it
        int tenths = level(target);
        if (tenths < 0 && cable && asks != 0) tenths = level(target = 9); // one headset is asked as if it were behind a dongle even on its cable
        if (tenths < 0) return empty ? Reading.Off : null;
        int power = get(target, 0x10); // 1 charging, 2 on battery, 3 full. Devices with replaceable batteries refuse.
        // On its cable at least one mouse says 100% whatever the real level is.
        if (cable && tenths == 1000 && power != 3) return new Reading { Unknown = true, Charging = true, Via = via };
        return Reading.Of(tenths / 10, power == 1, power == 3, via);
    }
}
