using System;

public static class MoneyShopRewardService
{
    public static event Action RewardsChanged;

    public static bool CanGrant(MoneyShopProductDefinition product)
    {
        return product != null &&
            product.RevealPieceHints <= PlayerResources.GetRemainingHintCapacity(HintType.RevealPiece) &&
            product.EmptyCellsHints <= PlayerResources.GetRemainingHintCapacity(HintType.RevealEmptyCells);
    }

    // This is the existing local grant path, not purchase verification.
    // Real IAP must call a verified, idempotent transaction service later.
    public static void Grant(MoneyShopProductDefinition product)
    {
        if (!CanGrant(product))
        {
            UnityEngine.Debug.LogWarning("MoneyShop: product exceeds hint inventory capacity.");
            return;
        }
        PlayerSaveService.Commit(d =>
        {
            d.coins = PlayerSaveService.AddNonNegative(d.coins, product.Coins);
            PlayerSaveService.SetHints(d, HintType.RevealPiece, d.revealPieceHints + product.RevealPieceHints);
            PlayerSaveService.SetHints(d, HintType.RevealEmptyCells, d.emptyCellsHints + product.EmptyCellsHints);
            if (product.RemoveAds) d.adsRemoved = true;
        });
        RewardsChanged?.Invoke();
    }
}
