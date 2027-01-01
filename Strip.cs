// The optional strip of batteries on the taskbar. It is an ordinary window kept on top of the taskbar, so Explorer itself is never touched.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

class Strip : Window
{
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; public int W { get { return Right - Left; } } public int H { get { return Bottom - Top; } } }
    [StructLayout(LayoutKind.Sequential)] struct Spot { public int X, Y; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Spot p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint what);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Spot p);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    delegate void WinEvent(IntPtr hook, uint what, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent call, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

    readonly Engine engine;
    readonly Border box = new Border { CornerRadius = new CornerRadius(8) };
    readonly WinEvent switched; // kept here so it is not cleaned up while Windows still calls it
    readonly IntPtr hook;
    IntPtr handle;
    int grabbedAt, grabbedLeft, shownAt; bool grabbed, dragged, any, looking;
    List<Room.Span> taken = new List<Room.Span>(); DateTime looked, moved; int full = 1, shown = 1; // devices that could show, and that do

    public Strip(Engine engine, Action open, System.Windows.Forms.ContextMenuStrip menu)
    {
        this.engine = engine;
        Title = "Battery strip"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Topmost = true;
        FontFamily = Look.Font; UseLayoutRounding = true; Left = -9999; Top = -9999; Content = box; Fill();
        SourceInitialized += (s, e) => { handle = new WindowInteropHelper(this).Handle; SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x80 | 0x08000000); }; // out of Alt+Tab, never takes focus
        SizeChanged += (s, e) => Follow();
        MouseLeftButtonDown += (s, e) => { Spot p; GetCursorPos(out p); grabbedAt = p.X; grabbedLeft = shownAt; grabbed = true; dragged = false; CaptureMouse(); };
        MouseMove += (s, e) =>
        {
            if (!grabbed) return;
            Spot p; GetCursorPos(out p); if (!dragged && Math.Abs(p.X - grabbedAt) < 8) return;
            dragged = true; Settings.Save("StripX", grabbedLeft + p.X - grabbedAt); Follow();
        };
        MouseLeftButtonUp += (s, e) => { if (!grabbed) return; grabbed = false; ReleaseMouseCapture(); if (dragged) return; if (mic != null && mic.IsMouseOver) { Mic.Toggle(); Refresh(); } else open(); };
        LostMouseCapture += (s, e) => grabbed = false;
        MouseRightButtonUp += (s, e) => menu.Show(System.Windows.Forms.Cursor.Position);
        // Clicking the taskbar puts it in front of the strip, and a full-screen game covers it. Both change the active window.
        switched = (a, b, c, d, f, g, h) => Dispatcher.BeginInvoke(new Action(() => { moved = DateTime.UtcNow; Follow(); })); // an app opening or closing also moves the buttons
        hook = SetWinEventHook(3, 3, IntPtr.Zero, switched, 0, 0, 0);
        Closed += (s, e) => UnhookWinEvent(hook);
    }

    static bool Taskbar(out IntPtr bar, out Box at, out int right)
    {
        at = new Box(); right = 0; bar = FindWindow("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero || !IsWindowVisible(bar) || !GetWindowRect(bar, out at) || at.W <= at.H) return false; // upright taskbars have no room for it
        Box corner; var c = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
        right = c != IntPtr.Zero && GetWindowRect(c, out corner) && corner.Left > at.Left + at.W / 4 && corner.Left < at.Right ? corner.Left : at.Right;
        return true;
    }

    double Scale { get { var s = PresentationSource.FromVisual(this); return s == null ? 1 : s.CompositionTarget.TransformToDevice.M11; } }

    // Reads the taskbar again if the last time was longer ago than this.
    void Search(int seconds)
    {
        if (looking || Settings.Get("StripX") != int.MinValue || (DateTime.UtcNow - looked).TotalSeconds < seconds) return;
        IntPtr bar; Box at; int right; if (!Taskbar(out bar, out at, out right)) return;
        looking = true; looked = DateTime.UtcNow;
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            List<Room.Span> found = null; try { found = Room.Taken(bar, at.W); } catch (Exception e) { Report.Error(e); } // Explorer can be busy or restarting
            Dispatcher.BeginInvoke(new Action(() => { looking = false; if (found != null) { taken = found; Follow(); } }));
        });
    }

    // True once there is somewhere to put it. A place the user chose is enough by itself, as the taskbar is not searched then.
    public static bool Knows(int own, bool searched, bool searching, int buttons) { return own != int.MinValue || searched && (!searching || buttons > 0); }

    // Keeps the strip in place, and out of the way when something covers the taskbar. Runs every 2 seconds, so it has to stay cheap.
    public void Follow()
    {
        if (handle == IntPtr.Zero) return;
        IntPtr bar; Box at; int right;
        // The buttons slide for a moment after an app opens or closes, so they are read once they have settled.
        if (moved > looked && (DateTime.UtcNow - moved).TotalSeconds >= 1) Search(5); else Search(120);
        bool found = Taskbar(out bar, out at, out right), show = any && found && Knows(Settings.Get("StripX"), looked != DateTime.MinValue, looking, taken.Count) && Uncovered(bar, at);
        int w = (int)Math.Ceiling(ActualWidth * Scale), h = (int)Math.Ceiling(ActualHeight * Scale), own = Settings.Get("StripX"); int? x = null;
        if (show) x = own != int.MinValue ? Math.Max(at.Left, Math.Min(own, at.Right - w)) : Place(at, right, w);
        NoRoom = show && x == null;
        if (x == null) { if (Visibility == Visibility.Visible) Visibility = Visibility.Hidden; return; }
        if (Visibility != Visibility.Visible) Visibility = Visibility.Visible;
        shownAt = x.Value; SetWindowPos(handle, new IntPtr(-1), shownAt, at.Top + (at.H - h) / 2, 0, 0, 0x11); // same size, no focus
    }

    int? Place(Box at, int right, int w)
    {
        int was = Settings.Get("StripSide"), side = was; var x = Room.Place(taken, at.Left, at.Right, right, w, w * full / shown, (int)(6 * Scale), ref side);
        if (side != was) Settings.Save("StripSide", side); return x;
    }

    public static bool NoRoom; // for the settings page

    // True if the taskbar can be seen somewhere. A full-screen game covers all of it, a hidden taskbar has slid away.
    bool Uncovered(IntPtr bar, Box at)
    {
        for (int i = 1; i < 12; i++)
            if (GetAncestor(WindowFromPoint(new Spot { X = at.Left + at.W * i / 12, Y = at.Top + at.H / 2 }), 2) == bar) return true;
        return false;
    }

    public void Refresh() { Fill(); UpdateLayout(); Follow(); }

    void Fill()
    {
        bool light = Settings.WindowsUsesLight("SystemUsesLightTheme"), grey = Settings.Get("WhenOff") == 1; var style = (CellStyle)Settings.Get("StripStyle");
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; bool times = Settings.On("StripTime");
        foreach (var each in engine.Devices.Where(d => d.Show && (d.On || grey && d.Plugged)))
        {
            var d = each; var h = times && d.On ? History.Hours(d.Key, d.Last) : null;
            Put(row, Cell.Make(d.Kind, d.Last, d.On, style, light, h == null ? null : History.Short(h.Value), Settings.On("StripSign"), Settings.On("StripBar")), style);
            Card.Attach((FrameworkElement)row.Children[row.Children.Count - 1], () => Card.Make(d, DateTime.UtcNow));
        }
        if (Settings.On("StripMic") && Mic.Live != null) { var m = Microphone(Mic.Live.Value, light); m.ToolTip = Mic.Live.Value ? "Microphone is on. Click to mute." : "Microphone is muted. Click to turn it on."; Put(row, m, style); mic = m; } else mic = null;
        any = row.Children.Count > 0; shown = Math.Max(1, row.Children.Count); full = Math.Max(shown, engine.Devices.Count(d => d.Show) + (mic != null ? 1 : 0));
        // Fully see-through areas let clicks fall through to the taskbar, so the background is never quite empty.
        box.Background = new SolidColorBrush(!Settings.On("StripBack") ? Color.FromArgb(1, 0, 0, 0) : light ? Color.FromArgb(205, 247, 247, 245) : Color.FromArgb(205, 23, 24, 28));
        box.Padding = new Thickness(4, 3, 4, 3); box.Child = row;
    }

    FrameworkElement mic;

    // Each one gets an almost invisible background, so the card opens from anywhere on it and not only from the drawn parts.
    public static void Put(StackPanel row, FrameworkElement c, CellStyle style)
    {
        double half = Cell.Space(style) / 2; row.Children.Add(new Border { Child = c, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Padding = new Thickness(half, 0, half, 0) });
    }

    public static FrameworkElement Microphone(bool live, bool light)
    {
        var ink = new SolidColorBrush(!live ? Look.Wpf(Settings.Colour("CriticalColour")) : light ? Color.FromRgb(23, 24, 28) : Color.FromRgb(243, 244, 246)); var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
        p.Children.Add(Look.Microphone(20, ink, !live)); p.Children.Add(new TextBlock { Text = live ? "Live" : "Muted", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }); return p;
    }
}
