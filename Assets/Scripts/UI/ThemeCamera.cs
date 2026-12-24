using UnityEngine;

[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public sealed class ThemeCamera : MonoBehaviour
{
    [SerializeField] private Camera target;
    [SerializeField] private Color darkColor = new Color32(21, 29, 39, 255);
    [SerializeField] private Color lightColor = new Color32(246, 239, 231, 255);

    private void OnEnable()
    {
        if (target == null) target = GetComponent<Camera>();
        GameSettings.ThemeChanged += Refresh;
        Refresh();
    }

    private void OnDisable() => GameSettings.ThemeChanged -= Refresh;
    private void Refresh()
    {
        if (target != null) target.backgroundColor = GameSettings.LightTheme ? lightColor : darkColor;
    }
}
