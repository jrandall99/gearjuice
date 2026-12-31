// Decides when to ask each device, and whether it is on, off or gone. Knows nothing about icons or windows.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

enum Notice { Low, VeryLow, Hour, Full }

class Device
{
    public string Key, Model, Alias;
    public Kind Kind;
    public int Slot, Usb;
    public bool Show = true, Pinned;
    public Reading Last;

    public bool On;          // answered recently
    public bool Plugged;     // it, or its dongle, is connected
    public int Offs, Misses; // unanswered or refused checks in a row
    public DateTime Next;    // when to ask again, ahead of the normal round
    public bool Warned, WarnedAgain, WarnedHour;

    public string Name { get { return string.IsNullOrEmpty(Alias) ? Model : Alias; } }

    public string Status
    {
        get
        {
            if (On) return Last.Text + (Last.Full ? ", fully charged" : Last.Charging ? ", charging" : "");
            string was = Last == null ? "" : ". Last " + Last.Text + " " + When(Last.At);
            return (Plugged ? "Off or asleep" : "Not connected") + was;
        }
    }

    public static string When(DateTime t)
    {
        t = t.ToLocalTime();
        return t.Date == DateTime.Today ? "at " + t.ToString("HH:mm") : "on " + t.ToString("d MMM");
    }
}

