using System.Windows;
using System.Windows.Media;

namespace SonaBar.App;

/// <summary>
/// The complete colour system of the application. Every surface, text and status colour is
/// defined here once; the styles only refer to these keys. The cyan and deep-blue brand colors
/// are sampled from the SonaBar mascot and remain restrained across both themes.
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
    // Product-facing tokens map to the detailed palette below so the brand remains coherent
    // without introducing a second color source.
    public string PrimaryColor => Accent;
    public string SecondaryColor => IsDark ? "#168CC8" : "#087EB8";
    public string AccentColor => AccentHover;
    public string BackgroundColor => AppBackground;
    public string SurfaceColor => Surface;
    public string BorderColor => Border;
    public string TextColor => TextPrimary;
    public string MutedTextColor => Muted;
    public string SuccessColor => Success;
    public string ErrorColor => Error;

    /// <summary>The dark theme. Deep blue-graphite surfaces with a calm cyan accent.</summary>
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
        Accent: "#19C8D2",
        AccentHover: "#49D9DF",
        AccentPressed: "#10AAB8",
        AccentInk: "#08212C",
        AccentSoft: "#18343B",
        Action: "#19C8D2",
        ActionHover: "#49D9DF",
        ActionInk: "#08212C",
        Success: "#46C48C",
        Danger: "#FF7B7B",
        Error: "#FF7B7B",
        Warning: "#E8B341",
        OverlaySurface: "#252528",
        OverlayInk: "#F4F4F5",
        OverlayAccent: "#19C8D2",
        OverlayError: "#FF7B7B");

    /// <summary>
    /// The light theme uses cool, near-white blue surfaces and the same mascot-derived cyan.
    /// </summary>
    public static Palette Light { get; } = new(
        AppBackground: "#F2F8FB",
        WindowBackground: "#F2F8FB",
        Surface: "#FFFFFF",
        SurfaceElevated: "#FFFFFF",
        BackgroundElevated: "#FFFFFF",
        Card: "#F7FBFD",
        Sidebar: "#F2F8FB",
        SurfaceHover: "#E7F2F7",
        Hover: "#E7F2F7",
        SurfacePressed: "#D8EAF2",
        SurfaceSelected: "#E8F7F9",
        Border: "#D8E6EC",
        Line: "#D8E6EC",
        BorderStrong: "#A9C1CD",
        TextPrimary: "#142A38",
        Ink: "#142A38",
        TextSecondary: "#526B79",
        Muted: "#526B79",
        TextTertiary: "#718895",
        Accent: "#087FAD",
        AccentHover: "#0799BA",
        AccentPressed: "#086A91",
        AccentInk: "#FFFFFF",
        AccentSoft: "#DFF4F7",
        Action: "#087FAD",
        ActionHover: "#0799BA",
        ActionInk: "#FFFFFF",
        Success: "#16845B",
        Danger: "#FF3B30",
        Error: "#FF3B30",
        Warning: "#FF9500",
        OverlaySurface: "#F7F7F7",
        OverlayInk: "#202020",
        OverlayAccent: "#087FAD",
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
        ("OverlaySurface", OverlaySurface), ("OverlayInk", OverlayInk), ("OverlayAccent", OverlayAccent), ("OverlayError", OverlayError),
        ("PrimaryColor", PrimaryColor), ("SecondaryColor", SecondaryColor), ("AccentColor", AccentColor),
        ("BackgroundColor", BackgroundColor), ("SurfaceColor", SurfaceColor), ("BorderColor", BorderColor),
        ("TextColor", TextColor), ("MutedTextColor", MutedTextColor), ("SuccessColor", SuccessColor), ("ErrorColor", ErrorColor)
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
