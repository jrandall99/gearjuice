// The shared look of the window and the widget: colours, device shapes and the logo.
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using GdiColor = System.Drawing.Color;

static class Look
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);

    public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI"), Display = new FontFamily("Segoe UI Variable Display, Segoe UI");

    public static readonly string[] Accents = { "#3A6BF0", "#7A5AF0", "#C93F86", "#D9513F", "#0E857C", "#5B6472" };

    // Nothing here moves, so the graphics card is not needed. Leaving it out saves well over 100 MB of memory.
    static Look()
    {
        RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        // Without this, any error in the window or widget would close the whole app.
        System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException += (s, e) => { Report.Error(e.Exception); e.Handled = true; };
    }

    public static ResourceDictionary Styles()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")) return (ResourceDictionary)XamlReader.Load(s);
    }

    public static Color Wpf(GdiColor c) { return Color.FromRgb(c.R, c.G, c.B); }

    static void Put(ResourceDictionary d, string name, Color c) { var b = new SolidColorBrush(c); b.Freeze(); d[name] = b; }
    static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }

    // Sets every named colour. Controls refer to them dynamically, so they follow at once.
    public static void Paint(ResourceDictionary d)
    {
        bool dark = Settings.DarkWindow;
        Put(d, "Bg", Hex(dark ? "#17181C" : "#F7F7F5"));
        Put(d, "Side", Hex(dark ? "#111215" : "#EDEDEA"));
        Put(d, "Card", Hex(dark ? "#1F2126" : "#FFFFFF"));
        Put(d, "Raised", Hex(dark ? "#282B32" : "#FFFFFF"));
        Put(d, "Line", Hex(dark ? "#30333B" : "#DEDED9"));
        Put(d, "Off", Hex(dark ? "#474B56" : "#A9ACB3"));
        Put(d, "Text", Hex(dark ? "#F3F4F6" : "#17181C"));
        Put(d, "Muted", Hex(dark ? "#A2A7B3" : "#5E636E"));
        var a = Settings.Colour("Accent");
        Put(d, "Accent", Wpf(a)); Put(d, "AccentInk", Wpf(Art.On(a)));
    }

    public static Brush Level(Reading r, bool on) { return new SolidColorBrush(Wpf(Art.Level(r, on, !Settings.DarkWindow))); }

    public static void TitleBar(IntPtr h)
    {
        bool dark = Settings.DarkWindow; int on = dark ? 1 : 0, caption = dark ? 0x151211 : 0xEAEDED; // blue, green, red
        DwmSetWindowAttribute(h, 20, ref on, 4); DwmSetWindowAttribute(h, 35, ref caption, 4);
    }

    static Geometry Box(double x, double y, double w, double h, double r) { return new RectangleGeometry(new Rect(x, y, w, h), r, r); }
    static Geometry Cut(Geometry g, params Geometry[] holes)
    {
        foreach (var h in holes) g = Geometry.Combine(g, h, GeometryCombineMode.Exclude, null);
        return g;
    }
    static Geometry Join(params Geometry[] parts)
    {
        var g = parts[0]; for (int i = 1; i < parts.Length; i++) g = Geometry.Combine(g, parts[i], GeometryCombineMode.Union, null);
        return g;
    }

    static readonly System.Collections.Generic.Dictionary<int, Geometry> shapes = new System.Collections.Generic.Dictionary<int, Geometry>();

    // Joining shapes is slow and they never change, so each is only made once.
    static Geometry Shape(Kind k)
    {
        bool outline = Settings.On("Shapes"); int id = (int)k * 2 + (outline ? 1 : 0); Geometry g;
        if (!shapes.TryGetValue(id, out g)) { g = outline ? Outline(k) : Solid(k); g.Freeze(); shapes[id] = g; }
        return g;
    }

    static Geometry Line(Geometry g) { return g.GetWidenedPathGeometry(new Pen(Brushes.Black, 2.4)); }

    static Geometry Outline(Kind k)
    {
        switch (k)
        {
            case Kind.Mouse: return Join(Line(Box(6.2, 1.2, 19.6, 29.6, 9.8)), Box(14.8, 6.4, 2.4, 6.6, 1.2));
            case Kind.Keyboard:
                return Join(Line(Box(1.2, 6.2, 29.6, 19.6, 3.6)), Box(6, 11, 2.6, 2.6, 1), Box(11.8, 11, 2.6, 2.6, 1), Box(17.6, 11, 2.6, 2.6, 1), Box(23.4, 11, 2.6, 2.6, 1), Box(9, 18, 14, 2.6, 1.2));
            case Kind.Headset:
                var arc = new PathFigure { StartPoint = new Point(3.6, 19) }; arc.Segments.Add(new ArcSegment(new Point(28.4, 19), new Size(12.4, 13.6), 0, true, SweepDirection.Clockwise, true));
                return Join(Line(new PathGeometry(new[] { arc })), Line(Box(3.6, 17.6, 5.6, 11.6, 2)), Line(Box(22.8, 17.6, 5.6, 11.6, 2)));
            case Kind.Controller:
                return Join(Line(Box(1.2, 7.2, 29.6, 17.6, 8.6)), Box(9.6, 12.4, 2.3, 7.2, 1), Box(7.15, 14.85, 7.2, 2.3, 1), new EllipseGeometry(new Point(20.6, 18), 1.7, 1.7), new EllipseGeometry(new Point(24, 14), 1.7, 1.7));
            default: return Join(Line(Box(1.2, 8.2, 26.4, 15.6, 3.6)), Box(28.8, 13, 2.6, 6, 1.2));
        }
    }

    public static readonly Geometry BoltShape = Geometry.Parse("M19,1 L6,18 L14.5,18 L12.5,31 L26,13 L17,13 Z");
    public static Path Bolt(double size, Brush fill) { return new Path { Data = BoltShape, Fill = fill, Width = 32, Height = 32, Stretch = Stretch.None, LayoutTransform = new ScaleTransform(size / 32, size / 32), VerticalAlignment = VerticalAlignment.Center }; }

    public static Path Microphone(double size, Brush fill, bool muted)
    {
        var arc = new PathFigure { StartPoint = new Point(6.5, 15) }; arc.Segments.Add(new ArcSegment(new Point(25.5, 15), new Size(9.5, 9.5), 0, true, SweepDirection.Counterclockwise, true));
        var g = Join(Box(11, 1.5, 10, 18, 5), Line(new PathGeometry(new[] { arc })), Box(14.8, 24, 2.4, 6.5, 1.2));
        if (muted) { var slash = new LineGeometry(new Point(4, 3), new Point(28, 29)); g = Join(Cut(g, slash.GetWidenedPathGeometry(new Pen(Brushes.Black, 6))), Line(slash)); }
        return new Path { Data = g, Fill = fill, Width = 32, Height = 32, Stretch = Stretch.None, LayoutTransform = new ScaleTransform(size / 32, size / 32), VerticalAlignment = VerticalAlignment.Center };
    }

    // The same shapes as the tray icons, with more detail as there is no number inside.
    static Geometry Solid(Kind k)
    {
        switch (k)
        {
            case Kind.Mouse: return Cut(Box(5, 0, 22, 32, 11), Box(14.7, 5, 2.6, 7, 1.3));
            case Kind.Keyboard:
                return Cut(Box(0, 5, 32, 22, 4.5), Box(4, 9.5, 3.4, 3, 1), Box(9.2, 9.5, 3.4, 3, 1), Box(14.3, 9.5, 3.4, 3, 1), Box(19.4, 9.5, 3.4, 3, 1), Box(24.6, 9.5, 3.4, 3, 1),
                    Box(4, 14.6, 3.4, 3, 1), Box(9.2, 14.6, 3.4, 3, 1), Box(14.3, 14.6, 3.4, 3, 1), Box(19.4, 14.6, 3.4, 3, 1), Box(24.6, 14.6, 3.4, 3, 1), Box(9.2, 19.7, 13.6, 3, 1));
            case Kind.Headset:
                var band = Cut(new EllipseGeometry(new Point(16, 16), 14.5, 14.5), new EllipseGeometry(new Point(16, 16), 11.3, 11.3), Box(-2, 17, 36, 18, 0));
                return Join(band, Box(0.5, 15, 8, 14, 3.5), Box(23.5, 15, 8, 14, 3.5));
            case Kind.Controller:
                return Cut(Join(Box(0, 6, 32, 17, 8), Box(0, 11, 10, 16, 5), Box(22, 11, 10, 16, 5)), Box(7, 10.5, 2.4, 7.4, 1), Box(4.5, 13, 7.4, 2.4, 1), new EllipseGeometry(new Point(23.8, 11.8), 1.6, 1.6), new EllipseGeometry(new Point(23.8, 16.6), 1.6, 1.6));
            default: return Join(Box(0, 7, 28.5, 18, 4), Box(28, 12.5, 4, 7, 1.6));
        }
    }

    public static Path Glyph(Kind k, double size, Brush fill)
    {
        var g = Shape(k);
        // Drawn on the full 32 unit square so every shape lines up.
        return new Path { Data = g, Fill = fill, Width = 32, Height = 32, Stretch = Stretch.None, LayoutTransform = new ScaleTransform(size / 32, size / 32), VerticalAlignment = VerticalAlignment.Center };
    }

    // The logo: a battery sitting in a tray.
    public static FrameworkElement Logo(double size, Brush tray, Brush battery)
    {
        var c = new System.Windows.Controls.Canvas { Width = 32, Height = 32, LayoutTransform = new ScaleTransform(size / 32, size / 32) };
        c.Children.Add(new Path { Data = Join(Box(9, 3.5, 14, 19.5, 3), Box(13, 0.8, 6, 5, 1.4)), Fill = battery });
        c.Children.Add(new Path { Data = Cut(Box(2, 13, 28, 18, 6), Box(6, 8, 20, 19, 3)), Fill = tray });
        return c;
    }

    public static RenderTargetBitmap Picture(FrameworkElement e, double scale)
    {
        e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); e.Arrange(new Rect(e.DesiredSize)); e.UpdateLayout();
        var b = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * scale), (int)Math.Ceiling(e.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        b.Render(e); return b;
    }
}
