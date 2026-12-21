using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Compatibility with saved scenes that still have the two theme toggles and
// point their percentage fields at the static row titles.
internal static class SettingsPopupLayout
{
    public static void EnsureVolumeRow(Slider slider, ref TMP_Text title, ref TMP_Text value, string fallbackTitle)
    {
        if (slider == null || slider.transform.parent == null) return;
        Transform row = slider.transform.parent;
        if (title == null)
        {
            Transform existing = row.Find("Label");
            if (existing != null) title = existing.GetComponent<TMP_Text>();
            if (title == null && value != null && value.gameObject.name == "Label") title = value;
        }
        if (title == null) return;

        // Recover even a legacy scene saved with a percentage in the title.
        if (string.IsNullOrWhiteSpace(title.text) ||
            title.text.TrimEnd().EndsWith("%", StringComparison.Ordinal))
            title.text = fallbackTitle;

        if (value != null && value != title && value.gameObject.name != "Label") return;
        Transform existingValue = row.Find("ValueText");
        if (existingValue != null) value = existingValue.GetComponent<TMP_Text>();
        if (value != null && value != title && value.gameObject.name != "Label") return;

        value = UnityEngine.Object.Instantiate(title, row, false);
        value.gameObject.name = "ValueText";
        value.raycastTarget = false;
        title.raycastTarget = false;

        RectTransform titleRect = title.rectTransform;
        titleRect.sizeDelta = new Vector2(titleRect.sizeDelta.x, 48f);
        titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, 22f);
        title.enableAutoSizing = true;
        title.fontSizeMin = 20f;
        title.fontSizeMax = 37f;
        title.textWrappingMode = TextWrappingModes.NoWrap;

