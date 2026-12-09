using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// Main-thread only. Each change writes a complete snapshot before publishing it.
public static class PlayerSaveService
{
    private const int Version = 1;
    private static PlayerSaveData current;
    private static int activeSlot = -1;
    private static readonly string[] Names = { "player_save.json", "player_save.backup.json" };

    [Serializable]
    private sealed class Envelope
    {
        public string payload;
        public string checksum;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntime()
    {
        current = null;
        activeSlot = -1;
    }

    internal static PlayerSaveData Data
    {
        get { EnsureLoaded(); return current; }
    }

    public static string SaveDirectory => Path.Combine(Application.persistentDataPath, "PlayerSave");
    public static string ExportJson() => JsonUtility.ToJson(Data, true);
    private static string SlotPath(int slot) => Path.Combine(SaveDirectory, Names[slot]);

    private static string Checksum(string value)
    {
        using (SHA256 sha = SHA256.Create())
        {
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }
    }

    private static PlayerSaveData ReadSlot(int slot)
    {
        string path = SlotPath(slot);
        if (!File.Exists(path)) return null;
        try
        {
            Envelope envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            if (envelope == null || string.IsNullOrEmpty(envelope.payload) ||
                envelope.checksum != Checksum(envelope.payload))
                throw new InvalidDataException("Invalid save checksum.");
            PlayerSaveData data = JsonUtility.FromJson<PlayerSaveData>(envelope.payload);
            if (data == null) throw new InvalidDataException("Empty save.");
            if (data.schemaVersion > Version)
                throw new NotSupportedException("Save requires a newer game version.");
            if (data.schemaVersion != Version || data.revision <= 0 || data.coins < 0 ||
                data.revealPieceHints < 0 || data.emptyCellsHints < 0 ||
                data.totalPiecesPlaced < 0 || data.totalHintsUsed < 0 ||
                data.dailyLevels < 0 || data.dailyHints < 0 || data.dailyDate == null ||
                data.levels == null || data.tutorialSteps == null ||
                data.achievementClaims == null || data.dailyClaims == null)
                throw new InvalidDataException("Invalid player data.");
            return data;
        }
        catch (NotSupportedException) { throw; }
        catch (Exception ex)
        {
            Debug.LogWarning("PlayerSave: cannot read " + path + ": " + ex.Message);
            return null;
        }
    }

    private static void EnsureLoaded()
    {
        if (current != null) return;
        PlayerSaveData first = ReadSlot(0);
        PlayerSaveData second = ReadSlot(1);
        if (first != null || second != null)
        {
            activeSlot = second != null && (first == null || second.revision > first.revision) ? 1 : 0;
            current = activeSlot == 0 ? first : second;
            if (current.revealPieceHints > PlayerResources.MaxHintCount || current.emptyCellsHints > PlayerResources.MaxHintCount)
            {
                // Migrate pre-limit saves without mutating the last valid snapshot.
                Commit(d => { });
            }
            return;
        }
        // Never silently overwrite damaged files with a new profile.
        if (File.Exists(SlotPath(0)) || File.Exists(SlotPath(1)))
            throw new InvalidDataException("PlayerSave: both save slots are unreadable. Preserve the files for recovery.");
        WriteSnapshot(MigrateLegacy());
    }

