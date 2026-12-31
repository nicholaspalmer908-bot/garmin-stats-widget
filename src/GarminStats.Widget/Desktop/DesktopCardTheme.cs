namespace GarminStats.Widget.Desktop;

internal sealed class DesktopCardTheme
{
    public required bool Light { get; init; }
    public required Color Background { get; init; }
    public required Color Surface { get; init; }
    public required Color Border { get; init; }
    public required Color Text { get; init; }
    public required Color Subtle { get; init; }
    public required Color Accent { get; init; }
    public required Color Track { get; init; }
    public required Color Warning { get; init; }
    public required Color Good { get; init; }
    public required Color Mid { get; init; }
    public required Color Low { get; init; }

    public static DesktopCardTheme For(bool light) =>
        light
            ? new DesktopCardTheme
            {
                Light = true,
                Background = Color.FromArgb(236, 246, 247, 249),
                Surface = Color.FromArgb(255, 255, 255),
                Border = Color.FromArgb(40, 15, 23, 42),
                Text = Color.FromArgb(17, 24, 39),
                Subtle = Color.FromArgb(100, 116, 139),
                Accent = Color.FromArgb(0, 125, 186),
                Track = Color.FromArgb(226, 232, 240),
                Warning = Color.FromArgb(180, 83, 9),
                Good = Color.FromArgb(5, 150, 105),
                Mid = Color.FromArgb(217, 119, 6),
                Low = Color.FromArgb(220, 38, 38),
            }
            : new DesktopCardTheme
            {
                Light = false,
                Background = Color.FromArgb(230, 18, 22, 28),
                Surface = Color.FromArgb(255, 28, 34, 42),
                Border = Color.FromArgb(70, 255, 255, 255),
                Text = Color.FromArgb(248, 250, 252),
                Subtle = Color.FromArgb(148, 163, 184),
                Accent = Color.FromArgb(56, 189, 248),
                Track = Color.FromArgb(51, 65, 85),
                Warning = Color.FromArgb(251, 191, 36),
                Good = Color.FromArgb(52, 211, 153),
                Mid = Color.FromArgb(251, 191, 36),
                Low = Color.FromArgb(248, 113, 113),
            };

    public Color ScoreColor(int? value)
    {
        if (value is not int score)
        {
            return Subtle;
        }

        if (score >= 70)
        {
            return Good;
        }

        return score >= 40 ? Mid : Low;
    }
}
