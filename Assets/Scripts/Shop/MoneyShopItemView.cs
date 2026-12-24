using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MoneyShopItemView : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Button buyButton;
    private MoneyShopProductDefinition product;
    private string normalPrice;
    private Action<MoneyShopProductDefinition> buyCallback;

    public bool CatalogFullWidth { get; private set; }

    private void OnEnable() { GameSettings.ThemeChanged += RefreshIconTheme; RefreshIconTheme(); }
    private void OnDisable() => GameSettings.ThemeChanged -= RefreshIconTheme;

    private void RefreshIconTheme()
    {
        if (icon == null || product == null) return;
        // Coins retain their gold colour; hint and starter glyphs are pale blue.
        bool coin = product.Id == "coins_1000" || product.Id == "coins_3000";
        icon.color = coin ? Color.white : ThemeColors.IconTint;
    }

    public void SetCatalogFullWidth(bool fullWidth)
    {
        CatalogFullWidth = fullWidth;
        if (transform.parent is RectTransform parent)
            LayoutRebuilder.MarkLayoutForRebuild(parent);
    }

    public void Initialize(MoneyShopProductDefinition definition, string displayedPrice,
        Action<MoneyShopProductDefinition> onBuy)
    {
        product = definition;
        normalPrice = displayedPrice;
        buyCallback = onBuy;
        if (product == null)
        {
            gameObject.SetActive(false);
            return;
        }
        if (icon != null)
        {
            icon.sprite = product.Icon;
            icon.preserveAspect = true;
            icon.enabled = icon.sprite != null;
            RefreshIconTheme();
        }
        if (titleText != null) titleText.text = product.Title;
        if (descriptionText != null) descriptionText.text = product.Description;
        if (priceText != null) priceText.text = displayedPrice;
        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(OnBuyClicked);
        }
        RefreshAvailability();
    }

    public void RefreshAvailability()
    {
        if (product == null) return;
        bool available = MoneyShopRewardService.CanGrant(product);
        if (buyButton != null) buyButton.interactable = available;
        if (priceText != null) priceText.text = available ? normalPrice : "ЛИМИТ";
    }

    private void OnBuyClicked()
    {
        if (product == null || !MoneyShopRewardService.CanGrant(product)) return;
        buyCallback?.Invoke(product);
    }
}
