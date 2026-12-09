public enum HintType
{
    RevealPiece,
    RevealEmptyCells
}

public static class PlayerResources
{
    public const int MaxHintCount = 999;
    public static int GetRemainingHintCapacity(HintType type) =>
        PlayerSaveService.ValidHint(type) ? MaxHintCount - GetHintCount(type) : 0;

    public static int GetCoins() => PlayerSaveService.Data.coins;
    public static void AddCoins(int amount)
    {
        if (amount <= 0) return;
        PlayerSaveService.Commit(d => d.coins = PlayerSaveService.AddNonNegative(d.coins, amount));
    }
    public static bool TrySpendCoins(int amount)
    {
        if (amount <= 0) return true;
        if (GetCoins() < amount) return false;
        PlayerSaveService.Commit(d => d.coins -= amount);
        return true;
    }
    public static int GetHintCount(HintType type) => PlayerSaveService.GetHints(PlayerSaveService.Data, type);
    public static void AddHints(HintType type, int amount)
    {
        if (!PlayerSaveService.ValidHint(type) || amount <= 0) return;
        int granted = System.Math.Min(amount, GetRemainingHintCapacity(type));
        if (granted <= 0) return;
        PlayerSaveService.Commit(d => PlayerSaveService.SetHints(d, type, PlayerSaveService.GetHints(d, type) + granted));
    }
    public static bool TrySpendHint(HintType type)
    {
        if (GetHintCount(type) <= 0) return false;
        PlayerSaveService.Commit(d => PlayerSaveService.SetHints(d, type, PlayerSaveService.GetHints(d, type) - 1));
        return true;
    }
    public static void ResetForTesting()
    {
        PlayerSaveService.Commit(d =>
        {
            d.coins = 0;
            d.revealPieceHints = 2;
            d.emptyCellsHints = 2;
        });
    }
}
