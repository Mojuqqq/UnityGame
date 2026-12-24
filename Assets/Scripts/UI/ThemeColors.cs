using UnityEngine;

/// <summary>Semantic colors used by UI whose state is controlled by gameplay code.
/// Authored static Graphics use ThemeGraphic; rounded shapes use their paired styles.</summary>
public static class ThemeColors
{
    public static bool Light => GameSettings.LightTheme;
    public static Color Ink => new Color32(76, 61, 73, 255);
    public static Color Secondary => Light ? (Color)new Color32(121, 106, 101, 255) : (Color)new Color32(167, 190, 200, 255);
    public static Color SoftIcon => new Color32(141, 127, 115, 255);
    public static Color IconTint => Color.white;
    public static Color LightTealInk => new Color32(52, 91, 76, 255);
    public static Color Pick(Color dark, Color light) => Light ? light : dark;
}
