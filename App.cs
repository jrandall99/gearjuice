// Battery Tray: finds wireless devices and shows each battery as a Windows tray icon.
// Asks the hardware directly, so the makers' own apps do not need to be running.
// Build with build.ps1. Test without the tray: BatteryTray.exe --once out.txt | --report out.txt | --render folder
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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
[assembly: AssemblyVersion("2.0.0.0")]

// One readable device, remembered between runs so its icon keeps its place and its show or hide choice.
class Device
{
    public string Key, Name;
    public Kind Kind;
    public int Slot;
    public bool Show = true, Present, Pinned;
    public Reading Last;
    public NotifyIcon Icon;

    // Wireless links drop out for a few seconds now and then, so a reading stays good for 3 minutes before going grey.
    public bool Fresh { get { return Last != null && DateTime.Now - Last.At < TimeSpan.FromMinutes(3); } }

    public string Status
    {
        get
        {
            if (Last == null) return "no reading yet (asleep or off?)";
            if (!Fresh) return "not answering. Was " + Last.Text + " at " + Last.At.ToString("HH:mm") + " (asleep or off?)";
            return Last.Text + (Last.Full ? ", fully charged" : Last.Charging ? ", charging" : "") + " (" + Last.Via + ")";
        }
    }
}

static class Store
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", AppKey = @"Software\BatteryTray";

    public static bool StartupOn()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("BatteryTray") != null;
    }

    public static void SetStartup(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            if (on) k.SetValue("BatteryTray", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("BatteryTray", false);
    }

    // Once only, so a later choice to turn it off is left alone.
    public static void FirstRun()
    {
        using (var app = Registry.CurrentUser.CreateSubKey(AppKey))
            if (app.GetValue("Startup") == null) { SetStartup(true); app.SetValue("Startup", 1); }
    }

    // Windows remembers icons by number, so each device keeps the number it was first given.
    public static Device Load(Found f)
    {
        using (var app = Registry.CurrentUser.CreateSubKey(AppKey))
        using (var all = app.CreateSubKey("Devices"))
        using (var k = all.CreateSubKey(f.Key))
        {
            var d = new Device { Key = f.Key, Name = f.Name, Kind = f.Kind };
            if (!(k.GetValue("Slot") is int))
            {
                int max = 0;
                foreach (var n in all.GetSubKeyNames()) using (var o = all.OpenSubKey(n)) if (o.GetValue("Slot") is int) max = Math.Max(max, (int)o.GetValue("Slot"));
                k.SetValue("Slot", max + 1);
                // The version with three fixed icons kept one shared count of the icons it had pinned.
                object old = app.GetValue("Pinned");
                if (old is int && max + 1 <= ((int)old == 1 ? 2 : (int)old)) k.SetValue("Pinned", 1);
            }
            d.Slot = (int)k.GetValue("Slot");
            d.Show = !(k.GetValue("Show") is int) || (int)k.GetValue("Show") == 1;
            d.Pinned = k.GetValue("Pinned") is int;
            return d;
        }
    }

    static void Set(Device d, string name, int value)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(AppKey + @"\Devices\" + d.Key)) k.SetValue(name, value);
    }

    public static void SaveShow(Device d) { Set(d, "Show", d.Show ? 1 : 0); }

    // Moves a new icon out of the hidden overflow, once, so later choices in Windows settings are left alone.
    public static void Pin(Device d)
    {
        if (d.Pinned) return;
        using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
        {
            if (root == null) return;
            foreach (var id in root.GetSubKeyNames())
                using (var k = root.OpenSubKey(id, true))
                {
                    if (k == null || !string.Equals(k.GetValue("ExecutablePath") as string, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!(k.GetValue("UID") is int) || (int)k.GetValue("UID") != d.Slot) continue;
                    k.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                    d.Pinned = true; Set(d, "Pinned", 1);
                    return;
                }
        }
    }
}

class TrayApp : Form
{
    readonly Dictionary<string, Device> devices = new Dictionary<string, Device>();
    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer(), soon = new System.Windows.Forms.Timer();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly ToolStripMenuItem startup = new ToolStripMenuItem("Start with Windows");
    readonly NotifyIcon empty = new NotifyIcon(); // shown only when no device icon is, so the app can still be reached
    List<Found> unreadable = new List<Found>();
    DevicesWindow window;
    bool polled;
    int busy;

    public TrayApp()
    {
        ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.FixedToolWindow;
        CreateHandle(); // hidden window, only here to hear about devices being plugged in

        menu.Items.Add("Devices...", null, (s, e) => OpenWindow());
        menu.Items.Add("Refresh now", null, (s, e) => Refresh(true));
        startup.Click += (s, e) => { Store.SetStartup(!Store.StartupOn()); startup.Checked = Store.StartupOn(); };
        menu.Opening += (s, e) => startup.Checked = Store.StartupOn();
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (s, e) => { foreach (var d in devices.Values) d.Icon.Visible = false; empty.Visible = false; Application.Exit(); });
        Wire(empty, 1000);

        Store.FirstRun();
        poll.Interval = 60000; poll.Tick += (s, e) => Refresh(false); poll.Start();
        soon.Interval = 2000; soon.Tick += (s, e) => { soon.Stop(); Refresh(true); };
        Refresh(true);
    }

    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x219 && soon != null) { soon.Stop(); soon.Start(); } // WM_DEVICECHANGE, settled for 2s
        base.WndProc(ref m);
    }

    void Wire(NotifyIcon ni, int slot)
    {
        var id = typeof(NotifyIcon).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance);
        if (id != null) id.SetValue(ni, slot); // .NET numbers icons by order of creation, which would change as devices come and go
        ni.ContextMenuStrip = menu;
        ni.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenWindow(); };
    }

    void OpenWindow()
    {
        if (window == null || window.IsDisposed)
        {
            window = new DevicesWindow(() => Refresh(true), (key, show) => { devices[key].Show = show; Store.SaveShow(devices[key]); Redraw(); });
            window.Update(devices.Values, unreadable);
        }
        window.Show(); window.Activate();
        Refresh(true);
    }

    void Refresh(bool rescan)
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        if (rescan) LogitechHidpp.Rescan();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            List<Found> found = null;
            try { found = Detect.All(); } catch (Exception) { }
            try { BeginInvoke((Action)(() => { try { if (found != null) Apply(found); } finally { busy = 0; } })); }
            catch (InvalidOperationException) { busy = 0; }
        });
    }

    void Apply(List<Found> found)
    {
        polled = true;
        foreach (var d in devices.Values) d.Present = false;
        unreadable = found.Where(f => !f.Readable).ToList();
        bool dropped = false;
        foreach (var f in found.Where(x => x.Readable).OrderBy(x => x.Kind))
        {
            Device d;
            if (!devices.TryGetValue(f.Key, out d))
            {
                d = Store.Load(f); d.Icon = new NotifyIcon();
                Wire(d.Icon, d.Slot);
                devices[f.Key] = d;
            }
            d.Present = true; d.Name = f.Name; d.Kind = f.Kind;
            if (f.R != null) d.Last = f.R; else dropped |= d.Fresh;
        }
        dropped |= devices.Values.Any(d => !d.Present && d.Fresh);
        poll.Interval = dropped ? 15000 : 60000;
        Redraw();
    }

    void Redraw()
    {
        foreach (var d in devices.Values)
        {
            Art.Apply(d.Icon, Art.Draw(d.Kind, d.Last, d.Fresh, SystemInformation.SmallIconSize.Width));
            d.Icon.Text = Tip(d.Name, d.Status);
            bool visible = d.Show && (d.Present || d.Fresh);
            if (d.Icon.Visible != visible) d.Icon.Visible = visible;
            if (visible) Store.Pin(d); // Windows can take a moment to register a new icon, so this is tried on every refresh
        }
        bool none = polled && !devices.Values.Any(d => d.Icon.Visible);
        if (none && !empty.Visible)
        {
            Art.Apply(empty, Art.Draw(Kind.Other, null, false, SystemInformation.SmallIconSize.Width));
            empty.Text = "Battery Tray: no batteries to show. Click for details.";
        }
        empty.Visible = none;
        if (window != null && !window.IsDisposed) window.Update(devices.Values, unreadable);
    }

    // Tooltips are limited to 63 characters. The battery matters more than the full name.
    static string Tip(string name, string status)
    {
        int room = 61 - status.Length;
        if (name.Length > room) name = room > 4 ? name.Substring(0, room - 3).TrimEnd() + "..." : "";
        string t = name == "" ? status : name + ": " + status;
        return t.Length > 63 ? t.Substring(0, 63) : t;
    }
}

