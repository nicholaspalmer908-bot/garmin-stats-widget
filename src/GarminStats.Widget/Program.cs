using System.Runtime.InteropServices;
using GarminStats.Widget.Com;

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

    [MTAThread]
    private static int Main(string[] args)
    {
        if (args.Any(arg => arg is "--preview" or "--mock-preview"))
        {
            AttachConsole(AttachParentProcess);
            return Preview();
        }

        if (args.Length == 0 ||
            !string.Equals(args[0], "-RegisterProcessAsComServer", StringComparison.Ordinal))
        {
            return 0;
        }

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
