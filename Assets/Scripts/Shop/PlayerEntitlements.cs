public static class PlayerEntitlements
{
    public static bool AreAdsRemoved() => PlayerSaveService.Data.adsRemoved;

    public static void SetAdsRemoved(bool value)
    {
        if (AreAdsRemoved() == value) return;
        PlayerSaveService.Commit(d => d.adsRemoved = value);
    }

    public static void ResetForTesting() => SetAdsRemoved(false);
}
