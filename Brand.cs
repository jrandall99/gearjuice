// The GearJuice logo: a wireless mouse drawn as a glass of juice, with a straw where the wire used to be.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

static class Brand
{
    public static readonly Color Orange = Color.FromRgb(0xFF, 0x7A, 0x00), Brown = Color.FromRgb(0x24, 0x16, 0x08), Cream = Color.FromRgb(0xFF, 0xF6, 0xE6);

    // Laid out on a 100 unit square. The juice reaches a little way under the glass, so no gap shows between them.
    static readonly Geometry inside = Make("M44,30 H56 A22,22 0 0 1 78,52 V70 A22,22 0 0 1 56,92 H44 A22,22 0 0 1 22,70 V52 A22,22 0 0 1 44,30 Z"),
        juice = Make("M22,64.6 L78,53.4 V70 A22,22 0 0 1 56,92 H44 A22,22 0 0 1 22,70 Z"),
        straw = Make("M45,21 V10 A8,8 0 0 1 53,2 H78 V12 H55 V21 Z"),
        glass = Make("M44,24 H56 A28,28 0 0 1 84,52 V70 A28,28 0 0 1 56,98 H44 A28,28 0 0 1 16,70 V52 A28,28 0 0 1 44,24 Z M44,33 A19,19 0 0 0 25,52 V70 A19,19 0 0 0 44,89 H56 A19,19 0 0 0 75,70 V52 A19,19 0 0 0 56,33 Z"),
        wheel = Make("M50,38 A4,4 0 0 1 54,42 V48 A4,4 0 0 1 46,48 V42 A4,4 0 0 1 50,38 Z"),
        // "GearJuice" in Dela Gothic One, which is free to use in a logo (SIL Open Font License).
        name = Make("F1 M56.7 43L115.6 43L115.6 100L91.3 100L88.4 75.6Q84.3 88.7 73.7 95Q63.1 101.4 47.8 101.4Q33.9 101.4 23.1 95.2Q12.3 89 6.1 77.4Q0 65.8 0 50.4Q0 25.8 14.7 11.4Q29.5 -2.9 60.6 -2.9Q78.4 -2.9 91.9 2.9Q105.5 8.7 115 20.8Q108.8 24 90.8 33.5L87.3 35.4Q82 30 74.8 27.3Q67.6 24.7 59.6 24.7Q46.4 24.7 39.9 31.6Q33.5 38.6 33.5 48.8Q33.5 59.8 40.4 66.5Q47.4 73.3 61.7 73.3Q67.9 73.3 73.8 71.5Q79.6 69.7 83.6 65.3L56.7 65.3ZM312 77.1Q312 81.8 313.1 83.7Q314.2 85.7 317.5 86.5L316.9 99.4Q312.5 100.1 309.3 100.4Q306.1 100.7 300.7 100.7Q288.8 100.7 285 95.4Q281.1 90.1 281.1 81.8L281.1 78.4Q277.1 89.7 269.5 95.2Q261.8 100.7 250 100.7Q236.2 100.7 229.3 95.2Q222.3 89.7 222.3 78.8Q222.3 69.8 228.2 64.7Q234.2 59.6 246.6 57.7Q236.1 50.3 225.6 44.8Q233.9 34.3 244.5 28.9Q255.1 23.4 270.2 23.4Q291.5 23.4 301.7 32.6Q312 41.7 312 60.7ZM153.2 65.6Q154.3 71.6 158.6 75.4Q162.9 79.2 170.9 79.2Q176.7 79.2 181.8 76.9Q186.9 74.7 189.9 70.5Q199.2 75.1 214.5 80.3Q210.2 89.9 199 95.7Q187.7 101.4 169.7 101.4Q146.3 101.4 135.1 90.6Q123.8 79.8 123.8 62.1Q123.8 44.9 135 34.2Q146.1 23.4 169.7 23.4Q183.7 23.4 194.1 28.1Q204.4 32.8 209.9 41.1Q215.4 49.4 215.4 60.2Q215.4 63.8 215.2 65.6L153.2 65.6ZM356.3 45.2Q362.1 24.4 385.1 24.4Q389.1 24.4 392.8 24.9L388.4 55.8Q378.5 52.1 372.2 52.1Q364.3 52.1 360.6 56.7Q356.9 61.4 356.9 69.1L356.7 78.2Q356.7 88 357.3 100L324.4 100Q325.5 80.2 325.5 62.5Q325.5 44.9 324.4 24.8Q333.5 25.2 338.3 25.2Q343.4 25.2 352.2 24.8ZM171.6 44.2Q164.7 44.2 160.3 46.8Q155.9 49.4 154.1 54L186.6 54Q185 49.6 181.3 46.9Q177.5 44.2 171.6 44.2ZM258.7 78.2Q266.4 78.2 272.6 75.3Q278.8 72.3 281.1 67.5L281.1 63.9Q277.8 65.6 273.8 66.5Q269.8 67.4 264.2 68.2L259.2 69Q251.5 70.5 251.5 74.2Q251.5 78.2 258.7 78.2ZM273.1 47.7Q266.1 47.7 260.7 50Q255.4 52.3 251.1 57Q259.4 56.1 271.8 56.1Q276.9 56.1 278.9 54.8Q281 53.6 281 51.7Q281 50 278.9 48.8Q276.9 47.7 273.1 47.7Z M512.6 -0.1L512.6 48.5Q512.6 74.2 499.3 87.8Q486 101.4 457.2 101.4Q440.7 101.4 426.7 96.6Q412.7 91.7 401.8 84Q404.5 75.5 406.1 67.6Q407.8 59.8 408.6 50.4Q422.8 61.8 434.8 66.3Q446.7 70.7 457.6 70.7Q468.9 70.7 473.7 65.6Q478.6 60.5 478.7 48.1L478.7 37.6Q478.7 15.3 477.5 -0.1ZM787.1 65.6Q788.2 71.6 792.5 75.4Q796.9 79.2 804.9 79.2Q810.7 79.2 815.7 76.9Q820.8 74.7 823.9 70.5Q833.1 75.1 848.4 80.3Q844.1 89.9 832.9 95.7Q821.7 101.4 803.6 101.4Q780.2 101.4 769 90.6Q757.8 79.8 757.8 62.1Q757.8 44.9 768.9 34.2Q780.1 23.4 803.6 23.4Q817.7 23.4 828 28.1Q838.3 32.8 843.8 41.1Q849.4 49.4 849.4 60.2Q849.4 63.8 849.1 65.6L787.1 65.6ZM606.9 24.8Q606 42.1 606 62.3Q606 82.5 606.9 100Q598.1 99.6 593 99.6Q588.2 99.6 579.1 100L575.1 79.8Q571.9 90.8 565.2 96.1Q558.4 101.4 549.5 101.4Q541.2 101.4 535.2 97.7Q529.1 94.1 526 87.9Q522.9 81.7 522.9 74L522.9 54.1Q522.9 35.8 522.2 24.8L553.2 24.8Q552.4 45 552.4 64.9Q552.4 70.9 555.3 74.5Q558.3 78.1 562.9 78.1Q567.1 78.1 570.4 74.3Q573.6 70.5 574.3 63.9L574.3 60.7Q574.6 50 574.6 45.9Q574.6 36.4 574 24.8ZM691.1 62.4Q691.4 69.4 695.6 73.7Q699.8 78 708 78Q712.6 78 716.2 76.2Q719.7 74.5 722.8 71.1Q734.5 75.6 750.2 78.9Q745.6 89.5 734.8 95.5Q724 101.4 706.8 101.4Q683.8 101.4 672.8 90.6Q661.8 79.9 661.8 62.4Q661.8 44.9 672.8 34.2Q683.8 23.4 706.8 23.4Q724 23.4 734.8 29.3Q745.6 35.3 750.2 45.9Q737.9 48.5 722.8 53.7Q719.7 50.3 716.2 48.6Q712.6 46.8 708 46.8Q699.8 46.8 695.6 51.1Q691.4 55.4 691.1 62.4ZM619.1 100Q620 77.8 620 63.4Q620 46.1 618.9 24.8L652 24.8Q650.9 45.3 650.9 63.4Q650.9 78.5 651.8 100ZM635 16.7Q626.4 16.7 622.2 12.4Q618 8.1 618 1.2Q618 -5.5 622.2 -9.9Q626.4 -14.3 635 -14.3Q643.3 -14.3 647.7 -9.8Q652.1 -5.4 652.1 1.2Q652.1 8.1 647.8 12.4Q643.6 16.7 635 16.7ZM805.6 44.2Q798.7 44.2 794.3 46.8Q789.9 49.4 788.1 54L820.6 54Q818.9 49.6 815.2 46.9Q811.5 44.2 805.6 44.2Z");

