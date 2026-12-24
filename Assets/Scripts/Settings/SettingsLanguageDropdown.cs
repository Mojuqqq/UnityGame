using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the authored language picker; never creates or replaces UI at runtime.
/// ExecuteAlways keeps the saved hierarchy previewable in the Scene view.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class SettingsLanguageDropdown : MonoBehaviour
{
    [Serializable]
    public sealed class LanguageOption
    {
        public string code;
        public Text label;
        public RoundedImage background;
    }

    [Header("Scene references")]
    [SerializeField] private RectTransform trigger;
    [SerializeField] private Text selectedLabel;
    [SerializeField] private RectTransform overlay;
    [SerializeField] private RectTransform menu;
    [SerializeField] private LanguageOption[] languages = Array.Empty<LanguageOption>();

    [Header("Editor preview only")]
    [SerializeField] private string previewLanguageCode = "ru";

    [Header("Size (Canvas units)")]
    [SerializeField, Min(12)] private int fontSize = 34;
    [SerializeField, Min(0f)] private float horizontalPadding = 18f;
    [SerializeField, Min(0f)] private float verticalPadding = 9f;
    [SerializeField, Min(30f)] private float minimumRowHeight = 64f;
    [SerializeField, Min(0f)] private float menuInset = 7f;
    [SerializeField, Min(0f)] private float rowGap = 3f;
    [SerializeField, Min(0f)] private float gapAboveButton = 8f;

    [Header("Selection colors")]
    [SerializeField] private Color textColor = new Color32(245, 242, 233, 255);
    [SerializeField] private Color selectedText = new Color32(119, 230, 211, 255);
    [SerializeField] private Color itemFill = new Color32(35, 52, 65, 255);
    [SerializeField] private Color selectedFill = new Color32(34, 89, 88, 255);

    private bool layoutDirty = true;
    private float previousAvailableWidth = -1f;

    public bool IsConfigured => trigger != null && selectedLabel != null &&
        overlay != null && menu != null && languages != null && languages.Length > 0;

    // Kept for compatibility with SettingsPopupController. No runtime building.
    public static SettingsLanguageDropdown Ensure(GameObject popupRoot)
    {
        if (popupRoot == null) return null;
        return popupRoot.GetComponentInChildren<SettingsLanguageDropdown>(true);
    }

    private void OnEnable()
    {
        layoutDirty = true;
        if (Application.isPlaying)
        {
            GameSettings.LanguageChanged += RefreshSelection;
            GameSettings.ThemeChanged += RefreshSelection;
            Close();
        }
        RefreshSelection();
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshSelection;
        GameSettings.ThemeChanged -= RefreshSelection;
        if (Application.isPlaying) Close();
    }

    private void OnValidate() => layoutDirty = true;

    private void OnRectTransformDimensionsChange() => layoutDirty = true;

    private void LateUpdate()
    {
        if (!IsConfigured) return;
        float availableWidth = ((RectTransform)transform).rect.width;
        if (layoutDirty || Mathf.Abs(availableWidth - previousAvailableWidth) > .25f)
        {
            layoutDirty = false;
            previousAvailableWidth = availableWidth;
            RecalculateLayout();
            RefreshSelection();
        }

        if (overlay.gameObject.activeSelf) PositionMenu();
    }

    // Persistent Button.onClick event on LanguageButton.
    public void ToggleMenu()
    {
        if (!Application.isPlaying || !IsConfigured) return;
        if (overlay.gameObject.activeSelf)
        {
            Close();
            return;
        }
        Canvas.ForceUpdateCanvases();
        RecalculateLayout();
        RefreshSelection();
        overlay.gameObject.SetActive(true);
        PositionMenu();
    }

    // Persistent Button.onClick event with this row's language code.
    public void SelectLanguage(string code)
    {
        if (!Application.isPlaying || !IsConfigured) return;
        foreach (LanguageOption option in languages)
        {
            if (option == null || option.label == null || option.code != code) continue;
            GameSettings.SetLanguageCode(option.code);
            RefreshSelection();
            Close();
            return;
        }
    }

    public void Close()
    {
        if (overlay != null && overlay.gameObject.activeSelf)
            overlay.gameObject.SetActive(false);
    }

    private void RefreshSelection()
    {
        if (!IsConfigured) return;
        string code = Application.isPlaying ? GameSettings.LanguageCode : previewLanguageCode;
        LanguageOption selected = null;
        foreach (LanguageOption option in languages)
        {
            if (option == null || option.label == null) continue;
            if (selected == null) selected = option;
            if (option.code == code) { selected = option; break; }
        }
        if (selected == null) return;

        // Use the actual scene-authored label (no separately stored names).
        if (selectedLabel.font != selected.label.font) selectedLabel.font = selected.label.font;
        if (selectedLabel.fontStyle != selected.label.fontStyle) selectedLabel.fontStyle = selected.label.fontStyle;
        if (selectedLabel.text != selected.label.text) selectedLabel.text = selected.label.text;
        bool light = Application.isPlaying && GameSettings.LightTheme;
        Color normalText = light ? ThemeColors.Ink : textColor;
        Color activeText = light ? ThemeColors.LightTealInk : selectedText;
        Color normalFill = light ? (Color)new Color32(252, 244, 237, 255) : itemFill;
        Color activeFill = light ? (Color)new Color32(221, 238, 225, 255) : selectedFill;
        if (selectedLabel.color != normalText) selectedLabel.color = normalText;
        foreach (LanguageOption option in languages)
        {
            if (option == null || option.label == null) continue;
            bool active = option == selected;
            Color color = active ? activeText : normalText;
            if (option.label.color != color) option.label.color = color;
            Color fill = active ? activeFill : normalFill;
            if (option.background != null && option.background.FillColor != fill)
                option.background.FillColor = fill;
        }
    }

    // This is ordinary layout, not UI creation. The same calculation runs
    // in the editor and in the player, including on narrow aspect ratios.
    public void RecalculateLayout()
    {
        if (!IsConfigured) return;
        float maxTextWidth = 0f;
        float maxTextHeight = 0f;
        int rowCount = 0;
        foreach (LanguageOption option in languages)
        {
            if (option == null || option.label == null || option.background == null) continue;
            Text label = option.label;
            if (label.font != null)
            {
                // Measure at the design font size, independent of the currently fitted size.
                TextGenerationSettings settings = label.GetGenerationSettings(Vector2.zero);
                settings.fontSize = fontSize;
                settings.resizeTextForBestFit = false;
                settings.scaleFactor = 1f;
                settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                maxTextWidth = Mathf.Max(maxTextWidth, label.cachedTextGeneratorForLayout.GetPreferredWidth(label.text, settings));
                maxTextHeight = Mathf.Max(maxTextHeight, label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings));
            }
            rowCount++;
        }
        if (rowCount == 0) return;
        float padding = 2f * (horizontalPadding + menuInset);
        float naturalWidth = Mathf.Ceil(maxTextWidth + padding);
        float available = ((RectTransform)transform).rect.width;
        float width = available > 1f ? Mathf.Min(naturalWidth, available) : naturalWidth;
        float rowHeight = Mathf.Ceil(Mathf.Max(minimumRowHeight, maxTextHeight + 2f * verticalPadding));
        float totalHeight = 2f * menuInset + rowCount * rowHeight + (rowCount - 1) * rowGap;
        int fittedFont = Mathf.Max(1, Mathf.FloorToInt(fontSize * Mathf.Clamp01(
            Mathf.Max(1f, width - padding) / Mathf.Max(1f, naturalWidth - padding))));
        SetSize(trigger, new Vector2(width, rowHeight));
        SetSize(menu, new Vector2(width, totalHeight));
        SetInsets(selectedLabel.rectTransform, horizontalPadding + menuInset, verticalPadding);
        if (selectedLabel.fontSize != fittedFont) selectedLabel.fontSize = fittedFont;
        int index = 0;
        foreach (LanguageOption option in languages)
        {
            if (option == null || option.label == null || option.background == null) continue;
            RectTransform row = option.background.rectTransform;
            SetSize(row, new Vector2(Mathf.Max(1f, width - 2f * menuInset), rowHeight));
            Vector2 pos = new Vector2(-menuInset, -menuInset - index * (rowHeight + rowGap));
            if (row.anchoredPosition != pos) row.anchoredPosition = pos;
            SetInsets(option.label.rectTransform, horizontalPadding, verticalPadding);
            if (option.label.fontSize != fittedFont) option.label.fontSize = fittedFont;
            index++;
        }
        PositionMenu();
    }

    private static void SetSize(RectTransform rect, Vector2 size)
    {
        if (rect.sizeDelta != size) rect.sizeDelta = size;
    }

    private static void SetInsets(RectTransform rect, float x, float y)
    {
        Vector2 min = new Vector2(x, y), max = new Vector2(-x, -y);
        if (rect.offsetMin != min) rect.offsetMin = min;
        if (rect.offsetMax != max) rect.offsetMax = max;
    }

    private void PositionMenu()
    {
        if (!IsConfigured) return;
        Vector3 worldTopRight = trigger.TransformPoint(new Vector3(
            trigger.rect.xMax, trigger.rect.yMax + gapAboveButton, 0f));
        Vector3 x = overlay.InverseTransformVector(trigger.TransformVector(Vector3.right));
        Vector3 y = overlay.InverseTransformVector(trigger.TransformVector(Vector3.up));
        Vector3 scale = new Vector3(x.magnitude, y.magnitude, 1f);
        Vector3 position = overlay.InverseTransformPoint(worldTopRight);
        if (menu.localScale != scale) menu.localScale = scale;
        if (menu.localPosition != position) menu.localPosition = position;
    }

#if UNITY_EDITOR
    // Used only by the explicit editor migration command.
    public void ConfigureInEditor(RectTransform triggerRect, Text selectedTextLabel,
        RectTransform overlayRect, RectTransform menuRect, LanguageOption[] options)
    {
        trigger = triggerRect;
        selectedLabel = selectedTextLabel;
        overlay = overlayRect;
        menu = menuRect;
        languages = options;
        previewLanguageCode = "ru";
        layoutDirty = true;
        RecalculateLayout();
        RefreshSelection();
        Close();
    }
#endif
}