    // Replace the older slot, never the current valid slot. A failed write leaves
    // the latest committed data available. The checksum detects damaged payloads,
    // not cheating or malicious edits.
    private static void WriteSnapshot(PlayerSaveData candidate)
    {
        candidate.revealPieceHints = Mathf.Clamp(candidate.revealPieceHints, 0, PlayerResources.MaxHintCount);
        candidate.emptyCellsHints = Mathf.Clamp(candidate.emptyCellsHints, 0, PlayerResources.MaxHintCount);
        candidate.schemaVersion = Version;
        candidate.revision = checked((current == null ? 0L : current.revision) + 1L);
        string payload = JsonUtility.ToJson(candidate);
        string json = JsonUtility.ToJson(new Envelope { payload = payload, checksum = Checksum(payload) });
        int nextSlot = activeSlot == 0 ? 1 : 0;
        string path = SlotPath(nextSlot);
        string temp = path + ".tmp";
        Directory.CreateDirectory(SaveDirectory);
        using (FileStream stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
        if (File.Exists(path)) File.Delete(path);
        File.Move(temp, path);
        current = candidate;
        activeSlot = nextSlot;
    }

    internal static void Commit(Action<PlayerSaveData> change)
    {
        PlayerSaveData copy = JsonUtility.FromJson<PlayerSaveData>(JsonUtility.ToJson(Data));
        change(copy);
        WriteSnapshot(copy);
    }
    internal static int AddNonNegative(int value, int amount)
    {
        return (int)Math.Min(int.MaxValue, (long)Math.Max(0, value) + Math.Max(0, amount));
    }
    private static int LegacyInt(string key, int fallback = 0) => Math.Max(0, PlayerPrefs.GetInt(key, fallback));
    private static bool LegacyFlag(string key) => PlayerPrefs.GetInt(key, 0) == 1;
    private static List<string> LegacyClaims(string key)
    {
        var result = new List<string>();
        foreach (string token in PlayerPrefs.GetString(key, "").Split('|'))
        {
            string id = token.Trim();
            if (id.Length > 0 && !result.Contains(id)) result.Add(id);
        }
        return result;
    }
    private static PlayerSaveData MigrateLegacy()
    {
        var data = new PlayerSaveData
        {
            coins = LegacyInt("Puzzle_Player_Coins"),
            revealPieceHints = LegacyInt("Puzzle_Hints_RevealPiece", 2),
            emptyCellsHints = LegacyInt("Puzzle_Hints_EmptyCells", 2),
            totalPiecesPlaced = LegacyInt("Puzzle_Stats_TotalPiecesPlaced"),
            totalHintsUsed = LegacyInt("Puzzle_Stats_TotalHintsUsed"),
            dailyDate = PlayerPrefs.GetString("Puzzle_Stats_DailyDate", ""),
            dailyLevels = LegacyInt("Puzzle_Stats_DailyLevels"),
            dailyHints = LegacyInt("Puzzle_Stats_DailyHints"),
            achievementClaims = LegacyClaims("Puzzle_Task_AchievementClaims"),
            dailyClaims = LegacyClaims("Puzzle_Task_DailyClaims"),
            tutorialCompleted = LegacyFlag("Puzzle_Tutorial_Completed"),
            adsRemoved = LegacyFlag("Puzzle_Ads_Removed")
        };
        foreach (TutorialStep step in Enum.GetValues(typeof(TutorialStep)))
            if (LegacyFlag("Puzzle_Tutorial_" + step)) data.tutorialSteps.Add((int)step);
        ResetDailyIfNeeded(data);
        return data;
    }

    // PlayerPrefs cannot enumerate keys. Import known level IDs from LevelDatabase,
    // and support a fallback level opened directly from the editor.
    internal static LevelSaveEntry FindLevel(PlayerSaveData data, int number)
    {
        return data.levels.Find(e => e != null && e.levelNumber == number);
    }
    internal static LevelSaveEntry GetOrImportLevel(PlayerSaveData data, int number)
    {
        LevelSaveEntry entry = FindLevel(data, number);
        if (entry != null) return entry;
        string suffix = number.ToString(CultureInfo.InvariantCulture);
        entry = new LevelSaveEntry
        {
            levelNumber = number,
            unlocked = LegacyFlag("Puzzle_Level_Unlocked_" + suffix),
            completed = LegacyFlag("Puzzle_Level_Completed_" + suffix),
            tripleRewardClaimed = LegacyFlag("Puzzle_Level_TripleRewardClaimed_" + suffix)
        };
        data.levels.Add(entry);
        return entry;
    }
    internal static LevelSaveEntry ReadLevel(int number)
    {
        if (number <= 0) return null;
        if (FindLevel(Data, number) == null)
            Commit(d => GetOrImportLevel(d, number));
        return FindLevel(Data, number);
    }
    public static void ImportLegacyLevels(LevelDatabase database)
    {
        if (database == null || database.Levels == null) return;
        var missing = new List<int>();
        foreach (LevelData level in database.Levels)
            if (level != null && level.LevelNumber > 0 && FindLevel(Data, level.LevelNumber) == null && !missing.Contains(level.LevelNumber))
                missing.Add(level.LevelNumber);
        if (missing.Count == 0) return;
        Commit(d => { foreach (int number in missing) GetOrImportLevel(d, number); });
    }
    private static string Today => DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    internal static void ResetDailyIfNeeded(PlayerSaveData data)
    {
        string today = Today;
        if (data.dailyDate == today) return;
        data.dailyDate = today;
        data.dailyLevels = 0;
        data.dailyHints = 0;
        data.dailyClaims.Clear();
    }
    internal static void EnsureDailyReset()
    {
        if (Data.dailyDate != Today) Commit(ResetDailyIfNeeded);
    }

    // Atomic gameplay operations.
    public static int CompleteLevelAndReward(int levelNumber, int nextLevelNumber, int reward)
    {
        if (levelNumber <= 0) return 0;
        int granted = 0;
        Commit(d =>
        {
            ResetDailyIfNeeded(d);
            LevelSaveEntry level = GetOrImportLevel(d, levelNumber);
            if (!level.completed)
            {
                granted = Math.Min(Math.Max(0, reward), int.MaxValue - d.coins);
                d.coins += granted;
            }
            level.completed = true;
            d.dailyLevels = AddNonNegative(d.dailyLevels, 1);
            if (nextLevelNumber > 0) GetOrImportLevel(d, nextLevelNumber).unlocked = true;
        });
        return granted;
    }
    public static bool TryGrantTripleReward(int levelNumber, int bonus)
    {
        LevelSaveEntry level = ReadLevel(levelNumber);
        if (level == null || !level.completed || level.tripleRewardClaimed) return false;
        Commit(d =>
        {
            FindLevel(d, levelNumber).tripleRewardClaimed = true;
            d.coins = AddNonNegative(d.coins, bonus);
        });
        return true;
    }
    public static bool TryClaimTaskReward(string taskId, TaskCategory category, int reward)
    {
        if (string.IsNullOrWhiteSpace(taskId) || taskId.Contains("|")) return false;
        string id = taskId.Trim();
        if (category == TaskCategory.Daily) EnsureDailyReset();
        if (Claims(Data, category).Contains(id)) return false;
        Commit(d =>
        {
            Claims(d, category).Add(id);
            d.coins = AddNonNegative(d.coins, reward);
        });
        return true;
    }
    internal static List<string> Claims(PlayerSaveData data, TaskCategory category) =>
        category == TaskCategory.Daily ? data.dailyClaims : data.achievementClaims;
    internal static bool ValidHint(HintType type) => type == HintType.RevealPiece || type == HintType.RevealEmptyCells;
    internal static int GetHints(PlayerSaveData data, HintType type) =>
        type == HintType.RevealPiece ? data.revealPieceHints : type == HintType.RevealEmptyCells ? data.emptyCellsHints : 0;
    internal static void SetHints(PlayerSaveData data, HintType type, int amount)
    {
        amount = Mathf.Clamp(amount, 0, PlayerResources.MaxHintCount);
        if (type == HintType.RevealPiece) data.revealPieceHints = amount;
        else if (type == HintType.RevealEmptyCells) data.emptyCellsHints = amount;
    }
    public static bool TryBuyHints(HintType type, int quantity, int totalPrice)
    {
        if (!ValidHint(type) || quantity <= 0 || totalPrice < 0 || Data.coins < totalPrice ||
            quantity > PlayerResources.GetRemainingHintCapacity(type)) return false;
        Commit(d => { d.coins -= totalPrice; SetHints(d, type, GetHints(d, type) + quantity); });
        return true;
    }
    public static bool TryUseHint(HintType type)
    {
        if (!ValidHint(type) || GetHints(Data, type) <= 0) return false;
        Commit(d =>
        {
            ResetDailyIfNeeded(d);
            SetHints(d, type, GetHints(d, type) - 1);
            d.totalHintsUsed = AddNonNegative(d.totalHintsUsed, 1);
            d.dailyHints = AddNonNegative(d.dailyHints, 1);
        });
        return true;
    }
}