    static Geometry Make(string path) { var g = Geometry.Parse(path); g.Freeze(); return g; }

    static void Put(Canvas c, Geometry g, Brush b) { c.Children.Add(new Path { Data = g, Fill = b }); }

    // back fills the empty part of the glass, for when the logo sits on a strong colour.
    public static FrameworkElement Logo(double size, Brush ink, Brush drink, Brush back, Brush drinkingStraw)
    {
        var c = new Canvas { Width = 100, Height = 100, LayoutTransform = new ScaleTransform(size / 100, size / 100), VerticalAlignment = VerticalAlignment.Center };
        if (back != null) Put(c, inside, back);
        Put(c, juice, drink); Put(c, straw, drinkingStraw); Put(c, glass, ink); if (size >= 22) Put(c, wheel, ink); // too small to see below that
        return c;
    }

    public static FrameworkElement Logo(double size, Brush ink) { var o = new SolidColorBrush(Orange); return Logo(size, ink, o, null, o); }

    // The app's icon: the logo on an orange square.
    public static FrameworkElement Tile(double size, double corner)
    {
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(size * corner), Background = new SolidColorBrush(Orange) });
        var l = OnOrange(size * 0.76); l.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(l); return g;
    }

    public static FrameworkElement OnOrange(double size) { var b = new SolidColorBrush(Brown); return Logo(size, b, new SolidColorBrush(Orange), new SolidColorBrush(Cream), b); }

    // height is that of a capital letter.
    public static FrameworkElement Name(double height, Brush ink)
    {
        var box = name.Bounds; double s = height / 100;
        var c = new Canvas { Width = box.Right, Height = 100, LayoutTransform = new ScaleTransform(s, s), VerticalAlignment = VerticalAlignment.Center }; Put(c, name, ink); return c;
    }
}
