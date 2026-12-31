// The battery history of one device: a line for the level, shading for charging, and the exact value under the mouse.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

class Chart : FrameworkElement
{
    const double Side = 34, Foot = 20, Head = 12;
    readonly IList<Sample> samples; readonly DateTime from, to, now; readonly int days; readonly double? ahead; readonly Reading last;
    double hover = -1;

    // ahead is how many hours are left, which adds a dashed forecast. It stops at a day so the past stays readable.
    public Chart(IList<Sample> samples, DateTime now, int days, double? ahead = null, Reading last = null)
    {
        this.samples = samples; this.days = days; this.now = now; this.ahead = last == null ? null : ahead; this.last = last; to = this.ahead == null ? now : now.AddHours(Math.Max(3, Math.Min(24, ahead.Value * 1.08))); from = now.AddDays(-days); Height = 128; ClipToBounds = true;
        MouseMove += (s, e) => { hover = e.GetPosition(this).X; InvalidateVisual(); };
        MouseLeave += (s, e) => { hover = -1; InvalidateVisual(); };
    }

    double W { get { return Math.Max(1, ActualWidth - Side); } }
    double X(DateTime t) { return (t - from).TotalSeconds / (to - from).TotalSeconds * W; }
    double Y(double pct) { return Head + (ActualHeight - Head - Foot) * (100 - pct) / 100; }
    Brush Ink(string name) { return (Brush)FindResource(name); }

    FormattedText Words(string t, string colour, double size = 11)
    {
        return new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Ink(colour), null, TextFormattingMode.Display);
    }

    protected override void OnRender(DrawingContext g)
    {
        g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); // so the mouse is noticed everywhere
        var grid = new Pen(Ink("Line"), 1);
        foreach (int p in new[] { 0, 50, 100 })
        {
            double y = Math.Round(Y(p)) + 0.5; g.DrawLine(grid, new Point(0, y), new Point(W, y));
            var t = Words(p + "%", "Muted"); g.DrawText(t, new Point(ActualWidth - t.Width, y - t.Height / 2));
        }
        Times(g);

        var green = new SolidColorBrush(Look.Wpf(Settings.Colour("ChargingColour"))); var tint = green.Clone(); tint.Opacity = 0.22;
        var line = new Pen(Ink("Text"), 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        g.PushClip(new RectangleGeometry(new Rect(0, 0, W, ActualHeight)));
        foreach (var r in History.Runs(samples).Where(r => r.Charging && r.To >= from))
        {
            double x = X(r.From), w = Math.Max(3, X(r.To) - x); g.DrawRectangle(tint, null, new Rect(x, Y(100), w, Y(0) - Y(100)));
            if (w >= 12) { g.PushTransform(new MatrixTransform(10 / 32.0, 0, 0, 10 / 32.0, x + w / 2 - 5, 1)); g.DrawGeometry(green, null, Look.BoltShape); g.Pop(); }
        }
        for (int i = 0; i < samples.Count; i++)
        {
            var a = samples[i]; if (a.State == Power.Off) continue;
            bool joined = i + 1 < samples.Count && samples[i + 1].At - a.At <= History.Gap;
            if (joined) g.DrawLine(line, new Point(X(a.At), Y(a.Percent)), new Point(X(samples[i + 1].At), Y(samples[i + 1].Percent)));
            else if (i == 0 || samples[i - 1].State == Power.Off || a.At - samples[i - 1].At > History.Gap) g.DrawEllipse(Ink("Text"), null, new Point(X(a.At), Y(a.Percent)), 1.5, 1.5); // on its own
        }
        if (ahead != null)
        {
            var end = new Point(X(now.AddHours(ahead.Value)), Y(last.Charging ? 100 : 0)); var here = new Point(X(now), Y(last.Percent));
            g.DrawLine(new Pen(Ink("Accent"), 2) { DashStyle = new DashStyle(new double[] { 2.5, 2.5 }, 0), DashCap = PenLineCap.Round }, here, end);
            g.DrawEllipse(Ink("Accent"), null, end, 3.5, 3.5); g.DrawEllipse(Ink("Text"), new Pen(Ink("Card"), 2), here, 5, 5);
        }
        g.Pop();
        Hover(g);
    }

    // Whole hours or days, in local time.
    void Times(DrawingContext g)
    {
        var step = days == 1 ? TimeSpan.FromHours(6) : TimeSpan.FromDays(days == 7 ? 1 : 5);
        while (step.TotalSeconds / (to - from).TotalSeconds * W < 46) step += step; // leave out every other label rather than squeeze them
        var t = to.ToLocalTime().Date.AddDays(1); double lastX = double.MaxValue;
        for (; t.ToUniversalTime() > from; t -= step)
        {
            if (t.ToUniversalTime() > to) continue;
            var w = Words(days == 1 ? t.ToString("HH:mm") : days == 7 ? t.ToString("ddd") : t.ToString("d MMM"), "Muted"); double x = X(t.ToUniversalTime());
            g.DrawLine(new Pen(Ink("Line"), 1), new Point(Math.Round(x) + 0.5, Y(0)), new Point(Math.Round(x) + 0.5, Y(0) + 4));
            double left = x - w.Width / 2; if (left < 0 || left + w.Width > Math.Min(W, lastX - 6)) continue;
            g.DrawText(w, new Point(left, Y(0) + 5)); lastX = left;
        }
    }

    void Hover(DrawingContext g)
    {
        if (hover < 0 || hover > W) return;
        var at = from.AddSeconds((to - from).TotalSeconds * hover / W); int i = samples.Count - 1; while (i >= 0 && samples[i].At > at) i--;
        bool known = i >= 0 && samples[i].State != Power.Off && (i + 1 < samples.Count ? samples[i + 1].At - samples[i].At : now - samples[i].At) <= History.Gap;
        bool future = ahead != null && at > now; double guess = !future ? 0 : last.Percent + ((last.Charging ? 100 : 0) - last.Percent) * Math.Min(1, (at - now).TotalHours / ahead.Value);
        if (future) known = false;
        string text = at.ToLocalTime().ToString(days == 1 ? "HH:mm" : "ddd d MMM, HH:mm") + "   " + (future ? "about " + (int)Math.Round(guess) + "%" : known ? samples[i].Percent + "%" + (samples[i].State == Power.Charging ? ", charging" : samples[i].State == Power.Full ? ", full" : "") : "off, or the PC was asleep");
        double x = Math.Round(hover) + 0.5; g.DrawLine(new Pen(Ink("Muted"), 1), new Point(x, Y(100)), new Point(x, Y(0)));
        if (known) g.DrawEllipse(Ink("Accent"), new Pen(Ink("Card"), 2), new Point(x, Y(samples[i].Percent)), 5, 5);
        var t = Words(text, "Text", 12); double w = t.Width + 16, left = Math.Max(0, Math.Min(x + 10 + w > W ? x - 10 - w : x + 10, W - w)), top = known && samples[i].Percent > 50 ? Y(0) - t.Height - 14 : Y(100) + 4;
        g.DrawRoundedRectangle(Ink("Raised"), new Pen(Ink("Line"), 1), new Rect(left, top, w, t.Height + 10), 6, 6); g.DrawText(t, new Point(left + 8, top + 5));
    }
}
