// Batteries in the corner of a full-screen game. An ordinary see-through window: nothing is put inside the game, and clicks go straight through.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

class Overlay : Window
{
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);

    readonly Engine engine; readonly Border box = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 12, 16, 12) };
    IntPtr handle; DateTime peekUntil;

    public Overlay(Engine engine)
    {
        this.engine = engine; Title = "Battery overlay"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; IsHitTestVisible = false;
        ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Topmost = true; Left = -9999; Top = -9999;
        FontFamily = Look.Font; UseLayoutRounding = true; Content = box;
        SourceInitialized += (s, e) => { handle = new WindowInteropHelper(this).Handle; SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x80 | 0x20 | 0x08000000); }; // clicks pass through, never takes focus
    }

    // The screen a full-screen app is on, or null when there is none.
    public static System.Windows.Forms.Screen FullScreen()
    {
        var h = GetForegroundWindow(); Box r; if (h == IntPtr.Zero || !GetWindowRect(h, out r)) return null;
        var name = new StringBuilder(64); GetClassName(h, name, 64); string n = name.ToString();
        if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "Windows.UI.Core.CoreWindow" || n == "XamlExplorerHostIslandWindow") return null;
        return System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => r.Left <= s.Bounds.Left && r.Top <= s.Bounds.Top && r.Right >= s.Bounds.Right && r.Bottom >= s.Bounds.Bottom && r.Right - r.Left < s.Bounds.Width + 40);
    }

    public void Peek() { peekUntil = DateTime.UtcNow.AddSeconds(5); Follow(); }

    // Off, only when something is low, or all the time. The shortcut shows it for 5 seconds anywhere.
    public void Follow()
    {
        int mode = Settings.Get("Overlay"); bool peek = DateTime.UtcNow < peekUntil; var game = mode == 0 && !peek ? null : FullScreen();
        var list = engine.Devices.Where(d => d.On && d.Last != null).ToList();
        if (mode == 1 && !peek) list = list.Where(d => !d.Last.Charging && !d.Last.Full && d.Last.Percent <= Settings.Get("LowAt")).ToList();
        if (list.Count == 0 || game == null && !peek) { if (IsVisible) Hide(); return; }
        box.Child = List(list.Select(d => Tuple.Create(d.Kind, d.Name, d.Last, Short(d)))); box.Background = new SolidColorBrush(Color.FromArgb(200, 17, 18, 21));
        if (!IsVisible) Show();
        UpdateLayout();
        var on = (game ?? System.Windows.Forms.Screen.PrimaryScreen).Bounds; double scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
        int w = (int)(ActualWidth * scale), h = (int)(ActualHeight * scale), gap = (int)(20 * scale), corner = Settings.Get("OverlayCorner");
        SetWindowPos(handle, new IntPtr(-1), corner % 2 == 0 ? on.Left + gap : on.Right - w - gap, corner < 2 ? on.Top + gap : on.Bottom - h - gap, 0, 0, 0x11);
    }

    static string Short(Device d) { var h = History.Hours(d.Key, d.Last); return h == null ? "" : History.Short(h.Value); }

    public static Grid List(System.Collections.Generic.IEnumerable<Tuple<Kind, string, Reading, string>> devices)
    {
        var g = new Grid(); for (int i = 0; i < 4; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        foreach (var d in devices)
        {
            int row = g.RowDefinitions.Count; g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var level = new SolidColorBrush(Look.Wpf(Art.Level(d.Item3, true, false)));
            var white = new SolidColorBrush(Color.FromRgb(243, 244, 246)); var dim = new SolidColorBrush(Color.FromRgb(176, 181, 192));
            var parts = new FrameworkElement[] { Look.Glyph(d.Item1, 19, level), new TextBlock { Text = d.Item2, FontSize = 14, Foreground = white, MaxWidth = 210, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(11, 0, 22, 0) },
                new TextBlock { Text = d.Item3.Label ?? d.Item3.Percent + "%", FontSize = 16, FontWeight = FontWeights.SemiBold, FontFamily = Look.Display, Foreground = white, HorizontalAlignment = HorizontalAlignment.Right }, new TextBlock { Text = d.Item4, FontSize = 12.5, Foreground = dim, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(d.Item4 == "" ? 0 : 12, 0, 0, 0) } };
            for (int i = 0; i < 4; i++) { var e = parts[i]; e.VerticalAlignment = VerticalAlignment.Center; if (row > 0) e.Margin = new Thickness(e.Margin.Left, 8, e.Margin.Right, 0); Grid.SetRow(e, row); Grid.SetColumn(e, i); g.Children.Add(e); }
        }
        return g;
    }
}
