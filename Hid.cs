// Finds HID devices and talks to them. Nothing in this file knows about particular brands.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// One HID collection. A single USB device usually has several.
class HidInfo
{
    public string Path, Product;
    public int Vid, Pid, Mi, Page, Usage, In, Out, Feature;
    public bool Is(int vid, int pid) { return Vid == vid && Pid == pid; }
}

static class Hid
{
    [StructLayout(LayoutKind.Sequential)] struct IfData { public int cbSize; public Guid g; public int flags; public IntPtr r; }
    [StructLayout(LayoutKind.Sequential)] struct Attrs { public int Size; public ushort Vid, Pid, Version; }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref Attrs a);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, byte[] caps);
    [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle h, byte[] b, int n);
    [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
    [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int n);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr e, IntPtr h, int f);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IfData x);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr s, ref IfData x, IntPtr b, int n, out int need, IntPtr d);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);

    // Descriptions never change while a device is plugged in, so each one is only asked for once.
    static readonly Dictionary<string, HidInfo> known = new Dictionary<string, HidInfo>();

    public static SafeFileHandle Open(string path, bool readWrite)
    {
        return CreateFileW(path, readWrite ? 0xC0000000 : 0, 3, IntPtr.Zero, 3, readWrite ? 0x40000000u : 0, IntPtr.Zero);
    }

    public static List<HidInfo> All()
    {
        var res = new List<HidInfo>();
        var paths = Paths();
        foreach (var p in paths)
        {
            HidInfo i;
            if (!known.TryGetValue(p, out i)) { i = Describe(p); if (i != null) known[p] = i; }
            if (i != null) res.Add(i);
        }
        foreach (var gone in new List<string>(known.Keys)) if (!paths.Contains(gone)) known.Remove(gone);
        return res;
    }

    static HidInfo Describe(string path)
    {
        using (var h = Open(path, false))
        {
            if (h.IsInvalid) return null;
            var a = new Attrs(); a.Size = Marshal.SizeOf(typeof(Attrs));
            IntPtr pre;
            if (!HidD_GetAttributes(h, ref a) || !HidD_GetPreparsedData(h, out pre)) return null;
            var c = new byte[64];
            HidP_GetCaps(pre, c); HidD_FreePreparsedData(pre);
            var s = new byte[254];
            string name = HidD_GetProductString(h, s, s.Length) ? Encoding.Unicode.GetString(s).Split('\0')[0].Trim() : "";
            var m = Regex.Match(path, "mi_([0-9a-f]{2})");
            return new HidInfo
            {
                Path = path, Product = name, Vid = a.Vid, Pid = a.Pid, Mi = m.Success ? Convert.ToInt32(m.Groups[1].Value, 16) : -1,
                Usage = BitConverter.ToUInt16(c, 0), Page = BitConverter.ToUInt16(c, 2),
                In = BitConverter.ToUInt16(c, 4), Out = BitConverter.ToUInt16(c, 6), Feature = BitConverter.ToUInt16(c, 8)
            };
        }
    }

    static List<string> Paths()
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
                    Marshal.WriteInt32(b, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetailW(set, ref d, b, need, out need, IntPtr.Zero))
                        res.Add(Marshal.PtrToStringUni(b + 4).ToLowerInvariant());
                }
                finally { Marshal.FreeHGlobal(b); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return res;
    }

    // Sends a feature report and reads the answer. Works on mice and keyboards, which Windows will not open for normal reading.
    // Slow devices are read again after each wait until done says the answer is ready. The request itself is only sent once.
    public static byte[] FeatureExchange(HidInfo d, byte[] report, int[] waits, Predicate<byte[]> done)
    {
        using (var h = Open(d.Path, false))
        {
            if (h.IsInvalid || !HidD_SetFeature(h, report, report.Length)) return null;
            foreach (int ms in waits)
            {
                Thread.Sleep(ms);
                var b = new byte[report.Length]; b[0] = report[0];
                if (HidD_GetFeature(h, b, b.Length) && done(b)) return b;
            }
            return null;
        }
    }
}

// An open connection to one collection. Listens on a single pending read for as long as it is open.
class HidLink : IDisposable
{
    // Set while checking a device that is probably off, so its dongle is only asked briefly.
    [ThreadStatic] public static bool Brief;

    readonly FileStream fs;
    readonly HidInfo dev;
    byte[] buf;
    IAsyncResult read;

    protected HidLink() { } // for tests
    HidLink(HidInfo d, SafeFileHandle h) { dev = d; fs = new FileStream(h, FileAccess.ReadWrite, 1, true); Listen(); }

    public static HidLink Open(HidInfo d)
    {
        var h = Hid.Open(d.Path, true);
        if (h.IsInvalid) return null;
        try { return new HidLink(d, h); } catch (Exception) { h.Dispose(); return null; }
    }

    void Listen() { buf = new byte[dev.In]; read = fs.BeginRead(buf, 0, buf.Length, null, null); }

    // Sends a request and returns the first reply that matches, or null. Asks up to `tries` times, `gapMs` apart.
    // Keep tries low where possible: one keyboard dongle stopped answering until replugged, and heavy polling may have contributed.
    public virtual byte[] Ask(byte[] cmd, int tries, int gapMs, Predicate<byte[]> match)
    {
        if (cmd.Length > dev.Out) return null;
        var o = new byte[dev.Out];
        Array.Copy(cmd, o, cmd.Length);
        if (Brief) tries = Math.Min(tries, 2);
        for (int i = 0; i < tries; i++)
        {
            var w = fs.BeginWrite(o, 0, o.Length, null, null);
            if (!w.AsyncWaitHandle.WaitOne(1000)) throw new TimeoutException();
            fs.EndWrite(w);
            var r = Wait(gapMs, match);
            if (r != null) return r;
        }
        return null;
    }

    // Listens without sending anything.
    public virtual byte[] Wait(int ms, Predicate<byte[]> match)
    {
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (true)
        {
            int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
            if (left <= 0 || !read.AsyncWaitHandle.WaitOne(left)) return null;
            fs.EndRead(read);
            var got = buf;
            Listen();
            if (match(got)) return got;
        }
    }

    // Closing cancels the pending read, but .NET keeps it and its handle for good unless it is also ended.
    public void Dispose()
    {
        if (fs == null) return;
        fs.Dispose();
        try { if (read.AsyncWaitHandle.WaitOne(1000)) fs.EndRead(read); } catch (Exception) { }
    }
}

// Listens to one collection without ever sending, and without using a thread while nothing arrives.
class HidListener : IDisposable
{
    readonly FileStream fs;
    readonly byte[] buf;
    readonly Action<byte[]> heard;
    volatile bool closed;
    public readonly string Path;
    public bool Closed { get { return closed; } }

    public HidListener(HidInfo d, Action<byte[]> onPacket)
    {
        Path = d.Path; heard = onPacket; buf = new byte[d.In];
        var h = Hid.Open(d.Path, true);
        if (h.IsInvalid) { closed = true; return; }
        try { fs = new FileStream(h, FileAccess.ReadWrite, 1, true); Next(); }
        catch (Exception) { Dispose(); }
    }

    void Next() { fs.BeginRead(buf, 0, buf.Length, Done, null); }

    void Done(IAsyncResult r)
    {
        try { fs.EndRead(r); if (closed) return; heard((byte[])buf.Clone()); Next(); }
        catch (Exception) { Dispose(); } // unplugged, or closed by us
    }

    public void Dispose() { closed = true; if (fs != null) fs.Dispose(); }
}
