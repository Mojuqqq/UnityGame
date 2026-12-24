using System;
using UnityEngine;

public static class GameSettings
{
    private const string SoundKey = "Puzzle_Settings_Sound";
    private const string MusicKey = "Puzzle_Settings_Music";
    private const string HapticsKey = "Puzzle_Settings_Haptics";
    private const string SoundVolumeKey = "Puzzle_Settings_SoundVolume";
    private const string MusicVolumeKey = "Puzzle_Settings_MusicVolume";
    private const string HapticsIntensityKey = "Puzzle_Settings_HapticsIntensity";

    private const string LanguageKey = "Puzzle_Settings_Language";
    private const string LightThemeKey = "Puzzle_Settings_LightTheme";

    public static event Action SettingsChanged;
    public static event Action ThemeChanged;
    public static event Action LanguageChanged;

    // Stable language code for the future localization service.
    public static string LanguageCode => PlayerPrefs.GetString(LanguageKey, "ru");

    public static void SetLanguageCode(string languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode) || LanguageCode == languageCode) return;
        PlayerPrefs.SetString(LanguageKey, languageCode);
        Save();
        LanguageChanged?.Invoke();
    }

    // This preference is independent of sound, music and haptics.
    public static bool LightTheme => PlayerPrefs.GetInt(LightThemeKey, 0) == 1;

    public static void SetLightTheme(bool light)
    {
        bool changed = LightTheme != light;
        PlayerPrefs.SetInt(LightThemeKey, light ? 1 : 0);
        Save(); // Commit immediately before the player navigates away or the app is terminated.
        if (changed) ThemeChanged?.Invoke();
    }

    public static float SoundVolume => GetVolume(SoundVolumeKey, SoundKey);
    public static bool SoundEnabled => SoundVolume > 0f;
    public static void SetSoundVolume(float value) => SetVolume(SoundVolumeKey, value);
    public static void SetSoundEnabled(bool enabled)
    {
        SetSoundVolume(enabled ? 1f : 0f);
        Save();
    }

    public static float MusicVolume => GetVolume(MusicVolumeKey, MusicKey);
    public static bool MusicEnabled => MusicVolume > 0f;
    public static void SetMusicVolume(float value) => SetVolume(MusicVolumeKey, value);
    public static void SetMusicEnabled(bool enabled)
    {
        SetMusicVolume(enabled ? 1f : 0f);
        Save();
    }

    public static float HapticsIntensity => GetVolume(HapticsIntensityKey, HapticsKey);
    public static bool HapticsEnabled => HapticsIntensity > 0f;

    public static void SetHapticsIntensity(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(HapticsIntensity, value)) return;
        PlayerPrefs.SetInt(HapticsKey, value > 0f ? 1 : 0);
        SetVolume(HapticsIntensityKey, value);
    }

    // Legacy toggle API remains available to existing callers.
    public static void SetHapticsEnabled(bool enabled)
    {
        if (HapticsEnabled == enabled) return;
        SetHapticsIntensity(enabled ? 1f : 0f);
        Save();
    }

    private static float GetVolume(string volumeKey, string legacyKey)
    {
        float defaultValue = PlayerPrefs.GetInt(legacyKey, 1) == 1 ? 1f : 0f;
        return Mathf.Clamp01(PlayerPrefs.GetFloat(volumeKey, defaultValue));
    }

    private static void SetVolume(string key, float value)
    {
        PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
        SettingsChanged?.Invoke();
    }

    public static void Save() => PlayerPrefs.Save();

    public static void ResetForTesting()
    {
        PlayerPrefs.DeleteKey(SoundKey);
        PlayerPrefs.DeleteKey(MusicKey);
        PlayerPrefs.DeleteKey(HapticsKey);
        PlayerPrefs.DeleteKey(SoundVolumeKey);
        PlayerPrefs.DeleteKey(MusicVolumeKey);
        PlayerPrefs.DeleteKey(HapticsIntensityKey);
        PlayerPrefs.DeleteKey(LightThemeKey);
        PlayerPrefs.DeleteKey(LanguageKey);
        Save();
        SettingsChanged?.Invoke();
        ThemeChanged?.Invoke();
        LanguageChanged?.Invoke();
    }
}
