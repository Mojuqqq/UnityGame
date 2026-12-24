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
    [SerializeField] private TMP_Text minusSymbol;
    [SerializeField] private TMP_Text plusSymbol;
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
    [SerializeField] private Sprite lightRevealPieceIcon;
    [SerializeField] private Sprite lightEmptyCellsIcon;
    [Header("Prices")]
    [SerializeField, Min(1)] private int revealPiecePrice = 50;
    [SerializeField, Min(1)] private int emptyCellsPrice = 30;
    [Header("Rewarded Ad")]
    [SerializeField, Min(1)] private int adRewardAmount = 1;
    [Tooltip("Пока рекламный SDK не подключён, кнопка рекламы сразу выдаёт награду.")]
    [SerializeField] private bool simulateRewardedAd = true;

    private HintType selectedType = HintType.RevealPiece;
    private int selectedQuantity = 1;
    private bool updatingQuantity;
    private int observedCoins = -1;
    private int observedRevealCount = -1;
    private int observedEmptyCount = -1;

    private void OnEnable() { GameSettings.ThemeChanged += RefreshHintIcon; RefreshHintIcon(); }
    private void OnDisable() => GameSettings.ThemeChanged -= RefreshHintIcon;

    private void RefreshHintIcon()
    {
        if (selectedHintIcon == null) return;
        selectedHintIcon.sprite = GetHintIcon(selectedType);
        selectedHintIcon.preserveAspect = true;
        selectedHintIcon.color = GameSettings.LightTheme ? ThemeColors.SoftIcon : Color.white;
    }

    private void Start()
    {
        if (quantitySlider != null)
        {
            quantitySlider.wholeNumbers = true;
            quantitySlider.onValueChanged.AddListener(OnQuantityChanged);
        }
        HideShopImmediate();
        RefreshAllUI();
    }

    private void OnDestroy()
    {
        if (quantitySlider != null)
            quantitySlider.onValueChanged.RemoveListener(OnQuantityChanged);
    }

    // Other shops, rewards and tasks may change the balance while this popup
    // is open. Rebuild only when the actual saved resources change.
    private void LateUpdate()
    {
        if (shopPopup == null || !shopPopup.activeInHierarchy) return;
        if (observedCoins != PlayerResources.GetCoins() ||
            observedRevealCount != PlayerResources.GetHintCount(HintType.RevealPiece) ||
            observedEmptyCount != PlayerResources.GetHintCount(HintType.RevealEmptyCells))
            RefreshAllUI();
    }

    public void OpenRevealPieceShop() => OpenShop(HintType.RevealPiece);
    public void OpenEmptyCellsShop() => OpenShop(HintType.RevealEmptyCells);

    private void OpenShop(HintType type)
    {
        selectedType = type;
        selectedQuantity = 1;
        RefreshAllUI();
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

    // The only purchase limit: what the current balance can buy, capped
    // by the unused inventory capacity for this particular hint type.
    private int GetMaximumQuantity()
    {
        int affordable = Mathf.Max(0, PlayerResources.GetCoins()) / GetUnitPrice(selectedType);
        int remaining = Mathf.Max(0, PlayerResources.GetRemainingHintCapacity(selectedType));
        return Mathf.Min(affordable, remaining);
    }

    public void OnQuantityChanged(float value)
    {
        if (updatingQuantity) return;
        selectedQuantity = Mathf.RoundToInt(value);
        RefreshPopup();
    }

    public void IncreaseQuantity()
    {
        if (selectedQuantity < GetMaximumQuantity()) selectedQuantity++;
        RefreshPopup();
    }

    public void DecreaseQuantity()
    {
        if (selectedQuantity > 1) selectedQuantity--;
        RefreshPopup();
    }

    public void BuySelectedHints()
    {
        int quantity = selectedQuantity;
        // Re-check on click, before multiplying or modifying the save.
        // Never silently buy a smaller amount if the balance changed.
        if (quantity <= 0 || quantity > GetMaximumQuantity())
        {
            RefreshAllUI();
            return;
        }

        // The maximum is already bounded by balance / price, so the
        // multiplication cannot overflow an int.
        int totalPrice = GetUnitPrice(selectedType) * quantity;
        if (!PlayerSaveService.TryBuyHints(selectedType, quantity, totalPrice))
        {
            RefreshAllUI();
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
        observedCoins = PlayerResources.GetCoins();
        observedRevealCount = PlayerResources.GetHintCount(HintType.RevealPiece);
        observedEmptyCount = PlayerResources.GetHintCount(HintType.RevealEmptyCells);
        if (revealPieceCountText != null)
            revealPieceCountText.text = observedRevealCount.ToString();
        if (emptyCellsCountText != null)
            emptyCellsCountText.text = observedEmptyCount.ToString();
        RefreshPopup();
    }

    private void RefreshPopup()
    {
        if (updatingQuantity) return;
        int capacity = Mathf.Max(0, PlayerResources.GetRemainingHintCapacity(selectedType));
        int maximum = GetMaximumQuantity();
        int minimum = maximum > 0 ? 1 : 0;
        selectedQuantity = Mathf.Clamp(selectedQuantity, minimum, maximum);

        if (quantitySlider != null)
        {
            updatingQuantity = true;
            try
            {
                // When maximum is zero, lower min first. When it becomes
                // positive again, raise max first so min never exceeds max.
                if (maximum == 0) quantitySlider.minValue = 0;
                quantitySlider.maxValue = maximum;
                quantitySlider.minValue = minimum;
                quantitySlider.SetValueWithoutNotify(selectedQuantity);
                quantitySlider.interactable = maximum > minimum;
            }
            finally { updatingQuantity = false; }
        }

        // A lack of coins does not disable the free rewarded-ad route.
        if (rewardedAdButton != null)
            rewardedAdButton.interactable = capacity >= adRewardAmount;

        int totalPrice = GetUnitPrice(selectedType) * selectedQuantity;
        int owned = PlayerResources.GetHintCount(selectedType);
        RefreshHintIcon();
        if (descriptionText != null)
            descriptionText.text = selectedType == HintType.RevealPiece
                ? "Показывает правильное расположение одной фигуры на игровом поле."
                : "Отмечает клетки, которые должны остаться пустыми.";

        // The inventory ceiling is intentionally not shown.
        if (ownedText != null) ownedText.text = $"В наличии: <b>{owned}</b>";
        if (quantityText != null) quantityText.text = selectedQuantity.ToString();
        if (costText != null) costText.text = totalPrice.ToString();
        if (priceCoinIcon != null) priceCoinIcon.gameObject.SetActive(true);

        SetQuantityButton(minusButton, minusSymbol, selectedQuantity > minimum);
        SetQuantityButton(plusButton, plusSymbol, selectedQuantity < maximum);
        if (buyButton != null) buyButton.interactable = selectedQuantity > 0;

        CoinRewardAnimator.RefreshCounter(coinsText);
    }

    private static void SetQuantityButton(Button button, TMP_Text symbol, bool available)
    {
        if (button != null) button.interactable = available;
        if (symbol != null)
        {
            // ThemeGraphic preserves this alpha when the theme changes.
            Color color = symbol.color;
            color.a = available ? 1f : 0.42f;
            symbol.color = color;
        }
    }

    private int GetUnitPrice(HintType type)
    {
        return Mathf.Max(1, type == HintType.RevealPiece ? revealPiecePrice : emptyCellsPrice);
    }

    private Sprite GetHintIcon(HintType type)
    {
        switch (type)
        {
            case HintType.RevealPiece: return GameSettings.LightTheme && lightRevealPieceIcon != null ? lightRevealPieceIcon : revealPieceIcon;
            case HintType.RevealEmptyCells: return GameSettings.LightTheme && lightEmptyCellsIcon != null ? lightEmptyCellsIcon : emptyCellsIcon;
        }
        return null;
    }
}
