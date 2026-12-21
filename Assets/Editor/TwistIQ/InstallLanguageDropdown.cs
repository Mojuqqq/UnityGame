using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Optional one-time migration of the OPEN Menu scene.</summary>
public static class InstallLanguageDropdown
{
    private const string FontPath = "Assets/Resources/TwistIQ/Fonts/LanguageUI-Bold.otf";
    private static readonly Color32 TextColor = new Color32(245, 242, 233, 255);
    private static readonly Color32 Border = new Color32(77, 103, 116, 255);

    [MenuItem("Tools/TwistIQ/Settings/Install Language Dropdown")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Language Dropdown", "Exit Play Mode first.", "OK");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        RectTransform popup = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name != "SettingsPopup") continue;
                popup = rect;
                break;
            }
            if (popup != null) break;
        }
        RectTransform selector = null;
        if (popup != null)
        {
            foreach (RectTransform rect in popup.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name != "LanguageSelector") continue;
                selector = rect;
                break;
            }
        }
        if (popup == null || selector == null)
        {
            EditorUtility.DisplayDialog("Language Dropdown", "Open the Menu scene with SettingsPopup first.", "OK");
            return;
        }
        SettingsLanguageDropdown existing = selector.GetComponent<SettingsLanguageDropdown>();
        if (existing != null && existing.IsConfigured)
        {
            Selection.activeGameObject = selector.gameObject;
            EditorUtility.DisplayDialog("Language Dropdown", "This scene already contains the authored language dropdown.", "OK");
            return;
        }
        Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            EditorUtility.DisplayDialog("Language Dropdown", "Import the supplied LanguageUI-Bold.otf font first.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Install Language Dropdown",
                "Replace only the old language controls in the active scene. The rest of the scene is left unchanged.",
                "Install", "Cancel")) return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install Settings Language Dropdown");
        try
        {
            foreach (string oldName in new[] { "EN", "RU", "ES", "DE", "More", "LanguageButton" })
            {
                Transform child = selector.Find(oldName);
                if (child != null) Undo.DestroyObjectImmediate(child.gameObject);
            }
            Transform oldOverlay = popup.Find("LanguageDropdownOverlay");
            if (oldOverlay != null) Undo.DestroyObjectImmediate(oldOverlay.gameObject);

            HorizontalLayoutGroup layout = selector.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) Undo.DestroyObjectImmediate(layout);
            ToggleGroup group = selector.GetComponent<ToggleGroup>();
            if (group != null) Undo.DestroyObjectImmediate(group);
            Graphic previousBackground = selector.GetComponent<Graphic>();
            if (previousBackground != null) Undo.DestroyObjectImmediate(previousBackground);
            CanvasRenderer previousRenderer = selector.GetComponent<CanvasRenderer>();
            if (previousRenderer != null && selector.GetComponent<Graphic>() == null)
                Undo.DestroyObjectImmediate(previousRenderer);
            if (existing != null) Undo.DestroyObjectImmediate(existing);
            SettingsLanguageDropdown dropdown = Undo.AddComponent<SettingsLanguageDropdown>(selector.gameObject);

            RectTransform trigger = Rect("LanguageButton", selector, new Vector2(1f, .5f),
                new Vector2(1f, .5f), new Vector2(1f, .5f), new Vector2(194f, 64f), Vector2.zero);
            RoundedImage triggerBackground = Rounded(trigger, new Color32(48, 68, 81, 255),
                new Color32(29, 45, 57, 255), Border, 20f, 2f, true);
            Button triggerButton = ButtonFor(trigger, triggerBackground);
            UnityEventTools.AddPersistentListener(triggerButton.onClick, dropdown.ToggleMenu);
            Text selectedLabel = Label("SelectedLanguage", trigger, font, "Русский", 25f, 9f);

            RectTransform overlay = Rect("LanguageDropdownOverlay", popup, Vector2.zero,
                Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            overlay.SetAsLastSibling();
            RectTransform blocker = Rect("OutsideClick", overlay, Vector2.zero, Vector2.one,
                new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            Image hit = Undo.AddComponent<Image>(blocker.gameObject);
            hit.color = Color.clear;
            hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;
            Button outside = ButtonFor(blocker, hit);
            outside.transition = Selectable.Transition.None;
            UnityEventTools.AddPersistentListener(outside.onClick, dropdown.Close);

            RectTransform menu = Rect("LanguageMenu", overlay, new Vector2(.5f, .5f),
                new Vector2(.5f, .5f), new Vector2(1f, 0f), new Vector2(194f, 279f), Vector2.zero);
            Rounded(menu, new Color32(37, 53, 66, 255), new Color32(23, 37, 49, 255),
                Border, 20f, 2f, true);

            string[] codes = { "ru", "en", "zh", "ja" };
            string[] names = { "Русский", "English", "汉语", "日本語" };
            SettingsLanguageDropdown.LanguageOption[] options =
                new SettingsLanguageDropdown.LanguageOption[codes.Length];
            for (int i = 0; i < codes.Length; i++)
            {
                RectTransform row = Rect("Language_" + codes[i], menu, Vector2.one, Vector2.one,
                    Vector2.one, new Vector2(180f, 64f), new Vector2(-7f, -7f - i * 67f));
                Color fill = new Color32(35, 52, 65, 255);
                RoundedImage background = Rounded(row, fill, fill, Color.clear, 13f, 0f, false);
                Button button = ButtonFor(row, background);
                UnityEventTools.AddStringPersistentListener(button.onClick, dropdown.SelectLanguage, codes[i]);
                Text label = Label("Label", row, font, names[i], 18f, 9f);
                options[i] = new SettingsLanguageDropdown.LanguageOption
                {
                    code = codes[i],
                    label = label,
                    background = background
                };
            }

            Undo.RecordObject(dropdown, "Configure language references");
            dropdown.ConfigureInEditor(trigger, selectedLabel, overlay, menu, options);
            EditorUtility.SetDirty(dropdown);
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = selector.gameObject;
            if (EditorUtility.DisplayDialog("Language Dropdown",
                    "The new controls are now real objects in the scene. Save this scene now?",
                    "Save scene", "Save later"))
                EditorSceneManager.SaveScene(scene);
        }
        catch (System.Exception exception)
        {
            Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Language Dropdown", "Installation reverted. See Console for details.", "OK");
        }
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 amin, Vector2 amax,
        Vector2 pivot, Vector2 size, Vector2 pos)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = amin;
        rect.anchorMax = amax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        return rect;
    }

    private static RoundedImage Rounded(RectTransform rect, Color top, Color bottom,
        Color border, float radius, float borderWidth, bool gradient)
    {
        RoundedImage image = Undo.AddComponent<RoundedImage>(rect.gameObject);
        image.color = Color.white;
        image.raycastTarget = true;
        image.CornerRadius = radius;
        image.BorderWidth = borderWidth;
        image.BorderColor = border;
        image.FillColor = top;
        image.GradientTop = top;
        image.GradientBottom = bottom;
        image.UseGradient = gradient;
        return image;
    }

    private static Button ButtonFor(RectTransform rect, Graphic target)
    {
        Button button = Undo.AddComponent<Button>(rect.gameObject);
        button.targetGraphic = target;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.9607843f, .9607843f, .9607843f);
        colors.pressedColor = new Color(.7843137f, .7843137f, .7843137f);
        colors.selectedColor = colors.highlightedColor;
        colors.fadeDuration = .1f;
        button.colors = colors;
        return button;
    }

    private static Text Label(string name, RectTransform parent, Font font, string value,
        float horizontalPadding, float verticalPadding)
    {
        RectTransform rect = Rect(name, parent, Vector2.zero, Vector2.one,
            new Vector2(.5f, .5f), new Vector2(-2f * horizontalPadding, -2f * verticalPadding),
            Vector2.zero);
        Text label = Undo.AddComponent<Text>(rect.gameObject);
        label.font = font;
        label.fontStyle = FontStyle.Normal; // The supplied font itself is bold.
        label.fontSize = 34;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.resizeTextForBestFit = false;
        label.supportRichText = false;
        label.color = TextColor;
        label.raycastTarget = false;
        label.text = value;
        return label;
    }
}
