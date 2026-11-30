public static class ProgressManager
{
    public static bool IsLevelUnlocked(int levelNumber) => PlayerSaveService.ReadLevel(levelNumber)?.unlocked == true;
    public static bool IsLevelCompleted(int levelNumber) => PlayerSaveService.ReadLevel(levelNumber)?.completed == true;
    public static bool IsTripleRewardClaimed(int levelNumber) => PlayerSaveService.ReadLevel(levelNumber)?.tripleRewardClaimed == true;

    public static void UnlockLevel(int levelNumber)
    {
        if (levelNumber <= 0 || IsLevelUnlocked(levelNumber)) return;
        PlayerSaveService.Commit(d => PlayerSaveService.GetOrImportLevel(d, levelNumber).unlocked = true);
    }

    public static void CompleteLevel(int levelNumber)
    {
        if (levelNumber <= 0 || IsLevelCompleted(levelNumber)) return;
        PlayerSaveService.Commit(d => PlayerSaveService.GetOrImportLevel(d, levelNumber).completed = true);
    }

    public static void MarkTripleRewardClaimed(int levelNumber)
    {
        if (levelNumber <= 0 || IsTripleRewardClaimed(levelNumber)) return;
        PlayerSaveService.Commit(d => PlayerSaveService.GetOrImportLevel(d, levelNumber).tripleRewardClaimed = true);
    }

    public static LevelData GetCurrentPlayableLevel(LevelDatabase database)
    {
        if (database == null || database.Levels == null) return null;
        PlayerSaveService.ImportLegacyLevels(database);
        foreach (LevelData level in database.Levels)
        {
            if (level == null || IsLevelCompleted(level.LevelNumber)) continue;
            UnlockLevel(level.LevelNumber);
            return level;
        }
        return null;
    }

    public static int GetCompletedLevelCount(LevelDatabase database)
    {
        if (database == null || database.Levels == null) return 0;
        PlayerSaveService.ImportLegacyLevels(database);
        int count = 0;
        foreach (LevelData level in database.Levels)
            if (level != null && IsLevelCompleted(level.LevelNumber)) count++;
        return count;
    }

    public static bool AreAllLevelsCompleted(LevelDatabase database) =>
        database != null && database.Count > 0 && GetCompletedLevelCount(database) >= database.Count;

    public static void ResetProgress(LevelDatabase database)
    {
        if (database == null || database.Levels == null) return;
        PlayerSaveService.Commit(d =>
        {
            foreach (LevelData level in database.Levels)
            {
                if (level == null || level.LevelNumber <= 0) continue;
                LevelSaveEntry entry = PlayerSaveService.GetOrImportLevel(d, level.LevelNumber);
                entry.unlocked = false;
                entry.completed = false;
                entry.tripleRewardClaimed = false;
            }
        });
    }
}
