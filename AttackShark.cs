// Attack Shark mice on the common 2.4 GHz dongle. The mouse sends its level by itself every 2 seconds, so this only listens:
//   03 MM 40 SS LL     MM model, SS 1 on battery, 2 or 3 on a cable or dock, LL percent
// Other brands use the same dongle with other model numbers. Those are left alone.
using System;
using System.Collections.Generic;
using System.Linq;

static class AttackShark
{
    static readonly byte[] percent = { 0x55, 0x4E, 0xE5, 0x07, 0x08, 0x0E, 0x01, 0x4D, 0xB1, 0xBE, 0x02, 0x06, 0xEA };
    const byte Tens = 0x10; // this one counts from 0 to 10 and has no state

    static Func<HidInfo, HidLink> open = HidLink.Open; // replaceable for tests

    public static IEnumerable<Found> Read(List<HidInfo> hid, HashSet<int> claimed, ICollection<string> only)
    {
        var f = new Found { Key = "shark-1d57", Name = "Attack Shark mouse", Kind = Kind.Mouse };
        // On its cable the mouse is a USB device of its own and the level it sends stands still, so it is only said to be charging.
        var cable = hid.FirstOrDefault(d => d.Vid == 0x1D57 && (d.Pid == 0xFA55 || d.Pid == 0x2155 || d.Pid == 0x2126 || d.Pid == 0x212C));
        if (cable != null) { f.Usb = Detect.Id(cable); f.R = new Reading { Unknown = true, Charging = true, Via = "cable" }; }
        else
        {
            var d = hid.FirstOrDefault(x => x.Vid == 0x1D57 && (x.Pid == 0xFA60 || x.Pid == 0xFA65) && x.Page == 0x0A && x.In == 5);
            if (d == null) yield break;
            f.Usb = Detect.Id(d);
            try { using (var link = open(d)) if (link != null) f.R = Listen(link); } catch (Exception) { }
        }
        // The dongle does not say whose it is, so it is only listed once a known mouse has been heard.
        if (f.R == null && only == null) yield break;
        claimed.Add(f.Usb);
        yield return f;
    }

    static Reading Listen(HidLink link)
    {
        Predicate<byte[]> known = b => b.Length > 4 && b[0] == 3 && b[2] == 0x40 && (b[1] == Tens || percent.Contains(b[1]));
        var r = link.Wait(2500, known);
        if (r == null) return null;
        // Each time it connects it first claims to be full, so that is only believed when the next one says it too.
        if (r[4] == 100 && r[1] != Tens && r[3] == 1 && (r = link.Wait(2500, known)) == null) return null;
        if (r[1] == Tens) return r[4] == 0 || r[4] > 10 ? null : Reading.Of(r[4] * 10, false, false, "wireless");
        if (r[3] == 2 || r[3] == 3) return new Reading { Unknown = true, Charging = true, Via = "dock" };
        return r[3] == 1 ? Reading.Of(r[4], false, false, "wireless") : null;
    }
}
