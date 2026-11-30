using System;

public enum TutorialStep
{
    DragPiece,
    ReadHints,
    RotatePiece,
    BlockedCell,
    HintButtons
}

public static class TutorialProgress
{
    public static bool IsTutorialCompleted() => PlayerSaveService.Data.tutorialCompleted;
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
            if (all) d.tutorialCompleted = true;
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
