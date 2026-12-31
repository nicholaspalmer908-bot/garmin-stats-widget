using System.Drawing.Drawing2D;
using System.Drawing.Text;
using GarminStats;

namespace GarminStats.Widget.Desktop;

internal static class DesktopCardPainter
{
    public const int LogicalWidth = 400;
    public const int LogicalHeight = 432;

    public static Size Measure(int dpi)
    {
        var scale = dpi / 96f;
        return new Size(
            (int)Math.Ceiling(LogicalWidth * scale),
            (int)Math.Ceiling(LogicalHeight * scale));
    }

    public static void Paint(Graphics g, Rectangle bounds, DesktopCardModel model, DesktopCardTheme theme, int dpi)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        var scale = dpi / 96f;
        float S(float value) => value * scale;

        using var background = new SolidBrush(theme.Background);
        using var surface = new SolidBrush(theme.Surface);
        using var border = new Pen(theme.Border, Math.Max(1f, S(1)));
        var radius = S(18);
        using var cardPath = RoundedRect(bounds.X + S(1), bounds.Y + S(1), bounds.Width - S(2), bounds.Height - S(2), radius);
        g.FillPath(background, cardPath);
        g.DrawPath(border, cardPath);

        var x = bounds.X + S(22);
        var y = bounds.Y + S(18);
        var width = bounds.Width - S(44);

        using var titleFont = Font("Segoe UI Semibold", 9.5f * scale, FontStyle.Bold);
        using var activityFont = Font("Segoe UI Semibold", 20f * scale, FontStyle.Bold);
        using var bodyFont = Font("Segoe UI", 9.5f * scale, FontStyle.Regular);
        using var valueFont = Font("Segoe UI Semibold", 12.5f * scale, FontStyle.Bold);
        using var captionFont = Font("Segoe UI", 8.5f * scale, FontStyle.Regular);
        using var footerFont = Font("Segoe UI", 8.25f * scale, FontStyle.Regular);
        using var textBrush = new SolidBrush(theme.Text);
        using var subtleBrush = new SolidBrush(theme.Subtle);
        using var accentBrush = new SolidBrush(theme.Accent);
        using var warningBrush = new SolidBrush(theme.Warning);

        DrawActivityIcon(g, accentBrush, x, y + S(1), S(16));
        g.DrawString(model.Title.ToUpperInvariant(), titleFont, subtleBrush, x + S(24), y);
        y += S(28);

        if (model.MissingKey)
        {
            g.DrawString("Add your Garmin key", activityFont, textBrush, new RectangleF(x, y, width, S(52)));
            y += S(56);
            DrawWrapped(g, model.MissingKeyMessage, bodyFont, warningBrush, x, y, width, S(72));
            DrawFooter(g, footerFont, subtleBrush, model.UpdatedLine, x, bounds.Bottom - S(28), width);
            return;
        }

        DrawActivityIcon(g, accentBrush, x, y + S(8), S(18));
        var activityRect = new RectangleF(x + S(28), y, width - S(28), S(56));
        DrawWrapped(g, model.ActivityType, activityFont, textBrush, activityRect.X, activityRect.Y, activityRect.Width, activityRect.Height);
        y += S(56);
        g.DrawString(model.ActivityWhen, bodyFont, subtleBrush, x + S(28), y);
        y += S(24);

        var chips = new[]
        {
            ("Duration", model.ActivityDuration),
            ("Avg HR", model.ActivityAvgHr),
            ("Max HR", model.ActivityMaxHr),
            ("Activity", model.ActivityCalories),
        };
        var chipWidth = (width - S(18)) / 4f;
        for (var i = 0; i < chips.Length; i++)
        {
            var chipX = x + (chipWidth + S(6)) * i;
            using var chipPath = RoundedRect(chipX, y, chipWidth, S(46), S(10));
            g.FillPath(surface, chipPath);
            g.DrawPath(border, chipPath);
            g.DrawString(chips[i].Item1, captionFont, subtleBrush, chipX + S(8), y + S(5));
            g.DrawString(chips[i].Item2, valueFont, textBrush, chipX + S(8), y + S(20));
        }

        y += S(60);
        using var divider = new Pen(theme.Border, Math.Max(1f, S(1)));
        g.DrawLine(divider, x, y, x + width, y);
        y += S(16);

        var ringSize = S(62);
        DrawRing(g, x, y, ringSize, (float)model.StepsProgress, theme, scale);
        DrawStepsIcon(g, accentBrush, x + ringSize + S(12), y + S(5), S(14));
        g.DrawString("Steps", captionFont, subtleBrush, x + ringSize + S(32), y + S(4));
        g.DrawString(model.StepsLine, valueFont, textBrush, x + ringSize + S(12), y + S(24));