class Engine : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public int Size; public uint Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);

    static readonly TimeSpan SilentFor = TimeSpan.FromSeconds(25); // wireless links drop out for around 12 seconds now and then
    static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(5), IdleRound = TimeSpan.FromMinutes(5), StuckAfter = TimeSpan.FromMinutes(2);

    readonly Action<Action> onUi, background;
    readonly Func<ICollection<string>, List<Found>> ask;
    readonly Dictionary<string, Device> devices = new Dictionary<string, Device>();
    readonly Dictionary<string, HidListener> listeners = new Dictionary<string, HidListener>();
    readonly HashSet<string> forgotten;
    DateTime nextRound = DateTime.MinValue, started;
    bool busy, again, wasIdle, disposed;

    public List<Found> Unreadable = new List<Found>();
    public bool Ready;                        // the first round has finished
    public event Action Changed;              // something worth redrawing
    public event Action<Device, Notice> Notify;

    // Replaceable for tests. All times are UTC, so summer time and travel change nothing.
    public Func<DateTime> Clock = () => DateTime.UtcNow;
    public Func<int, bool> Present = usb => Detect.LastHid.Any(d => Detect.Id(d) == usb);

    // onUi runs an action on the thread that owns the engine, background runs one off it.
    public Engine(Action<Action> onUi, Func<ICollection<string>, List<Found>> ask, Action<Action> background = null)
    {
        this.onUi = onUi; this.ask = ask;
        this.background = background ?? (a => ThreadPool.QueueUserWorkItem(_ => a()));
        forgotten = DeviceStore.Forgotten();
        foreach (var d in DeviceStore.All()) devices[d.Key] = d;
    }

    public IEnumerable<Device> Devices { get { return devices.Values.OrderBy(d => d.Slot); } }

    static TimeSpan Round { get { return TimeSpan.FromSeconds(new[] { 15, 30, 120 }[Settings.Get("Speed")]); } }
    static TimeSpan OffRound { get { return TimeSpan.FromSeconds(new[] { 8, 12, 60 }[Settings.Get("Speed")]); } }

    public static TimeSpan IdleTime()
    {
        var i = new LastInput(); i.Size = Marshal.SizeOf(typeof(LastInput));
        return GetLastInputInfo(ref i) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - i.Time)) : TimeSpan.Zero;
    }

    // Called every couple of seconds. Costs almost nothing unless a check is due.
    public void Tick() { Tick(Clock(), IdleTime() > IdleAfter); }

    public void Tick(DateTime now, bool idle)
    {
        if (wasIdle && !idle) nextRound = DateTime.MinValue; // someone is back: catch up at once
        wasIdle = idle;
        if (busy)
        {
            // A device call that never returns would otherwise leave old numbers showing for good.
            if ((now - started).Duration() > StuckAfter) { started = now; Apply(new List<Found>(), null, now); }
            return;
        }
        if (nextRound - now > IdleRound) nextRound = now; // the clock was put back
        if (now >= nextRound) { nextRound = now + (idle ? IdleRound : Round); Check(null); return; }
        // While nobody is at the PC nothing extra is asked, so devices are free to sleep.
        var due = devices.Values.Where(d => d.Plugged && d.Next != DateTime.MinValue && now >= d.Next && (!idle || d.On)).Select(d => d.Key).ToList();
        if (due.Count > 0) Check(due);
    }

    public void RefreshNow() { if (busy) again = true; else { nextRound = Clock() + Round; Check(null); } }

    public void DevicesPlugged() { Detect.Changed(); RefreshNow(); }

    void Check(ICollection<string> only)
    {
        busy = true; started = Clock();
        bool brief = only != null && only.All(k => !devices[k].On);
        background(() =>
        {
            List<Found> found = null;
            HidLink.Brief = brief;
            try { found = ask(only); } catch (Exception) { } finally { HidLink.Brief = false; }
            onUi(() =>
            {
                busy = false;
                if (disposed) return;
                if (found != null) Apply(found, only, Clock());
                if (again) { again = false; RefreshNow(); }
            });
        });
    }

    public void Apply(List<Found> found, ICollection<string> only, DateTime now)
    {
        bool changed = !Ready;
        foreach (var f in found.Where(x => x.Readable).OrderBy(x => x.Kind))
        {
            Device d;
            if (forgotten.Contains(f.Key)) { if (f.R == null) continue; forgotten.Remove(f.Key); } // only comes back once it is switched on
            if (!devices.TryGetValue(f.Key, out d)) { d = DeviceStore.Add(f); devices[f.Key] = d; changed = true; }
            if (d.Model != f.Name || d.Kind != f.Kind) { d.Model = f.Name; d.Kind = f.Kind; DeviceStore.SaveModel(d); changed = true; }
            if (f.R != null && f.Usb != d.Usb) { d.Usb = f.Usb; DeviceStore.SaveUsb(d); }
            changed |= Update(d, f, now);
        }
        // A device that was not found, but whose dongle is connected, counts as silent rather than unplugged.
        foreach (var d in devices.Values.Where(x => only == null || only.Contains(x.Key)))
            if (!found.Any(f => f.Readable && f.Key == d.Key)) changed |= Update(d, d.Usb != 0 && Present(d.Usb) ? new Found() : null, now);
        if (only == null)
        {
            var others = found.Where(f => !f.Readable && !devices.Values.Any(d => d.Usb != 0 && d.Usb == f.Usb && d.Plugged)).ToList();
            changed |= !others.Select(f => f.Key).SequenceEqual(Unreadable.Select(f => f.Key));
            Unreadable = others; Ready = true;
            Listen();
        }
        if (changed && Changed != null) Changed();
    }

    // Returns true if anything visible changed. f is null when the device was not found at all.
    bool Update(Device d, Found f, DateTime now)
    {
        bool wasOn = d.On, wasPlugged = d.Plugged; var old = d.Last;
        d.Plugged = f != null;
        d.Next = DateTime.MinValue;
        if (f != null && f.R != null)
        {
            if (f.R.Unknown) { f.R.Percent = old == null ? 50 : old.Percent; f.R.Label = old == null ? "?" : old.Label; }
            d.Last = f.R; d.Last.At = now; d.On = true; d.Offs = d.Misses = 0;
            if (old == null || old.Percent != d.Last.Percent || old.Label != d.Last.Label || now - old.At > TimeSpan.FromMinutes(10)) DeviceStore.SaveLast(d);
            History.Add(d.Key, now, d.Last.Percent, d.Last.Full ? Power.Full : d.Last.Charging ? Power.Charging : Power.Battery);
            Warn(d, old);
            return !wasOn || !wasPlugged || old == null || old.Percent != d.Last.Percent || old.Label != d.Last.Label || old.Charging != d.Last.Charging || old.Full != d.Last.Full || old.Via != d.Last.Via;
        }
        if (f != null && !f.Off) d.Misses++; else d.Offs++;
        if (d.On)
        {
            // A clear "off" or an unplugged dongle only needs confirming once. Silence needs longer, as links drop out briefly.
            bool gone = d.Offs >= 2 || d.Misses >= 3 && (now - d.Last.At).Duration() >= SilentFor;
            if (gone) { d.On = false; DeviceStore.SaveLast(d); History.Add(d.Key, now, d.Last.Percent, Power.Off); }
            else d.Next = now + TimeSpan.FromSeconds(d.Offs > 0 ? 3 : 8);
        }
        if (!d.On && d.Plugged) d.Next = now + OffRound;
        return wasOn != d.On || wasPlugged != d.Plugged;
    }

    // Each warning is given once, and at most one at a time. Charging the device makes them ready again.
    void Warn(Device d, Reading old)
    {
        var r = d.Last; int low = Settings.Get("LowAt"), critical = Math.Min(low, Settings.Get("CriticalAt")); Notice? say = null;
        if (r.Charging || r.Full)
        {
            d.Warned = d.WarnedAgain = d.WarnedHour = false;
            if (Done(r) && old != null && old.Charging && !Done(old) && Settings.On("AlertFull") && Notify != null) Notify(d, Notice.Full);
            return;
        }
        var hours = History.Hours(d.Key, r);
        if (r.Percent > low + 5) d.Warned = false;
        if (r.Percent > critical + 5) d.WarnedAgain = false;
        if (hours == null || hours > 1.5) d.WarnedHour = false;
        if (hours <= 1 && !d.WarnedHour) { d.WarnedHour = true; if (Settings.On("AlertHour")) say = Notice.Hour; }
        if (r.Percent <= low && !d.Warned) { d.Warned = true; say = Notice.Low; }
        if (r.Percent <= critical && !d.WarnedAgain) { d.WarnedAgain = true; if (Settings.On("AlertAgain") || say == Notice.Low) say = Notice.VeryLow; }
        if (say != null && Settings.On("Alerts") && Notify != null) Notify(d, say.Value);
    }

    static bool Done(Reading r) { return r.Full || r.Charging && r.Percent >= 100 && !r.Unknown; }

    // Some dongles announce a device switching on or off, which beats waiting for the next check.
    void Listen()
    {
        var want = Models.Events(Detect.LastHid).ToList();
        foreach (var path in listeners.Keys.ToList())
            if (listeners[path].Closed || !want.Any(w => w.Item2.Path == path)) { listeners[path].Dispose(); listeners.Remove(path); }
        foreach (var w in want)
        {
            if (listeners.ContainsKey(w.Item2.Path)) continue;
            string key = w.Item1; var matters = w.Item3;
            listeners[w.Item2.Path] = new HidListener(w.Item2, b => { if (matters(b)) onUi(() => Nudge(key)); });
        }
    }

    // Asks one device again shortly. A burst of announcements leads to a single check.
    void Nudge(string key)
    {
        Device d;
        if (!disposed && devices.TryGetValue(key, out d)) { d.Next = Clock(); }
    }

    public void SetShow(Device d, bool show) { d.Show = show; DeviceStore.SaveShow(d); Changed(); }

    public void Rename(Device d, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length > 40) name = name.Substring(0, 40);
        d.Alias = name == "" || name == d.Model ? null : name;
        DeviceStore.SaveAlias(d); Changed();
    }

    public void Forget(Device d) { devices.Remove(d.Key); forgotten.Add(d.Key); DeviceStore.Forget(d); History.Forget(d.Key); Changed(); }

    public void Dispose() { disposed = true; foreach (var l in listeners.Values) l.Dispose(); listeners.Clear(); }
}
