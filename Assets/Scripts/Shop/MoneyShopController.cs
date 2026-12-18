using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[Serializable]
public class StringUnityEvent : UnityEvent<string> { }

public class MoneyShopController : MonoBehaviour
{
    [Header("Popup")]
    [SerializeField] private GameObject shopPopup;
    [Header("Products")]
    [SerializeField] private MoneyShopDatabase database;
    [SerializeField] private MoneyShopItemView itemPrefab;
    [SerializeField] private RectTransform productsContent;

    [Header("Catalog Layout (Optional)")]
    [SerializeField] private MoneyShopItemView featuredItemPrefab;
    [SerializeField] private MoneyShopItemView wideItemPrefab;
    [SerializeField] private string featuredProductId = "starter_bundle";
    [SerializeField] private string wideProductId = "coins_3000";

    [Header("Remove Ads")]
    [SerializeField] private Button removeAdsButton;
    [SerializeField] private TMP_Text removeAdsButtonText;
    [SerializeField] private TMP_Text removeAdsPriceText;
    [Header("Counters")]
    [SerializeField] private TMP_Text coinsText;
    [SerializeField] private TMP_Text revealPieceCountText;
    [SerializeField] private TMP_Text emptyCellsCountText;
    [Header("Testing")]
    [Tooltip("ON = покупка сразу выдаётся без настоящего магазина.")]
    [SerializeField] private bool simulatePurchases = true;
    [Header("Real Purchase")]
    [SerializeField] private StringUnityEvent purchaseRequested;

    private MoneyShopProductDefinition removeAdsProduct;

    private void OnEnable() => MoneyShopRewardService.RewardsChanged += OnRewardsChanged;
    private void OnDisable() => MoneyShopRewardService.RewardsChanged -= OnRewardsChanged;

    private void Start()
    {
        HideShopImmediate();
        RefreshCounters();
    }

    public void OpenShop()
    {
        if (!ValidateReferences()) return;
        PopupAnimator animator = shopPopup.GetComponent<PopupAnimator>();
        if (animator != null) animator.Open();
        else shopPopup.SetActive(true);
        BuildProducts();
        RefreshCounters();
        RefreshRemoveAdsButton();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(productsContent);
        Canvas.ForceUpdateCanvases();
        ScrollRect scroll = productsContent.GetComponentInParent<ScrollRect>();
        if (scroll != null)
        {
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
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

    private bool ValidateReferences()
    {
        if (shopPopup == null)
        {
            Debug.LogError("MoneyShopController: Shop Popup is not assigned.");
            return false;
        }
        if (database == null)
        {
            Debug.LogError("MoneyShopController: Database is not assigned.");
            return false;
        }
        if (!database.IsValid(out string errorMessage))
        {
            Debug.LogError("MoneyShopController: " + errorMessage);
            return false;
        }
        if (itemPrefab == null || productsContent == null)
        {
            Debug.LogError("MoneyShopController: Item Prefab or Products Content is not assigned.");
            return false;
        }
        return true;
    }

    private void BuildProducts()
    {
        MoneyShopCatalogLayout catalog = productsContent.GetComponent<MoneyShopCatalogLayout>();
        if (catalog != null) catalog.ClearFullWidthItems();
        ClearProducts();
        removeAdsProduct = null;
        MoneyShopProductDefinition featured = null;
        MoneyShopProductDefinition wide = null;
        var regular = new System.Collections.Generic.List<MoneyShopProductDefinition>();

        foreach (MoneyShopProductDefinition product in database.Products)
        {
            if (product == null) continue;
            if (product.Placement == MoneyShopProductPlacement.RemoveAds)
            {
                removeAdsProduct = product;
                continue;
            }
            if (catalog != null && product.Id == featuredProductId)
                featured = product;
            else if (catalog != null && product.Id == wideProductId)
                wide = product;
            else
                regular.Add(product);
        }

        // Each database entry is instantiated once; feature/wide are only visual placements.
        if (featured != null) CreateItem(featured, featuredItemPrefab, catalog, true);
        foreach (var product in regular) CreateItem(product, itemPrefab, catalog, false);
        if (wide != null) CreateItem(wide, wideItemPrefab, catalog, true);
        Debug.Log($"MoneyShop: created {regular.Count + (featured != null ? 1 : 0) + (wide != null ? 1 : 0)} product cards.");
    }

    private void CreateItem(MoneyShopProductDefinition product, MoneyShopItemView prefab,
        MoneyShopCatalogLayout catalog, bool fullWidth)
    {
        if (prefab == null)
        {
            Debug.LogWarning($"MoneyShop: missing special prefab for {product.Id}; using Item Prefab.");
            prefab = itemPrefab;
        }
        MoneyShopItemView item = Instantiate(prefab, productsContent);
        if (catalog != null) catalog.SetFullWidth(item.transform as RectTransform, fullWidth);
        item.Initialize(product, product.FallbackPriceText, RequestPurchase);
    }

    private void ClearProducts()
    {
        for (int i = productsContent.childCount - 1; i >= 0; i--)
        {
            GameObject child = productsContent.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    private void RequestPurchase(MoneyShopProductDefinition product)
    {
        if (product == null) return;
        if (!MoneyShopRewardService.CanGrant(product))
        {
            Debug.LogWarning("MoneyShop: insufficient hint inventory capacity.");
            return;
        }
        if (simulatePurchases)
        {
            Debug.Log($"SIMULATED PURCHASE: {product.StoreProductId}");
            MoneyShopRewardService.Grant(product);
            return;
        }
        purchaseRequested?.Invoke(product.StoreProductId);
    }

    public void BuyRemoveAds()
    {
        if (removeAdsProduct == null || PlayerEntitlements.AreAdsRemoved()) return;
        RequestPurchase(removeAdsProduct);
    }

    private void RefreshRemoveAdsButton()
    {
        if (removeAdsButton == null) return;
        if (removeAdsProduct == null)
        {
            removeAdsButton.gameObject.SetActive(false);
            return;
        }
        removeAdsButton.gameObject.SetActive(true);
        bool owned = PlayerEntitlements.AreAdsRemoved();
        bool available = MoneyShopRewardService.CanGrant(removeAdsProduct);
        removeAdsButton.interactable = !owned && available;
        if (removeAdsButtonText != null)
            removeAdsButtonText.text = owned ? "РЕКЛАМА ОТКЛЮЧЕНА" : removeAdsProduct.Title;
        if (removeAdsPriceText != null)
            removeAdsPriceText.text = owned ? "КУПЛЕНО" : available ? removeAdsProduct.FallbackPriceText : "ЛИМИТ";
    }

    private void RefreshCounters()
    {
        CoinRewardAnimator.RefreshCounter(coinsText);
        if (revealPieceCountText != null)
            revealPieceCountText.text = PlayerResources.GetHintCount(HintType.RevealPiece).ToString();
        if (emptyCellsCountText != null)
            emptyCellsCountText.text = PlayerResources.GetHintCount(HintType.RevealEmptyCells).ToString();
    }

    private void OnRewardsChanged()
    {
        if (productsContent != null)
            foreach (var item in productsContent.GetComponentsInChildren<MoneyShopItemView>(true))
                item.RefreshAvailability();
        RefreshCounters();
        RefreshRemoveAdsButton();
    }
}
