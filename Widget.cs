// The optional desktop widget.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

class Widget : Window
{
    [StructLayout(LayoutKind.Sequential)] struct Pos { public IntPtr Hwnd, After; public int X, Y, W, H; public uint Flags; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);

    readonly Engine engine;
    readonly Border box = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1) };
    readonly int layer = Settings.Get("WidgetLayer");

    public Widget(Engine engine, Action open)
    {
        this.engine = engine;
        Title = "Battery Tray widget"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = Look.Font; UseLayoutRounding = true; Topmost = layer == 1;
        Resources = Look.Styles(); Look.Paint(Resources); SetResourceReference(ForegroundProperty, "Text");
        Content = box; Fill();

        // Belonging to the desktop keeps it visible when "Show desktop" hides everything else.
        if (layer == 0) new WindowInteropHelper(this).Owner = FindWindow("Progman", null);
        SourceInitialized += (s, e) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80 | 0x08000000); // out of Alt+Tab, never takes focus
            HwndSource.FromHwnd(h).AddHook(Hook);
            if (layer == 0) SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x13); // behind everything
        };
        Loaded += (s, e) => Place();
        MouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount == 2) { open(); return; }
            if (Settings.On("WidgetLocked")) return;
            double x = Left, y = Top; DragMove();
            if (x != Left || y != Top) { Settings.Save("WidgetX", (int)Left); Settings.Save("WidgetY", (int)Top); }
        };
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Open Battery Tray", null, (s, e) => open());
        var locked = new System.Windows.Forms.ToolStripMenuItem("Lock in place"); locked.Click += (s, e) => Settings.Set("WidgetLocked", Settings.On("WidgetLocked") ? 0 : 1);
        menu.Items.Add(locked); menu.Opening += (s, e) => locked.Checked = Settings.On("WidgetLocked");
        menu.Items.Add("Hide widget", null, (s, e) => Settings.Set("Widget", 0));
        MouseRightButtonUp += (s, e) => menu.Show(System.Windows.Forms.Cursor.Position);
        Closed += (s, e) => menu.Dispose();
    }

    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x46 && layer == 0) // WM_WINDOWPOSCHANGING: whatever happens, stay at the back
        {
            var p = (Pos)Marshal.PtrToStructure(l, typeof(Pos)); p.After = new IntPtr(1); p.Flags &= ~4u; Marshal.StructureToPtr(p, l, false);
        }
        return IntPtr.Zero;
    }

    void Place()
    {
        int x = Settings.Get("WidgetX"), y = Settings.Get("WidgetY");
        double vx = SystemParameters.VirtualScreenLeft, vy = SystemParameters.VirtualScreenTop;
        if (x == int.MinValue || y == int.MinValue) { Left = SystemParameters.WorkArea.Right - ActualWidth - 24; Top = SystemParameters.WorkArea.Bottom - ActualHeight - 24; return; }
        // Screens can be unplugged or rearranged, so never trust the saved place blindly.
        Left = Math.Max(vx, Math.Min(x, vx + SystemParameters.VirtualScreenWidth - ActualWidth));
        Top = Math.Max(vy, Math.Min(y, vy + SystemParameters.VirtualScreenHeight - ActualHeight));
    }

    // False when it has to be made again, as Windows fixes the layer of a window when it is created.
    public bool StillFits { get { return layer == Settings.Get("WidgetLayer"); } }

    public void Refresh()
    {
        Look.Paint(Resources); Fill();
        if (IsLoaded) { UpdateLayout(); Place(); }
    }

    void Fill()
    {
        double s = new[] { 0.85, 1.0, 1.3 }[Settings.Get("WidgetSize")];
        bool row = Settings.Get("WidgetLayout") == 1, names = Settings.On("WidgetNames");
        var back = ((SolidColorBrush)Resources["Card"]).Color; back.A = (byte)(Settings.Get("WidgetOpacity") * 255 / 100);
        box.Background = new SolidColorBrush(back); box.SetResourceReference(Border.BorderBrushProperty, "Line");
        box.Padding = new Thickness(16, 12, 16, 12); box.LayoutTransform = new ScaleTransform(s, s);
        var p = new StackPanel { Orientation = row ? Orientation.Horizontal : Orientation.Vertical };
        var on = engine.Devices.Where(d => d.On).ToList();
        foreach (var d in on)
        {
            var brush = Look.Level(d.Last, true); bool first = d == on[0];
            string text = d.Last.Label ?? d.Last.Percent + "%";
            var number = new TextBlock { Text = text, FontFamily = Look.Display, FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            var name = new TextBlock { Text = d.Name, FontSize = 12.5, MaxWidth = row ? 100 : 196, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            name.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            FrameworkElement item;
            if (row)
            {
                var v = new StackPanel { Width = names ? 104 : 56 };
                var glyph = Look.Glyph(d.Kind, 26, brush); glyph.HorizontalAlignment = HorizontalAlignment.Center; v.Children.Add(glyph);
                number.HorizontalAlignment = name.HorizontalAlignment = HorizontalAlignment.Center; number.Margin = new Thickness(0, 4, 0, 0); v.Children.Add(number);
                if (names) v.Children.Add(name);
                item = v; item.Margin = new Thickness(first ? 0 : 10, 0, 0, 0);
            }
            else
            {
                var g = new DockPanel { Width = names ? 290 : 118 };
                var glyph = Look.Glyph(d.Kind, 22, brush); glyph.Margin = new Thickness(0, 0, 12, 0); g.Children.Add(glyph);
                DockPanel.SetDock(number, Dock.Right); g.Children.Add(number);
                if (names) g.Children.Add(name); else g.Children.Add(new Border());
                item = g; item.Margin = new Thickness(0, first ? 0 : 11, 0, 0);
            }
            item.ToolTip = d.Name + ": " + d.Status; p.Children.Add(item);
        }
        if (on.Count == 0) { var t = new TextBlock { Text = engine.Ready ? "Nothing switched on" : "Looking for devices...", FontSize = 12.5 }; t.SetResourceReference(TextBlock.ForegroundProperty, "Muted"); p.Children.Add(t); }
        box.Child = p;
    }
}
