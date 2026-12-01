using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

internal sealed class ScreenAppearance : IDisposable
{
    private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");
    private static readonly Color ClockBackground = Color.FromArgb(16, 22, 28);
    private Image image;

    public string Mode { get; private set; }
    public bool CodexShowDetails { get; private set; }
    public bool ShowsCodexUsage { get { return Mode == "codex" || Mode == "codex-dual"; } }
    public Color Background { get { return Mode == "clock" || ShowsCodexUsage ? ClockBackground : Color.Black; } }

    public static ScreenAppearance Load(string directory)
    {
        return Load(ScreenConfiguration.Load(directory), directory);
    }

    public static ScreenAppearance Load(ScreenConfiguration configuration, string directory)
    {
        var appearance = new ScreenAppearance { Mode = configuration.Mode, CodexShowDetails = configuration.CodexShowDetails };
        switch (appearance.Mode)
        {
            case "clock":
            case "black":
            case "codex":
            case "codex-dual":
                return appearance;

            case "image":
                if (string.IsNullOrWhiteSpace(configuration.ImagePath))
                    throw new InvalidDataException("Set imagePath in screen.json when mode is image.");

                string path = Path.GetFullPath(Path.Combine(directory, configuration.ImagePath));
                using (var stream = File.OpenRead(path))
                using (var source = Image.FromStream(stream, true, true))
                    appearance.image = new Bitmap(source);

                return appearance;

            default:
                throw new InvalidDataException("Set mode to clock, black, image, codex, or codex-dual in screen.json.");
        }
    }

    public void Draw(Graphics graphics, Rectangle area, DateTime clock)
    {
        if (Mode == "image")
        {
            var target = Fit(image.Size, area);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(image, target);
        }
        else if (Mode == "clock")
        {
            DrawClock(graphics, area, clock);
        }
    }

    public static Rectangle Fit(Size size, Rectangle area)
    {
        float scale = Math.Min((float)area.Width / size.Width, (float)area.Height / size.Height);
        int width = (int)Math.Round(size.Width * scale);
        int height = (int)Math.Round(size.Height * scale);
        return new Rectangle(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);
    }

    private static void DrawClock(Graphics graphics, Rectangle area, DateTime clock)
    {
        int size = Math.Min(area.Width, area.Height);
        int middle = area.Y + area.Height / 2;
        int timeHeight = (int)(size * 0.25);
        int dateHeight = (int)(size * 0.065);
        var timeArea = new Rectangle(area.X, middle - timeHeight * 2 / 3, area.Width, timeHeight);
        var dateArea = new Rectangle(area.X, timeArea.Bottom, area.Width, dateHeight);
        var alignment = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;

        using (var timeFont = new Font("Segoe UI Light", Math.Max(1f, size * 0.19f), FontStyle.Regular, GraphicsUnit.Pixel))
        using (var dateFont = new Font("Microsoft YaHei UI", Math.Max(1f, size * 0.031f), FontStyle.Regular, GraphicsUnit.Pixel))
        {
            TextRenderer.DrawText(graphics, clock.ToString("HH:mm", Chinese), timeFont, timeArea, Color.FromArgb(228, 235, 241), alignment);
            TextRenderer.DrawText(graphics, clock.ToString("M月d日  dddd", Chinese), dateFont, dateArea, Color.FromArgb(159, 180, 194), alignment);
        }
    }

    public void Dispose()
    {
        if (image != null)
            image.Dispose();
    }
}
