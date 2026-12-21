using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SettingsPopupController : MonoBehaviour
{
    [Header("Popup")]
    [SerializeField] private GameObject popupRoot;

    [Header("Controls")]
    [SerializeField] private Slider soundSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Toggle hapticsToggle; // Legacy scene compatibility.
    [SerializeField] private Slider hapticsSlider;

    [Header("Setting Names (Never Overwritten)")]
    [SerializeField] private TMP_Text soundNameText;
    [SerializeField] private TMP_Text musicNameText;
    [SerializeField] private TMP_Text hapticsNameText;

    [Header("Volume Labels (Optional)")]
    [SerializeField] private TMP_Text soundValueText;
    [SerializeField] private TMP_Text musicValueText;
    [SerializeField] private TMP_Text hapticsValueText;

    [Header("Haptics Preview")]
    [SerializeField] private bool previewHaptics = true;
    [SerializeField, Min(0.1f)] private float previewInterval = 0.2f;

    private PopupAnimator popupAnimator;
    private SettingsLanguageDropdown languageDropdown;
    private float lastPreviewTime = float.NegativeInfinity;

    private void Awake()
    {
        if (popupRoot == null) return;
        EnsureLayout();
        popupAnimator = popupRoot.GetComponent<PopupAnimator>();
        if (popupAnimator != null) popupAnimator.HideImmediate();
        else popupRoot.SetActive(false);
    }

    private void OnEnable()
    {
        GameSettings.SettingsChanged += RefreshUI;
        if (soundSlider != null) soundSlider.onValueChanged.AddListener(SetSoundVolume);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(SetMusicVolume);
        if (hapticsSlider != null) hapticsSlider.onValueChanged.AddListener(SetHapticsIntensity);
        else if (hapticsToggle != null) hapticsToggle.onValueChanged.AddListener(SetHapticsEnabled);
        RefreshUI();
    }

    private void OnDisable()
    {
        GameSettings.SettingsChanged -= RefreshUI;
        if (soundSlider != null) soundSlider.onValueChanged.RemoveListener(SetSoundVolume);
        if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(SetMusicVolume);
        if (hapticsSlider != null) hapticsSlider.onValueChanged.RemoveListener(SetHapticsIntensity);
        if (hapticsToggle != null) hapticsToggle.onValueChanged.RemoveListener(SetHapticsEnabled);
        GameSettings.Save();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) GameSettings.Save();
    }

    public void Open()
    {
        EnsureLayout();
        RefreshUI();
        if (popupRoot == null) return;
        if (popupAnimator != null) popupAnimator.Open();
        else popupRoot.SetActive(true);
    }

    public void Close()
    {
        if (languageDropdown != null) languageDropdown.Close();
        GameSettings.Save();
        if (popupRoot == null) return;
        if (popupAnimator != null) popupAnimator.Close();
        else popupRoot.SetActive(false);
    }

    public void SetSoundVolume(float value) => GameSettings.SetSoundVolume(value);
    public void SetMusicVolume(float value) => GameSettings.SetMusicVolume(value);
    public void SetHapticsEnabled(bool enabled) => GameSettings.SetHapticsEnabled(enabled);

    public void SetHapticsIntensity(float value)
    {
        GameSettings.SetHapticsIntensity(value);
        if (!previewHaptics || value <= 0f || popupRoot == null || !popupRoot.activeInHierarchy) return;
        if (Time.unscaledTime - lastPreviewTime < previewInterval) return;
        lastPreviewTime = Time.unscaledTime;
        HapticManager.Vibrate();
    }

    private void EnsureLayout()
    {
        SettingsPopupLayout.EnsureVolumeRow(soundSlider, ref soundNameText, ref soundValueText, "ЗВУК");
        SettingsPopupLayout.EnsureVolumeRow(musicSlider, ref musicNameText, ref musicValueText, "МУЗЫКА");
        SettingsPopupLayout.EnsureVolumeRow(hapticsSlider, ref hapticsNameText, ref hapticsValueText, "ВИБРАЦИЯ");
        SettingsPopupLayout.EnsureThemeSelector(popupRoot);
        languageDropdown = SettingsLanguageDropdown.Ensure(popupRoot);
    }

    private void RefreshUI()
    {
        if (soundSlider != null) soundSlider.SetValueWithoutNotify(GameSettings.SoundVolume);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (hapticsSlider != null) hapticsSlider.SetValueWithoutNotify(GameSettings.HapticsIntensity);
        if (hapticsToggle != null) hapticsToggle.SetIsOnWithoutNotify(GameSettings.HapticsEnabled);
        WritePercent(soundValueText, GameSettings.SoundVolume);
        WritePercent(musicValueText, GameSettings.MusicVolume);
        WritePercent(hapticsValueText, GameSettings.HapticsIntensity);
    }

    private void WritePercent(TMP_Text label, float value)
    {
        // Refuse title references, including the legacy Menu hierarchy.
        if (label == null || label == soundNameText || label == musicNameText ||
            label == hapticsNameText || label.gameObject.name == "Label")
            return;
        label.text = Percent(value);
    }

    private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100)}%";
}
