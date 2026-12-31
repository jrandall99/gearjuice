// Lightweight mice built on the Compx platform: Pulsar, Lamzu's first models, VXE, VGN, ATK, Scyrox and others.
// Everything is 17 bytes, and all 17 add up to 55 (hex, last byte only):
//   request  08 CC 00 .. SS              CC 03 asks the dongle whether its mouse is linked, 04 asks for the battery
//   reply    08 CC EE 00 00 NN D0 D1 ..  EE 0 when it went well, data from byte 6: linked, or level and charging
using System;
using System.Collections.Generic;

static partial class Models
{
    static void Compx(List<Model> l)
    {
        Action<string, int, int, int> add = (n, vid, cable, dongle) => l.Add(new Model
        {
            Key = vid.ToString("x4") + "-" + (dongle == 0 ? cable : dongle).ToString("x4"), Name = n, Named = true, Kind = Kind.Mouse, Vid = vid, Cable = cable, Dongle = dongle, Mi = 1, Page = 0xFF02, Size = 17, Read = Compx
        });
        add("Pulsar X2 V2", 0x3554, 0xF507, 0xF508); add("Pulsar X2 V2 4K", 0x3554, 0, 0xF509); add("Pulsar 8K mouse", 0x3710, 0, 0x5406);
        add("Lamzu Atlantis", 0x3554, 0xF50F, 0xF50D); add("Lamzu Atlantis 4K", 0x3554, 0, 0xF510);
        add("VXE Dragonfly R1 Pro", 0x3554, 0xF58C, 0xF58A); add("VXE Dragonfly R1 SE", 0x3554, 0xF58F, 0xF58E); add("VXE Dragonfly R1 SE+", 0x373B, 0, 0x1085); add("VXE MAD R", 0x373B, 0x103F, 0x1040);
        add("VGN Dragonfly R1", 0x3554, 0xF506, 0xF505); add("VGN Dragonfly F2", 0x3554, 0xFB57, 0xFB56);
        add("ATK mouse", 0x373B, 0, 0x101A); add("ATK mouse 8K", 0x373B, 0, 0x101B); add("ATK U2 Plus", 0x373B, 0, 0x10C9); add("ATK A9 Ultra Max 2.0", 0x373B, 0, 0x11FE);
        add("Scyrox V8", 0x3554, 0xF5F6, 0xF5F7); add("Kysona M600", 0x3554, 0xF57D, 0xF57C); add("Kysona M600 V2", 0x3554, 0, 0xF5D5);
        add("Hitscan Hyperlight", 0x3770, 0x0100, 0x0200); add("Hitscan Hyperlight 4K", 0x3770, 0, 0x0300);
        add("Corsair Sabre v2 Pro Ultralight Wireless", 0x1B1C, 0x2B28, 0x2B2A);
    }

    static Reading Compx(HidLink k, string via)
    {
        Func<byte, byte[]> ask = what =>
        {
            var q = new byte[17]; q[0] = 8; q[1] = what; q[16] = (byte)(0x55 - 8 - what);
            return k.Ask(q, 3, 200, b =>
            {
                if (b.Length < 17 || b[0] != 8 || b[1] != what || b[2] != 0) return false;
                int sum = 0; for (int i = 0; i < 17; i++) sum += b[i];
                return (byte)sum == 0x55;
            });
        };
        // Some dongles go on repeating the last level of a mouse that is off, so they are asked about the link first.
        var linked = via == "cable" ? null : ask(3);
        if (linked != null && linked[6] == 0) return Reading.Off;
        var r = ask(4);
        if (r == null || r[7] > 3 || r[6] == 0 && r[7] == 0) return null;
        return Reading.Of(r[6], r[7] == 1, r[7] == 2, via);
    }
}
