using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public enum HintIndicatorState { Empty, Filled, Overflow }

[RequireComponent(typeof(Image))]
public class HintIndicatorView : MonoBehaviour
{
    [Header("Colors")]
    [SerializeField] private Color emptyColor = Color.white;
    [SerializeField] private Color filledColor = new Color(0.45f, 1f, 0.2f, 1f);
    [SerializeField] private Color overflowColor = new Color(1f, 0.2f, 0.2f, 1f);

    [Header("Feedback")]
    [SerializeField, Min(0f)] private float colorDuration = 0.12f;
    [SerializeField, Min(0f)] private float pulseDuration = 0.24f;
    [SerializeField, Range(1f, 1.25f)] private float successScale = 1.15f;
    [SerializeField, Range(1f, 1.25f)] private float overflowScale = 1.10f;

    private Image targetImage;
    private RectTransform rectTransform;
    private Vector3 baseScale;
    private HintIndicatorState state;
    private bool initialized;
    private Coroutine colorRoutine;
    private Coroutine pulseRoutine;

    private void Awake() => EnsureReferences();

    private void OnEnable()
    {
        GameSettings.ThemeChanged += RefreshTheme;
        RefreshTheme();
    }

    private void RefreshTheme()
    {
        EnsureReferences();
        StopAnimations();
        if (targetImage != null) targetImage.color = GetColor(state);
    }

    public void SetState(HintIndicatorState value) => SetState(value, true);

    public void SetState(HintIndicatorState value, bool animate)
    {
        EnsureReferences();
        if (initialized && state == value) return;
        bool first = !initialized;
        initialized = true;
        state = value;
        StopAnimations();
        Color target = GetColor(value);
        if (first || !animate || !isActiveAndEnabled || colorDuration <= 0f)
            targetImage.color = target;
        else
            colorRoutine = StartCoroutine(AnimateColor(target));
    }

    public void PlayFeedback(bool overflow)
    {
        EnsureReferences();
        if (!isActiveAndEnabled || pulseDuration <= 0f) return;
        if (pulseRoutine != null) StopCoroutine(pulseRoutine);
        rectTransform.localScale = baseScale;
        pulseRoutine = StartCoroutine(Pulse(overflow ? overflowScale : successScale));
    }

    private IEnumerator AnimateColor(Color target)
    {
        Color from = targetImage.color;
        float elapsed = 0f;
        while (elapsed < colorDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / colorDuration);
            targetImage.color = Color.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        targetImage.color = target;
        colorRoutine = null;
    }

    private IEnumerator Pulse(float scale)
    {
        float elapsed = 0f;
        while (elapsed < pulseDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / pulseDuration);
            rectTransform.localScale = baseScale * (1f + (scale - 1f) * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        rectTransform.localScale = baseScale;
        pulseRoutine = null;
    }

    private Color GetColor(HintIndicatorState value)
    {
        if (GameSettings.LightTheme)
        {
            switch (value)
            {
                case HintIndicatorState.Filled: return new Color32(84, 138, 113, 255);
                case HintIndicatorState.Overflow: return new Color32(188, 103, 95, 255);
                default: return new Color32(116, 101, 116, 255);
            }
        }
        switch (value)
        {
            case HintIndicatorState.Filled: return filledColor;
            case HintIndicatorState.Overflow: return overflowColor;
            default: return emptyColor;
        }
    }

    private void StopAnimations()
    {
        if (colorRoutine != null) StopCoroutine(colorRoutine);
        if (pulseRoutine != null) StopCoroutine(pulseRoutine);
        colorRoutine = null;
        pulseRoutine = null;
        if (rectTransform != null) rectTransform.localScale = baseScale;
    }

    private void OnDisable()
    {
        GameSettings.ThemeChanged -= RefreshTheme;
        StopAnimations();
        if (initialized && targetImage != null) targetImage.color = GetColor(state);
    }

    public void SetSize(Vector2 size)
    {
        EnsureReferences();
        rectTransform.sizeDelta = size;
    }

    public void SetPosition(Vector2 anchoredPosition)
    {
        EnsureReferences();
        rectTransform.anchorMin = rectTransform.anchorMax = rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = anchoredPosition;
    }

    private void EnsureReferences()
    {
        if (targetImage == null) targetImage = GetComponent<Image>();
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
            baseScale = rectTransform.localScale;
        }
    }
}
