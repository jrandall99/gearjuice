// More HyperX headsets and mice. The ones already in Readers.cs share its requests, the rest have their own here.
using System;
using System.Collections.Generic;

static partial class Models
{
    static void MoreHyperX(List<Model> l)
    {
        // Name, kind, brand ID, cable, dongle, interface, channel, request length, reader. Before HP bought HyperX the brand ID was 0951.
        Action<string, Kind, int, int, int, int, int, int, Reader> add = (n, kind, vid, cable, dongle, mi, page, size, read) => l.Add(new Model
        {
            Key = vid.ToString("x4") + "-" + (dongle == 0 ? cable : dongle).ToString("x4"), Name = "HyperX " + n, Named = true, Kind = kind, Vid = vid, Cable = cable, Dongle = dongle, Mi = mi, Page = page, Size = size, Read = read
        });
        foreach (int d in new[] { 0x05B7, 0x0C9D }) add("Cloud III Wireless", Kind.Headset, 0x03F0, 0, d, -1, 0xFF13, 62, CloudIII);
        foreach (int d in new[] { 0x069F, 0x0995 }) add("Cloud II Core Wireless", Kind.Headset, 0x03F0, 0, d, -1, 0xFF13, 62, CloudIII);
        add("Cloud III S Wireless", Kind.Headset, 0x03F0, 0, 0x06BE, 3, 0x01C0, 64, CloudIIIS);
        add("Cloud Stinger 2 Wireless", Kind.Headset, 0x03F0, 0, 0x0D93, -1, 0xFF90, 0, CloudII);
        add("Cloud II Wireless", Kind.Headset, 0x0951, 0, 0x1718, -1, 0xFF13, 62, OldCloudII);
        foreach (int d in new[] { 0x16EA, 0x16EB }) add("Cloud Flight S", Kind.Headset, 0x0951, 0, d, -1, 0xFF13, 62, OldCloudII);
        foreach (int d in new[] { 0x16C4, 0x1723, 0x1749 }) add("Cloud Flight", Kind.Headset, 0x0951, 0, d, -1, 0, 0, CloudFlight);
        add("Cloud Flight", Kind.Headset, 0x03F0, 0, 0x0E90, -1, 0, 0, CloudFlight);

        add("Pulsefire Haste 2 Wireless", Kind.Mouse, 0x03F0, 0x0D97, 0x0F98, -1, 0xFF00, 64, HasteTwo);
        add("Pulsefire Haste 2 Core Wireless", Kind.Mouse, 0x03F0, 0, 0x0AB5, -1, 0xFF00, 64, HasteTwo);
        add("Pulsefire Haste 2 Mini", Kind.Mouse, 0x03F0, 0, 0x0DA0, -1, 0xFF90, 64, HasteTwo);
        add("Pulsefire Haste 2 S", Kind.Mouse, 0x03F0, 0x0AB8, 0x0BB8, -1, 0xFF90, 64, HasteTwo);
        add("Pulsefire Haste Wireless", Kind.Mouse, 0x03F0, 0x048E, 0x028E, 2, 0xFF00, 65, Haste);
        add("Pulsefire Dart", Kind.Mouse, 0x0951, 0, 0x16E1, 2, 0xFF00, 65, Haste);
    }

    // 66 82 link, 66 8A charging, 66 89 level. The dongle also reports changes by itself, with its own number for each.
    static Reading CloudIII(HidLink k, string via)
    {
        Func<byte, byte, byte[]> ask = (what, news) => k.Ask(new byte[] { 0x66, what }, 3, 400, b => b.Length > 4 && b[0] == 0x66 && (b[1] == what || b[1] == news));
        var on = ask(0x82, 0x0B); if (on == null) return null; if (on[2] != 1) return Reading.Off;
        var level = ask(0x89, 0x0D); if (level == null || level[2] == 0 && level[3] == 0) return null; // no voltage, so no level yet
        var power = ask(0x8A, 0x0C);
        return Reading.Of(level[4], power != null && power[2] == 1, power != null && power[2] == 2, via);
    }

    // The first Cloud II Wireless wraps the later one's question in a longer packet.
    static Reading OldCloudII(HidLink k, string via)
    {
        Func<byte, byte[]> ask = what => k.Ask(new byte[] { 6, 0, 2, 0, 0x9A, 0, 0, 0x68, 0x4A, 0x8E, 0x0A, 0, 0, 0, 0xBB, what }, 3, 400, b => b.Length > 7 && b[0] == 0x0B && b[2] == 0xBB && b[3] == what);
        var level = ask(2); if (level == null || level[7] == 0) return null;
        var power = ask(3);
        return Reading.Of(level[7], power != null && power[4] == 1, power != null && power[4] == 2, via);
    }

    // Only gives a voltage, which goes above that of a full battery while charging.
    static Reading CloudFlight(HidLink k, string via)
    {
        var r = k.Ask(new byte[] { 0x21, 0xFF, 5 }, 3, 400, b => b.Length > 4 && b[0] == 0x21 && b[1] == 0xFF && b[2] == 5);
        if (r == null) return null;
        int mv = r[3] << 8 | r[4];
        if (mv < 3000 || mv > 4500) return null;
        if (mv > 4107) return new Reading { Unknown = true, Charging = true, Via = via };
        var e = Reading.Of(LogitechHidpp.FromVoltage(mv), false, false, via); e.Estimated = true;
        return e;
    }

    // Asked about the link first, as the dongle would keep a question for a sleeping mouse and pass it on later.
    static Reading HasteTwo(HidLink k, string via)
    {
        var on = via == "cable" ? null : k.Ask(new byte[] { 0x52, 1 }, 3, 300, b => b.Length > 7 && b[0] == 0x53 && b[1] == 1);
        return on != null && on[2] == 0 ? Reading.Off : HyperX(k, via);
    }

    // 46 link: 1 at byte 4 is a dongle, then whether its mouse is awake. 51 battery: level at byte 5, state at byte 6.
    static Reading Haste(HidLink k, string via)
    {
        Func<byte, byte[]> ask = what => k.Ask(new byte[] { 0, what }, 3, 300, b => b.Length > 6 && b[0] == 0 && b[1] == what && b[2] == 0 && b[3] == 0);
        if (via != "cable") { var on = ask(0x46); if (on == null) return null; if (on[4] == 1 && on[5] == 0) return Reading.Off; }
        var r = ask(0x51); if (r == null) return null;
        if (r[5] == 0 || r[5] > 100) return via == "cable" || r[6] == 1 ? new Reading { Unknown = true, Charging = true, Via = via } : null;
        return Reading.Of(r[5], r[6] == 1, r[6] == 2, via);
    }
}
