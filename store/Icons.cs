// Draws the package's icons from the app's own logo, at every size Windows asks for.
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Icons
{
    static string folder;

    [STAThread] static void Main(string[] a)
    {
        if (a[0].EndsWith(".ico")) { Ico(a[0]); return; } // Icons.exe app.ico remakes the exe's icon
        folder = a[0]; Directory.CreateDirectory(folder);
        foreach (int s in new[] { 100, 125, 150, 200, 400 })
        {
            Tile("Square150x150Logo.scale-" + s, 150, 150, s, 0.5);
            Tile("Wide310x150Logo.scale-" + s, 310, 150, s, 0.5);
            Badge("Square44x44Logo.scale-" + s, Size(44, s));
            Badge("StoreLogo.scale-" + s, Size(50, s));
        }
        foreach (int n in new[] { 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256 })
            foreach (var form in new[] { "", "_altform-unplated", "_altform-lightunplated" }) Badge("Square44x44Logo.targetsize-" + n + form, n);
    }

    static int Size(int at100, int scale) { return (int)Math.Round(at100 * scale / 100.0, MidpointRounding.AwayFromZero); }

    static FrameworkElement Logo(double size)
    {
        var l = Brand.OnOrange(size);
        l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Center; return l;
    }

    // The logo alone. Windows paints the background colour from the manifest behind it.
    static void Tile(string name, int w, int h, int scale, double part)
    {
        var g = new Grid { Width = Size(w, scale), Height = Size(h, scale) }; g.Children.Add(Logo(g.Height * part)); Save(name, g);
    }

    // The logo on its orange rounded square, as used for the exe.
    static void Badge(string name, int n)
    {
        Save(name, Brand.Tile(n, 0.22));
    }

    // The exe's icon file: a list of sizes, then a PNG for each.
    static void Ico(string file)
    {
        var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }; int at = 6 + 16 * sizes.Length;
        var pictures = Array.ConvertAll(sizes, n => { using (var m = new MemoryStream()) { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(Look.Picture(Brand.Tile(n, 0.22), 1))); p.Save(m); return m.ToArray(); } });
        using (var w = new BinaryWriter(File.Create(file)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            for (int i = 0; i < sizes.Length; i++) { w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pictures[i].Length); w.Write(at); at += pictures[i].Length; } // 256 is written as 0
            foreach (var p in pictures) w.Write(p);
        }
    }

    static void Save(string name, FrameworkElement e)
    {
        var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(Look.Picture(e, 1)));
        using (var f = File.Create(Path.Combine(folder, name + ".png"))) p.Save(f);
    }
}
