using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Visual-only segment. Selection is managed by the Unity ToggleGroup.
// Does not apply a theme or change the game's language.
[DisallowMultipleComponent]
[RequireComponent(typeof(Toggle))]
public sealed class SettingsSegmentVisual : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private Color selectedColor = new Color32(18, 45, 50, 255);
    [SerializeField] private Color unselectedColor = new Color32(245, 242, 233, 255);
    private Toggle toggle;

    private void OnEnable()
    {
        toggle = GetComponent<Toggle>();
        toggle.onValueChanged.AddListener(Refresh);
        GameSettings.ThemeChanged += RefreshTheme;
        Refresh(toggle.isOn);
    }

    private void OnDisable()
    {
        GameSettings.ThemeChanged -= RefreshTheme;
        if (toggle != null) toggle.onValueChanged.RemoveListener(Refresh);
    }

    private void RefreshTheme() { if (toggle != null) Refresh(toggle.isOn); }

    private void Refresh(bool selected)
    {
        if (label != null) label.color = selected ? selectedColor : ThemeColors.Pick(unselectedColor, ThemeColors.Ink);
    }

#if UNITY_EDITOR
    private void Reset() => label = GetComponentInChildren<TMP_Text>(true);
#endif
}