        var caloriesX = x + width * 0.54f;
        DrawFlameIcon(g, accentBrush, caloriesX, y + S(3), S(14));
        g.DrawString("Calories today", captionFont, subtleBrush, caloriesX + S(20), y + S(4));
        g.DrawString(model.CaloriesToday, valueFont, textBrush, caloriesX, y + S(24));
        if (!string.IsNullOrWhiteSpace(model.ActiveCaloriesLine))
        {
            g.DrawString(model.ActiveCaloriesLine, captionFont, subtleBrush, caloriesX, y + S(44));
        }

        y += S(78);
        DrawHeartIcon(g, accentBrush, x, y + S(2), S(14));
        g.DrawString("Resting HR", captionFont, subtleBrush, x + S(20), y);
        var restingSize = g.MeasureString(model.RestingHr, valueFont);
        g.DrawString(model.RestingHr, valueFont, textBrush, x + width - restingSize.Width, y - S(3));

        y += S(28);
        DrawMeter(g, x, y, width, "Sleep", model.SleepScore, 100, theme, captionFont, valueFont, "sleep", scale);
        y += S(28);
        DrawMeter(g, x, y, width, "Body Battery", model.BodyBattery, 100, theme, captionFont, valueFont, "battery", scale);

        if (model.HasError)
        {
            DrawWrapped(g, model.ErrorMessage, captionFont, warningBrush, x, bounds.Bottom - S(48), width, S(18));
        }

