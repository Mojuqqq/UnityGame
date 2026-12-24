using System;


public static class TutorialEvents
{
    // =====================================================
    // EVENTS
    // =====================================================

    public static event Action
        PieceDragStarted;


    public static event Action
        PieceDragCancelled;


    public static event Action
        PiecePlaced;


    public static event Action
        PieceRotated;

    public static event Action<bool, int> PiecesReset;


    // =====================================================
    // REPORT
    // =====================================================

    public static void ReportPieceDragStarted()
    {
        PieceDragStarted?.Invoke();
    }


    public static void ReportPieceDragCancelled()
    {
        PieceDragCancelled?.Invoke();
    }


    public static void ReportPiecePlaced()
    {
        PiecePlaced?.Invoke();
    }


    public static void ReportPieceRotated()
    {
        PieceRotated?.Invoke();
    }
    public static void ReportPiecesReset(bool all, int count)
    {
        PiecesReset?.Invoke(all, count);
    }
}
