using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Windows.Widgets.Providers;
using WinRT;

namespace BSCalendar.WidgetProvider;

/// <summary>
/// Out-of-process COM server entry point (manifest <c>com:ExeServer</c>).
/// The Widgets broker launches this exe with <c>-RegisterProcessAsComServer</c>;
/// we register a class factory for <see cref="BSWidgetProvider"/>'s CLSID and
/// stay alive serving callbacks until the broker terminates the process.
/// In-process (comhost) activation never reached managed code inside the
/// WidgetBoard host process, so the provider serves out-of-process — the
/// documented C# pattern (see AUDIT-2 §2.2 addendum).
/// </summary>
internal static class Program
{
    private const uint CLSCTX_LOCAL_SERVER = 0x4;
    private const uint REGCLS_MULTIPLEUSE = 0x1;

    internal static void Log(string message)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BSCalendar");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "widgetprovider.log"),
                $"{DateTime.Now:O} [server] {message}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never take the COM server down.
        }
    }

    [MTAThread]
    private static int Main(string[] args)
    {
        Log($"Main entered args=[{string.Join(" ", args)}]");
        if (args.Length == 0 || !string.Equals(args[0], "-RegisterProcessAsComServer", StringComparison.Ordinal))
            return 0; // manual launch: nothing to serve

        // Required so WinRT COM projections can marshal managed provider objects.
        ComWrappersSupport.InitializeComWrappers();
        Log("ComWrappers initialized");

        var factory = new WidgetProviderFactory();
        int hr = CoRegisterClassObject(
            typeof(BSWidgetProvider).GUID, factory, CLSCTX_LOCAL_SERVER, REGCLS_MULTIPLEUSE, out uint cookie);
        Log($"CoRegisterClassObject hr=0x{hr:X8}");
        if (hr != 0)
        {
            Marshal.ThrowExceptionForHR(hr);
        }

        try
        {
            // Serve until the broker terminates this process. Callbacks arrive
            // on COM threads; BSWidgetProvider state is concurrent-safe.
            new ManualResetEventSlim(false).Wait();
            return 0;
        }
        finally
        {
            if (cookie != 0) CoRevokeClassObject(cookie);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int CoRegisterClassObject(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rclsid,
        [MarshalAs(UnmanagedType.Interface)] IClassFactory pUnk,
        uint dwClsContext, uint flags, out uint lpdwRegister);

    [DllImport("ole32.dll")]
    private static extern int CoRevokeClassObject(uint dwRegister);
}

[ComImport]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
[Guid("00000001-0000-0000-C000-000000000046")]
internal interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject);

    [PreserveSig]
    int LockServer(bool fLock);
}

internal sealed class WidgetProviderFactory : IClassFactory
{
    private static readonly Guid IUnknownGuid = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid WidgetProviderInterfaceGuid = typeof(IWidgetProvider).GUID;

    public int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject)
    {
        ppvObject = IntPtr.Zero;
        if (pUnkOuter != IntPtr.Zero)
            return unchecked((int)0x80040110); // CLASS_E_NOAGGREGATION

        var classGuid = typeof(BSWidgetProvider).GUID;
        if (riid != classGuid && riid != WidgetProviderInterfaceGuid && riid != IUnknownGuid)
        {
            Program.Log($"CreateInstance E_NOINTERFACE riid={riid}");
            return unchecked((int)0x80004002); // E_NOINTERFACE
        }

        ppvObject = MarshalInspectable<IWidgetProvider>.FromManaged(new BSWidgetProvider());
        Program.Log($"CreateInstance OK riid={riid}");
        return 0; // S_OK
    }

    public int LockServer(bool fLock) => 0; // S_OK; broker owns lifetime
}
