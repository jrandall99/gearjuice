// Finds empty space on the taskbar. Windows only says where the clock normally is, which is wrong when another app rearranges the taskbar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;

static class Room
{
    public struct Span { public int From, To; public bool Tray; public int Width { get { return To - From; } } }

    // Where every button and icon on the taskbar is, left to right. Takes a moment, so it is never called on the main thread.
    public static List<Span> Taken(IntPtr bar, int width)
    {
        var res = new List<Span>(); var root = AutomationElement.FromHandle(bar); var want = new CacheRequest(); want.Add(AutomationElement.BoundingRectangleProperty); want.Add(AutomationElement.ClassNameProperty); want.Add(AutomationElement.IsOffscreenProperty); want.AutomationElementMode = AutomationElementMode.None;
        using (want.Activate())
            foreach (AutomationElement e in root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
            {
                var r = e.Cached.BoundingRectangle; if (e.Cached.IsOffscreen || r.IsEmpty || r.Width < 2 || r.Width > width / 2) continue;
                res.Add(new Span { From = (int)r.Left, To = (int)Math.Ceiling(r.Right), Tray = e.Cached.ClassName.StartsWith("SystemTray", StringComparison.Ordinal) });
            }
        return res.OrderBy(s => s.From).ToList();
    }

    // The left edge for something this wide: next to the clock's icons on their left, else on their right, else in the biggest space.
    // Null when it fits nowhere. usual is where the clock's icons start according to Windows, for taskbars that say nothing more.
    // side remembers which of the three it was (0 is not chosen yet). It stays there while it fits, so a device going on or off does not move it.
    // A new side has to fit full, the width with every device on, if any does.
    public static int? Place(List<Span> taken, int left, int right, int usual, int need, int full, int gap, ref int side)
    {
        int trayFrom = usual, trayTo = right; var tray = taken.Where(s => s.Tray).ToList();
        if (tray.Count > 0) { trayFrom = tray.Min(s => s.From); trayTo = tray.Max(s => s.To); }
        var free = new List<Span>(); int at = left;
        foreach (var s in taken.Where(s => !s.Tray).Concat(new[] { new Span { From = trayFrom, To = trayTo } }).OrderBy(s => s.From)) { if (s.From > at) free.Add(new Span { From = at, To = s.From }); at = Math.Max(at, s.To); }
        if (at < right) free.Add(new Span { From = at, To = right });
        int? x = side == 0 ? null : On(side, free, trayFrom, trayTo, need, need, gap); if (x != null) return x;
        foreach (int room in new[] { Math.Max(need, full), need })
            for (int n = 1; n <= 3; n++) { x = On(n, free, trayFrom, trayTo, need, room, gap); if (x != null) { side = n; return x; } }
        return null;
    }

    static int? On(int side, List<Span> free, int trayFrom, int trayTo, int need, int room, int gap)
    {
        var fits = free.Where(s => s.Width >= room + gap * 2).OrderByDescending(s => s.Width).ToList();
        if (side == 1) return fits.Any(s => s.To == trayFrom) ? trayFrom - gap - need : (int?)null;
        if (side == 2) return fits.Any(s => s.From == trayTo && s.Width >= room + gap * 5) ? trayTo + gap * 4 : (int?)null;
        if (fits.Count == 0) return null;
        return fits[0].From >= trayTo ? fits[0].From + gap : fits[0].To - gap - need;
    }
}
