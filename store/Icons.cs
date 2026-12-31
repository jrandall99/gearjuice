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
        var l = Look.Logo(size, Brushes.White, new SolidColorBrush(Color.FromRgb(0x5B, 0x86, 0xF5)));
        l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Center; return l;
    }

    // The logo alone. Windows paints the background colour from the manifest behind it.
    static void Tile(string name, int w, int h, int scale, double part)
    {
        var g = new Grid { Width = Size(w, scale), Height = Size(h, scale) }; g.Children.Add(Logo(g.Height * part)); Save(name, g);
    }

    // The logo on its dark rounded square, as used for the exe.
    static void Badge(string name, int n)
    {
        var g = new Grid { Width = n, Height = n };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(n * 0.22), Background = new SolidColorBrush(Color.FromRgb(0x17, 0x18, 0x1C)) });
        g.Children.Add(Logo(n * 0.68)); Save(name, g);
    }

    static void Save(string name, FrameworkElement e)
    {
        var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(Look.Picture(e, 1)));
        using (var f = File.Create(Path.Combine(folder, name + ".png"))) p.Save(f);
    }
}