        RectTransform valueRect = value.rectTransform;
        valueRect.sizeDelta = new Vector2(valueRect.sizeDelta.x, 34f);
        valueRect.anchoredPosition = new Vector2(valueRect.anchoredPosition.x, -23f);
        value.enableAutoSizing = true;
        value.fontSizeMin = 20f;
        value.fontSizeMax = 26f;
        value.fontStyle = FontStyles.Normal;
        value.textWrappingMode = TextWrappingModes.NoWrap;
        value.color = new Color32(167, 190, 200, 255);
        value.text = "100%";
        value.gameObject.SetActive(true);
    }

    public static void EnsureThemeSelector(GameObject popup)
    {
        if (popup == null) return;
        Transform selector = FindNamed(popup.transform, "ThemeSelector");
        if (selector == null) return;

        ThemeRadioSlider control = selector.GetComponent<ThemeRadioSlider>();
        if (control != null && control.IsConfigured) return;

        // If the new hierarchy exists but references were lost, reconnect it.
        TMP_Text dark = ChildComponent<TMP_Text>(selector, "DarkLabel");
        TMP_Text light = ChildComponent<TMP_Text>(selector, "LightLabel");
        RectTransform track = ChildComponent<RectTransform>(selector, "Track");
        RectTransform thumb = track != null ? ChildComponent<RectTransform>(track, "Thumb") : null;
        if (dark != null && light != null && track != null && thumb != null)
        {
            EnsureHitArea(selector);
            control = control != null ? control : selector.gameObject.AddComponent<ThemeRadioSlider>();
            control.Configure(track, thumb, dark, light);
            return;
        }

        // Legacy hierarchy. Make the conversion once at runtime if Menu.unity
        // was not replaced. No mutation to other settings or popup objects.
        TMP_Text template = selector.parent != null ? ChildComponent<TMP_Text>(selector.parent, "Label") : null;
        if (template == null) return;

        HorizontalLayoutGroup layout = selector.GetComponent<HorizontalLayoutGroup>();
        if (layout != null) layout.enabled = false;
        ToggleGroup toggles = selector.GetComponent<ToggleGroup>();
        if (toggles != null) toggles.enabled = false;
        foreach (string name in new[] { "DarkToggle", "LightToggle" })
        {
            Transform old = selector.Find(name);
            if (old != null) old.gameObject.SetActive(false);
        }
        Graphic previousBackground = selector.GetComponent<Graphic>();
        if (previousBackground != null) previousBackground.enabled = false;

        RectTransform selectorRect = selector as RectTransform;
        if (selectorRect != null)
            SetRect(selectorRect, new Vector2(.39f, .5f), new Vector2(1f, .5f),
                new Vector2(-24f, 88f), new Vector2(-12f, 0f));
        RectTransform titleRect = template.rectTransform;
        titleRect.anchorMax = new Vector2(.39f, titleRect.anchorMax.y);
        template.enableAutoSizing = true;
        template.fontSizeMin = 22f;
        template.fontSizeMax = 37f;
        template.textWrappingMode = TextWrappingModes.NoWrap;

        EnsureHitArea(selector);
        if (dark == null) dark = NewThemeLabel(template, selector, "DarkLabel", "ТЁМНАЯ");
        if (light == null) light = NewThemeLabel(template, selector, "LightLabel", "СВЕТЛАЯ");
        SetRect(dark.rectTransform, Vector2.zero, new Vector2(.345f, 1f), new Vector2(-4f, 0f), Vector2.zero);
        SetRect(light.rectTransform, new Vector2(.655f, 0f), Vector2.one, new Vector2(-4f, 0f), Vector2.zero);

        if (track == null)
        {
            RoundedImage image = NewRoundedImage("Track", selector, new Color32(47, 116, 119, 255),
                new Color32(32, 80, 88, 255), new Color32(77, 147, 150, 255), 27f, 2f);
            track = image.rectTransform;
        }
        SetRect(track, new Vector2(.345f, .5f), new Vector2(.655f, .5f), new Vector2(-4f, 54f), Vector2.zero);

        if (thumb == null)
        {
            RoundedImage image = NewRoundedImage("Thumb", track, new Color32(255, 252, 240, 255),
                new Color32(216, 229, 223, 255), Color.white, 22f, 1.2f);
            thumb = image.rectTransform;
        }
        SetRect(thumb, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(44f, 44f), Vector2.zero);

        control = control != null ? control : selector.gameObject.AddComponent<ThemeRadioSlider>();
        control.Configure(track, thumb, dark, light);
    }

    private static void EnsureHitArea(Transform selector)
    {
        // A dedicated transparent Image remains raycastable across the whole
        // selector, including the two labels. The pointer event bubbles to
        // ThemeRadioSlider on the parent.
        Transform existing = selector.Find("ThemeHitArea");
        if (existing != null) return;
        GameObject hit = new GameObject("ThemeHitArea", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        hit.layer = selector.gameObject.layer;
        RectTransform rect = hit.GetComponent<RectTransform>();
        rect.SetParent(selector, false);
        rect.SetAsFirstSibling();
        SetRect(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image image = hit.GetComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = true;
        image.canvasRenderer.cullTransparentMesh = false;
    }

    private static TMP_Text NewThemeLabel(TMP_Text template, Transform parent, string name, string text)
    {
        TMP_Text label = UnityEngine.Object.Instantiate(template, parent, false);
        label.gameObject.name = name;
        label.text = text;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = 29f;
        label.fontStyle = FontStyles.Bold;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.gameObject.SetActive(true);
        return label;
    }

    private static RoundedImage NewRoundedImage(string name, Transform parent, Color top, Color bottom,
        Color border, float radius, float width)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RoundedImage image = go.AddComponent<RoundedImage>();
        image.raycastTarget = false;
        image.color = Color.white;
        image.CornerRadius = radius;
        image.BorderWidth = width;
        image.BorderColor = border;
        image.FillColor = top;
        image.GradientTop = top;
        image.GradientBottom = bottom;
        image.UseGradient = true;
        return image;
    }

    private static void SetRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 size, Vector2 pos)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }

    private static T ChildComponent<T>(Transform parent, string name) where T : Component
    {
        Transform child = parent.Find(name);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static Transform FindNamed(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindNamed(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
