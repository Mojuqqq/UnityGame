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
    }

    public static void ResetForTesting()
    {
        PlayerSaveService.Commit(d =>
        {
            d.tutorialCompleted = false;
            d.tutorialSteps.Clear();
        });
    }
}
