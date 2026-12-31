// Draws the tray icons.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Art
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    static readonly Color Dark = Color.FromArgb(18, 20, 26), Grey = Color.FromArgb(128, 132, 142);

    // The colour that says how a battery is doing. Used by the icons, the window and the widget.
    public static Color Level(Reading r, bool on, bool lightBackground)
    {
        if (r == null || !on) return Grey;
        if (r.Charging || r.Full) return Settings.Colour("ChargingColour");
        if (r.Percent <= Settings.Get("CriticalAt")) return Settings.Colour("CriticalColour");
        if (r.Percent <= Settings.Get("LowAt")) return Settings.Colour("LowColour");
        if (Settings.Text("NormalColour") != "auto") return Settings.Colour("NormalColour");
        return lightBackground ? Color.FromArgb(38, 40, 46) : Color.FromArgb(246, 247, 250);
    }

    // Black or white, whichever is easier to read on top.
    public static Color On(Color c) { return c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 125 ? Dark : Color.White; }

    // Solid device shapes with contrasting numbers, so they stay readable on a see-through taskbar.
    // All shapes are laid out on a 32 unit grid and scaled to the tray's icon size.
    public static Bitmap Draw(Kind kind, Reading r, bool live, int size, bool lightTaskbar)
    {
        Color body = Level(r, live, lightTaskbar), ink = On(body);
        string text = r == null ? "?" : r.Label != null ? r.Label.Substring(0, 1) : r.Percent + (Settings.On("Percent") ? "%" : "");
        if (Settings.Get("IconStyle") == 1)
        {
            if (lightTaskbar && On(body) == Dark) body = Color.FromArgb(body.R * 5 / 9, body.G * 5 / 9, body.B * 5 / 9); // bright numbers need darkening to show on white
            var plain = new Bitmap(size, size);
            Number(plain, text, body, new RectangleF(0, 0, 32, 32), size / 32f);
            return plain;
        }

        // Shapes are drawn 8 times larger and shrunk for smooth curves. Text is drawn at real size to stay sharp.
        var bmp = new Bitmap(size, size);
        using (var big = new Bitmap(size * 8, size * 8))
        {
            using (var g = Graphics.FromImage(big))
            using (var fill = new SolidBrush(body))
            using (var cut = new SolidBrush(ink))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size * 8 / 32f, size * 8 / 32f);
                if (kind == Kind.Mouse)
                {
                    Pill(g, fill, 3, 0, 26, 32, 12);
                    Pill(g, cut, 14.6f, 2.7f, 2.8f, 5.3f, 1.4f);
                }
                else if (kind == Kind.Keyboard)
                {
                    Pill(g, fill, 0, 4, 32, 25.3f, 5);
                    Pill(g, cut, 4, 22.7f, 4, 2.7f, 1);
                    Pill(g, cut, 10.7f, 22.7f, 10.6f, 2.7f, 1);
                    Pill(g, cut, 24, 22.7f, 4, 2.7f, 1);
                }
                else if (kind == Kind.Controller)
                {
                    Pill(g, fill, 0, 5, 32, 19, 8);
                    Pill(g, fill, 0, 10, 10, 20, 5);
                    Pill(g, fill, 22, 10, 10, 20, 5);
                }
                else if (kind == Kind.Other)
                {
                    Pill(g, fill, 0, 6, 29, 20, 4);
                    Pill(g, fill, 28, 12, 4, 8, 1.8f);
                }
                else
                {
                    // Dark centre with a light number, the reverse of the other two, or it reads as a padlock.
                    Pill(g, cut, 2.7f, 1.3f, 26.6f, 29.4f, 12);
                    using (var band = new Pen(body, 3.2f)) g.DrawArc(band, 2.9f, 1.6f, 26.2f, 27, 180, 180);
                    Pill(g, fill, 0, 13.3f, 5.3f, 14.7f, 2.4f);
                    Pill(g, fill, 26.7f, 13.3f, 5.3f, 14.7f, 2.4f);
                }
            }
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(big, new Rectangle(0, 0, size, size));
            }
        }
        RectangleF area = kind == Kind.Mouse ? new RectangleF(4, 9.3f, 24, 18) : kind == Kind.Keyboard ? new RectangleF(1.5f, 6.4f, 29, 14.4f) : kind == Kind.Controller ? new RectangleF(3, 6, 26, 16) : kind == Kind.Other ? new RectangleF(2, 8, 25, 16) : new RectangleF(5.6f, 9.3f, 20.8f, 18);
        Number(bmp, text, kind == Kind.Headset ? body : ink, area, size / 32f);
        return bmp;
    }

    static void Pill(Graphics g, Brush b, float x, float y, float w, float h, float rad)
    {
        using (var p = Rounded(new RectangleF(x, y, w, h), rad)) g.FillPath(b, p);
    }

    // Largest whole-pixel font that fits, centred on the height of the digits rather than the font's line box.
    static void Number(Bitmap bmp, string t, Color ink, RectangleF area, float s)
    {
        const float digitHeight = 0.7f;
        using (var g = Graphics.FromImage(bmp))
        using (var fam = new FontFamily("Segoe UI"))
        using (var brush = new SolidBrush(ink))
        {
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            for (int px = Math.Max(40, bmp.Height); px >= 6; px--)
                using (var f = new Font(fam, px, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    float w = g.MeasureString(t, f, PointF.Empty, StringFormat.GenericTypographic).Width;
                    if (px > 6 && (w > area.Width * s || px * digitHeight > area.Height * s)) continue;
                    float ascent = px * fam.GetCellAscent(FontStyle.Bold) / (float)fam.GetEmHeight(FontStyle.Bold);
                    float x = (area.X + area.Width / 2) * s - w / 2;
                    float y = (area.Y + area.Height / 2) * s + px * digitHeight / 2 - ascent;
                    g.DrawString(t, f, brush, (float)Math.Round(x), (float)Math.Round(y), StringFormat.GenericTypographic);
                    return;
                }
        }
    }

    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static void Apply(NotifyIcon ni, Bitmap bmp)
    {
        var old = ni.Icon;
        ni.Icon = ToIcon(bmp);
        if (old != null) old.Dispose();
        bmp.Dispose();
    }

    // Clone makes its own copy, so the original handle can go.
    public static Icon ToIcon(Bitmap bmp)
    {
        IntPtr h = bmp.GetHicon();
        try { using (var tmp = Icon.FromHandle(h)) return (Icon)tmp.Clone(); }
        finally { DestroyIcon(h); }
    }
}

