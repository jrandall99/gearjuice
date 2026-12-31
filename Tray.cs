// Battery Tray: finds wireless devices and shows each battery as a Windows tray icon.
// Asks the hardware directly, so the makers' own apps do not need to be running.
// Build with build.ps1. Test without the tray: BatteryTray.exe --once out.txt | --report out.txt
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Battery Tray")]
[assembly: AssemblyProduct("Battery Tray")]
[assembly: AssemblyVersion("3.1.0.0")]

class TrayApp : Form
{
    readonly Engine engine;
    readonly Dictionary<string, NotifyIcon> icons = new Dictionary<string, NotifyIcon>();
    readonly Dictionary<string, string> drawn = new Dictionary<string, string>();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer(), soon = new System.Windows.Forms.Timer();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly ToolStripMenuItem widgetItem = new ToolStripMenuItem("Desktop widget");
    readonly NotifyIcon spare = new NotifyIcon(); // shown only when no device icon is, so the app can still be reached
    MainWindow window;
    Widget widget;
    bool quitting;

    public TrayApp(bool openWindow)
    {
        ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.FixedToolWindow;
        CreateHandle(); // hidden window, only here to hear about devices being plugged in

        menu.Items.Add("Open Battery Tray", null, (s, e) => OpenWindow());
        menu.Items.Add("Refresh now", null, (s, e) => engine.DevicesPlugged());
        widgetItem.Click += (s, e) => Settings.Set("Widget", Settings.On("Widget") ? 0 : 1);
        menu.Opening += (s, e) => widgetItem.Checked = Settings.On("Widget");
        menu.Items.Add(widgetItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (s, e) => Quit());
        Wire(spare, 1000);

        engine = new Engine(OnUi, Detect.All);
        engine.Changed += Redraw;
        engine.Low += d => Alert(d);
        Settings.Changed += Redraw;
        SystemEvents.UserPreferenceChanged += ThemeChanged;

        tick.Interval = 2000; tick.Tick += (s, e) => engine.Tick(); tick.Start();
        soon.Interval = 1500; soon.Tick += (s, e) => { soon.Stop(); engine.DevicesPlugged(); };
        engine.Tick();
        if (openWindow) OnUi(OpenWindow);
        Redraw();
    }

    public void OnUi(Action a)
    {
        try { BeginInvoke(a); } catch (InvalidOperationException) { } // closing down
    }

    void ThemeChanged(object s, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General) OnUi(Redraw);
    }

    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

    static readonly int explorerStarted = RegisterWindowMessage("TaskbarCreated");
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == explorerStarted && widget != null) { var old = widget; widget = null; try { old.Close(); } catch (InvalidOperationException) { } OnUi(Redraw); } // the desktop it belonged to is gone
        if (m.Msg == 0x219 && soon != null) { soon.Stop(); soon.Start(); } // WM_DEVICECHANGE, once things settle
        base.WndProc(ref m);
    }

    void Wire(NotifyIcon ni, int slot)
    {
        var id = typeof(NotifyIcon).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance);
        if (id != null) id.SetValue(ni, slot); // .NET numbers icons by order of creation, which would change as devices come and go
        ni.ContextMenuStrip = menu;
        ni.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenWindow(); };
        ni.BalloonTipClicked += (s, e) => OpenWindow();
    }

    public void OpenWindow()
    {
        if (window == null) { window = new MainWindow(engine, Quit); window.Closed += (s, e) => { window = null; if (!quitting) StillRunning(); }; }
        window.Bring();
        engine.DevicesPlugged();
    }

    // Closing the window leaves the app running. With the icons tucked away that looks like quitting, so it is said once.
    void StillRunning()
    {
        if (Settings.On("SeenCloseTip")) return;
        var from = AnyIcon(); if (!from.Visible) return;
        Settings.Save("SeenCloseTip", 1);
        from.ShowBalloonTip(8000, "Battery Tray is still running", "Look next to the clock, or behind the small arrow there. To stop it, right click an icon and choose Exit.", ToolTipIcon.Info);
    }

    NotifyIcon AnyIcon() { return icons.Values.FirstOrDefault(i => i.Visible) ?? spare; }

    void Alert(Device d)
    {
        NotifyIcon from; if (!icons.TryGetValue(d.Key, out from) || !from.Visible) from = AnyIcon();
        if (from.Visible) from.ShowBalloonTip(5000, d.Name + " is low", d.Last.Text + " left. Time to charge it.", ToolTipIcon.Warning);
    }

    void Redraw()
    {
        bool light = Settings.WindowsUsesLight("SystemUsesLightTheme"), keepGrey = Settings.Get("WhenOff") == 1;
        int size = SystemInformation.SmallIconSize.Width;
        var current = engine.Devices.ToList();
        foreach (var key in icons.Keys.Where(k => !current.Any(d => d.Key == k)).ToList())
        {
            icons[key].Visible = false; icons[key].Dispose(); icons.Remove(key); drawn.Remove(key);
        }
        foreach (var d in current)
        {
            bool visible = d.Show && (d.On || keepGrey && d.Plugged);
            NotifyIcon ni;
            if (!icons.TryGetValue(d.Key, out ni))
            {
                if (!visible) continue;
                ni = icons[d.Key] = new NotifyIcon(); Wire(ni, d.Slot);
            }
            if (visible)
            {
                PaintIcon(ni, d.Key, d.Kind, d.Last, d.On, size, light);
                string tip = Tip(d.Name, d.On ? d.Status + (d.Last.Via == "" ? "" : " (" + d.Last.Via + ")") : d.Status);
                if (ni.Text != tip) ni.Text = tip;
            }
            if (ni.Visible != visible) ni.Visible = visible;
            if (visible) DeviceStore.Pin(d);
        }
        bool none = engine.Ready && !icons.Values.Any(i => i.Visible);
        if (none) { PaintIcon(spare, "", Kind.Other, null, false, size, light); spare.Text = "Battery Tray: nothing switched on. Click to open."; }
        if (spare.Visible != none) spare.Visible = none;

        if (window != null) window.Refresh();
        if (widget != null && (!Settings.On("Widget") || !widget.StillFits)) widget.Close();
        if (Settings.On("Widget")) { if (widget == null) { widget = new Widget(engine, OpenWindow); widget.Closed += (s, e) => { if (s == widget) widget = null; }; widget.Show(); } widget.Refresh(); }
    }

    // Redraws an icon only when it would look different.
    void PaintIcon(NotifyIcon ni, string key, Kind kind, Reading r, bool on, int size, bool light)
    {
        Color c = Art.Level(r, on, light);
        string look = kind + "|" + (r == null ? "?" : r.Label ?? r.Percent.ToString()) + "|" + c.ToArgb() + "|" + size + "|" + Settings.Get("IconStyle") + Settings.Get("Percent"), was;
        if (drawn.TryGetValue(key, out was) && was == look) return;
        drawn[key] = look;
        Art.Apply(ni, Art.Draw(kind, r, on, size, light));
    }

    // Tooltips are limited to 63 characters. The battery matters more than the full name.
    public static string Tip(string name, string status)
    {
        int room = 61 - status.Length;
        if (name.Length > room) name = room > 4 ? name.Substring(0, room - 3).TrimEnd() + "..." : "";
        string t = name == "" ? status : name + ": " + status;
        return t.Length > 63 ? t.Substring(0, 63) : t;
    }

    void Quit()
    {
        quitting = true; tick.Stop(); soon.Stop();
        SystemEvents.UserPreferenceChanged -= ThemeChanged;
        Settings.Changed -= Redraw; engine.Changed -= Redraw;
        engine.Dispose();
        foreach (var i in icons.Values) { i.Visible = false; i.Dispose(); }
        spare.Visible = false; spare.Dispose();
        if (widget != null) widget.Close();
        if (window != null) window.Close();
        Application.Exit();
    }
}

