// One device drawn in one of the four styles. Shared by the taskbar strip, the widget and the style picker.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

enum CellStyle { Icon, Ring, Compact, Small }

static class Cell
{
    public static FrameworkElement Make(Kind kind, Reading r, bool on, CellStyle style, bool light, string time = null, bool sign = true, bool bar = false)
    {
        Brush level = new SolidColorBrush(Look.Wpf(Art.Level(r, on, light))), ink = new SolidColorBrush(light ? Color.FromRgb(23, 24, 28) : Color.FromRgb(243, 244, 246));
        if (!on) ink = level;
        bool charging = on && r != null && r.Charging && !r.Full;
        if (style == CellStyle.Ring) return Ring(kind, r, on, level, ink, light);

        bool small = style == CellStyle.Small, compact = style == CellStyle.Compact;
        var number = new TextBlock { FontFamily = small ? Look.Font : Look.Display, FontSize = small ? 12.5 : compact ? 12 : 17, FontWeight = small ? FontWeights.Normal : FontWeights.SemiBold, Foreground = ink, VerticalAlignment = VerticalAlignment.Center };
        if (r == null) number.Text = "?";
        else if (r.Label != null) number.Text = r.Label;
        else if (time != null) number.Text = time;
        else if (small || !sign) number.Text = r.Percent + (sign ? "%" : "");
        else
        {
            number.Inlines.Add(r.Percent.ToString());
            number.Inlines.Add(new System.Windows.Documents.Run("%") { FontSize = compact ? 9 : 11, FontWeight = FontWeights.Normal, Foreground = new SolidColorBrush(((SolidColorBrush)ink).Color) { Opacity = 0.7 } });
        }
        var line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        line.Children.Add(number);
        if (bar && r != null && on) { var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; line.Children.Clear(); stack.Children.Add(number); stack.Children.Add(Bar(r.Percent, compact ? 24 : small ? 28 : 34, level, light)); line.Children.Add(stack); }
        if (charging) { var b = Look.Bolt(small || compact ? 9 : 12, level); b.Margin = new Thickness(2, 0, 0, 0); line.Children.Add(b); }

        var glyph = Look.Glyph(kind, small ? 16 : compact ? 17 : 22, level);
        var p = new StackPanel { Orientation = compact ? Orientation.Vertical : Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (compact) { glyph.HorizontalAlignment = HorizontalAlignment.Center; line.Margin = new Thickness(0, 1, 0, 0); } else line.Margin = new Thickness(small ? 6 : 8, 0, 0, 0);
        p.Children.Add(glyph); p.Children.Add(line); return p;
    }

    static FrameworkElement Ring(Kind kind, Reading r, bool on, Brush level, Brush ink, bool light)
    {
        const double size = 36, thick = 3.2, radius = (size - thick) / 2;
        var g = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        g.Children.Add(new Ellipse { StrokeThickness = thick, Stroke = new SolidColorBrush(light ? Color.FromArgb(38, 0, 0, 0) : Color.FromArgb(48, 255, 255, 255)) });
        int pct = r == null || !on ? 0 : r.Percent;
        if (pct >= 100) g.Children.Add(new Ellipse { StrokeThickness = thick, Stroke = level });
        else if (pct > 0)
        {
            double a = pct * System.Math.PI / 50; var c = size / 2;
            var fig = new PathFigure { StartPoint = new Point(c, thick / 2) };
            fig.Segments.Add(new ArcSegment(new Point(c + radius * System.Math.Sin(a), c - radius * System.Math.Cos(a)), new Size(radius, radius), 0, pct > 50, SweepDirection.Clockwise, true));
            g.Children.Add(new Path { Data = new PathGeometry(new[] { fig }), Stroke = level, StrokeThickness = thick, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        }
        var glyph = Look.Glyph(kind, 17, ink); glyph.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(glyph);
        return g;
    }

    static FrameworkElement Bar(int percent, double width, Brush level, bool light)
    {
        var g = new Grid { Width = width, Height = 3, Margin = new Thickness(0, 2, 0, 0) }; var r = new CornerRadius(1.5);
        g.Children.Add(new Border { CornerRadius = r, Background = new SolidColorBrush(light ? Color.FromArgb(48, 0, 0, 0) : Color.FromArgb(60, 255, 255, 255)) });
        g.Children.Add(new Border { CornerRadius = r, Background = level, HorizontalAlignment = HorizontalAlignment.Left, Width = System.Math.Max(3, width * percent / 100) }); return g;
    }

    // Space between devices, which the wider styles need more of.
    public static double Space(CellStyle s) { return s == CellStyle.Ring ? 6 : s == CellStyle.Icon ? 16 : 13; }
}
