using UnityEngine;

/// <summary>Reusable visual preset for RoundedImage. Does not store layout or loading progress.</summary>
[CreateAssetMenu(menuName = "TwistIQ/UI/Rounded Image Style", fileName = "RoundedImageStyle")]
public sealed class RoundedImageStyle : ScriptableObject
{
    public RoundedImage.Appearance appearance = new RoundedImage.Appearance();

    /// <summary>Apply assigned presets to all RoundedImages in currently loaded scenes.
    /// Call again after loading a new scene. Does not recolor text, icons or backgrounds.</summary>
    public static void ApplyThemeToLoadedImages(bool light)
    {
        foreach (RoundedImage image in Object.FindObjectsByType<RoundedImage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            image.ApplyTheme(light);
    }
}
