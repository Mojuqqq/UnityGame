using System;

public static class MoneyShopRewardService
{
    public static event Action RewardsChanged;

    // This is the existing local grant path, not purchase verification.
    // Real IAP must call a verified, idempotent transaction service later.
    public static void Grant(MoneyShopProductDefinition product)
    {
        if (product == null) return;
        PlayerSaveService.Commit(d =>
        {
            d.coins = PlayerSaveService.AddNonNegative(d.coins, product.Coins);
            d.revealPieceHints = PlayerSaveService.AddNonNegative(d.revealPieceHints, product.RevealPieceHints);
            d.emptyCellsHints = PlayerSaveService.AddNonNegative(d.emptyCellsHints, product.EmptyCellsHints);
            if (product.RemoveAds) d.adsRemoved = true;
        });
        RewardsChanged?.Invoke();
    }
}
