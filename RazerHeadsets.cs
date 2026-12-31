// Razer headsets that answer a plain question. They do not understand the request that Razer mice and keyboards share.
//   request  02 00 60 00 00 00 04 00 00 TT CC 00 .. [62] all earlier bytes combined with exclusive or
//   reply    02 02 60 00 00 00 .. .. .. TT CC 01 NN VV .. [62] the same check
// TT is 80 for a headset behind its dongle and 00 for one on its own cable. CC 21 is the level in percent, 2A is charging.
// The BlackShark V3 is left out because asking it often makes it drop its connection, and the BlackShark V2 Pro of 2023
// because its dongle has to be switched into another mode first.
using System;
using System.Collections.Generic;

static partial class Models
{
    static void RazerHeadsets(List<Model> l)
    {
        Action<string, int, int, int> add = (n, cable, dongle, page) => l.Add(new Model
        {
            Key = "1532-" + dongle.ToString("x4"), Name = "Razer " + n, Named = true, Kind = Kind.Headset, Vid = 0x1532, Cable = cable, Dongle = dongle, Mi = -1, Page = page, Size = 64, Read = RazerHeadset
        });
        add("BlackShark V2 HyperSpeed", 0x056E, 0x0565, 0xFF14); add("Kraken V4", 0x056B, 0x056C, 0xFF14); add("Kraken V4 Pro", 0x0567, 0x0568, 0xFF00);
    }

    static Reading RazerHeadset(HidLink k, string via)
    {
        byte to = via == "cable" ? (byte)0 : (byte)0x80;
        Func<byte, int> ask = what =>
        {
            var q = new byte[64]; q[0] = 2; q[2] = 0x60; q[6] = 4; q[9] = to; q[10] = what; q[62] = Mixed(q, 0);
            var r = k.Ask(q, 2, 400, b => b.Length > 62 && b[0] == 2 && b[1] == 2 && b[9] == to && b[10] == what && b[11] == 1 && b[12] > 0 && (b[62] == Mixed(b, 0) || b[62] == Mixed(b, 1))); // some leave the first byte out of the check
            return r == null ? -1 : r[13];
        };
        int level = ask(0x21);
        if (level == 0xFF) return Reading.Off; // the dongle answering for a headset it cannot reach
        return level < 0 ? null : Reading.Of(level, ask(0x2A) == 1, false, via);
    }

    static byte Mixed(byte[] b, int from) { byte x = 0; for (int i = from; i < 62; i++) x ^= b[i]; return x; }
}
