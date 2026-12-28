using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WinRT;

namespace SpaceLens_App;

// We define our own Main so we can call CoInitializeSecurity before Application.Start.
// This prevents uiautomationcore.dll from making cross-apartment COM calls into the
// WinUI XAML island that crash with STATUS_STOWED_EXCEPTION (0xC000027B).
// ponytail: DISABLE_XAML_GENERATED_MAIN suppresses the generated Program class.
public static class Program
{
    // RPC_C_AUTHN_LEVEL_PKT_PRIVACY  = 6  -> but we need to DENY remote COM calls
    // RPC_C_IMP_LEVEL_IDENTIFY       = 2
    // EOAC_NONE                      = 0
    // Using EOAC_NO_CUSTOM_MARSHAL disallows marshaling of custom COM objects
    // across apartments, which is what UIA does when probing the XAML window.
    // Setting dwCapabilities = EOAC_NO_CUSTOM_MARSHAL | EOAC_DISABLE_AAA prevents
    // uiautomationcore from injecting its cross-thread COM proxy.

    [DllImport("ole32.dll")]
    private static extern int CoInitializeSecurity(
        IntPtr pSecDesc,
        int cAuthSvc,
        IntPtr asAuthSvc,
        IntPtr pReserved1,
        uint dwAuthnLevel,        // RPC_C_AUTHN_LEVEL_*
        uint dwImpLevel,          // RPC_C_IMP_LEVEL_*
        IntPtr pAuthList,
        uint dwCapabilities,      // EOLE_AUTHENTICATION_CAPABILITIES
        IntPtr pReserved3);

    // RPC_C_AUTHN_LEVEL_CONNECT = 2, RPC_C_IMP_LEVEL_IDENTIFY = 2
    // EOAC_NO_CUSTOM_MARSHAL = 0x2000, EOAC_DISABLE_AAA = 0x1000
    private const uint RPC_C_AUTHN_LEVEL_CONNECT = 2;
    private const uint RPC_C_IMP_LEVEL_IDENTIFY   = 2;
    private const uint EOAC_NONE                  = 0x0000;
    private const uint EOAC_NO_CUSTOM_MARSHAL     = 0x2000;
    private const uint EOAC_DISABLE_AAA           = 0x1000;

    [STAThread]
    public static void Main(string[] args)
    {
        // Call CoInitializeSecurity early — before any COM objects are created.
        // This sets process-wide COM security and prevents uiautomationcore from
        // making cross-apartment calls that crash Microsoft.UI.Xaml.dll+0x3A9C5D.
        int hr = CoInitializeSecurity(
            IntPtr.Zero,
            -1,                           // cAuthSvc = -1 -> use default
            IntPtr.Zero,                  // asAuthSvc
            IntPtr.Zero,                  // pReserved1
            RPC_C_AUTHN_LEVEL_CONNECT,
            RPC_C_IMP_LEVEL_IDENTIFY,
            IntPtr.Zero,                  // pAuthList
            EOAC_NO_CUSTOM_MARSHAL | EOAC_DISABLE_AAA,
            IntPtr.Zero);                 // pReserved3

        // hr == RPC_E_TOO_LATE (0x80010119) is OK - COM already initialized by the runtime
        if (hr != 0 && hr != unchecked((int)0x80010119))
        {
            System.Diagnostics.Debug.WriteLine($"[SpaceLens] CoInitializeSecurity returned 0x{hr:X8}");
        }

        // Single-file publish: tells Windows App SDK where the extracted files are.
        Environment.SetEnvironmentVariable("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY", AppContext.BaseDirectory);
        ComWrappersSupport.InitializeComWrappers();
        Application.Start((p) =>
        {
            var context = new DispatcherQueueSynchronizationContext(
                DispatcherQueue.GetForCurrentThread());
            System.Threading.SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
