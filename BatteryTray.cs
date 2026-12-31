// Battery Tray: mouse, keyboard and headset battery as three Windows tray icons.
// Asks the hardware directly over HID. Does not need SteelSeries GG, NGENUITY or G HUB running.
// Build with build.ps1. Test without the tray: BatteryTray.exe --once out.txt | --render folder
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

enum Kind { Mouse, Keyboard, Headset }

class Reading
{
    public int Percent;
    public bool Charging;
    public bool Full;
    public string Via;
    public string Raw;
    public DateTime At;
}

static class Hid
{
    [StructLayout(LayoutKind.Sequential)]
    struct IfData { public int cbSize; public Guid g; public int flags; public IntPtr r; }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr e, IntPtr h, int f);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IfData x);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr s, ref IfData x, IntPtr b, int n, out int need, IntPtr d);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFileW(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);

    public static List<string> Paths()
    {
        var res = new List<string>();
        Guid g; HidD_GetHidGuid(out g);
        IntPtr set = SetupDiGetClassDevsW(ref g, IntPtr.Zero, IntPtr.Zero, 0x12); // present + interfaces
        try
        {
            for (int i = 0; ; i++)
            {
                var d = new IfData(); d.cbSize = Marshal.SizeOf(typeof(IfData));
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                int need; SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
                IntPtr b = Marshal.AllocHGlobal(need);
                try
                {
                    Marshal.WriteInt32(b, 8);
                    if (SetupDiGetDeviceInterfaceDetailW(set, ref d, b, need, out need, IntPtr.Zero))
                        res.Add(Marshal.PtrToStringUni(b + 4).ToLowerInvariant());
                }
                finally { Marshal.FreeHGlobal(b); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return res;
    }

    // Sends a query and returns the first reply that matches, or null if none comes or on any device error.
    // Asks up to `tries` times, `gapMs` apart, listening throughout on one connection. Keep tries low where possible:
    // the keyboard dongle once stopped answering until replugged, and heavy polling may have contributed.
    public static byte[] Query(string path, byte[] cmd, int length, int tries, int gapMs, Predicate<byte[]> match)
    {
        try
        {
            var h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (h.IsInvalid) return null;
            using (var fs = new FileStream(h, FileAccess.ReadWrite, length, true))
            {
                var outBuf = new byte[length];
                Array.Copy(cmd, outBuf, cmd.Length);
                var buf = new byte[length];
                var read = fs.BeginRead(buf, 0, length, null, null);
                for (int i = 0; i < tries; i++)
                {
                    var w = fs.BeginWrite(outBuf, 0, length, null, null);
                    if (!w.AsyncWaitHandle.WaitOne(1000)) return null;
                    fs.EndWrite(w);
                    var end = DateTime.UtcNow.AddMilliseconds(gapMs);
                    while (true)
                    {
                        int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                        if (left <= 0 || !read.AsyncWaitHandle.WaitOne(left)) break;
                        fs.EndRead(read);
                        if (match(buf)) return buf;
                        buf = new byte[length];
                        read = fs.BeginRead(buf, 0, length, null, null);
                    }
                }
                return null;
            }
        }
        catch (Exception) { return null; } // unplugged mid-read, asleep, access denied: all mean "no reading"
    }
}

static class Devices
{
    // SteelSeries Aerox 5 Wireless. Cable 1854 uses command 92, dongle 1852 uses D2.
    // Reply byte: top bit is charging, the rest is (percent / 5) + 1. The mouse only reports 5% steps.
    public static Reading Mouse(List<string> paths)
    {
        return Mouse(paths, "pid_1854", 0x92, "cable") ?? Mouse(paths, "pid_1852", 0xD2, "wireless");
    }

    static Reading Mouse(List<string> paths, string pid, byte cmd, string via)
    {
        string p = paths.Find(x => x.Contains("vid_1038") && x.Contains(pid) && x.Contains("mi_03"));
        if (p == null) return null;
        // SteelSeries GG polls this dongle about 90 times a second and its replies can overwrite ours, so this one needs more tries.
        var r = Hid.Query(p, new byte[] { 0, cmd }, 65, 20, 100, b => b[1] == cmd);
        if (r == null) return null;
        int pct = ((r[2] & 0x7F) - 1) * 5;
        if (pct < 0 || pct > 100) return null;
        bool charging = (r[2] & 0x80) != 0;
        return Make(pct, charging, charging && pct == 100, via, r);
    }

    // HyperX Alloy Rise 75 Wireless. Cable 0EB8, dongle 01B9.
    // 50 02 is a read-only status query. Reply: 51 02 percent state(0 battery, 1 charging, 2 full) temp 0 millivolts.
    public static Reading Keyboard(List<string> paths)
    {
        return Keyboard(paths, "pid_0eb8", "cable") ?? Keyboard(paths, "pid_01b9", "wireless");
    }

    static Reading Keyboard(List<string> paths, string pid, string via)
    {
        string p = paths.Find(x => x.Contains("vid_03f0") && x.Contains(pid) && x.Contains("mi_02"));
        if (p == null) return null;
        var r = Hid.Query(p, new byte[] { 0x50, 0x02 }, 64, 5, 300, b => b[0] == 0x51 && b[1] == 0x02);
        // A zero voltage means the dongle answered without a keyboard behind it.
        if (r == null || r[2] > 100 || (r[6] == 0 && r[7] == 0)) return null;
        return Make(r[2], r[3] == 1, r[3] == 2, via, r);
    }

    // Logitech PRO X 2 LIGHTSPEED, dongle 0AF7. Read through the dongle only; the charging cable is untested as a data route.
    // Reply: 51 0B, tag 04 at byte 8, percent at byte 10, state at byte 12 (2 is charging). A 51 03 acknowledgement arrives first.
    public static Reading Headset(List<string> paths)
    {
        string p = paths.Find(x => x.Contains("vid_046d") && x.Contains("pid_0af7") && x.Contains("mi_03") && x.Contains("col03"));
        if (p == null) return null;
        var r = Hid.Query(p, new byte[] { 0x51, 0x08, 0, 0x03, 0x1A, 0, 0x03, 0, 0x04, 0x0A }, 64, 5, 300, b => b[0] == 0x51 && b[1] == 0x0B && b[8] == 0x04);
        if (r == null || r[10] > 100) return null;
        bool charging = r[12] == 2;
        return Make(r[10], charging, charging && r[10] == 100, "wireless", r);
    }

    static Reading Make(int pct, bool charging, bool full, string via, byte[] raw)
    {
        return new Reading { Percent = pct, Charging = charging, Full = full, Via = via, At = DateTime.Now, Raw = BitConverter.ToString(raw, 0, 13) };
    }
}

static class Art
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    static bool LightTaskbar()
    {
        object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
        return v is int && (int)v == 1;
    }

    // Solid device shapes with dark numbers, so they stay readable on a see-through taskbar.
    // All shapes are laid out on a 32 unit grid and scaled to the tray's icon size.
    public static Bitmap Draw(Kind kind, Reading r, bool live, int size)
    {
        bool light = LightTaskbar();
        Color body = light ? Color.FromArgb(38, 40, 46) : Color.FromArgb(246, 247, 250);
        Color ink = light ? Color.White : Color.FromArgb(18, 20, 26);
        if (r != null && live)
        {
            bool tint = true;
            if (r.Charging || r.Full) body = Color.FromArgb(74, 222, 128);
            else if (r.Percent <= 15) body = Color.FromArgb(255, 107, 107);
            else if (r.Percent <= 30) body = Color.FromArgb(255, 190, 70);
            else tint = false;
            if (tint) ink = Color.FromArgb(18, 20, 26);
        }
        if (!live) { body = Color.FromArgb(128, 132, 142); ink = Color.FromArgb(24, 26, 32); }

        // Shapes are drawn 8 times larger and shrunk for smooth curves. Text is drawn at real size to stay sharp.
        var bmp = new Bitmap(size, size);
        using (var big = new Bitmap(size * 8, size * 8))
        {
            using (var g = Graphics.FromImage(big))
            using (var fill = new SolidBrush(body))
            using (var cut = new SolidBrush(ink))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size * 8 / 32f, size * 8 / 32f);
                if (kind == Kind.Mouse)
                {
                    Pill(g, fill, 3, 0, 26, 32, 12);
                    Pill(g, cut, 14.6f, 2.7f, 2.8f, 5.3f, 1.4f);
                }
                else if (kind == Kind.Keyboard)
                {
                    Pill(g, fill, 0, 4, 32, 25.3f, 5);
                    Pill(g, cut, 4, 22.7f, 4, 2.7f, 1);
                    Pill(g, cut, 10.7f, 22.7f, 10.6f, 2.7f, 1);
                    Pill(g, cut, 24, 22.7f, 4, 2.7f, 1);
                }
                else
                {
                    // Dark centre with a light number, the reverse of the other two, or it reads as a padlock.
                    Pill(g, cut, 2.7f, 1.3f, 26.6f, 29.4f, 12);
                    using (var band = new Pen(body, 3.2f)) g.DrawArc(band, 2.9f, 1.6f, 26.2f, 27, 180, 180);
                    Pill(g, fill, 0, 13.3f, 5.3f, 14.7f, 2.4f);
                    Pill(g, fill, 26.7f, 13.3f, 5.3f, 14.7f, 2.4f);
                }
            }
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(big, new Rectangle(0, 0, size, size));
            }
        }
        RectangleF area = kind == Kind.Mouse ? new RectangleF(4, 9.3f, 24, 18) : kind == Kind.Keyboard ? new RectangleF(1.5f, 7.2f, 29, 15) : new RectangleF(5.6f, 9.3f, 20.8f, 18);
        Number(bmp, r == null ? "?" : r.Percent.ToString(), kind == Kind.Headset ? body : ink, area, size / 32f);
        return bmp;
    }

    static void Pill(Graphics g, Brush b, float x, float y, float w, float h, float rad)
    {
        using (var p = Rounded(new RectangleF(x, y, w, h), rad)) g.FillPath(b, p);
    }

    // Largest whole-pixel font that fits, centred on the height of the digits rather than the font's line box.
    static void Number(Bitmap bmp, string t, Color ink, RectangleF area, float s)
    {
        const float digitHeight = 0.7f;
        using (var g = Graphics.FromImage(bmp))
        using (var fam = new FontFamily("Segoe UI"))
        using (var brush = new SolidBrush(ink))
        {
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            for (int px = 40; px >= 6; px--)
                using (var f = new Font(fam, px, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    float w = g.MeasureString(t, f, PointF.Empty, StringFormat.GenericTypographic).Width;
                    if (px > 6 && (w > area.Width * s || px * digitHeight > area.Height * s)) continue;
                    float ascent = px * fam.GetCellAscent(FontStyle.Bold) / (float)fam.GetEmHeight(FontStyle.Bold);
                    float x = (area.X + area.Width / 2) * s - w / 2;
                    float y = (area.Y + area.Height / 2) * s + px * digitHeight / 2 - ascent;
                    g.DrawString(t, f, brush, (float)Math.Round(x), (float)Math.Round(y), StringFormat.GenericTypographic);
                    return;
                }
        }
    }

    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static void Apply(NotifyIcon ni, Bitmap bmp)
    {
        IntPtr h = bmp.GetHicon();
        using (var tmp = Icon.FromHandle(h))
        {
            var old = ni.Icon;
            ni.Icon = (Icon)tmp.Clone();
            if (old != null) old.Dispose();
        }
        bmp.Dispose();
        // Clone made its own copy, so the original handle can go.
        DestroyIcon(h);
    }
}

