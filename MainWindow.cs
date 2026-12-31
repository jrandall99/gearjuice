// The main window: devices, appearance, widget and general settings.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

class MainWindow : Window
{
    const string Site = "https://github.com/jrandall99/battery-tray";
    readonly Engine engine;
    readonly Action quit;
    readonly StackPanel page = new StackPanel { Margin = new Thickness(28, 22, 28, 28) };
    readonly ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    string current = "Devices";
    TextBox renaming;

    public MainWindow(Engine engine, Action quit)
    {
        this.engine = engine; this.quit = quit;
        Title = "Battery Tray"; Width = 780; Height = 600; MinWidth = 740; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Look.Font; FontSize = 13.5; UseLayoutRounding = true;
        Resources = Look.Styles(); Look.Paint(Resources);
        SetResourceReference(BackgroundProperty, "Bg"); SetResourceReference(ForegroundProperty, "Text");
        Icon = Look.Picture(Look.Logo(32, new SolidColorBrush(Color.FromRgb(140, 146, 158)), (Brush)Resources["Accent"]), 2);
        SourceInitialized += (s, e) => Look.TitleBar(new WindowInteropHelper(this).Handle);
        Forms.Integration.ElementHost.EnableModelessKeyboardInterop(this);

        var side = new StackPanel { Margin = new Thickness(14, 20, 14, 14) };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 22) };
        var logo = Look.Logo(26, null, null);
        ((System.Windows.Shapes.Path)((Canvas)logo).Children[0]).SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Accent");
        ((System.Windows.Shapes.Path)((Canvas)logo).Children[1]).SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Text");
        brand.Children.Add(logo);
        brand.Children.Add(new TextBlock { Text = "Battery Tray", FontFamily = Look.Display, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        side.Children.Add(brand);
        foreach (var n in new[] { "Devices", "History", "Taskbar", "Widget", "In games", "Alerts", "Appearance", "General" })
        {
            string name = n;
            var r = new RadioButton { Content = n, GroupName = "nav", IsChecked = n == current, Style = (Style)Resources["Nav"] };
            r.Checked += (s, e) => { current = name; renaming = null; Build(); scroll.ScrollToTop(); };
            side.Children.Add(r);
        }
        var sideBox = new Border { Width = 184, Child = side }; sideBox.SetResourceReference(Border.BackgroundProperty, "Side");
        scroll.Content = page;
        var root = new DockPanel(); DockPanel.SetDock(sideBox, Dock.Left); root.Children.Add(sideBox); root.Children.Add(scroll);
        Content = root;
        Build();
    }

    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    // Called whenever a reading or a setting changes.
    public void Refresh()
    {
        Look.Paint(Resources);
        var h = new WindowInteropHelper(this).Handle; if (h != IntPtr.Zero) Look.TitleBar(h);
        if (current == "Devices" && renaming == null || current == "Taskbar" || current == "History" && !page.IsMouseOver) Build();
    }

    void Build()
    {
        // Rebuilding drops keyboard focus, so put it back on the control with the same name.
        var had = Keyboard.FocusedElement as FrameworkElement; string focus = had != null && page.IsAncestorOf(had) ? AutomationProperties.GetName(had) : "";
        page.Children.Clear(); preview = null;
        page.Children.Add(new TextBlock { Text = current, FontFamily = Look.Display, FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16) });
        switch (current)
        {
            case "Devices": Devices(); break;
            case "History": HistoryPage(); break;
            case "Taskbar": TaskbarPage(); break;
            case "Widget": WidgetPage(); break;
            case "In games": GamesPage(); break;
            case "Alerts": AlertsPage(); break;
            case "Appearance": Appearance(); break;
            default: General(); break;
        }
        if (focus != "") { page.UpdateLayout(); var now = Named(page, focus); if (now != null) now.Focus(); }
    }

    static FrameworkElement Named(DependencyObject at, string name)
    {
        foreach (var c in LogicalTreeHelper.GetChildren(at).OfType<FrameworkElement>())
        {
            var hit = AutomationProperties.GetName(c) == name && c.Focusable ? c : Named(c, name);
            if (hit != null) return hit;
        }
        return null;
    }

    // ---- Building blocks

    static TextBlock Say(string text, string colour = "Text", double size = 13.5)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, colour); return t;
    }

    StackPanel Card(string title)
    {
        if (title != null) { var t = Say(title, "Muted", 12.5); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(2, page.Children.Count > 1 ? 20 : 0, 0, 7); page.Children.Add(t); }
        var inside = new StackPanel();
        var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(16, 3, 16, 3), Child = inside };
        b.SetResourceReference(Border.BackgroundProperty, "Card"); b.SetResourceReference(Border.BorderBrushProperty, "Line");
        page.Children.Add(b); return inside;
    }

    static void Add(StackPanel card, FrameworkElement row)
    {
        row.Margin = new Thickness(0, 11, 0, 11);
        if (card.Children.Count > 0) { var l = new Border { Height = 1 }; l.SetResourceReference(Border.BackgroundProperty, "Line"); card.Children.Add(l); }
        card.Children.Add(row);
    }

    static void Row(StackPanel card, string title, string about, FrameworkElement control)
    {
        var d = new DockPanel(); control.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(control, Dock.Right); d.Children.Add(control);
        var left = new StackPanel { Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(Say(title));
        if (about != null) { var a = Say(about, "Muted", 12); a.Margin = new Thickness(0, 2, 0, 0); left.Children.Add(a); }
        d.Children.Add(left);
        AutomationProperties.SetName(control, title);
        Add(card, d);
    }

    static CheckBox Toggle(bool on, Action<bool> set)
    {
        var c = new CheckBox { IsChecked = on }; c.Click += (s, e) => set(c.IsChecked == true); return c;
    }

    static CheckBox Toggle(string setting) { return Toggle(Settings.On(setting), v => Settings.Set(setting, v ? 1 : 0)); }

    Border Choice(string setting, params string[] options)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < options.Length; i++)
        {
            int n = i; var r = new RadioButton { Content = options[i], GroupName = setting, IsChecked = Settings.Get(setting) == i, Style = (Style)Resources["Seg"] };
            AutomationProperties.SetName(r, options[i]);
            r.Checked += (s, e) => Settings.Set(setting, n); p.Children.Add(r);
        }
        var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Child = p, BorderThickness = new Thickness(1) };
        b.SetResourceReference(Border.BackgroundProperty, "Bg"); b.SetResourceReference(Border.BorderBrushProperty, "Line"); return b;
    }

    // moved hears about every change, for sliders that limit each other.
    static StackPanel Range(string setting, int min, int max, int step, Action<int> moved = null)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        var v = Say(Settings.Get(setting) + "%"); v.Width = 42; v.TextAlignment = TextAlignment.Right;
        var s = new Slider { Minimum = min, Maximum = max, Value = Settings.Get(setting), TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step };
        s.ValueChanged += (o, e) => { int n = (int)Math.Round(s.Value); v.Text = n + "%"; if (n == Settings.Get(setting)) return; Settings.Set(setting, n); if (moved != null) moved(n); };
        p.Children.Add(s); p.Children.Add(v); return p;
    }

    Button Link(string text, Action go) { var b = new Button { Content = text, Style = (Style)Resources["Link"] }; b.Click += (s, e) => go(); return b; }

    bool Pick(ref string colour)
    {
        using (var d = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.ColorTranslator.FromHtml(colour == "auto" ? "#FFFFFF" : colour) })
        {
            if (d.ShowDialog(new Handle32(new WindowInteropHelper(this).Handle)) != Forms.DialogResult.OK) return false;
            colour = Settings.Hex(d.Color); return true;
        }
    }

    class Handle32 : Forms.IWin32Window { public Handle32(IntPtr h) { handle = h; } readonly IntPtr handle; public IntPtr Handle { get { return handle; } } }

    // ---- Devices

    void Devices()
    {
        if (Store.Installed && !Settings.On("SeenIconTip"))
        {
            var tip = Card(null); page.Children.OfType<Border>().Last().Margin = new Thickness(0, 0, 0, 20);
            Row(tip, "Put the icons next to the clock", IconHelp, Button("Got it", () => { Settings.Set("SeenIconTip", 1); Build(); }));
        }
        var all = engine.Devices.ToList();
        var on = all.Where(d => d.On).ToList(); var off = all.Where(d => !d.On).ToList();
        if (on.Count > 0) { var c = Card("Switched on"); foreach (var d in on) DeviceRow(c, d); }
        else
        {
            var c = Card(null);
            Add(c, Say(!engine.Ready ? "Looking for devices..." : all.Count > 0 ? "Nothing is switched on right now. Devices appear here a few seconds after you turn them on." : "No battery devices found yet. Switch on your wireless mouse, keyboard or headset and it should appear here.", "Muted"));
        }
        if (off.Count > 0) { var c = Card("Off or asleep"); foreach (var d in off) DeviceRow(c, d); }
        if (engine.Unreadable.Count > 0)
        {
            var c = Card("Connected, but no battery to show");
            foreach (var f in engine.Unreadable.OrderBy(x => x.Name))
            {
                var p = new StackPanel { Orientation = Orientation.Horizontal };
                var g = Look.Glyph(f.Kind, 20, null); g.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Off");
                p.Children.Add(g); var n = Say(f.Name, "Muted"); n.Margin = new Thickness(12, 0, 0, 0); p.Children.Add(n); Add(c, p);
            }
        }
        var foot = new DockPanel { Margin = new Thickness(0, 18, 0, 0), LastChildFill = true };
        var copy = new Button { Content = "Copy device report" }; DockPanel.SetDock(copy, Dock.Right);
        copy.Click += (s, e) =>
        {
            try { Clipboard.SetText(Report.Text()); copy.Content = "Copied"; } catch (ExternalException) { copy.Content = "Clipboard busy, try again"; }
        };
        foot.Children.Add(copy);
        var why = Say("Wireless device missing or without a battery? Copy a report and send it in, so support can be added. It has no serial numbers in it.", "Muted", 12); why.Margin = new Thickness(2, 0, 18, 0);
        foot.Children.Add(why); page.Children.Add(foot);
    }

    void DeviceRow(StackPanel card, Device d)
    {
        var g = new Grid();
        foreach (var w in new[] { new GridLength(48), new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var brush = Look.Level(d.Last, d.On);
        var glyph = Look.Glyph(d.Kind, 30, brush); glyph.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(glyph);

        var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        var name = Say(d.Name, d.On ? "Text" : "Muted", 15); name.FontWeight = FontWeights.SemiBold; name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis; name.MaxWidth = 250;
        line.Children.Add(name);
        var rename = Link("Rename", () => Rename(d, line)); rename.Margin = new Thickness(6, 1, 0, 0); AutomationProperties.SetName(rename, "Rename " + d.Name); line.Children.Add(rename);
        mid.Children.Add(line);
        string about = d.On ? (d.Last.Full ? "Fully charged" : d.Last.Charging ? "Charging" : "On battery") + (string.IsNullOrEmpty(d.Last.Via) ? "" : ", " + d.Last.Via) : d.Status;
        string left = History.Left(d); if (left != "") about += "  \u00B7  " + left;
        if (d.Name != d.Model) about = d.Model + "  \u00B7  " + about;
        var sub = Say(about, "Muted", 12); sub.Margin = new Thickness(0, 2, 0, 0); mid.Children.Add(sub);
        Grid.SetColumn(mid, 1); g.Children.Add(mid);

        if (d.On)
        {
            var level = new StackPanel { Width = 96, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
            level.Children.Add(new TextBlock { Text = d.Last.Label ?? d.Last.Percent + "%", FontFamily = Look.Display, FontSize = 21, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right });
            level.Children.Add(Bar(d.Last.Percent, 96, 5, brush));
            Grid.SetColumn(level, 2); g.Children.Add(level);
        }
        else
        {
            var forget = Link("Forget", () => engine.Forget(d)); forget.ToolTip = "Remove from this list. It comes back if it is switched on again."; AutomationProperties.SetName(forget, "Forget " + d.Name);
            if (Settings.Get("WhenOff") == 1) forget.Margin = new Thickness(0, 0, 12, 0); Grid.SetColumn(forget, 2); g.Children.Add(forget);
        }
        if (d.On || Settings.Get("WhenOff") == 1)
        {
            var show = Toggle(d.Show, v => engine.SetShow(d, v)); show.ToolTip = "Show in the taskbar"; AutomationProperties.SetName(show, "Show " + d.Name + " in the taskbar");
            Grid.SetColumn(show, 3); g.Children.Add(show);
        }
        Add(card, g);
    }

    public static Grid Bar(int percent, double width, double height, Brush fill)
    {
        var g = new Grid { Width = width, Height = height, Margin = new Thickness(0, 3, 0, 0) };
        var back = new Border { CornerRadius = new CornerRadius(height / 2), Opacity = 0.35 }; back.SetResourceReference(Border.BackgroundProperty, "Off");
        g.Children.Add(back);
        g.Children.Add(new Border { CornerRadius = new CornerRadius(height / 2), Background = fill, HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(height, width * percent / 100) });
        return g;
    }

    void Rename(Device d, StackPanel line)
    {
        var box = new TextBox { Text = d.Name, MaxLength = 40, Width = 230, FontSize = 14, ToolTip = "Leave empty for the original name" }; bool done = false;
        renaming = box;
        AutomationProperties.SetName(box, "New name for " + d.Name);
        Action<bool> finish = save => { if (done) return; done = true; if (renaming == box) renaming = null; else { line.Children.Clear(); line.Children.Add(Say(box.Text.Trim(), "Text", 15)); } if (save) engine.Rename(d, box.Text); else Build(); };
        box.KeyDown += (s, e) => { if (e.Key == Key.Enter) finish(true); else if (e.Key == Key.Escape) finish(false); };
        // Saving redraws the list, so wait for the mouse button to come up or the click that ended this would be lost.
        box.LostKeyboardFocus += (s, e) =>
        {
            var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            wait.Tick += (o, x) => { if (Forms.Control.MouseButtons != Forms.MouseButtons.None) return; wait.Stop(); if (!box.IsKeyboardFocused) finish(true); };
            wait.Start();
        };
        line.Children.Clear(); line.Children.Add(box);
        var hint = Say("Enter to save", "Muted", 12); hint.Margin = new Thickness(10, 0, 0, 0); line.Children.Add(hint);
        box.Focus(); box.SelectAll();
    }

    // ---- History

    static string Day(DateTime utc)
    {
        var t = utc.ToLocalTime(); int ago = (DateTime.Today - t.Date).Days;
        return (ago == 0 ? "Today" : ago == 1 ? "Yesterday" : t.ToString("d MMM")) + ", " + t.ToString("HH:mm");
    }

    static StackPanel Stat(string title, string value)
    {
        var p = new StackPanel { Margin = new Thickness(0, 0, 10, 0) }; p.Children.Add(Say(title, "Muted", 11.5));
        var v = Say(value, "Text", 15); v.FontWeight = FontWeights.SemiBold; v.Margin = new Thickness(0, 2, 0, 0); p.Children.Add(v); return p;
    }

    void HistoryPage()
    {
        int days = new[] { 1, 7, 30 }[Settings.Get("HistoryRange")]; var now = DateTime.UtcNow;
        var pick = Choice("HistoryRange", "24 hours", "7 days", "30 days"); pick.HorizontalAlignment = HorizontalAlignment.Left;
        foreach (var r in ((StackPanel)pick.Child).Children.OfType<RadioButton>()) r.Checked += (s, e) => Dispatcher.BeginInvoke(new Action(Build));
        page.Children.Add(pick);
        var shown = engine.Devices.Where(d => History.Of(d.Key).Any(s => s.At > now.AddDays(-days))).OrderByDescending(d => d.On).ToList();
        if (shown.Count == 0) Add(Card(""), Say("Nothing recorded yet. Leave the app running and this fills in by itself.", "Muted"));
        foreach (var d in shown)
        {
            var all = History.Of(d.Key); var c = Card(d.Name); var p = new StackPanel();
            var seen = all.Where(s => s.At > now.AddDays(-days) && s.State != Power.Off).ToList(); var charge = History.Runs(all).LastOrDefault(r => r.Charging && r.Last > r.First);
            var hours = d.On ? History.Hours(d.Key, d.Last) : null; var life = d.Last != null && d.Last.Label != null ? null : History.FullLife(d.Key);
            var stats = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            stats.Children.Add(Stat(hours != null && d.Last.Charging ? "Until full" : "Time left", hours != null ? History.Span(hours.Value) : !d.On ? "Off" : d.Last.Full ? "Full" : d.Last.Label != null ? "Not known" : "Still learning"));
            stats.Children.Add(Stat("A full charge lasts", life == null ? "Still learning" : History.Span(life.Value)));
            stats.Children.Add(Stat("Lowest and highest", seen.Count == 0 ? "None" : seen.Min(s => s.Percent) + "% to " + seen.Max(s => s.Percent) + "%"));
            stats.Children.Add(Stat("Last charged", d.On && d.Last.Charging ? "Charging now" : charge == null ? "Not seen yet" : Day(charge.To)));
            p.Children.Add(stats);
            var chart = new Chart(all, now, days, days == 1 ? hours : null, d.On ? d.Last : null) { Margin = new Thickness(0, 14, 0, 0) };
            AutomationProperties.SetName(chart, d.Name + " battery over the last " + (days == 1 ? "24 hours" : days + " days") + (seen.Count == 0 ? "" : ", from " + seen.Min(s => s.Percent) + "% to " + seen.Max(s => s.Percent) + "%"));
            p.Children.Add(chart); Add(c, p);
        }
        var foot = new DockPanel { Margin = new Thickness(0, 18, 0, 0) }; var clear = Button("Clear history", () => { if (MessageBox.Show(this, "Delete the battery history of every device? Time left has to be learned again.", "Clear history", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK) { History.Clear(); Build(); } });
        DockPanel.SetDock(clear, Dock.Right); foot.Children.Add(clear);
        var why = Say("Shaded parts are charging, dashes are the forecast, and gaps are when it was off or the PC was asleep. Kept for 30 days, only on this PC.", "Muted", 12); why.Margin = new Thickness(2, 0, 18, 0); foot.Children.Add(why); page.Children.Add(foot);
    }

    // ---- Taskbar

    void TaskbarPage()
    {
        bool light = Settings.WindowsUsesLight("SystemUsesLightTheme"); int show = Settings.Get("TaskbarShow");
        var c = Card(null);
        Row(c, "Show batteries as", null, Choice("TaskbarShow", "Icons by the clock", "Strip", "Both"));

        var title = Say(show == 0 ? "Strip styles. Pick one to turn the strip on." : "Strip styles", "Muted", 12.5); title.FontWeight = FontWeights.SemiBold; title.Margin = new Thickness(2, 20, 0, 7); page.Children.Add(title);
        var samples = new[] { Tuple.Create(Kind.Headset, 55, false, "9h"), Tuple.Create(Kind.Mouse, 78, false, "31h"), Tuple.Create(Kind.Keyboard, 50, true, "40m"), Tuple.Create(Kind.Controller, 12, false, "1h") };
        for (int i = 0; i < 4; i++)
        {
            int n = i; var style = (CellStyle)i; var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var s in samples) Strip.Put(row, Cell.Make(s.Item1, new Reading { Percent = s.Item2, Charging = s.Item3 }, true, style, light, Settings.On("StripTime") ? s.Item4 : null, Settings.On("StripSign"), Settings.On("StripBar")), style);
            if (Settings.On("StripMic")) Strip.Put(row, Strip.Microphone(true, light), style);
            var name = new TextBlock { Text = style.ToString(), FontSize = 14, FontWeight = FontWeights.SemiBold, Width = 96, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(light ? Color.FromRgb(23, 24, 28) : Color.FromRgb(243, 244, 246)) };
            var line = new StackPanel { Orientation = Orientation.Horizontal, Height = 52 }; line.Children.Add(name); line.Children.Add(row);
            var r = new RadioButton { Content = line, GroupName = "StripStyle", IsChecked = show > 0 && Settings.Get("StripStyle") == i, Style = (Style)Resources["Pick"], Margin = new Thickness(0, 0, 0, 7), Background = new SolidColorBrush(light ? Color.FromRgb(232, 234, 238) : Color.FromRgb(32, 34, 40)) };
            AutomationProperties.SetName(r, style + " strip style");
            r.Checked += (s, e) => { if (Settings.Get("TaskbarShow") == 0) Settings.Save("TaskbarShow", 1); Settings.Set("StripStyle", n); }; page.Children.Add(r);
        }
        c = Card("Strip options");
        Row(c, "Show the % sign", null, Toggle("StripSign"));
        Row(c, "Show time left instead of %", "Once enough is known about a device", Toggle("StripTime"));
        Row(c, "Level bar under the number", null, Toggle("StripBar"));
        Row(c, "Microphone", "Live or muted. Click it to switch. It never listens.", Toggle("StripMic"));
        Row(c, "Background", "Keeps it readable on a see-through taskbar", Toggle("StripBack"));
        Row(c, "Position", Strip.NoRoom && show > 0 ? "There is no empty space for this style. Try Ring or Compact, or drag it somewhere yourself." : "It finds an empty space by itself. Drag it to put it somewhere else.", Button("Automatic", () => Settings.Set("StripX", int.MinValue)));

        c = Card("Icons by the clock");
        preview = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        Add(c, new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 14, 12, 14), Child = preview }); FillPreview();
        Row(c, "Style", null, Choice("IconStyle", "Device shapes", "Number only"));
        Row(c, "Show the % sign in icons", "Makes the number smaller, so it can be hard to read on small screens", Toggle("Percent"));
        Row(c, "Icons not showing?", IconHelp, Button("Taskbar settings", () => Open("ms-settings:taskbar")));
    }

    // ---- In games

    void GamesPage()
    {
        var c = Card(null);
        Row(c, "Show batteries over full-screen games", null, Choice("Overlay", "Off", "Only when low", "Always"));
        Row(c, "Corner", null, Choice("OverlayCorner", "Top left", "Top right", "Bottom left", "Bottom right"));
        Row(c, "Shortcut", TrayApp.KeyTaken ? "Ctrl+Alt+B is already used by another app" : "Ctrl+Alt+B shows every battery for 5 seconds, in a game or not", Toggle(Settings.On("OverlayKey"), v => { Settings.Set("OverlayKey", v ? 1 : 0); Build(); }));
        c = Card("Good to know");
        Add(c, Say("Nothing is put inside the game, and clicks go straight through. If you do not see it, set the game to borderless or windowed full screen.", "Muted", 12.5));
        var sample = Overlay.List(new[] { Tuple.Create(Kind.Headset, "Headset", new Reading { Percent = 55 }, "9h"), Tuple.Create(Kind.Mouse, "Mouse", new Reading { Percent = 12 }, "2h") });
        Add(c, new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 12, 16, 12), Background = new SolidColorBrush(Color.FromRgb(17, 18, 21)), HorizontalAlignment = HorizontalAlignment.Left, Child = sample });
    }

    // ---- Alerts

    void AlertsPage()
    {
        var c = Card(null);
        Row(c, "Low battery alerts", "One notification when a device reaches " + Settings.Get("LowAt") + "%", Toggle("Alerts"));
        Row(c, "Again when nearly empty", "At " + Settings.Get("CriticalAt") + "%", Toggle("AlertAgain"));
        Row(c, "With about an hour left", "Worked out from how you use each device", Toggle("AlertHour"));
        Row(c, "Fully charged", "So it does not have to stay plugged in", Toggle("AlertFull"));
        c = Card("Levels"); Levels(c);
    }

    void Levels(StackPanel c)
    {
        StackPanel low = null, critical = null; // very low can never be above low
        low = Range("LowAt", 5, 60, 5, n => { var s = (Slider)critical.Children[0]; if (s.Value > n) s.Value = n; });
        critical = Range("CriticalAt", 5, 50, 5, n => { var s = (Slider)low.Children[0]; if (s.Value < n) s.Value = n; });
        Row(c, "Low from", "Also decides when the colours change", low);
        Row(c, "Very low from", null, critical);
    }

    // ---- Appearance

    StackPanel preview;

    void FillPreview()
    {
        preview.Children.Clear();
        bool light = Settings.WindowsUsesLight("SystemUsesLightTheme");
        int low = Settings.Get("LowAt"), critical = Settings.Get("CriticalAt");
        ((Border)preview.Parent).Background = new SolidColorBrush(light ? Color.FromRgb(232, 234, 238) : Color.FromRgb(32, 34, 40));
        var samples = new[] { Tuple.Create(Kind.Mouse, 80, false), Tuple.Create(Kind.Headset, 64, true), Tuple.Create(Kind.Keyboard, Math.Max(low, critical + 1), false), Tuple.Create(Kind.Controller, Math.Min(critical, low), false), Tuple.Create(Kind.Other, 100, false) };
        foreach (var s in samples)
            using (var b = Art.Draw(s.Item1, new Reading { Percent = s.Item2, Charging = s.Item3 }, true, 64, light))
            {
                IntPtr h = b.GetHbitmap(System.Drawing.Color.FromArgb(0, 0, 0, 0));
                try { preview.Children.Add(new Image { Source = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), Width = 32, Height = 32, Margin = new Thickness(9, 0, 9, 0) }); }
                finally { DeleteObject(h); }
            }
    }

    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

    void Appearance()
    {
        var c = Card("Window");
        Row(c, "Theme", null, Choice("Theme", "Match Windows", "Light", "Dark"));
        Row(c, "Accent colour", "Used for switches, highlights and the logo", Swatches());

        Row(c, "Device shapes", "In this window, the strip, the widget and the game overlay", Choice("Shapes", "Solid", "Outline"));

        c = Card("Battery colours");
        ColourRow(c, "Normal", "Automatic is white, or dark on a light taskbar", "NormalColour");
        ColourRow(c, "Charging", null, "ChargingColour");
        ColourRow(c, "Low", null, "LowColour");
        ColourRow(c, "Very low", null, "CriticalColour");
    }

    StackPanel Swatches()
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal }; string now = Settings.Text("Accent");
        foreach (var a in Look.Accents)
        {
            string hex = a; var b = Swatch(hex, a == now); AutomationProperties.SetName(b, "Accent " + a);
            b.Click += (s, e) => { Settings.Set("Accent", hex); Build(); }; p.Children.Add(b);
        }
        bool own = !Look.Accents.Contains(now);
        if (own) { var b = Swatch(now, true); b.Click += (s, e) => PickAccent(); p.Children.Add(b); }
        p.Children.Add(Link("Custom", PickAccent)); return p;
    }

    void PickAccent() { string v = Settings.Text("Accent"); if (Pick(ref v)) { Settings.Set("Accent", v); Build(); } }

    Button Swatch(string hex, bool on)
    {
        return new Button { Style = (Style)Resources["Swatch"], Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)), Tag = on ? "on" : null };
    }

    void ColourRow(StackPanel c, string title, string about, string setting)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal }; string now = Settings.Text(setting);
        if (now != Settings.Default(setting)) p.Children.Add(Link("Reset", () => { Settings.Set(setting, Settings.Default(setting)); Build(); }));
        if (now == "auto") p.Children.Add(Say("Automatic", "Muted", 12));
        var b = Swatch(now == "auto" ? "#F6F7FA" : now, false); b.Margin = new Thickness(8, 0, 0, 0); AutomationProperties.SetName(b, "Choose the colour for " + title.ToLowerInvariant());
        b.Click += (s, e) => { string v = Settings.Text(setting); if (Pick(ref v)) { Settings.Set(setting, v); Build(); } };
        p.Children.Add(b); Row(c, title, about, p);
    }

    // ---- Widget

    void WidgetPage()
    {
        var c = Card(null);
        Row(c, "Show the desktop widget", "Lists every device that is switched on. Drag it anywhere.", Toggle("Widget"));
        c = Card("Look");
        Row(c, "Size", null, Choice("WidgetSize", "Small", "Medium", "Large"));
        Row(c, "Layout", null, Choice("WidgetLayout", "List", "Compact", "Icon", "Ring", "Small"));
        Row(c, "Show device names", null, Toggle("WidgetNames"));
        Row(c, "Show time left", "Once enough is known about a device", Toggle("WidgetTime"));
        Row(c, "Background strength", "Lower lets more of the desktop show through", Range("WidgetOpacity", 20, 100, 4));
        c = Card("Behaviour");
        Row(c, "Position", null, Choice("WidgetLayer", "On the desktop", "Above other windows"));
        Row(c, "Lock in place", "Stops it being dragged by accident", Toggle("WidgetLocked"));
        Row(c, "Lost it?", "Moves it back to the corner of your main screen", Button("Reset position", () => { Settings.Save("WidgetX", int.MinValue); Settings.Set("WidgetY", int.MinValue); }));
    }

    static Button Button(string text, Action go) { var b = new Button { Content = text }; b.Click += (s, e) => go(); return b; }

    // ---- General

    const string IconHelp = "Windows hides new icons at first. Click the small arrow next to the clock, then drag them onto the taskbar.";

    static bool StartsWithWindows() { try { return Settings.Startup; } catch (Exception e) { Report.Error(e); return false; } }

    static void Open(string address) { try { Process.Start(address); } catch (Exception e) { Report.Error(e); } }

    void SetStartup(bool on)
    {
        try { Settings.Startup = on; if (on && !Settings.Startup) Open("ms-settings:startupapps"); } // turned off in Windows settings, so it can only be turned on again there
        catch (Exception e) { Report.Error(e); }
        Build();
    }

    void General()
    {
        var c = Card(null);
        Row(c, "Start with Windows", null, Toggle(StartsWithWindows(), SetStartup));
        Row(c, "When a device is off", "It always stays listed on the Devices page", Choice("WhenOff", "Hide its icon", "Keep it in grey"));
        Row(c, "How often to check", "Normal is every 30 seconds. All of them slow right down when you are away from the PC.", Choice("Speed", "Quick", "Normal", "Gentle"));

        c = Card("About");
        Row(c, "Battery Tray " + Report.Version + (Store.Installed ? " from the Microsoft Store" : ""), "Free and open source. Not connected to any device maker.", Button("View on GitHub", () => Open(Site)));
        Row(c, "Stop Battery Tray", "Closing this window leaves it running. Exit stops it until you start it again.", Button("Exit", quit));
    }
}
