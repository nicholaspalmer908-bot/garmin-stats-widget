using System.Runtime.InteropServices;
using GarminStats.Widget.Com;
using GarminStats.Widget.Desktop;

namespace GarminStats.Widget;

internal static class Program
{
    private const uint ClsctxLocalServer = 0x4;
    private const uint RegclsMultipleuse = 0x1;
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("ole32.dll")]
    private static extern int CoRegisterClassObject(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rclsid,
        [MarshalAs(UnmanagedType.IUnknown)] object factory,
        uint dwClsContext,
        uint flags,
        out uint lpdwRegister);

    [DllImport("ole32.dll")]
    private static extern int CoRevokeClassObject(uint dwRegister);

    [STAThread]
    private static int Main(string[] args)
    {
        if (AppLaunch.IsPreview(args))
        {
            AttachConsole(AttachParentProcess);
            return Preview();
        }

        if (AppLaunch.IsComServer(args))
        {
            var result = 0;
            var thread = new Thread(() => result = RunComServer())
            {
                IsBackground = false,
            };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            thread.Join();
            return result;
        }

        return RunDesktop();
    }

    private static int RunDesktop()
    {
        using var mutex = new Mutex(true, DesktopApplicationContext.MutexName, out var created);
        if (!created)
        {
            try
            {
                using var show = EventWaitHandle.OpenExisting(DesktopApplicationContext.ShowEventName);
                show.Set();
            }
            catch
            {
                // The existing instance may still be starting.
            }

            return 0;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new DesktopApplicationContext());
        return 0;
    }

    private static int RunComServer()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        var factory = new WidgetProviderFactory<WidgetProvider>();
        Marshal.ThrowExceptionForHR(
            CoRegisterClassObject(
                Guid.Parse(WidgetProvider.Clsid),
                factory,
                ClsctxLocalServer,
                RegclsMultipleuse,
                out var cookie));

        try
        {
            if (GetConsoleWindow() != IntPtr.Zero)
            {
                Console.WriteLine("Garmin Stats widget provider registered. Press ENTER to exit.");
                Console.ReadLine();
            }
            else
            {
                WidgetProvider.GetEmptyWidgetListEvent().WaitOne();
            }
        }
        finally
        {
            if (cookie != 0)
            {
                CoRevokeClassObject(cookie);
            }

            GC.KeepAlive(factory);
        }

        return 0;
    }

    private static int Preview()
    {
        Environment.SetEnvironmentVariable(ApiKeyStore.MockEnvironmentVariableName, "1");
        var stats = new StatsService();
        var snapshot = stats.RefreshAsync().GetAwaiter().GetResult();
        Console.WriteLine("TEMPLATE");
        Console.WriteLine(WidgetCardBuilder.TemplateJson);
        Console.WriteLine();
        Console.WriteLine("DATA");
        Console.WriteLine(WidgetCardBuilder.BuildDataJson(snapshot));
        Console.WriteLine();
        foreach (var size in new[] { "small", "medium" })
        {
            Console.WriteLine($"PREVIEW {size}");
            foreach (var pair in WidgetCardBuilder.PreviewLines(snapshot, size))
            {
                Console.WriteLine($"  {pair.Key}: {pair.Value}");
            }
        }

        var activity = snapshot.LatestActivity;
        var ok = activity is not null &&
                 activity.Type == "Strength" &&
                 GarminParsers.FormatDuration(activity.DurationSeconds) == "36:44" &&
                 activity.AverageHr == 105 &&
                 activity.MaxHr == 148 &&
                 activity.Calories == 342;
        return ok ? 0 : 2;
    }
}
