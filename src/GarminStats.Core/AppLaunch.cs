namespace GarminStats;

public static class AppLaunch
{
    public static bool IsPreview(IEnumerable<string> args) =>
        args.Any(arg => arg is "--preview" or "--mock-preview");

    public static bool IsComServer(IEnumerable<string> args) =>
        args.Any(arg => string.Equals(arg, "-RegisterProcessAsComServer", StringComparison.Ordinal));

    public static bool IsRenderCard(IEnumerable<string> args) =>
        args.Any(arg => string.Equals(arg, "--render-card", StringComparison.OrdinalIgnoreCase));

    public static bool IsDesktop(IEnumerable<string> args) =>
        !IsPreview(args) && !IsComServer(args) && !IsRenderCard(args);
}