class TrayApp : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppKey = @"Software\BatteryTray";
    readonly NotifyIcon mouseIcon = new NotifyIcon(), keyIcon = new NotifyIcon(), headIcon = new NotifyIcon();
    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer(), soon = new System.Windows.Forms.Timer();
    readonly ToolStripMenuItem startup = new ToolStripMenuItem("Start with Windows");
    Reading mouse, keyboard, headset;
    int busy;

    public TrayApp()
    {
        ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.FixedToolWindow;
        CreateHandle(); // hidden window, only here to hear about devices being plugged in

        var menu = new ContextMenuStrip();
        menu.Items.Add("Refresh now", null, (s, e) => Poll());
        startup.Click += (s, e) => { SetStartup(!StartupOn()); startup.Checked = StartupOn(); };
        menu.Opening += (s, e) => startup.Checked = StartupOn();
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (s, e) => { mouseIcon.Visible = keyIcon.Visible = headIcon.Visible = false; Application.Exit(); });

        foreach (var ni in new[] { mouseIcon, keyIcon, headIcon })
        {
            ni.ContextMenuStrip = menu;
            ni.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Poll(); };
        }
        Show(mouseIcon, Kind.Mouse, null, false);
        Show(keyIcon, Kind.Keyboard, null, false);
        Show(headIcon, Kind.Headset, null, false);
        mouseIcon.Visible = keyIcon.Visible = headIcon.Visible = true;

        FirstRun();
        poll.Interval = 60000; poll.Tick += (s, e) => Poll(); poll.Start();
        soon.Interval = 2000; soon.Tick += (s, e) => { soon.Stop(); Poll(); };
        Poll();
    }

    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x219 && soon != null) { soon.Stop(); soon.Start(); } // WM_DEVICECHANGE, settled for 2s
        base.WndProc(ref m);
    }

    void Poll()
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Reading m = null, k = null, h = null;
            try { var paths = Hid.Paths(); m = Devices.Mouse(paths); k = Devices.Keyboard(paths); h = Devices.Headset(paths); }
            catch (Exception) { }
            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (m != null) mouse = m;
                    if (k != null) keyboard = k;
                    if (h != null) headset = h;
                    Show(mouseIcon, Kind.Mouse, mouse, Fresh(mouse));
                    Show(keyIcon, Kind.Keyboard, keyboard, Fresh(keyboard));
                    Show(headIcon, Kind.Headset, headset, Fresh(headset));
                    bool dropped = m == null && Fresh(mouse) || k == null && Fresh(keyboard) || h == null && Fresh(headset);
                    poll.Interval = dropped ? 15000 : 60000;
                    FirstRun(); // Windows can take a moment to register new icons, so pinning is retried here
                    busy = 0;
                }));
            }
            catch (InvalidOperationException) { busy = 0; }
        });
    }

    // Wireless links drop out for a few seconds now and then, so a reading stays good for 3 minutes before going grey.
    static bool Fresh(Reading r) { return r != null && DateTime.Now - r.At < TimeSpan.FromMinutes(3); }

    static void Show(NotifyIcon ni, Kind kind, Reading r, bool live)
    {
        Art.Apply(ni, Art.Draw(kind, r, live, SystemInformation.SmallIconSize.Width));
        string t, name = kind.ToString();
        if (r == null) t = name + ": no reading yet (asleep or off?)";
        else if (live) t = name + ": " + r.Percent + "%" + (r.Full ? ", fully charged" : r.Charging ? ", charging" : "") + " (" + r.Via + ")";
        else t = name + ": not answering. Was " + r.Percent + "% at " + r.At.ToString("HH:mm") + " (asleep or off?)";
        ni.Text = t.Length > 63 ? t.Substring(0, 63) : t;
    }

    static bool StartupOn()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("BatteryTray") != null;
    }

    static void SetStartup(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            if (on) k.SetValue("BatteryTray", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("BatteryTray", false);
    }

    // Once only per icon, so later choices made in the menu or in Windows settings are left alone.
    // Pinned holds the number of icons already pinned. The two-icon version stored 1 for "done".
    static void FirstRun()
    {
        using (var app = Registry.CurrentUser.CreateSubKey(AppKey))
        {
            if (app.GetValue("Startup") == null) { SetStartup(true); app.SetValue("Startup", 1); }
            object p = app.GetValue("Pinned");
            int done = !(p is int) ? 0 : (int)p == 1 ? 2 : (int)p, found = 0;
            if (done >= 3) return;
            using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
            {
                if (root == null) return;
                foreach (var id in root.GetSubKeyNames())
                    using (var k = root.OpenSubKey(id, true))
                    {
                        if (k == null || !string.Equals(k.GetValue("ExecutablePath") as string, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                        object uid = k.GetValue("UID");
                        if (!(uid is int) || (int)uid <= done) continue;
                        k.SetValue("IsPromoted", 1, RegistryValueKind.DWord); found++;
                    }
            }
            if (found >= 3 - done) app.SetValue("Pinned", 3);
        }
    }
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    static string Line(string name, Reading r)
    {
        return name + ": " + (r == null ? "no reading" : r.Percent + "% charging=" + r.Charging + " full=" + r.Full + " via=" + r.Via + " raw=" + r.Raw);
    }

    [STAThread]
    static void Main(string[] a)
    {
        SetProcessDPIAware();
        if (a.Length == 2 && a[0] == "--once")
        {
            var paths = Hid.Paths();
            File.WriteAllLines(a[1], new[] { Line("mouse", Devices.Mouse(paths)), Line("keyboard", Devices.Keyboard(paths)), Line("headset", Devices.Headset(paths)) });
            return;
        }
        if (a.Length == 2 && a[0] == "--render")
        {
            int[] pct = { 100, 75, 28, 9 };
            using (var sheet = new Bitmap(6 * 40 * 6, 3 * 40 * 6))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(70, 74, 80)); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                int n = SystemInformation.SmallIconSize.Width;
                for (int row = 0; row < 3; row++)
                    for (int c = 0; c < 6; c++)
                    {
                        Reading r = c == 5 ? null : new Reading { Percent = c == 4 ? 60 : pct[c], Charging = c == 1 };
                        using (var b = Art.Draw((Kind)row, r, c < 4, n)) g.DrawImage(b, c * 240 + 20, row * 240 + 20, 200, 200);
                    }
                sheet.Save(Path.Combine(a[1], "icons-" + n + "px.png"));
            }
            return;
        }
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
}
