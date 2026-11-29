namespace GostCheck.App;

/// <summary>
/// Корпоративная палитра и шрифты ПАО «Банк ПСБ» (по прототипу ТЗ ред. 1.3).
/// Шрифты создаются один раз и живут до завершения процесса.
/// </summary>
internal static class Theme
{
    public static readonly Color Indigo = FromHex("#1A2B6D");
    public static readonly Color IndigoDark = FromHex("#121E4E");
    public static readonly Color IndigoLight = FromHex("#273E99");
    public static readonly Color Orange = FromHex("#F26522");
    public static readonly Color OrangeHover = FromHex("#D95416");
    public static readonly Color WindowBackground = FromHex("#F5F7FA");
    public static readonly Color CardBackground = Color.White;
    public static readonly Color Border = FromHex("#D5DCE6");
    public static readonly Color TextMain = FromHex("#1C2434");
    public static readonly Color TextMuted = FromHex("#5A657D");
    public static readonly Color LedGray = FromHex("#9AA5B4");
    public static readonly Color LedYellow = FromHex("#F5B800");
    public static readonly Color LedYellowPale = FromHex("#FDE68A");
    public static readonly Color LedGreen = FromHex("#16A34A");
    public static readonly Color LedRed = FromHex("#DC2626");
    public static readonly Color FooterBackground = FromHex("#EAEFF7");
    public static readonly Color OutlineBorder = FromHex("#B8C4D4");
    public static readonly Color HighlightBackground = FromHex("#F8FAFC");
    public static readonly Color ButtonBarBackground = FromHex("#F1F5F9");
    public static readonly Color TitleButtonFore = FromHex("#CBD5E1");

    public const string FamilyName = "Segoe UI";

    public static readonly Font Title = CreateFont(9.75f, FontStyle.Bold);
    public static readonly Font Tab = CreateFont(9.75f, FontStyle.Bold);
    public static readonly Font Body = CreateFont(9f);
    public static readonly Font BodyBold = CreateFont(9f, FontStyle.Bold);
    public static readonly Font Small = CreateFont(8.25f);
    public static readonly Font SmallBold = CreateFont(8.25f, FontStyle.Bold);
    public static readonly Font Button = CreateFont(9f, FontStyle.Bold);
    public static readonly Font SectionHeader = CreateFont(10f, FontStyle.Bold);
    public static readonly Font Logo = CreateFont(6.5f, FontStyle.Bold);
    public static readonly Font Mono = CreateMonoFont(9f);

    private static Font CreateFont(float size, FontStyle style = FontStyle.Regular)
    {
        // Если Segoe UI недоступен (нештатная сборка Windows), GDI подставит
        // системный шрифт — размеры и стиль сохранятся.
        try
        {
            return new Font(FamilyName, size, style, GraphicsUnit.Point);
        }
        catch (ArgumentException)
        {
            return new Font(SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
        }
    }

    private static Font CreateMonoFont(float size)
    {
        foreach (var name in new[] { "Consolas", "Courier New" })
        {
            try
            {
                return new Font(name, size, FontStyle.Regular, GraphicsUnit.Point);
            }
            catch (ArgumentException)
            {
                // пробуем следующий моноширинный шрифт
            }
        }
        return new Font(FontFamily.GenericMonospace, size, FontStyle.Regular, GraphicsUnit.Point);
    }

    private static Color FromHex(string hex) => ColorTranslator.FromHtml(hex);

    /// <summary>Осветление цвета для отключённого состояния (аналог opacity).</summary>
    public static Color Blend(Color color, Color background, float backgroundShare)
    {
        backgroundShare = Math.Clamp(backgroundShare, 0f, 1f);
        var keep = 1f - backgroundShare;
        return Color.FromArgb(
            (int)(color.R * keep + background.R * backgroundShare),
            (int)(color.G * keep + background.G * backgroundShare),
            (int)(color.B * keep + background.B * backgroundShare));
    }
}
