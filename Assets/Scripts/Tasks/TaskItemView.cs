using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TaskItemView : MonoBehaviour
{
    // Existing serialized field names are preserved for prefab compatibility.
    [Header("Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text rewardText;

    [Header("Claim Button")]
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimButtonText;

    [Header("Progress Bar")]
    [SerializeField] private RoundedImage progressFill;

    [Header("Task Icon (Optional)")]
    [SerializeField] private Image taskIcon;
    [SerializeField] private Sprite piecesIcon;
    [SerializeField] private Sprite levelsIcon;
    [SerializeField] private Sprite hintsIcon;
    [SerializeField] private Sprite softPiecesIcon;
    [SerializeField] private Sprite softLevelsIcon;
    [SerializeField] private Sprite softHintsIcon;
    [SerializeField] private Sprite softClaimedIcon;
    [SerializeField] private Sprite softLockedIcon;


    [Header("Card Backgrounds (Optional)")]
    [SerializeField] private GameObject normalBackground;
    [SerializeField] private GameObject readyBackground;

    [Header("Claim Button Backgrounds (Optional)")]
    [SerializeField] private GameObject readyButtonBackground;
    [SerializeField] private GameObject claimedButtonBackground;
    [SerializeField] private GameObject lockedButtonBackground;

    [Header("Status Icon (Optional)")]
    [SerializeField] private Image statusIcon;
    [SerializeField] private Sprite claimedIcon;
    [SerializeField] private Sprite lockedIcon;

    [Header("Claim Text Colors (Both Themes)")]
    [SerializeField] private Color readyTextColor = new Color32(18, 45, 50, 255);
    [SerializeField] private Color claimedTextColor = new Color32(225, 240, 236, 255);
    [SerializeField] private Color lockedTextColor = new Color32(222, 228, 233, 255);

    private TaskDefinition taskDefinition;
    private Action<TaskDefinition> claimCallback;
    private bool canClaim;
    private bool lastRewardClaimed;

    private void OnEnable() { GameSettings.ThemeChanged += RefreshTheme; RefreshTheme(); }
    private void OnDisable() => GameSettings.ThemeChanged -= RefreshTheme;

    private void RefreshTheme()
    {
        if (taskDefinition == null) return;
        UpdateTaskIcon();
        ApplyClaimTheme(lastRewardClaimed);
    }

    private void ApplyClaimTheme(bool rewardClaimed)
    {
        if (claimButtonText != null)
            claimButtonText.color = GameSettings.LightTheme
                ? (canClaim ? ThemeColors.LightTealInk : rewardClaimed ? ThemeColors.LightTealInk : ThemeColors.Ink)
                : rewardClaimed ? claimedTextColor : canClaim ? readyTextColor : lockedTextColor;
        if (statusIcon == null) return;
        Sprite claimed = GameSettings.LightTheme && softClaimedIcon != null ? softClaimedIcon : claimedIcon;
        Sprite locked = GameSettings.LightTheme && softLockedIcon != null ? softLockedIcon : lockedIcon;
        Sprite icon = rewardClaimed ? claimed : canClaim ? null : locked;
        statusIcon.sprite = icon;
        statusIcon.color = GameSettings.LightTheme ? (rewardClaimed ? ThemeColors.LightTealInk : ThemeColors.SoftIcon) : Color.white;
        statusIcon.preserveAspect = true;
        statusIcon.gameObject.SetActive(icon != null);
    }

    public RectTransform RewardOrigin => rewardText != null
        ? rewardText.rectTransform
        : transform as RectTransform;

    public void Initialize(TaskDefinition definition, int currentProgress,
        bool rewardClaimed, Action<TaskDefinition> onClaim)
    {
        taskDefinition = definition;
        claimCallback = onClaim;
        canClaim = false;

        if (claimButton != null)
        {
            claimButton.onClick.RemoveListener(OnClaimClicked);
            claimButton.onClick.AddListener(OnClaimClicked);
        }

        Refresh(currentProgress, rewardClaimed);
    }

    public void Refresh(int currentProgress, bool rewardClaimed)
    {
        if (taskDefinition == null) return;

        int target = taskDefinition.Target;
        int visibleProgress = rewardClaimed ? target : Mathf.Clamp(currentProgress, 0, target);
        bool completed = currentProgress >= target;
        canClaim = completed && !rewardClaimed;
        lastRewardClaimed = rewardClaimed;

        if (titleText != null) titleText.text = taskDefinition.Title;
        if (progressText != null) progressText.text = $"{visibleProgress} / {target}";
        if (rewardText != null) rewardText.text = $"+{taskDefinition.RewardCoins}";
        if (progressFill != null) progressFill.Progress = (float)visibleProgress / target;

        UpdateTaskIcon();

        // A ready background is a separate graphic, not a theme override.
        // Each background can have its own Dark/Light presets.
        bool useReadyCard = canClaim && readyBackground != null;
        SetVisible(normalBackground, !useReadyCard);
        SetVisible(readyBackground, useReadyCard);

        SetVisible(readyButtonBackground, canClaim);
        SetVisible(claimedButtonBackground, rewardClaimed);
        SetVisible(lockedButtonBackground, !completed && !rewardClaimed);

        if (claimButton != null) claimButton.interactable = canClaim;
        if (claimButtonText != null)
        {
            claimButtonText.text = rewardClaimed ? "ПОЛУЧЕНО" : canClaim ? "ПОЛУЧИТЬ" : "НЕ ГОТОВО";
        }
        ApplyClaimTheme(rewardClaimed);
    }

    private void UpdateTaskIcon()
    {
        if (taskIcon == null) return;
        Sprite icon = null;
        switch (taskDefinition.Condition)
        {
            case TaskCondition.TotalPiecesPlaced:
                icon = GameSettings.LightTheme && softPiecesIcon != null ? softPiecesIcon : piecesIcon;
                break;
            case TaskCondition.LevelsCompleted:
            case TaskCondition.DailyLevelsCompleted:
                icon = GameSettings.LightTheme && softLevelsIcon != null ? softLevelsIcon : levelsIcon;
                break;
            case TaskCondition.TotalHintsUsed:
            case TaskCondition.DailyHintsUsed:
                icon = GameSettings.LightTheme && softHintsIcon != null ? softHintsIcon : hintsIcon;
                break;
        }
        taskIcon.sprite = icon;
        taskIcon.color = GameSettings.LightTheme ? ThemeColors.SoftIcon : Color.white;
        taskIcon.preserveAspect = true;
        taskIcon.enabled = icon != null;
    }

    private static void SetVisible(GameObject obj, bool visible)
    {
        if (obj != null && obj.activeSelf != visible) obj.SetActive(visible);
    }

    private void OnClaimClicked()
    {
        if (taskDefinition == null || !canClaim || claimButton == null || !claimButton.IsInteractable()) return;
        claimCallback?.Invoke(taskDefinition);
    }
}