class DevicesWindow : Form
{
    readonly ListView list = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None };
    readonly Action<string, bool> show;
    bool filling;

    public DevicesWindow(Action refresh, Action<string, bool> showChanged)
    {
        show = showChanged;
        Text = "Battery Tray"; Font = SystemFonts.MessageBoxFont; AutoScaleMode = AutoScaleMode.Font;
        float s = Font.Height / 15f;
        ClientSize = new Size((int)(640 * s), (int)(330 * s)); MinimumSize = new Size((int)(460 * s), (int)(240 * s));
        StartPosition = FormStartPosition.CenterScreen; MaximizeBox = false;
        using (var bmp = Art.Draw(Kind.Other, new Reading { Percent = 100, Full = true }, true, 32)) Icon = Art.ToIcon(bmp);

        list.Columns.Add("Device", (int)(270 * s)); list.Columns.Add("Battery", (int)(340 * s));
        list.Groups.Add("a", "Batteries (tick to show in the taskbar)"); list.Groups.Add("b", "Also connected");
        list.ItemCheck += (o, e) =>
        {
            if (filling) return;
            var key = list.Items[e.Index].Tag as string;
            if (key == null) e.NewValue = CheckState.Unchecked; // nothing to show for these
            else BeginInvoke((Action)(() => show(key, e.NewValue == CheckState.Checked)));
        };

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding((int)(8 * s)), WrapContents = false };
        var again = new Button { Text = "Refresh", AutoSize = true };
        again.Click += (o, e) => refresh();
        var copy = new Button { Text = "Copy device report", AutoSize = true };
        copy.Click += (o, e) =>
        {
            try { Clipboard.SetText(Report.Text()); copy.Text = "Copied"; } catch (ExternalException) { copy.Text = "Clipboard busy, try again"; }
        };
        var boot = new CheckBox { Text = "Start with Windows", AutoSize = true, Checked = Store.StartupOn(), Margin = new Padding((int)(14 * s), (int)(7 * s), 0, 0) };
        boot.CheckedChanged += (o, e) => Store.SetStartup(boot.Checked);
        bar.Controls.AddRange(new Control[] { again, copy, boot });
        Controls.Add(list); Controls.Add(bar);
    }

    public void Update(IEnumerable<Device> devices, List<Found> others)
    {
        filling = true;
        list.BeginUpdate(); list.Items.Clear();
        foreach (var d in devices.OrderBy(x => x.Slot))
            list.Items.Add(new ListViewItem(new[] { d.Name, d.Present || d.Fresh ? d.Status : "not connected" }, list.Groups[0]) { Checked = d.Show, Tag = d.Key });
        foreach (var f in others.OrderBy(x => x.Name))
            list.Items.Add(new ListViewItem(new[] { f.Name, "no battery reading available, or wired" }, list.Groups[1]) { ForeColor = SystemColors.GrayText });
        list.EndUpdate();
        filling = false;
    }
}

