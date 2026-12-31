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
    public static int? Place(List<Span> taken, int left, int right, int usual, int need, int gap)
    {
        int trayFrom = usual, trayTo = right; var tray = taken.Where(s => s.Tray).ToList();
        if (tray.Count > 0) { trayFrom = tray.Min(s => s.From); trayTo = tray.Max(s => s.To); }
        var free = new List<Span>(); int at = left;
        foreach (var s in taken.Where(s => !s.Tray).Concat(new[] { new Span { From = trayFrom, To = trayTo } }).OrderBy(s => s.From)) { if (s.From > at) free.Add(new Span { From = at, To = s.From }); at = Math.Max(at, s.To); }
        if (at < right) free.Add(new Span { From = at, To = right });
        free = free.Where(s => s.Width >= need + gap * 2).ToList(); if (free.Count == 0) return null;
        foreach (var s in free) if (s.To == trayFrom) return trayFrom - gap - need;
        foreach (var s in free) if (s.From == trayTo && s.Width >= need + gap * 5) return trayTo + gap * 4;
        var best = free.OrderByDescending(s => s.Width).First(); return best.From >= trayTo ? best.From + gap : best.To - gap - need;
    }
}