// Enough detail to add support for a new device. Leaves out serial numbers and Bluetooth addresses.
static class Report
{
    public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(2); } }

    public static string Text()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Battery Tray device report, version " + Version + (Store.Installed ? " (Store)" : "") + ", Windows build " + Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "?"));
        foreach (var g in Detect.LastHid.GroupBy(d => d.Vid.ToString("X4") + ":" + d.Pid.ToString("X4")).OrderBy(x => x.Key))
        {
            sb.AppendLine().AppendLine(g.Key + "  " + (g.Select(d => d.Product).FirstOrDefault(p => p != "") ?? "(no name)"));
            foreach (var d in g.OrderBy(x => x.Mi).ThenBy(x => x.Page))
                sb.AppendLine(string.Format("  interface {0}  page {1:X4}  usage {2:X4}  in {3}  out {4}  feature {5}", d.Mi, d.Page, d.Usage, d.In, d.Out, d.Feature));
        }
        if (LastError != null) sb.AppendLine().AppendLine("Last error: " + LastError);
        return sb.ToString();
    }

    // Kept for the report instead of closing the app. Only the type and place, as messages can contain folder names.
    public static string LastError;
    public static void Error(Exception e)
    {
        var at = new System.Diagnostics.StackTrace(e).GetFrames();
        var mine = at == null ? null : at.Select(f => f.GetMethod()).FirstOrDefault(m => m.DeclaringType != null && m.DeclaringType.Assembly == Assembly.GetExecutingAssembly());
        LastError = e.GetType().Name + (mine == null ? "" : " in " + mine.DeclaringType.Name + "." + mine.Name);
    }
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);

    [STAThread]
    static void Main(string[] a)
    {
        SetProcessDPIAware();
        if (a.Length == 2 && (a[0] == "--once" || a[0] == "--report"))
        {
            var found = Detect.All();
            if (a[0] == "--report") File.WriteAllText(a[1], Report.Text());
            else File.WriteAllLines(a[1], found.Select(f => (f.Readable ? "" : "[unreadable] ") + f.Kind + " | " + f.Name + " | " + (f.R != null ? f.R.Text + " charging=" + f.R.Charging + " full=" + f.R.Full + " via=" + f.R.Via : f.Off ? "off" : "no answer") + " | " + f.Key));
            return;
        }
        bool byWindows = a.Contains("--startup");
        if (Store.Installed) try { Store.RestartAfterUpdate(); byWindows |= Store.StartedByWindows(); } catch (Exception e) { Report.Error(e); }
        bool first;
        using (new Mutex(true, "BatteryTray-single-instance", out first))
        using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, "BatteryTray-open"))
        {
            if (!first && byWindows) return; // both the Store and the downloaded version are installed and start with Windows: one is enough
            if (!first) { AllowSetForegroundWindow(-1); open.Set(); return; } // started again: show the window of the one already running
            Application.EnableVisualStyles();
            Application.ThreadException += (s, e) => Report.Error(e.Exception);
            bool firstRun = Settings.FirstRun();
            try { Settings.RepairStartup(); } catch (Exception e) { Report.Error(e); }
            var app = new TrayApp(firstRun);
            var wait = ThreadPool.RegisterWaitForSingleObject(open, (s, t) => app.OnUi(app.OpenWindow), null, -1, false);
            Application.Run();
            wait.Unregister(null);
            GC.KeepAlive(app);
        }
    }
}
