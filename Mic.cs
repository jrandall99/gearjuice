// Whether the microphone is muted in Windows, and a way to switch it. Never listens to it.
using System;
using System.Runtime.InteropServices;

static class Mic
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Finder { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFinder { [PreserveSig] int List(int flow, int state, out IntPtr all); [PreserveSig] int Default(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(ref Guid what, int context, IntPtr none, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); void K(); // not needed here, but the order matters
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    public static bool? Live; // null when there is no microphone

    static T With<T>(Func<IVolume, T> use, T otherwise)
    {
        object finder = null, volume = null; IDevice d = null;
        try
        {
            finder = new Finder(); if (((IFinder)finder).Default(1, 2, out d) != 0) return otherwise; // the one used for calls
            var id = typeof(IVolume).GUID; if (d.Activate(ref id, 1, IntPtr.Zero, out volume) != 0) return otherwise;
            return use((IVolume)volume);
        }
        catch (COMException) { return otherwise; }
        finally { foreach (var o in new[] { volume, d, finder }) if (o != null) Marshal.ReleaseComObject(o); }
    }

    // True if it changed since last time.
    public static bool Check()
    {
        var now = With<bool?>(v => { bool m; return v.GetMute(out m) == 0 ? !m : (bool?)null; }, null);
        if (now == Live) return false; Live = now; return true;
    }

    public static void Toggle() { With(v => { bool m; return v.GetMute(out m) == 0 && v.SetMute(!m, IntPtr.Zero) == 0; }, false); Check(); }
}
