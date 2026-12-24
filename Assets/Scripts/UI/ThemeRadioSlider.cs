using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A slider with two committed states and a continuously moving thumb.
// Dragging previews the position; only release commits the selected theme.
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
[AddComponentMenu("UI/Theme Radio Slider")]
public sealed class ThemeRadioSlider : Selectable, IDragHandler, IInitializePotentialDragHandler, ISubmitHandler
{
    [SerializeField] private RectTransform track;
    [SerializeField] private RectTransform thumb;
    [SerializeField] private TMP_Text darkLabel;
    [SerializeField] private TMP_Text lightLabel;
    [SerializeField, Min(0f)] private float slideDuration = 0.18f;
    [SerializeField, Min(0f)] private float thumbPadding = 5f;
    [SerializeField] private Color activeLabelColor = new Color32(128, 243, 217, 255);
    [SerializeField] private Color inactiveLabelColor = new Color32(199, 211, 217, 255);

    private float position;
    private float from, target, elapsed;
    private bool sliding;
    private bool pressed;
    private int pointerId;
    private float lastTrackWidth = -1f;

    public bool IsConfigured => track != null && thumb != null && darkLabel != null && lightLabel != null;

    public void Configure(RectTransform trackRect, RectTransform thumbRect, TMP_Text dark, TMP_Text light)
    {
        track = trackRect;
        thumb = thumbRect;
        darkLabel = dark;
        lightLabel = light;
        transition = Transition.None;
        targetGraphic = thumb != null ? thumb.GetComponent<Graphic>() : null;
        SetImmediate(GameSettings.LightTheme ? 1f : 0f);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        GameSettings.ThemeChanged += OnThemeChanged;
        SetImmediate(GameSettings.LightTheme ? 1f : 0f);
    }

    protected override void OnDisable()
    {
        GameSettings.ThemeChanged -= OnThemeChanged;
        pressed = sliding = false;
        base.OnDisable();
    }

    private void Update()
    {
        if (track != null && !Mathf.Approximately(track.rect.width, lastTrackWidth))
            ApplyPosition();
        if (!sliding) return;
        elapsed += Time.unscaledDeltaTime;
        float t = slideDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / slideDuration);
        position = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t));
        ApplyPosition();
        if (t >= 1f) sliding = false;
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        ApplyPosition();
    }

    private void SetImmediate(float value)
    {
        position = target = Mathf.Clamp01(value);
        sliding = false;
        ApplyPosition();
    }

    private void AnimateTo(float value)
    {
        from = position;
        target = Mathf.Clamp01(value);
        elapsed = 0f;
        sliding = slideDuration > 0f && !Mathf.Approximately(from, target);
        if (!sliding) SetImmediate(target);
    }

    private void ApplyPosition()
    {
        if (track != null && thumb != null)
        {
            lastTrackWidth = track.rect.width;
            float travel = Mathf.Max(0f, lastTrackWidth - thumb.rect.width - 2f * thumbPadding);
            thumb.anchoredPosition = new Vector2((position - .5f) * travel, 0f);
        }
        Color active = ThemeColors.Pick(activeLabelColor, ThemeColors.LightTealInk);
        Color inactive = ThemeColors.Pick(inactiveLabelColor, new Color32(121, 106, 101, 255));
        if (darkLabel != null) darkLabel.color = Color.Lerp(active, inactive, position);
        if (lightLabel != null) lightLabel.color = Color.Lerp(inactive, active, position);
    }

    private bool TryGetPosition(PointerEventData eventData, out float value)
    {
        value = position;
        if (track == null || thumb == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(track, eventData.position, eventData.pressEventCamera, out Vector2 local))
            return false;
        float travel = Mathf.Max(1f, track.rect.width - thumb.rect.width - 2f * thumbPadding);
        value = Mathf.Clamp01(.5f + (local.x - track.rect.center.x) / travel);
        return true;
    }

    public override void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !IsActive() || !IsInteractable() || pressed)
            return;
        base.OnPointerDown(eventData);
        pressed = true;
        pointerId = eventData.pointerId;
        sliding = false;
    }

    public void OnInitializePotentialDrag(PointerEventData eventData)
    {
        // Keep Unity's normal drag threshold so a tap animates smoothly.
        eventData.useDragThreshold = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!pressed || pointerId != eventData.pointerId || !IsInteractable()) return;
        if (TryGetPosition(eventData, out float value))
            SetImmediate(value);
    }

    public override void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !pressed || pointerId != eventData.pointerId)
            return;
        pressed = false;
        base.OnPointerUp(eventData);
        float value = position;
        if (IsInteractable() && TryGetPosition(eventData, out value))
            SelectTheme(value >= .5f);
        else
            AnimateTo(GameSettings.LightTheme ? 1f : 0f);
    }

    public override void OnMove(AxisEventData eventData)
    {
        if (IsActive() && IsInteractable())
        {
            if (eventData.moveDir == MoveDirection.Left) { SelectTheme(false); eventData.Use(); return; }
            if (eventData.moveDir == MoveDirection.Right) { SelectTheme(true); eventData.Use(); return; }
        }
        base.OnMove(eventData);
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (IsActive() && IsInteractable()) SelectTheme(!GameSettings.LightTheme);
    }

    public void SelectTheme(bool light)
    {
        GameSettings.SetLightTheme(light);
        AnimateTo(light ? 1f : 0f);
    }

    private void OnThemeChanged()
    {
        if (!pressed)
            AnimateTo(GameSettings.LightTheme ? 1f : 0f);
    }
}

#if UNITY_EDITOR
// Selectable's standard inspector may hide fields belonging to subclasses.
[UnityEditor.CustomEditor(typeof(ThemeRadioSlider))]
[UnityEditor.CanEditMultipleObjects]
internal sealed class ThemeRadioSliderEditor : UnityEditor.Editor
{
    public override void OnInspectorGUI() => DrawDefaultInspector();
}
#endif
