using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Compact, upward-opening language picker for SettingsPopup.
/// It upgrades the existing LanguageSelector without replacing Menu.unity.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class SettingsLanguageDropdown : MonoBehaviour
{
    [Serializable]
    public class LanguageOption
    {
        public string code;
        public string displayName;
        public TMP_FontAsset fontOverride;

        public LanguageOption(string code, string displayName)
        {
            this.code = code;
            this.displayName = displayName;
        }
    }

    [Header("Languages")]
    [SerializeField] private LanguageOption[] languages =
    {
        new LanguageOption("ru", "Русский"),
        new LanguageOption("en", "English"),
        new LanguageOption("zh", "汉语"),
        new LanguageOption("ja", "日本語")
    };

    [Header("Size (Canvas units)")]
    [SerializeField, Min(12f)] private float fontSize = 34f;
    [SerializeField, Min(0f)] private float horizontalPadding = 18f;
    [SerializeField, Min(0f)] private float verticalPadding = 9f;
    [SerializeField, Min(30f)] private float minimumRowHeight = 64f;
    [SerializeField, Min(0f)] private float menuInset = 7f;
    [SerializeField, Min(0f)] private float rowGap = 3f;
    [SerializeField, Min(0f)] private float gapAboveButton = 8f;

    [Header("Graphite palette")]
    [SerializeField] private Color buttonTop = new Color32(48, 68, 81, 255);
    [SerializeField] private Color buttonBottom = new Color32(29, 45, 57, 255);
    [SerializeField] private Color menuTop = new Color32(37, 53, 66, 255);
    [SerializeField] private Color menuBottom = new Color32(23, 37, 49, 255);
    [SerializeField] private Color border = new Color32(77, 103, 116, 255);
    [SerializeField] private Color textColor = new Color32(245, 242, 233, 255);
    [SerializeField] private Color selectedText = new Color32(119, 230, 211, 255);
    [SerializeField] private Color itemFill = new Color32(35, 52, 65, 255);
    [SerializeField] private Color selectedFill = new Color32(34, 89, 88, 255);

    private readonly List<LanguageOption> options = new List<LanguageOption>();
    private readonly List<TMP_Text> optionLabels = new List<TMP_Text>();
    private readonly List<RoundedImage> optionBackgrounds = new List<RoundedImage>();

    private RectTransform pendingPopupRoot;
    private TMP_Text pendingTemplate;
    private RectTransform selectorRect;
    private RectTransform triggerRect;
    private RectTransform overlay;
    private RectTransform menu;
    private TMP_Text triggerLabel;
    private TMP_FontAsset mainFont;
    private TMP_FontAsset subsetFont;
    private float naturalWidth;
    private float fittedWidth;
    private float rowHeight;
    private float naturalMenuHeight;
    private bool initialized;

    public static SettingsLanguageDropdown Ensure(GameObject popupRoot)
    {
        if (popupRoot == null) return null;

        RectTransform selector = null;
        foreach (RectTransform candidate in popupRoot.GetComponentsInChildren<RectTransform>(true))
        {
            if (candidate.name != "LanguageSelector") continue;
            selector = candidate;
            break;
        }

        if (selector == null) return null;
        SettingsLanguageDropdown dropdown = selector.GetComponent<SettingsLanguageDropdown>();
        if (dropdown == null) dropdown = selector.gameObject.AddComponent<SettingsLanguageDropdown>();

        if (!dropdown.initialized)
        {
            Transform title = selector.parent != null ? selector.parent.Find("Label") : null;
            TMP_Text template = title != null ? title.GetComponent<TMP_Text>() : null;
            dropdown.pendingPopupRoot = popupRoot.transform as RectTransform;
            dropdown.pendingTemplate = template;
            if (dropdown.isActiveAndEnabled)
                dropdown.Initialize(dropdown.pendingPopupRoot, dropdown.pendingTemplate);
        }
        return dropdown;
    }

    private void Initialize(RectTransform popupRoot, TMP_Text template)
    {
        if (initialized || popupRoot == null) return;
        selectorRect = (RectTransform)transform;
        mainFont = template != null ? template.font : TMP_Settings.defaultFontAsset;

        // This tiny font contains the exact four names, including required CJK
        // glyphs. Do not depend on OS fonts or mutate the project's default font.
        Font source = Resources.Load<Font>("TwistIQ/Fonts/LanguageUI-Bold");
        if (source != null)
        {
            subsetFont = TMP_FontAsset.CreateFontAsset(source, 48, 5,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 256, 256,
                AtlasPopulationMode.Dynamic, false);
        }
        else
        {
            Debug.LogWarning("Settings language font is missing. Import Assets/Resources/TwistIQ/Fonts.", this);
        }

        HashSet<string> codes = new HashSet<string>(StringComparer.Ordinal);
        if (languages != null)
        {
            foreach (LanguageOption option in languages)
            {
                if (option == null || string.IsNullOrWhiteSpace(option.code) ||
                    string.IsNullOrWhiteSpace(option.displayName) || !codes.Add(option.code)) continue;
                options.Add(option);
            }
        }
        if (options.Count == 0) options.Add(new LanguageOption("ru", "Русский"));

        // Keep the old editor hierarchy intact. Only deactivate legacy
        // segments at runtime; the title "Язык" and icon are siblings.
        HorizontalLayoutGroup layout = GetComponent<HorizontalLayoutGroup>();
        if (layout != null) layout.enabled = false;
        ToggleGroup toggles = GetComponent<ToggleGroup>();
        if (toggles != null) toggles.enabled = false;
        foreach (string oldName in new[] { "EN", "RU", "ES", "DE", "More" })
        {
            Transform old = transform.Find(oldName);
            if (old != null) old.gameObject.SetActive(false);
        }
        Graphic oldBackground = GetComponent<Graphic>();
        if (oldBackground != null) oldBackground.enabled = false;

        RoundedImage trigger = MakeRounded("LanguageButton", selectorRect,
            buttonTop, buttonBottom, border, 20f, 2f);
        triggerRect = trigger.rectTransform;
        triggerRect.anchorMin = triggerRect.anchorMax = new Vector2(1f, .5f);
        triggerRect.pivot = new Vector2(1f, .5f);
        triggerRect.anchoredPosition = Vector2.zero;
        MakeButton(trigger.gameObject, trigger, ToggleMenu);
        triggerLabel = MakeLabel(triggerRect, "SelectedLanguage");
        SetLabelInsets(triggerLabel.rectTransform, horizontalPadding + menuInset, verticalPadding);

        // The overlay is a final sibling of SettingsPanel, outside its layout
        // group. It therefore never changes row heights or clips the list.
        overlay = NewRect("LanguageDropdownOverlay", popupRoot);
        Stretch(overlay);
        overlay.SetAsLastSibling();

        RectTransform blocker = NewRect("OutsideClick", overlay);
        Stretch(blocker);
        Image hit = blocker.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        hit.raycastTarget = true;
        hit.canvasRenderer.cullTransparentMesh = false;
        Button outside = MakeButton(blocker.gameObject, hit, Close);
        outside.transition = Selectable.Transition.None;

        RoundedImage menuBackground = MakeRounded("LanguageMenu", overlay,
            menuTop, menuBottom, border, 20f, 2f);
        menu = menuBackground.rectTransform;
        menu.anchorMin = menu.anchorMax = new Vector2(.5f, .5f);
        menu.pivot = new Vector2(1f, 0f);

        float maxTextWidth = 0f;
        float maxTextHeight = 0f;
        for (int i = 0; i < options.Count; i++)
        {
            LanguageOption option = options[i];
            RoundedImage item = MakeRounded("Language_" + option.code, menu,
                itemFill, itemFill, Color.clear, 13f, 0f);
            item.UseGradient = false;
            MakeButton(item.gameObject, item, () => Select(option));
            RectTransform rect = item.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);

            TMP_Text label = MakeLabel(rect, "Label");
            ApplyLanguage(label, option);
            SetLabelInsets(label.rectTransform, horizontalPadding, verticalPadding);
            Vector2 preferred = label.GetPreferredValues(option.displayName, Mathf.Infinity, Mathf.Infinity);
            maxTextWidth = Mathf.Max(maxTextWidth, preferred.x);
            maxTextHeight = Mathf.Max(maxTextHeight, preferred.y);
            optionLabels.Add(label);
            optionBackgrounds.Add(item);
        }

        naturalWidth = Mathf.Ceil(maxTextWidth + 2f * (horizontalPadding + menuInset));
        rowHeight = Mathf.Ceil(Mathf.Max(minimumRowHeight, maxTextHeight + verticalPadding * 2f));
        naturalMenuHeight = menuInset * 2f + options.Count * rowHeight +
            Mathf.Max(0, options.Count - 1) * rowGap;
        initialized = true;
        FitWidth(true);
        RefreshSelection();
        Close();
    }

    private TMP_Text MakeLabel(RectTransform parent, string objectName)
    {
        RectTransform rect = NewRect(objectName, parent);
        TMP_Text label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = mainFont != null ? mainFont : subsetFont;
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.enableAutoSizing = false;
        label.margin = Vector4.zero;
        label.color = textColor;
        label.raycastTarget = false;
        label.richText = false;
        return label;
    }

    private void ApplyLanguage(TMP_Text label, LanguageOption option)
    {
        // Keep the existing game font where all glyphs are available.
        // The subset is preferred for the Chinese and Japanese language names.
        TMP_FontAsset font = option.fontOverride;
        if (font == null)
        {
            bool useSubset = option.code == "zh" || option.code == "ja" || mainFont == null;
            if (!useSubset && mainFont != null)
            {
                foreach (char character in option.displayName)
                {
                    if (mainFont.HasCharacter(character)) continue;
                    useSubset = true;
                    break;
                }
            }
            font = useSubset && subsetFont != null ? subsetFont : mainFont;
        }
        if (font != null) label.font = font;
        label.fontStyle = font == subsetFont ? FontStyles.Normal : FontStyles.Bold;
        label.text = option.displayName;
    }

    private void FitWidth(bool force = false)
    {
        if (!initialized) return;
        float available = selectorRect.rect.width;
        // Before the first layout pass the rect may still have zero width.
        float wanted = available > 1f ? Mathf.Min(naturalWidth, available) : naturalWidth;
        if (!force && Mathf.Abs(wanted - fittedWidth) < .25f) return;
        fittedWidth = wanted;
        triggerRect.sizeDelta = new Vector2(fittedWidth, rowHeight);
        menu.sizeDelta = new Vector2(fittedWidth, naturalMenuHeight);

        // Only narrow screens can require a smaller font. Preserve row height
        // and keep the exact same outer width on the trigger and menu.
        float padding = 2f * (horizontalPadding + menuInset);
        float fontScale = Mathf.Clamp01(Mathf.Max(1f, fittedWidth - padding) /
            Mathf.Max(1f, naturalWidth - padding));
        float fittedFont = fontSize * fontScale;
        triggerLabel.fontSize = fittedFont;
        for (int i = 0; i < optionLabels.Count; i++)
        {
            RectTransform rect = optionBackgrounds[i].rectTransform;
            rect.sizeDelta = new Vector2(Mathf.Max(1f, fittedWidth - 2f * menuInset), rowHeight);
            rect.anchoredPosition = new Vector2(-menuInset, -menuInset - i * (rowHeight + rowGap));
            optionLabels[i].fontSize = fittedFont;
        }
    }

    private void ToggleMenu()
    {
        if (!initialized) return;
        if (overlay.gameObject.activeSelf) { Close(); return; }
        RefreshSelection();
        Canvas.ForceUpdateCanvases();
        FitWidth(true);
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        PositionMenu();
    }

    private void PositionMenu()
    {
        // Transform directly from the trigger into the full-screen popup.
        // This also follows PopupAnimator scaling and CanvasScaler changes.
        Vector3 worldTopRight = triggerRect.TransformPoint(new Vector3(
            triggerRect.rect.xMax, triggerRect.rect.yMax + gapAboveButton, 0f));
        Vector3 localX = overlay.InverseTransformVector(triggerRect.TransformVector(Vector3.right));
        Vector3 localY = overlay.InverseTransformVector(triggerRect.TransformVector(Vector3.up));
        menu.localScale = new Vector3(localX.magnitude, localY.magnitude, 1f);
        menu.localPosition = overlay.InverseTransformPoint(worldTopRight);
    }

    private void Select(LanguageOption option)
    {
        GameSettings.SetLanguageCode(option.code);
        RefreshSelection();
        Close();
    }

    private void RefreshSelection()
    {
        if (!initialized) return;
        LanguageOption selected = options.Find(option => option.code == GameSettings.LanguageCode) ?? options[0];
        ApplyLanguage(triggerLabel, selected);
        triggerLabel.color = textColor;
        for (int i = 0; i < options.Count; i++)
        {
            bool active = options[i] == selected;
            optionLabels[i].color = active ? selectedText : textColor;
            optionBackgrounds[i].FillColor = active ? selectedFill : itemFill;
        }
    }

    public void Close()
    {
        if (overlay != null) overlay.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (!initialized && pendingPopupRoot != null)
            Initialize(pendingPopupRoot, pendingTemplate);
        GameSettings.LanguageChanged += RefreshSelection;
        RefreshSelection();
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshSelection;
        Close();
    }

    private void LateUpdate()
    {
        if (!initialized) return;
        FitWidth();
        if (overlay.gameObject.activeSelf) PositionMenu();
    }

    private void OnDestroy()
    {
        if (overlay != null) Destroy(overlay.gameObject);
        if (subsetFont != null)
        {
            Material runtimeMaterial = subsetFont.material;
            Texture2D[] runtimeAtlases = subsetFont.atlasTextures;
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
            if (runtimeAtlases != null)
                foreach (Texture2D texture in runtimeAtlases)
                    if (texture != null) Destroy(texture);
            Destroy(subsetFont);
        }
    }

    private static Button MakeButton(GameObject go, Graphic target, UnityEngine.Events.UnityAction onClick)
    {
        Button button = go.AddComponent<Button>();
        button.targetGraphic = target;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.94f, .97f, 1f);
        colors.pressedColor = new Color(.8f, .87f, .89f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = .09f;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        return button;
    }

    private static RoundedImage MakeRounded(string objectName, Transform parent,
        Color top, Color bottom, Color outline, float radius, float borderWidth)
    {
        RectTransform rect = NewRect(objectName, parent);
        RoundedImage image = rect.gameObject.AddComponent<RoundedImage>();
        image.color = Color.white;
        image.raycastTarget = true;
        image.CornerRadius = radius;
        image.BorderWidth = borderWidth;
        image.BorderColor = outline;
        image.FillColor = top;
        image.GradientTop = top;
        image.GradientBottom = bottom;
        image.UseGradient = true;
        return image;
    }

    private static RectTransform NewRect(string objectName, Transform parent)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetLabelInsets(RectTransform rect, float x, float y)
    {
        Stretch(rect);
        rect.offsetMin = new Vector2(x, y);
        rect.offsetMax = new Vector2(-x, -y);
    }
}
