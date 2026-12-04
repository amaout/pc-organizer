using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace PcOrganizer.App.Helpers;

/// <summary>
/// Thème « Aurora » : une couleur par module, appliquée aux boutons, interrupteurs, cases,
/// barres de progression, lignes, bordures et même au contour de la fenêtre (Windows 11).
/// Les pinceaux sont partagés : changer leur couleur met à jour toute l'interface instantanément.
/// </summary>
public static class ModuleTheme
{
    // Couleur en thème clair (assez foncée pour du texte blanc) / thème sombre (assez claire pour du texte noir)
    private static readonly Dictionary<string, (string Light, string Dark, string Glyph)> Palette = new()
    {
        ["home"] = ("#2563EB", "#7C9CFF", ""),
        ["sort"] = ("#0369A1", "#38BDF8", ""),
        ["duplicates"] = ("#7C3AED", "#A78BFA", ""),
        ["disk"] = ("#0F766E", "#2DD4BF", ""),
        ["clean"] = ("#B45309", "#FBBF24", ""),
        ["startup"] = ("#BE185D", "#F472B6", ""),
        ["journal"] = ("#475569", "#94A3B8", ""),
        ["settings"] = ("#475569", "#94A3B8", ""),
    };

    public static readonly string[] Intensities = { "Discrètes", "Marquées", "Fortes" };

    public static SolidColorBrush Accent { get; private set; } = new();
    public static SolidColorBrush AccentHover { get; } = new();
    public static SolidColorBrush AccentPressed { get; } = new();
    public static SolidColorBrush OnAccent { get; private set; } = new();
    public static SolidColorBrush Tint { get; private set; } = new();
    public static SolidColorBrush Line { get; private set; } = new();
    public static SolidColorBrush SoftLine { get; private set; } = new();

    public static string CurrentModule { get; private set; } = "home";
    public static event EventHandler? Changed;

    private static bool _dark;
    private static string _intensity = "Marquées";
    private static IntPtr _hwnd;

    /// <summary>À appeler une fois, juste après le chargement de App.xaml.</summary>
    public static void Install(ResourceDictionary res)
    {
        Accent = (SolidColorBrush)res["ModuleBrush"];
        Tint = (SolidColorBrush)res["ModuleTintBrush"];
        Line = (SolidColorBrush)res["ModuleLineBrush"];
        SoftLine = (SolidColorBrush)res["ModuleSoftLineBrush"];
        OnAccent = (SolidColorBrush)res["ModuleOnAccentBrush"];

        // « Lightweight styling » : on remplace les pinceaux d'accent des contrôles standard.
        var overrides = new Dictionary<string, Brush>
        {
            ["AccentButtonBackground"] = Accent,
            ["AccentButtonBackgroundPointerOver"] = AccentHover,
            ["AccentButtonBackgroundPressed"] = AccentPressed,
            ["AccentButtonForeground"] = OnAccent,
            ["AccentButtonForegroundPointerOver"] = OnAccent,
            ["AccentButtonForegroundPressed"] = OnAccent,
            ["AccentButtonBorderBrush"] = Accent,
            ["AccentButtonBorderBrushPointerOver"] = AccentHover,
            ["AccentButtonBorderBrushPressed"] = AccentPressed,
            ["ToggleSwitchFillOn"] = Accent,
            ["ToggleSwitchFillOnPointerOver"] = AccentHover,
            ["ToggleSwitchFillOnPressed"] = AccentPressed,
            ["ToggleSwitchStrokeOn"] = Accent,
            ["ToggleSwitchStrokeOnPointerOver"] = AccentHover,
            ["ToggleSwitchStrokeOnPressed"] = AccentPressed,
            ["ToggleSwitchKnobFillOn"] = OnAccent,
            ["ToggleSwitchKnobFillOnPointerOver"] = OnAccent,
            ["ToggleSwitchKnobFillOnPressed"] = OnAccent,
            ["CheckBoxCheckBackgroundFillChecked"] = Accent,
            ["CheckBoxCheckBackgroundFillCheckedPointerOver"] = AccentHover,
            ["CheckBoxCheckBackgroundFillCheckedPressed"] = AccentPressed,
            ["CheckBoxCheckBackgroundStrokeChecked"] = Accent,
            ["CheckBoxCheckBackgroundStrokeCheckedPointerOver"] = AccentHover,
            ["CheckBoxCheckBackgroundStrokeCheckedPressed"] = AccentPressed,
            ["CheckBoxCheckGlyphForegroundChecked"] = OnAccent,
            ["CheckBoxCheckGlyphForegroundCheckedPointerOver"] = OnAccent,
            ["CheckBoxCheckGlyphForegroundCheckedPressed"] = OnAccent,
            ["ProgressBarForeground"] = Accent,
            ["NavigationViewSelectionIndicatorForeground"] = Accent,
            ["NavigationViewContentGridBorderBrush"] = Line,
            ["AccentTextFillColorPrimaryBrush"] = Accent,
            ["HyperlinkButtonForeground"] = Accent,
        };

        foreach (var dict in res.ThemeDictionaries.Values.OfType<ResourceDictionary>().Append(res))
            foreach (var (key, brush) in overrides)
                dict[key] = brush;
    }

    public static void AttachWindow(IntPtr hwnd) => _hwnd = hwnd;

    public static string Glyph(string module) => Palette.TryGetValue(module, out var p) ? p.Glyph : "";

    public static Color ColorFor(string module, bool dark)
    {
        var p = Palette.TryGetValue(module, out var v) ? v : Palette["home"];
        return Parse(dark ? p.Dark : p.Light);
    }

    public static void SetIntensity(string intensity)
    {
        _intensity = Intensities.Contains(intensity) ? intensity : "Marquées";
        Apply();
    }

    public static void SetDark(bool dark)
    {
        _dark = dark;
        Apply();
    }

    public static void SetModule(string module)
    {
        CurrentModule = module;
        Apply();
    }

    private static void Apply()
    {
        var c = ColorFor(CurrentModule, _dark);
        byte line = _intensity switch { "Discrètes" => 0x40, "Fortes" => 0xFF, _ => 0x8C };

        Accent.Color = c;
        AccentHover.Color = WithAlpha(c, 0xE0);
        AccentPressed.Color = WithAlpha(c, 0xC0);
        OnAccent.Color = _dark ? Color.FromArgb(255, 0x0B, 0x10, 0x20) : Color.FromArgb(255, 255, 255, 255);
        Tint.Color = WithAlpha(c, (byte)(_dark ? 0x2E : 0x1F));
        Line.Color = WithAlpha(c, line);
        SoftLine.Color = WithAlpha(c, (byte)(line / 2));

        SetWindowBorder(c);
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    private static Color Parse(string hex)
    {
        uint v = Convert.ToUInt32(hex.TrimStart('#'), 16);
        return Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    // ---- Contour de la fenêtre aux couleurs du module (Windows 11 uniquement) ----
    private const int DWMWA_BORDER_COLOR = 34;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint value, int size);

    private static void SetWindowBorder(Color c)
    {
        if (_hwnd == IntPtr.Zero) return;
        try
        {
            uint colorref = (uint)(c.R | (c.G << 8) | (c.B << 16));
            DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, ref colorref, sizeof(uint));
        }
        catch { /* Windows 10 : pas de couleur de bordure, sans conséquence */ }
    }
}