// Enough detail to add support for a new device. Leaves out serial numbers and Bluetooth addresses.
static class Report
{
    public static string Text()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Battery Tray device report, version " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + ", Windows build " + Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "?"));
        foreach (var g in Detect.LastHid.GroupBy(d => d.Vid.ToString("X4") + ":" + d.Pid.ToString("X4")).OrderBy(x => x.Key))
        {
            sb.AppendLine().AppendLine(g.Key + "  " + (g.Select(d => d.Product).FirstOrDefault(p => p != "") ?? "(no name)"));
            foreach (var d in g.OrderBy(x => x.Mi).ThenBy(x => x.Page))
                sb.AppendLine(string.Format("  interface {0}  page {1:X4}  usage {2:X4}  in {3}  out {4}  feature {5}", d.Mi, d.Page, d.Usage, d.In, d.Out, d.Feature));
        }
        return sb.ToString();
    }
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] a)
    {
        SetProcessDPIAware();
        if (a.Length == 2 && (a[0] == "--once" || a[0] == "--report"))
        {
            var found = Detect.All();
            if (a[0] == "--report") File.WriteAllText(a[1], Report.Text());
            else File.WriteAllLines(a[1], found.Select(f => (f.Readable ? "" : "[unreadable] ") + f.Kind + " | " + f.Name + " | " + (f.R == null ? "no reading" : f.R.Text + " charging=" + f.R.Charging + " full=" + f.R.Full + " via=" + f.R.Via) + " | " + f.Key));
            return;
        }
        if (a.Length == 2 && a[0] == "--render") { Render(a[1]); return; }
        bool first;
        using (new Mutex(true, "BatteryTray-single-instance", out first))
        {
            if (!first) return;
            Application.EnableVisualStyles();
            Application.ThreadException += (s, e) => { };
            var app = new TrayApp();
            Application.Run();
            GC.KeepAlive(app);
        }
    }

    // Every icon in every state, enlarged, for checking the drawing.
    static void Render(string folder)
    {
        var states = new[] { new Reading { Percent = 100 }, new Reading { Percent = 75, Charging = true }, new Reading { Percent = 28 }, new Reading { Percent = 9 }, new Reading { Percent = 60, Label = "Medium" }, new Reading { Percent = 60 }, null };
        int n = SystemInformation.SmallIconSize.Width, kinds = Enum.GetValues(typeof(Kind)).Length;
        using (var sheet = new Bitmap(states.Length * 200, kinds * 200))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(70, 74, 80)); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int k = 0; k < kinds; k++)
                for (int c = 0; c < states.Length; c++)
                    using (var b = Art.Draw((Kind)k, states[c], c < 5, n)) g.DrawImage(b, c * 200 + 20, k * 200 + 20, 160, 160);
            sheet.Save(Path.Combine(folder, "icons-" + n + "px.png"));
        }
    }
}
