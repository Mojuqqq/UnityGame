using UnityEngine;
using UnityEngine.UI;
using TMPro;

[AddComponentMenu("UI/Theme Graphic")]
[DisallowMultipleComponent]
public sealed class ThemeGraphic : MonoBehaviour
{
    [SerializeField] private Graphic target;
    [SerializeField] private Color darkColor = Color.white;
    [SerializeField] private Color lightColor = Color.white;
    [SerializeField] private bool preserveAlpha;
    [Header("Optional sprite pair (static icon)")]
    [SerializeField] private Sprite darkSprite;
    [SerializeField] private Sprite lightSprite;
    [Header("Optional static rich-text variant")]
    [SerializeField] private string darkText;
    [SerializeField] private string lightText;

    private void OnEnable()
    {
        if (target == null) target = GetComponent<Graphic>();
        GameSettings.ThemeChanged += Refresh;
        Refresh();
    }

    private void OnDisable() => GameSettings.ThemeChanged -= Refresh;

    public void Refresh() => Apply(GameSettings.LightTheme);

    public void Apply(bool light)
    {
        if (target == null) return;
        Color tint = light ? lightColor : darkColor;
        if (preserveAlpha) tint.a = target.color.a;
        if (target.color != tint) target.color = tint;
        if (target is TMP_Text text)
        {
            string value = light ? lightText : darkText;
            if (!string.IsNullOrEmpty(value) && text.text != value) text.text = value;
        }
        if (target is Image image)
        {
            Sprite sprite = light ? lightSprite : darkSprite;
            if (sprite != null && image.sprite != sprite) image.sprite = sprite;
        }
    }

    private void Reset() => target = GetComponent<Graphic>();
}
