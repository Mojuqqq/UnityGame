using System;

public enum TutorialStep
{
    DragPiece,
    ReadHints,
    RotatePiece,
    BlockedCell,
    HintButtons,
    ResetOne,
    ResetAll
}

public static class TutorialProgress
{
    public static event Action Changed;

    public static bool IsTutorialCompleted()
    {
        // Previous versions had five lessons. Keep their IDs and recognize
        // the two new lessons without deleting the player's saved progress.
        foreach (TutorialStep step in Enum.GetValues(typeof(TutorialStep)))
            if (!IsStepCompleted(step)) return false;
        return true;
    }
    public static bool IsStepCompleted(TutorialStep step) => PlayerSaveService.Data.tutorialSteps.Contains((int)step);

    public static void MarkStepCompleted(TutorialStep step)
    {
        if (!Enum.IsDefined(typeof(TutorialStep), step) || IsStepCompleted(step)) return;
        PlayerSaveService.Commit(d =>
        {
            d.tutorialSteps.Add((int)step);
            bool all = true;
            foreach (TutorialStep value in Enum.GetValues(typeof(TutorialStep)))
                if (!d.tutorialSteps.Contains((int)value)) { all = false; break; }
            d.tutorialCompleted = all;
        });
        Changed?.Invoke();
    }

    public static void ResetForTesting()
    {
        PlayerSaveService.Commit(d =>
        {
            d.tutorialCompleted = false;
            d.tutorialSteps.Clear();
        });
        Changed?.Invoke();
    }
}

/// <summary>Gameplay mechanics become available at their respective tutorial lessons.
/// Later levels stay playable for existing saves; replaying early levels preserves their rules.</summary>
public static class TutorialFeatureUnlocks
{
    public const int RotationLevel = 3;
    public const int SingleResetLevel = 5;
    public const int HintButtonsLevel = 7;
    public const int FullResetLevel = 8;

    public static bool CanRotate(int levelNumber) => levelNumber >= RotationLevel;
    public static bool CanResetOne(int levelNumber) => levelNumber >= SingleResetLevel;
    public static bool CanResetAll(int levelNumber) => levelNumber >= FullResetLevel;
    public static bool CanUseHints(int levelNumber) =>
        levelNumber > HintButtonsLevel ||
        (levelNumber == HintButtonsLevel &&
         TutorialProgress.IsStepCompleted(TutorialStep.HintButtons));
}
