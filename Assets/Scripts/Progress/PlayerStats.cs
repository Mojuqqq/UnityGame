using System;

public static class PlayerStats
{
    public static void EnsureDailyReset() => PlayerSaveService.EnsureDailyReset();
    public static int GetTotalPiecesPlaced() => PlayerSaveService.Data.totalPiecesPlaced;
    public static int GetTotalHintsUsed() => PlayerSaveService.Data.totalHintsUsed;

    public static int GetDailyLevelsCompleted()
    {
        EnsureDailyReset();
        return PlayerSaveService.Data.dailyLevels;
    }

    public static int GetDailyHintsUsed()
    {
        EnsureDailyReset();
        return PlayerSaveService.Data.dailyHints;
    }

    public static void RecordPiecePlaced()
    {
        PlayerSaveService.Commit(d => d.totalPiecesPlaced = PlayerSaveService.AddNonNegative(d.totalPiecesPlaced, 1));
    }

    public static void RecordLevelCompletedToday()
    {
        PlayerSaveService.Commit(d =>
        {
            PlayerSaveService.ResetDailyIfNeeded(d);
            d.dailyLevels = PlayerSaveService.AddNonNegative(d.dailyLevels, 1);
        });
    }

    public static void RecordHintUsed()
    {
        PlayerSaveService.Commit(d =>
        {
            PlayerSaveService.ResetDailyIfNeeded(d);
            d.totalHintsUsed = PlayerSaveService.AddNonNegative(d.totalHintsUsed, 1);
            d.dailyHints = PlayerSaveService.AddNonNegative(d.dailyHints, 1);
        });
    }

    public static bool IsTaskRewardClaimed(string taskId, TaskCategory category)
    {
        if (category == TaskCategory.Daily) EnsureDailyReset();
        return !string.IsNullOrWhiteSpace(taskId) &&
            PlayerSaveService.Claims(PlayerSaveService.Data, category).Contains(taskId.Trim());
    }

    public static void MarkTaskRewardClaimed(string taskId, TaskCategory category)
    {
        if (string.IsNullOrWhiteSpace(taskId) || taskId.Contains("|")) return;
        if (IsTaskRewardClaimed(taskId, category)) return;
        PlayerSaveService.Commit(d => PlayerSaveService.Claims(d, category).Add(taskId.Trim()));
    }

    public static void ResetForTesting()
    {
        PlayerSaveService.Commit(d =>
        {
            d.totalPiecesPlaced = 0;
            d.totalHintsUsed = 0;
            d.dailyDate = "";
            d.dailyLevels = 0;
            d.dailyHints = 0;
            d.achievementClaims.Clear();
            d.dailyClaims.Clear();
            PlayerSaveService.ResetDailyIfNeeded(d);
        });
    }
}
