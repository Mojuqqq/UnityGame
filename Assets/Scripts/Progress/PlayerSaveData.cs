using System;
using System.Collections.Generic;

[Serializable]
public sealed class PlayerSaveData
{
    public int schemaVersion = 1;
    public long revision;
    public int coins;
    public int revealPieceHints = 2;
    public int emptyCellsHints = 2;
    public int totalPiecesPlaced;
    public int totalHintsUsed;
    public string dailyDate = "";
    public int dailyLevels;
    public int dailyHints;
    public List<string> achievementClaims = new List<string>();
    public List<string> dailyClaims = new List<string>();
    public List<LevelSaveEntry> levels = new List<LevelSaveEntry>();
    public bool tutorialCompleted;
    public List<int> tutorialSteps = new List<int>();
    public bool adsRemoved;
}

[Serializable]
public sealed class LevelSaveEntry
{
    public int levelNumber;
    public bool unlocked;
    public bool completed;
    public bool tripleRewardClaimed;
}