        DrawFooter(g, footerFont, subtleBrush, model.UpdatedLine, x, bounds.Bottom - S(28), width);
    }

    public static Bitmap Render(DesktopCardModel model, bool light, int dpi)
    {
        var size = Measure(dpi);
        var bitmap = new Bitmap(size.Width, size.Height);
        bitmap.SetResolution(dpi, dpi);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        Paint(g, new Rectangle(0, 0, size.Width, size.Height), model, DesktopCardTheme.For(light), dpi);
        return bitmap;
    }

    private static void DrawMeter(
        Graphics g,
        float x,
        float y,
        float width,
        string label,
        int? value,
        int max,
        DesktopCardTheme theme,
        Font captionFont,
        Font valueFont,
        string icon,
        float scale)
    {
        float S(float v) => v * scale;
        using var accent = new SolidBrush(theme.Accent);
        using var text = new SolidBrush(theme.Text);
        using var subtle = new SolidBrush(theme.Subtle);
        using var track = new SolidBrush(theme.Track);
        using var fill = new SolidBrush(theme.ScoreColor(value));
        if (icon == "sleep")
        {
            DrawMoonIcon(g, accent, x, y, S(14));
        }
        else
        {
            DrawBatteryIcon(g, accent, x, y + S(2), S(16), S(10));
        }
        g.DrawString(label, captionFont, subtle, x + S(20), y - S(1));
        var valueText = DesktopCardModel.FormatScore(value);
        var valueSize = g.MeasureString(valueText, valueFont);
        g.DrawString(valueText, valueFont, text, x + width - valueSize.Width, y - S(3));

        var barY = y + S(18);
        var barHeight = S(7);
        using var trackPath = RoundedRect(x, barY, width, barHeight, barHeight / 2f);
        g.FillPath(track, trackPath);
        if (value is int score && max > 0)
        {
            var fillWidth = Math.Max(barHeight, width * Math.Clamp(score / (float)max, 0, 1));
            using var fillPath = RoundedRect(x, barY, fillWidth, barHeight, barHeight / 2f);
            g.FillPath(fill, fillPath);
        }
    }

    private static void DrawRing(Graphics g, float x, float y, float size, float progress, DesktopCardTheme theme, float scale)
    {
        var thickness = Math.Max(5f, 6.5f * scale);
        var rect = new RectangleF(x + thickness / 2f, y + thickness / 2f, size - thickness, size - thickness);
        using var track = new Pen(theme.Track, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new Pen(theme.Accent, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(track, rect, -90, 360);
        if (progress > 0)
        {
            g.DrawArc(fill, rect, -90, 360f * Math.Clamp(progress, 0, 1));
        }
    }

    private static void DrawFooter(Graphics g, Font font, Brush brush, string text, float x, float y, float width)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        g.DrawString(text, font, brush, new RectangleF(x, y, width, font.GetHeight(g) + 4));
    }

    private static void DrawWrapped(Graphics g, string text, Font font, Brush brush, float x, float y, float width, float height)
    {
        using var format = new StringFormat
        {
            Trimming = StringTrimming.EllipsisWord,
            FormatFlags = 0,
        };
        g.DrawString(text, font, brush, new RectangleF(x, y, width, height), format);
    }

    private static void DrawActivityIcon(Graphics g, Brush brush, float x, float y, float size)
    {
        using var pen = new Pen(brush, Math.Max(1.6f, size / 8f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(pen, x + size * 0.35f, y, size * 0.28f, size * 0.28f);
        g.DrawLine(pen, x + size * 0.48f, y + size * 0.30f, x + size * 0.42f, y + size * 0.62f);
        g.DrawLine(pen, x + size * 0.42f, y + size * 0.62f, x + size * 0.22f, y + size * 0.95f);
        g.DrawLine(pen, x + size * 0.42f, y + size * 0.62f, x + size * 0.72f, y + size * 0.95f);
        g.DrawLine(pen, x + size * 0.46f, y + size * 0.42f, x + size * 0.18f, y + size * 0.55f);
        g.DrawLine(pen, x + size * 0.46f, y + size * 0.42f, x + size * 0.78f, y + size * 0.50f);
    }

    private static void DrawStepsIcon(Graphics g, Brush brush, float x, float y, float size)
    {
        g.FillEllipse(brush, x, y + size * 0.15f, size * 0.42f, size * 0.70f);
        g.FillEllipse(brush, x + size * 0.50f, y, size * 0.42f, size * 0.70f);
    }

    private static void DrawFlameIcon(Graphics g, Brush brush, float x, float y, float size)
    {
        using var path = new GraphicsPath();
        path.AddBezier(x + size * 0.50f, y, x + size * 0.78f, y + size * 0.28f, x + size * 0.92f, y + size * 0.52f, x + size * 0.72f, y + size * 0.78f);
        path.AddBezier(x + size * 0.72f, y + size * 0.78f, x + size * 0.62f, y + size * 0.96f, x + size * 0.38f, y + size * 0.96f, x + size * 0.28f, y + size * 0.78f);
        path.AddBezier(x + size * 0.28f, y + size * 0.78f, x + size * 0.08f, y + size * 0.52f, x + size * 0.22f, y + size * 0.28f, x + size * 0.50f, y);
        g.FillPath(brush, path);
    }

    private static void DrawHeartIcon(Graphics g, Brush brush, float x, float y, float size)
    {
        using var path = new GraphicsPath();
        path.AddBezier(x + size * 0.50f, y + size * 0.32f, x + size * 0.50f, y, x, y, x, y + size * 0.38f);
        path.AddBezier(x, y + size * 0.38f, x, y + size * 0.62f, x + size * 0.50f, y + size * 0.82f, x + size * 0.50f, y + size);
        path.AddBezier(x + size * 0.50f, y + size, x + size * 0.50f, y + size * 0.82f, x + size, y + size * 0.62f, x + size, y + size * 0.38f);
        path.AddBezier(x + size, y + size * 0.38f, x + size, y, x + size * 0.50f, y, x + size * 0.50f, y + size * 0.32f);
        g.FillPath(brush, path);
    }

    private static void DrawMoonIcon(Graphics g, Brush brush, float x, float y, float size)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(x, y, size, size);
        using var cut = new GraphicsPath();
        cut.AddEllipse(x + size * 0.32f, y - size * 0.08f, size, size);
        using var region = new Region(path);
        region.Exclude(cut);
        g.FillRegion(brush, region);
    }

    private static void DrawBatteryIcon(Graphics g, Brush brush, float x, float y, float width, float height)
    {
        using var pen = new Pen(brush, 1.6f);
        g.DrawRectangle(pen, x, y, width * 0.82f, height);
        g.FillRectangle(brush, x + width * 0.82f, y + height * 0.28f, width * 0.18f, height * 0.44f);
        g.FillRectangle(brush, x + 2, y + 2, width * 0.50f, height - 4);
    }

    private static Font Font(string preferred, float size, FontStyle style)
    {
        foreach (var name in new[] { preferred, "Segoe UI Variable", "Segoe UI Semibold", "Segoe UI" })
        {
            try
            {
                return new Font(name, size, style, GraphicsUnit.Pixel);
            }
            catch
            {
                // Try the next installed family.
            }
        }

        return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Pixel);
    }

    private static GraphicsPath RoundedRect(float x, float y, float width, float height, float radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
