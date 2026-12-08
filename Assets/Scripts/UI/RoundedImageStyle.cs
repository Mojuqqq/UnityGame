using UnityEngine;

/// <summary>Reusable visual preset for RoundedImage. Does not store layout or loading progress.</summary>
[CreateAssetMenu(menuName = "TwistIQ/UI/Rounded Image Style", fileName = "RoundedImageStyle")]
public sealed class RoundedImageStyle : ScriptableObject
{
    public RoundedImage.Appearance appearance = new RoundedImage.Appearance();

    [Header("Text Style")]
    [Tooltip("Apply Text Color to the RoundedImage's Linked Texts when this style is applied.")]
    public bool overrideTextColor = false;
    public Color textColor = Color.white;

    /// <summary>Apply assigned presets to all RoundedImages in currently loaded scenes.
    /// Call again after loading a new scene. Recolors explicitly linked texts when enabled.
    /// Does not recolor unrelated text, icons or backgrounds.</summary>
    public static void ApplyThemeToLoadedImages(bool light)
    {
        foreach (RoundedImage image in Object.FindObjectsByType<RoundedImage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            image.ApplyTheme(light);
    }
}
