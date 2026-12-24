using UnityEngine;

/// <summary>Semantic colors used by UI whose state is controlled by gameplay code.
/// Authored static Graphics use ThemeGraphic; rounded shapes use their paired styles.</summary>
public static class ThemeColors
{
    public static bool Light => GameSettings.LightTheme;
    public static Color Ink => new Color32(53, 64, 75, 255);
    public static Color Secondary => Light ? (Color)new Color32(88, 105, 118, 255) : (Color)new Color32(167, 190, 200, 255);
    public static Color IconTint => Light ? (Color)new Color32(118, 139, 151, 255) : Color.white;
    public static Color LightTealInk => new Color32(15, 105, 95, 255);
    public static Color Pick(Color dark, Color light) => Light ? light : dark;
}
