using System.Windows;
using System.Windows.Media;

namespace SonaBar.App;

/// <summary>
/// The complete colour system of the application. Every surface, text and status colour is
/// defined here once; the styles only refer to these keys. Dark anthracite surfaces with a
/// restrained teal accent are the default, a light variant is available for bright rooms.
/// </summary>
public sealed record Palette(
    string AppBackground,
    string WindowBackground,
    string Surface,
    string SurfaceElevated,
    string BackgroundElevated,
    string Card,
    string Sidebar,
    string SurfaceHover,
    string Hover,
    string SurfacePressed,
    string SurfaceSelected,
    string Border,
    string Line,
    string BorderStrong,
    string TextPrimary,
    string Ink,
    string TextSecondary,
    string Muted,
    string TextTertiary,
    string Accent,
    string AccentHover,
    string AccentPressed,
    string AccentInk,
    string AccentSoft,
    string Action,
    string ActionHover,
    string ActionInk,
    string Success,
    string Danger,
    string Error,
    string Warning,
    string OverlaySurface,
    string OverlayInk,
    string OverlayAccent,
    string OverlayError)
{
    /// <summary>The dark theme. Neutral graphite with a single restrained teal accent.</summary>
    public static Palette Dark { get; } = new(
        AppBackground: "#141416",
        WindowBackground: "#141416",
        Surface: "#1C1C1F",
        SurfaceElevated: "#252528",
        BackgroundElevated: "#252528",
        Card: "#252528",
        Sidebar: "#141416",
        SurfaceHover: "#2C2C30",
        Hover: "#2C2C30",
        SurfacePressed: "#303035",
        SurfaceSelected: "#303035",
        Border: "#303035",
        Line: "#303035",
        BorderStrong: "#52525B",
        TextPrimary: "#F4F4F5",
        Ink: "#F4F4F5",
        TextSecondary: "#A1A1AA",
        Muted: "#A1A1AA",
        TextTertiary: "#85858D",
        Accent: "#73B9B0",
        AccentHover: "#8AC8C0",
        AccentPressed: "#5C9F96",
        AccentInk: "#141416",
        AccentSoft: "#263437",
        Action: "#73B9B0",
        ActionHover: "#8AC8C0",
        ActionInk: "#141416",
        Success: "#46C48C",
        Danger: "#FF7B7B",
        Error: "#FF7B7B",
        Warning: "#E8B341",
        OverlaySurface: "#252528",
        OverlayInk: "#F4F4F5",
        OverlayAccent: "#73B9B0",
        OverlayError: "#FF7B7B");

    /// <summary>
    /// The light theme follows a restrained, compact dictation-bar palette: warm neutral
    /// window surfaces, white cards, a saturated blue for the record control and a clear
    /// green for positive actions and checked boxes.
    /// </summary>
    public static Palette Light { get; } = new(
        AppBackground: "#F1F0EB",
        WindowBackground: "#F1F0EB",
        Surface: "#FAFAF8",
        SurfaceElevated: "#FAFAF8",
        BackgroundElevated: "#FAFAF8",
        Card: "#F0EFE9",
        Sidebar: "#F1F0EB",
        SurfaceHover: "#E5E5E5",
        Hover: "#E5E5E5",
        SurfacePressed: "#DCDCDC",
        SurfaceSelected: "#FAFAF8",
        Border: "#E5E3DB",
        Line: "#E5E3DB",
        BorderStrong: "#C6C6C6",
        TextPrimary: "#202020",
        Ink: "#202020",
        TextSecondary: "#666666",
        Muted: "#666666",
        TextTertiary: "#8E8E93",
        Accent: "#287B76",
        AccentHover: "#338C85",
        AccentPressed: "#20645F",
        AccentInk: "#FAFAF8",
        AccentSoft: "#E3EEEA",
        Action: "#287B76",
        ActionHover: "#338C85",
        ActionInk: "#FAFAF8",
        Success: "#287B76",
        Danger: "#FF3B30",
        Error: "#FF3B30",
        Warning: "#FF9500",
        OverlaySurface: "#F7F7F7",
        OverlayInk: "#202020",
        OverlayAccent: "#287B76",
        OverlayError: "#FF3B30");

    /// <summary>Every key with its value, so the application resources can be filled in one pass.</summary>
    public IEnumerable<(string Key, string Value)> Entries => new (string, string)[]
    {
        ("AppBackground", AppBackground), ("WindowBackground", WindowBackground),
        ("Surface", Surface), ("Background", Surface), ("SurfaceElevated", SurfaceElevated), ("BackgroundElevated", BackgroundElevated),
        ("Card", Card), ("Sidebar", Sidebar),
        ("SurfaceHover", SurfaceHover), ("Hover", Hover), ("SurfacePressed", SurfacePressed), ("SurfaceSelected", SurfaceSelected),
        ("Border", Border), ("Line", Line), ("BorderStrong", BorderStrong),
        ("TextPrimary", TextPrimary), ("Ink", Ink), ("TextSecondary", TextSecondary), ("Muted", Muted), ("TextTertiary", TextTertiary),
        ("Accent", Accent), ("AccentHover", AccentHover), ("AccentPressed", AccentPressed), ("AccentInk", AccentInk), ("AccentSoft", AccentSoft),
        ("Action", Action), ("ActionHover", ActionHover), ("ActionInk", ActionInk),
        ("Success", Success), ("Danger", Danger), ("Error", Error), ("Warning", Warning),
        ("OverlaySurface", OverlaySurface), ("OverlayInk", OverlayInk), ("OverlayAccent", OverlayAccent), ("OverlayError", OverlayError)
    };

    /// <summary>True when the theme is the dark one, used for the native title bar.</summary>
    public bool IsDark => ReferenceEquals(this, Dark) || TextPrimary == Dark.TextPrimary;

    /// <summary>Converts a colour into the value the window manager expects (0x00BBGGRR).</summary>
    public static int ToWindowColour(string hex)
    {
        var colour = (Color)ColorConverter.ConvertFromString(hex);
        return colour.B | (colour.G << 8) | (colour.R << 16);
    }
}

/// <summary>Applies a <see cref="Palette"/> to the running application.</summary>
public static class PaletteService
{
    /// <summary>Resolves the palette for a theme choice and writes it into the application resources.</summary>
    public static Palette Apply(string choice)
    {
        var dark = choice switch
        {
            "Dark" => true,
            "Light" => false,
            _ => SystemParameters.HighContrast || IsWindowsDark()
        };
        var palette = dark ? Palette.Dark : Palette.Light;
        var resources = Application.Current.Resources;
        foreach (var (key, value) in palette.Entries)
            resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        return palette;
    }

    /// <summary>Reads the personalization setting of Windows to follow the system theme.</summary>
    public static bool IsWindowsDark()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme", 1) is int value && value == 0;
        }
        catch (Exception) { return false; }
    }
}
