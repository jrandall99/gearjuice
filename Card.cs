// The card that pops up when the mouse rests on a device: how much is left, how long that lasts, and the last day.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

static class Card
{
    // Only built when it opens, so it costs nothing until then and is always up to date.
    public static void Attach(FrameworkElement on, Func<FrameworkElement> make)
    {
        var tip = new ToolTip { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), HasDropShadow = false, Placement = PlacementMode.Top, VerticalOffset = -8, Content = "" };
        on.ToolTip = tip; ToolTipService.SetInitialShowDelay(on, 200); ToolTipService.SetShowDuration(on, 60000);
        on.ToolTipOpening += (s, e) => tip.Content = make();
        tip.Closed += (s, e) => tip.Content = "";
    }

    static TextBlock Say(string text, string colour, double size, FontWeight weight)
    {
        var t = new TextBlock { Text = text, FontFamily = size > 15 ? Look.Display : Look.Font, FontSize = size, FontWeight = weight, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        t.SetResourceReference(TextBlock.ForegroundProperty, colour); return t;
    }

    static DockPanel Ends(FrameworkElement left, FrameworkElement right)
    {
        var d = new DockPanel(); DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); d.Children.Add(left); return d;
    }

    public static FrameworkElement Make(Device d, DateTime now)
    {
        var level = Look.Level(d.Last, d.On); var p = new StackPanel { Width = 288 }; bool charging = d.On && d.Last.Charging;
        var head = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(Look.Glyph(d.Kind, 18, level));
        var name = Say(d.Name, "Text", 13.5, FontWeights.SemiBold); name.Margin = new Thickness(9, 0, 0, 0); name.MaxWidth = 185; head.Children.Add(name);
        p.Children.Add(Ends(head, Say(d.On ? d.Last.Via ?? "" : "", "Muted", 11.5, FontWeights.Normal)));

        double? hours = d.On ? History.Hours(d.Key, d.Last) : null;
        var big = Say(d.Last == null ? "?" : d.Last.Label ?? d.Last.Percent + "%", d.On ? "Text" : "Muted", 34, FontWeights.SemiBold);
        // The answer people want is how long it lasts, so that gets the same line as the level.
        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        side.Children.Add(Right(Say(hours != null ? History.Span(hours.Value) : d.On && d.Last.Full ? "Full" : "", "Text", 17, FontWeights.SemiBold)));
        side.Children.Add(Right(Say(hours != null ? (charging ? "until full" : "of use left") : "", "Muted", 11.5, FontWeights.Normal)));
        var mid = Ends(big, side); mid.Margin = new Thickness(0, 8, 0, 4); p.Children.Add(mid);
        if (d.Last != null) { var bar = MainWindow.Bar(d.On ? d.Last.Percent : 0, 288, 6, level); p.Children.Add(bar); }

        var samples = History.Of(d.Key);
        if (samples.Count > 0) p.Children.Add(new Chart(samples, now, 1, hours, d.On ? d.Last : null) { Height = 104, Margin = new Thickness(0, 14, 0, 0) });

        string line = !d.On ? d.Status : History.Until(d, now) ?? (d.Last.Full ? "Fully charged. You can unplug it." : d.Last.Label != null ? "This device only gives a rough level." : hours == null ? "Still learning how long it lasts." : "At the rate you usually use it.");
        var foot = Say(line, "Muted", 12, FontWeights.Normal); foot.TextWrapping = TextWrapping.Wrap; foot.Margin = new Thickness(0, 10, 0, 0); p.Children.Add(foot);
        return Frame(p);
    }

    static TextBlock Right(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Right; return t; }

    public static FrameworkElement Frame(FrameworkElement inside)
    {
        var b = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(18, 15, 18, 15), Child = inside, UseLayoutRounding = true };
        Look.Paint(b.Resources); b.SetResourceReference(Border.BackgroundProperty, "Card"); b.SetResourceReference(Border.BorderBrushProperty, "Line"); return b;
    }
}
