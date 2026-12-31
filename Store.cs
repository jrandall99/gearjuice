// What works differently when the app was installed from the Microsoft Store. The same file is used for both.
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;

static class Store
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int length, StringBuilder name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int RegisterApplicationRestart(string arguments, int flags);

    const string Task = "BatteryTray"; // the same as in the package manifest

    public static readonly bool Installed = HasPackage();

    static bool HasPackage() { int n = 0; return GetCurrentPackageFullName(ref n, null) != 15700; } // 15700 is "not from a package"

    // Store apps cannot add themselves to the usual startup list. Windows keeps a switch for them, which people can also turn off themselves.
    public static bool Startup
    {
        get { var s = Find().State; return s == StartupTaskState.Enabled || s == StartupTaskState.EnabledByPolicy; }
        set { if (value) Wait(Find().RequestEnableAsync()); else Find().Disable(); }
    }

    static StartupTask Find() { return Wait(StartupTask.GetAsync(Task)); }

    static T Wait<T>(IAsyncOperation<T> op)
    {
        for (int i = 0; i < 300 && op.Status == AsyncStatus.Started; i++) Thread.Sleep(10);
        return op.GetResults();
    }

    public static bool StartedByWindows() { var a = AppInstance.GetActivatedEventArgs(); return a != null && a.Kind == ActivationKind.StartupTask; }

    // The Store closes the app to update it. This asks Windows to open it again afterwards, but not after a crash or a restart.
    public static void RestartAfterUpdate() { RegisterApplicationRestart("--startup", 1 | 2 | 8); }
}
