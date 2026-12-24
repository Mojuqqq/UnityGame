using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Short press: undo latest placement. Hold: return every placed piece.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class ResetPiecesButton : MonoBehaviour, IPointerDownHandler,
    IPointerUpHandler, IPointerClickHandler, IPointerExitHandler, ISubmitHandler
{
    [Header("References")]
    [SerializeField] private Button button;
    [SerializeField] private PieceSpawner pieceSpawner;
    [SerializeField] private Image icon;
    [SerializeField] private RectTransform holdProgress;

    [Header("Timing (unscaled seconds)")]
    [SerializeField, Range(0.5f, 0.6f)] private float holdDuration = 0.55f;
    [SerializeField, Min(0.01f)] private float singleReturnDuration = 0.20f;
    [SerializeField, Min(0.01f)] private float allReturnDuration = 0.32f;

    // Migrate serialized values from older scenes (1–1.5 seconds).
    public float HoldDuration => holdDuration >= 0.5f && holdDuration <= 0.6f
        ? holdDuration : 0.55f;

    private void OnValidate()
    {
        holdDuration = HoldDuration;
    }

    private bool armed;
    private bool held;
    private int activePointer;
    private float holdStarted;
    private int releaseFrame = -1;
    private bool availabilityKnown;
    private bool lastAvailable;

    private void Awake()
    {
        holdDuration = HoldDuration;
        if (button == null)
            button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        CancelPress();
        availabilityKnown = false;
        RefreshAvailability();
    }

    private void Update()
    {
        bool available = RefreshAvailability();
        if (!held)
        {
            if (armed && releaseFrame >= 0 && Time.frameCount > releaseFrame)
                CancelPress();
            return;
        }
        if (!available || button == null || !button.IsInteractable())
        {
            CancelPress();
            return;
        }

        float elapsed = Time.unscaledTime - holdStarted;
        if (!pieceSpawner.FullResetUnlocked)
        {
            // Before the hold lesson a long press is neither a full reset
            // nor a short tap. Do not show a progress bar for a locked action.
            HideProgress();
            if (elapsed >= HoldDuration)
                CancelPress();
            return;
        }

        float progress = Mathf.Clamp01(elapsed / HoldDuration);
        ShowProgress(progress);
        if (progress >= 1f)
            TriggerReturn(true);
    }

    private bool RefreshAvailability()
    {
        bool available = pieceSpawner != null && pieceSpawner.CanResetPlacedPieces();
        if (!availabilityKnown || available != lastAvailable)
        {
            availabilityKnown = true;
            lastAvailable = available;
            if (button != null)
                button.interactable = available;
            if (icon != null)
            {
                Color color = icon.color;
                color.a = available ? 1f : 0.45f;
                icon.color = color;
            }
        }
        return available;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (armed || eventData.button != PointerEventData.InputButton.Left ||
            !RefreshAvailability() || button == null || !button.IsInteractable())
            return;

        armed = true;
        held = true;
        activePointer = eventData.pointerId;
        holdStarted = Time.unscaledTime;
        if (pieceSpawner.FullResetUnlocked)
            ShowProgress(0f);
        else
            HideProgress();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!held || eventData.pointerId != activePointer ||
            eventData.button != PointerEventData.InputButton.Left)
            return;

        // Also check here in case the release arrived before this frame's Update.
        if (Time.unscaledTime - holdStarted >= HoldDuration)
        {
            if (pieceSpawner != null && pieceSpawner.FullResetUnlocked)
                TriggerReturn(true);
            else
                CancelPress();
            return;
        }

        held = false;
        releaseFrame = Time.frameCount;
        HideProgress();
        // The EventSystem sends OnPointerClick only for a valid release.
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!armed || eventData.pointerId != activePointer ||
            eventData.button != PointerEventData.InputButton.Left)
            return;

        TriggerReturn(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (armed && eventData.pointerId == activePointer)
            CancelPress();
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (!armed && RefreshAvailability() && button != null && button.IsInteractable())
            TriggerReturn(false);
    }

    private void TriggerReturn(bool all)
    {
        // Clear both flags before starting any return: release after a hold
        // must never undo one additional piece.
        CancelPress();
        if (pieceSpawner != null && button != null && button.IsInteractable())
            pieceSpawner.TryResetPlacedPieces(all,
                all ? allReturnDuration : singleReturnDuration);
        RefreshAvailability();
    }

    private void ShowProgress(float progress)
    {
        if (holdProgress == null)
            return;
        holdProgress.localScale = new Vector3(Mathf.Clamp01(progress), 1f, 1f);
        if (!holdProgress.gameObject.activeSelf)
            holdProgress.gameObject.SetActive(true);
    }

    private void HideProgress()
    {
        if (holdProgress != null)
            holdProgress.gameObject.SetActive(false);
    }

    private void CancelPress()
    {
        armed = false;
        held = false;
        releaseFrame = -1;
        HideProgress();
    }

    private void OnDisable() => CancelPress();

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            CancelPress();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            CancelPress();
    }
}
