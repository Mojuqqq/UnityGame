using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HintShopController : MonoBehaviour
{
    [Header("Popup")]
    [SerializeField] private GameObject shopPopup;
    [Header("Selected Hint")]
    [SerializeField] private Image selectedHintIcon;
    [SerializeField] private TMP_Text ownedText;
    [SerializeField] private TMP_Text descriptionText;
    [Header("Quantity")]
    [SerializeField] private Slider quantitySlider;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private Image priceCoinIcon;
    [SerializeField] private Button minusButton;
    [SerializeField] private Button plusButton;
    [Header("Buttons")]
    [SerializeField] private Button buyButton;
    [SerializeField] private Button rewardedAdButton;
    [Header("Main Menu Counters")]
    [SerializeField] private TMP_Text revealPieceCountText;
    [SerializeField] private TMP_Text emptyCellsCountText;
    [SerializeField] private TMP_Text coinsText;
    [Header("Icons")]
    [SerializeField] private Sprite revealPieceIcon;
    [SerializeField] private Sprite emptyCellsIcon;
    [Header("Prices")]
    [SerializeField, Min(1)] private int revealPiecePrice = 50;
    [SerializeField, Min(1)] private int emptyCellsPrice = 30;
    [Header("Purchase")]
    [SerializeField, Min(1)] private int maxPurchaseAmount = 10;
    [Header("Rewarded Ad")]
    [SerializeField, Min(1)] private int adRewardAmount = 1;
    [Tooltip("Пока рекламный SDK не подключён, кнопка рекламы сразу выдаёт награду.")]
    [SerializeField] private bool simulateRewardedAd = true;
    private HintType selectedType = HintType.RevealPiece;
    private bool updatingQuantity;

    private void Start()
    {
        ConfigureSlider();
        HideShopImmediate();
        RefreshAllUI();
    }
    private void ConfigureSlider()
    {
        if (quantitySlider == null) return;
        quantitySlider.minValue = 1;
        quantitySlider.maxValue = maxPurchaseAmount;
        quantitySlider.wholeNumbers = true;
        quantitySlider.value = 1;
        quantitySlider.onValueChanged.AddListener(OnQuantityChanged);
    }
    public void OpenRevealPieceShop() => OpenShop(HintType.RevealPiece);
    public void OpenEmptyCellsShop() => OpenShop(HintType.RevealEmptyCells);
    private void OpenShop(HintType type)
    {
        selectedType = type;
        if (quantitySlider != null) quantitySlider.SetValueWithoutNotify(1);
        RefreshPopup();
        if (shopPopup != null)
        {
            PopupAnimator animator = shopPopup.GetComponent<PopupAnimator>();
            if (animator != null) animator.Open();
            else shopPopup.SetActive(true);
        }
    }
    public void CloseShop()
    {
        if (shopPopup == null) return;
        PopupAnimator animator = shopPopup.GetComponent<PopupAnimator>();
        if (animator != null) animator.Close();
        else shopPopup.SetActive(false);
    }
    private void HideShopImmediate()
    {
        if (shopPopup == null) return;
        PopupAnimator animator = shopPopup.GetComponent<PopupAnimator>();
        if (animator != null) animator.HideImmediate();
        else shopPopup.SetActive(false);
    }
    public void OnQuantityChanged(float value)
    {
        if (!updatingQuantity) RefreshPopup();
    }
    public void IncreaseQuantity()
    {
        if (quantitySlider == null) return;
        quantitySlider.value = Mathf.Min(quantitySlider.value + 1f, quantitySlider.maxValue);
    }
    public void DecreaseQuantity()
    {
        if (quantitySlider == null) return;
        quantitySlider.value = Mathf.Max(quantitySlider.value - 1f, quantitySlider.minValue);
    }
    private int GetSelectedQuantity()
    {
        if (quantitySlider == null) return Mathf.Min(1, PlayerResources.GetRemainingHintCapacity(selectedType));
        return Mathf.RoundToInt(quantitySlider.value);
    }
    public void BuySelectedHints()
    {
        int quantity = GetSelectedQuantity();
        int totalPrice = GetUnitPrice(selectedType) * quantity;
        bool purchased = PlayerSaveService.TryBuyHints(selectedType, quantity, totalPrice);
        if (!purchased)
        {
            RefreshPopup();
            return;
        }
        RefreshAllUI();
    }
    public void WatchAdForHint()
    {
        if (PlayerResources.GetRemainingHintCapacity(selectedType) < adRewardAmount)
        {
            RefreshPopup();
            return;
        }
        if (!simulateRewardedAd)
        {
            Debug.LogWarning("Rewarded Ad SDK is not connected yet.");
            return;
        }
        GrantAdReward();
    }
    public void GrantAdReward()
    {
        PlayerResources.AddHints(selectedType, adRewardAmount);
        RefreshAllUI();
    }
    private void RefreshAllUI()
    {
        if (revealPieceCountText != null)
            revealPieceCountText.text = PlayerResources.GetHintCount(HintType.RevealPiece).ToString();
        if (emptyCellsCountText != null)
            emptyCellsCountText.text = PlayerResources.GetHintCount(HintType.RevealEmptyCells).ToString();
        CoinRewardAnimator.RefreshCounter(coinsText);
        RefreshPopup();
    }
    private void RefreshPopup()
    {
        if (updatingQuantity) return;
        int capacity = PlayerResources.GetRemainingHintCapacity(selectedType);
        int maximum = Mathf.Min(Mathf.Max(1, maxPurchaseAmount), capacity);
        if (quantitySlider != null)
        {
            updatingQuantity = true;
            try
            {
                int previous = Mathf.RoundToInt(quantitySlider.value);
                int minimum = maximum > 0 ? 1 : 0;
                quantitySlider.minValue = minimum;
                quantitySlider.maxValue = maximum;
                quantitySlider.SetValueWithoutNotify(Mathf.Clamp(previous, minimum, maximum));
                quantitySlider.interactable = maximum > 1;
            }
            finally { updatingQuantity = false; }
        }
        if (rewardedAdButton != null) rewardedAdButton.interactable = capacity >= adRewardAmount;
        int quantity = GetSelectedQuantity();
        int unitPrice = GetUnitPrice(selectedType);
        int totalPrice = unitPrice * quantity;
        int owned = PlayerResources.GetHintCount(selectedType);
        if (selectedHintIcon != null)
        {
            selectedHintIcon.sprite = GetHintIcon(selectedType);
            selectedHintIcon.preserveAspect = true;
        }
        if (descriptionText != null)
            descriptionText.text = selectedType == HintType.RevealPiece
                ? "Показывает правильное расположение одной фигуры на игровом поле."
                : "Отмечает клетки, которые должны остаться пустыми.";
        if (ownedText != null) ownedText.text = $"В наличии: <b>{owned}</b>/{PlayerResources.MaxHintCount}";
        if (quantityText != null) quantityText.text = quantity.ToString();
        if (costText != null) costText.text = quantity > 0 ? totalPrice.ToString() : "ЛИМИТ";
        if (priceCoinIcon != null) priceCoinIcon.gameObject.SetActive(quantity > 0);
        if (minusButton != null && quantitySlider != null)
            minusButton.interactable = quantitySlider.value > quantitySlider.minValue;
        if (plusButton != null && quantitySlider != null)
            plusButton.interactable = quantitySlider.value < quantitySlider.maxValue;
        if (buyButton != null)
            buyButton.interactable = quantity > 0 && quantity <= capacity && PlayerResources.GetCoins() >= totalPrice;
        CoinRewardAnimator.RefreshCounter(coinsText);
    }
    private int GetUnitPrice(HintType type)
    {
        switch (type)
        {
            case HintType.RevealPiece: return revealPiecePrice;
            case HintType.RevealEmptyCells: return emptyCellsPrice;
        }
        return 0;
    }
    private Sprite GetHintIcon(HintType type)
    {
        switch (type)
        {
            case HintType.RevealPiece: return revealPieceIcon;
            case HintType.RevealEmptyCells: return emptyCellsIcon;
        }
        return null;
    }
}
