using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-authored tutorial UI and interactive, persistent lessons.</summary>
public class TutorialManager : MonoBehaviour
{
    [Header("Gameplay")]
    [SerializeField] private LevelManager levelManager;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private PieceSpawner pieceSpawner;
    [Header("Tutorial Targets")]
    [SerializeField] private RectTransform piecesContainer;
    [SerializeField] private RectTransform topHintsContainer;
    [SerializeField] private RectTransform rowHintsContainer;
    [SerializeField] private RectTransform gridContainer;
    [SerializeField] private RectTransform hintButtons;
    [SerializeField] private ResetPiecesButton resetButton;
    [Header("Gameplay Interaction")]
    [SerializeField] private CanvasGroup headerGroup;
    [SerializeField] private CanvasGroup boardGroup;
    [SerializeField] private CanvasGroup hintButtonsGroup;
    [SerializeField] private CanvasGroup piecePanelGroup;
    [SerializeField] private CanvasGroup dragLayerGroup;
    [Header("Tutorial UI")]
    [SerializeField] private GameObject tutorialRoot;
    [SerializeField] private RectTransform tutorialRootRect;
    [SerializeField] private RectTransform focusFrame;
    [SerializeField] private TutorialPointerAnimator pointerAnimator;
    [SerializeField] private RectTransform dimmerTop, dimmerBottom, dimmerLeft, dimmerRight;
    [SerializeField] private RectTransform messagePanel;
    [SerializeField] private TMP_Text titleText, bodyText, stepText;
    [SerializeField] private Button continueButton;
    [SerializeField] private TMP_Text continueButtonText;
    [Header("Focus Padding")]
    [SerializeField] private Vector2 dragFocusPadding = new Vector2(54, 54);
    [SerializeField] private Vector2 hintsFocusPadding = new Vector2(24, 24);
    [SerializeField] private Vector2 rotationFocusPadding = new Vector2(54, 54);
    [SerializeField] private Vector2 blockedFocusPadding = new Vector2(18, 18);
    [SerializeField] private Vector2 hintButtonsFocusPadding = new Vector2(24, 24);
    [SerializeField] private Vector2 resetFocusPadding = new Vector2(22, 22);
    [Header("Message Layout")]
    [SerializeField, Min(0)] private float messageTargetGap = 28;
    [SerializeField, Min(0)] private float messageEdgePadding = 36;
    [SerializeField, Min(100)] private float messageMaxWidth = 880;
    [SerializeField, Min(100)] private float messageActionHeight = 252;
    [SerializeField, Min(100)] private float messageContinueHeight = 342;
    private TutorialStep currentStep;
    private bool tutorialActive;
    private int hintsSubStep;
    private bool preparingReset;
    private bool waitingForReturn;
    private bool resetReady;
    private bool dragging;
    private RectTransform currentTarget;
    private Vector2 lastRootSize;
    private Coroutine resetRoutine;

    private void OnEnable()
    {
        TutorialEvents.PieceDragStarted += HandlePieceDragStarted;
        TutorialEvents.PieceDragCancelled += HandlePieceDragCancelled;
        TutorialEvents.PiecePlaced += HandlePiecePlaced;
        TutorialEvents.PieceRotated += HandlePieceRotated;
        TutorialEvents.PiecesReset += HandlePiecesReset;
    }

    private void OnDisable()
    {
        TutorialEvents.PieceDragStarted -= HandlePieceDragStarted;
        TutorialEvents.PieceDragCancelled -= HandlePieceDragCancelled;
        TutorialEvents.PiecePlaced -= HandlePiecePlaced;
        TutorialEvents.PieceRotated -= HandlePieceRotated;
        TutorialEvents.PiecesReset -= HandlePiecesReset;
        if (resetRoutine != null) StopCoroutine(resetRoutine);
        resetRoutine = null;
        HideTutorial();
    }

    private IEnumerator Start()
    {
        HideTutorial();
        yield return null;
        yield return new WaitUntil(() => levelManager != null && levelManager.CurrentLevel != null);
        Canvas.ForceUpdateCanvases();
        TryStartTutorialForCurrentLevel();
    }

    private void TryStartTutorialForCurrentLevel()
    {
        if (TutorialProgress.IsTutorialCompleted()) return;
        switch (levelManager.CurrentLevel.LevelNumber)
        {
            case 1:
                if (!TutorialProgress.IsStepCompleted(TutorialStep.DragPiece)) BeginDragTutorial();
                break;
            case 2:
                if (!TutorialProgress.IsStepCompleted(TutorialStep.ReadHints)) BeginHintsTutorial(0);
                break;
            case TutorialFeatureUnlocks.RotationLevel:
                if (!TutorialProgress.IsStepCompleted(TutorialStep.RotatePiece)) BeginRotationTutorial();
                break;
            case TutorialFeatureUnlocks.SingleResetLevel:
                if (!TutorialProgress.IsStepCompleted(TutorialStep.ResetOne)) BeginResetTutorial(false);
                break;
            case 6:
                if (!TutorialProgress.IsStepCompleted(TutorialStep.BlockedCell)) BeginBlockedCellTutorial();
                break;
            case TutorialFeatureUnlocks.HintButtonsLevel:
                if (!TutorialProgress.IsStepCompleted(TutorialStep.HintButtons)) BeginHintButtonsTutorial();
                break;
            case TutorialFeatureUnlocks.FullResetLevel:
                if (!TutorialProgress.IsStepCompleted(TutorialStep.ResetAll)) BeginResetTutorial(true);
                break;
        }
    }

    private void BeginDragTutorial()
    {
        currentStep = TutorialStep.DragPiece;
        SetTutorialInteraction(false, true, false, true);
        RectTransform piece = GetFirstPiece();
        ShowTutorial("Перемещение", "Перетащи фигуру с нижней панели на игровое поле.", piece);
        if (pointerAnimator != null) pointerAnimator.ShowDrag(piece, GetFirstSolutionTargetCell());
    }

    private void BeginHintsTutorial(int subStep)
    {
        currentStep = TutorialStep.ReadHints;
        hintsSubStep = subStep;
        SetTutorialInteraction(false, false, false, false);
        if (subStep == 0)
            ShowTutorial("Подсказки сверху", "Они показывают, сколько клеток должно быть занято в каждом столбце.", topHintsContainer, "Далее");
        else
            ShowTutorial("Подсказки сбоку", "Они показывают, сколько клеток должно быть занято в каждой строке.", rowHintsContainer, "Понятно");
    }

    private void BeginRotationTutorial()
    {
        currentStep = TutorialStep.RotatePiece;
        SetTutorialInteraction(false, false, false, true);
        RectTransform piece = GetFirstPiece();
        ShowTutorial("Поворот фигуры", "Коснись фигуры на нижней панели — она повернётся на 90°.", piece);
        if (pointerAnimator != null) pointerAnimator.ShowTap(piece);
    }

    private void BeginBlockedCellTutorial()
    {
        currentStep = TutorialStep.BlockedCell;
        SetTutorialInteraction(false, false, false, false);
        ShowTutorial("Закрытая клетка", "На клетку с крестиком нельзя ставить фигуры. Обойди её при поиске решения.", GetFirstBlockedCell(), "Понятно");
    }

    private void BeginHintButtonsTutorial()
    {
        currentStep = TutorialStep.HintButtons;
        SetTutorialInteraction(false, false, false, false);
        ShowTutorial("Нужна помощь?", "Первая подсказка покажет положение фигуры. Вторая отметит клетки, которые должны остаться пустыми.", hintButtons, "Понятно");
    }

    private bool IsResetLesson => currentStep == TutorialStep.ResetOne || currentStep == TutorialStep.ResetAll;
    private int ResetTargetCount => currentStep == TutorialStep.ResetAll ? 2 : 1;

    private int CountPlaced()
    {
        int count = 0;
        if (pieceSpawner == null) return count;
        foreach (PieceView piece in pieceSpawner.SpawnedPieces)
        {
            if (piece == null) continue;
            PieceDragHandler handler = piece.GetComponent<PieceDragHandler>();
            if (handler != null && handler.IsPlaced) count++;
        }
        return count;
    }

    private void BeginResetTutorial(bool all)
    {
        // A lesson must never prevent progress if its scene references are missing
        // or its level has been redesigned to contain too few pieces.
        if (pieceSpawner == null || resetButton == null ||
            pieceSpawner.SpawnedPieces.Count <= (all ? 2 : 1))
        {
            Debug.LogWarning("Tutorial: reset lesson requires a ResetPiecesButton and enough pieces.");
            return;
        }
        currentStep = all ? TutorialStep.ResetAll : TutorialStep.ResetOne;
        BeginResetPreparation();
    }

    private void BeginResetPreparation()
    {
        preparingReset = true;
        waitingForReturn = false;
        resetReady = false;
        SetTutorialInteraction(false, true, false, true);
        int count = CountPlaced();
        bool all = currentStep == TutorialStep.ResetAll;
        ShowTutorial(all ? "Полный сброс" : "Отмена хода",
            all ? "Перенеси на поле любые две фигуры. (" + count + "/2)"
                : "Перенеси на поле любую одну фигуру.",
            piecesContainer);
        if (count >= ResetTargetCount) BeginResetAction();
    }

    private void BeginResetAction()
    {
        preparingReset = false;
        waitingForReturn = false;
        resetReady = false;
        dragging = false;
        // Lock everything except the real reset button. Dimmers also intercept
        // input to pieces in DragLayer and to the two neighbouring paid hints.
        SetTutorialInteraction(false, false, true, false);
        bool all = currentStep == TutorialStep.ResetAll;
        ShowTutorial(all ? "Верни все фигуры" : "Верни последнюю фигуру",
            all ? "Удерживай кнопку сброса, пока заполнится полоска. Все фигуры вернутся вниз."
                : "Коротко нажми кнопку сброса. Последняя фигура вернётся на нижнюю панель.",
            (RectTransform)resetButton.transform);
        resetReady = true;
        if (pointerAnimator != null)
        {
            if (all) pointerAnimator.ShowHold(currentTarget, resetButton.HoldDuration);
            else pointerAnimator.ShowTap(currentTarget);
        }
    }

    public void ContinueTutorial()
    {
        if (!tutorialActive) return;
        if (currentStep == TutorialStep.ReadHints && hintsSubStep == 0)
        {
            BeginHintsTutorial(1);
            return;
        }
        if (currentStep == TutorialStep.ReadHints ||
            currentStep == TutorialStep.BlockedCell ||
            currentStep == TutorialStep.HintButtons)
            CompleteCurrentStep();
    }

    private void HandlePieceDragStarted()
    {
        if (!tutorialActive) return;
        if (currentStep == TutorialStep.DragPiece || preparingReset)
        {
            dragging = true;
            if (pointerAnimator != null) pointerAnimator.HidePointer();
            RefreshGeometry();
        }
    }

    private void HandlePieceDragCancelled()
    {
        if (!tutorialActive) return;
        dragging = false;
        if (currentStep == TutorialStep.DragPiece)
        {
            currentTarget = GetFirstPiece();
            RefreshGeometry();
            if (pointerAnimator != null) pointerAnimator.ShowDrag(currentTarget, GetFirstSolutionTargetCell());
        }
        else if (preparingReset) BeginResetPreparation();
    }

    private void HandlePiecePlaced()
    {
        if (!tutorialActive) return;
        dragging = false;
        if (currentStep == TutorialStep.DragPiece) CompleteCurrentStep();
        else if (preparingReset) BeginResetPreparation();
        else if (currentStep == TutorialStep.RotatePiece)
            CompleteCurrentStep(); // Do not cover victory if a player solves by dragging.
    }

    private void HandlePieceRotated()
    {
        if (tutorialActive && currentStep == TutorialStep.RotatePiece) CompleteCurrentStep();
    }

    private void HandlePiecesReset(bool all, int count)
    {
        if (!tutorialActive || !IsResetLesson || preparingReset || !resetReady || waitingForReturn) return;
        resetReady = false;
        waitingForReturn = true;
        SetTutorialInteraction(false, false, false, false);
        if (pointerAnimator != null) pointerAnimator.HidePointer();
        bool correct = currentStep == TutorialStep.ResetAll ? all && count >= 2 : !all && count == 1;
        if (correct)
            ShowTutorial("Готово!", currentStep == TutorialStep.ResetAll
                ? "Все фигуры возвращаются на нижнюю панель."
                : "Последняя фигура возвращается на нижнюю панель.", piecesContainer);
        else
            ShowTutorial("Попробуй ещё раз", currentStep == TutorialStep.ResetAll
                ? "Для полного сброса удерживай кнопку до заполнения полоски."
                : "Для отмены одного хода нужно короткое нажатие.", piecesContainer);
        resetRoutine = StartCoroutine(FinishResetAfterAnimation(correct));
    }

    private IEnumerator FinishResetAfterAnimation(bool correct)
    {
        yield return null;
        while (pieceSpawner != null && pieceSpawner.IsPanelReflowing) yield return null;
        if (correct) yield return new WaitForSecondsRealtime(.35f);
        resetRoutine = null;
        waitingForReturn = false;
        if (!tutorialActive) yield break;
        if (correct) CompleteCurrentStep();
        // Wrong gesture: let the player restore the required number of placed
        // pieces and retry. A long hold cannot accidentally pass the tap lesson.
        else BeginResetPreparation();
    }

    private void CompleteCurrentStep()
    {
        TutorialProgress.MarkStepCompleted(currentStep);
        HideTutorial();
    }

    private int LessonNumber()
    {
        switch (currentStep)
        {
            case TutorialStep.DragPiece: return 1;
            case TutorialStep.ReadHints: return 2;
            case TutorialStep.RotatePiece: return 3;
            case TutorialStep.ResetOne: return 4;
            case TutorialStep.BlockedCell: return 5;
            case TutorialStep.HintButtons: return 6;
            case TutorialStep.ResetAll: return 7;
            default: return 1;
        }
    }

    private void ShowTutorial(string title, string body, RectTransform target, string buttonText = null)
    {
        tutorialActive = true;
        currentTarget = target;
        if (tutorialRoot != null) tutorialRoot.SetActive(true);
        if (pointerAnimator != null) pointerAnimator.HidePointer();
        if (titleText != null) titleText.text = title;
        if (bodyText != null) bodyText.text = body;
        if (stepText != null) stepText.text = "ОБУЧЕНИЕ   " + LessonNumber() + " / 7";
        if (continueButton != null) continueButton.gameObject.SetActive(!string.IsNullOrEmpty(buttonText));
        if (continueButtonText != null && buttonText != null) continueButtonText.text = buttonText;
        Canvas.ForceUpdateCanvases();
        RefreshGeometry();
    }

    private void HideTutorial()
    {
        tutorialActive = false;
        preparingReset = false;
        resetReady = false;
        dragging = false;
        if (pointerAnimator != null) pointerAnimator.HidePointer();
        // WinConditionManager already locked everything before the final
        // PiecePlaced event; do not re-enable gameplay during victory.
        if (pieceSpawner == null || !pieceSpawner.GameplayLocked)
            SetTutorialInteraction(true, true, true, true);
        if (tutorialRoot != null) tutorialRoot.SetActive(false);
    }

    private void LateUpdate()
    {
        if (tutorialActive && tutorialRootRect != null && lastRootSize != tutorialRootRect.rect.size)
            RefreshGeometry();
    }

    private Rect BoundsOf(RectTransform target)
    {
        if (target == null || tutorialRootRect == null) return new Rect();
        Vector3[] corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Vector2 min = tutorialRootRect.InverseTransformPoint(corners[0]);
        Vector2 max = min;
        for (int i = 1; i < 4; i++)
        {
            Vector2 local = tutorialRootRect.InverseTransformPoint(corners[i]);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private Vector2 FocusPadding()
    {
        switch (currentStep)
        {
            case TutorialStep.DragPiece: return dragFocusPadding;
            case TutorialStep.ReadHints: return hintsFocusPadding;
            case TutorialStep.RotatePiece: return rotationFocusPadding;
            case TutorialStep.BlockedCell: return blockedFocusPadding;
            case TutorialStep.HintButtons: return hintButtonsFocusPadding;
            default: return resetFocusPadding;
        }
    }

    private void RefreshGeometry()
    {
        if (tutorialRootRect == null || messagePanel == null) return;
        Rect root = tutorialRootRect.rect;
        lastRootSize = root.size;
        Rect hole = BoundsOf(currentTarget);
        Vector2 pad = FocusPadding() * .5f;
        hole = Rect.MinMaxRect(
            Mathf.Clamp(hole.xMin - pad.x, root.xMin, root.xMax),
            Mathf.Clamp(hole.yMin - pad.y, root.yMin, root.yMax),
            Mathf.Clamp(hole.xMax + pad.x, root.xMin, root.xMax),
            Mathf.Clamp(hole.yMax + pad.y, root.yMin, root.yMax));

        bool handsOn = preparingReset || waitingForReturn || currentStep == TutorialStep.DragPiece;
        bool showFocus = currentTarget != null && !dragging && !waitingForReturn;
        if (focusFrame != null)
        {
            focusFrame.gameObject.SetActive(showFocus);
            if (showFocus) SetRect(focusFrame, hole);
        }

        // Preparing/dragging must keep the board visible and touchable.
        // Other lessons use four raycast blockers around the focus opening.
        bool dim = !handsOn;
        SetDimmer(dimmerTop, Rect.MinMaxRect(root.xMin, hole.yMax, root.xMax, root.yMax), dim);
        SetDimmer(dimmerBottom, Rect.MinMaxRect(root.xMin, root.yMin, root.xMax, hole.yMin), dim);
        SetDimmer(dimmerLeft, Rect.MinMaxRect(root.xMin, hole.yMin, hole.xMin, hole.yMax), dim);
        SetDimmer(dimmerRight, Rect.MinMaxRect(hole.xMax, hole.yMin, root.xMax, hole.yMax), dim);

        float width = Mathf.Min(messageMaxWidth, root.width - messageEdgePadding * 2);
        bool hasButton = continueButton != null && continueButton.gameObject.activeSelf;
        float height = hasButton ? messageContinueHeight : messageActionHeight;
        // While the player places a piece, keep the card in the header area,
        // not in the path from the piece panel to the grid.
        Rect avoid = handsOn ? BoundsOf(gridContainer) : hole;
        if (handsOn && topHintsContainer != null)
            avoid.yMax = Mathf.Max(avoid.yMax, BoundsOf(topHintsContainer).yMax);
        float above = root.yMax - messageEdgePadding - avoid.yMax - messageTargetGap;
        float below = avoid.yMin - root.yMin - messageEdgePadding - messageTargetGap;
        bool placeAbove = handsOn || above >= below;
        float room = placeAbove ? above : below;
        // Compact on short displays; TMP auto sizing remains enabled in scene.
        // Non-interactive text can overlap only if no sufficient region exists.
        if (handsOn && room < height)
            height = Mathf.Max(232, Mathf.Min(height, room));
        height = Mathf.Min(height, root.height - messageEdgePadding * 2);
        float y = placeAbove ? avoid.yMax + messageTargetGap + height * .5f
                             : avoid.yMin - messageTargetGap - height * .5f;
        y = Mathf.Clamp(y, root.yMin + messageEdgePadding + height * .5f,
                           root.yMax - messageEdgePadding - height * .5f);
        SetRect(messagePanel, new Rect(root.center.x - width * .5f, y - height * .5f, width, height));
        // The body extends into the button's space for action-only steps.
        if (bodyText != null)
        {
            RectTransform body = bodyText.rectTransform;
            body.offsetMin = new Vector2(body.offsetMin.x, hasButton ? 118 : 28);
        }
    }

    private static void SetRect(RectTransform target, Rect rect)
    {
        if (target == null) return;
        target.anchorMin = target.anchorMax = target.pivot = new Vector2(.5f, .5f);
        target.anchoredPosition = rect.center;
        target.sizeDelta = rect.size;
    }

    private static void SetDimmer(RectTransform target, Rect rect, bool visible)
    {
        if (target == null) return;
        target.gameObject.SetActive(visible && rect.width > 0 && rect.height > 0);
        if (target.gameObject.activeSelf) SetRect(target, rect);
    }

    private RectTransform GetFirstPiece()
    {
        return piecesContainer != null && piecesContainer.childCount > 0
            ? piecesContainer.GetChild(0) as RectTransform : piecesContainer;
    }

    private RectTransform GetFirstBlockedCell()
    {
        if (levelManager == null || levelManager.CurrentLevel == null || gridManager == null) return gridContainer;
        Vector2Int[] blocked = levelManager.CurrentLevel.BlockedCells;
        if (blocked == null || blocked.Length == 0) return gridContainer;
        GridCell cell = gridManager.GetCell(blocked[0].x, blocked[0].y);
        return cell != null ? cell.GetComponent<RectTransform>() : gridContainer;
    }

    private RectTransform GetFirstSolutionTargetCell()
    {
        if (levelManager == null || levelManager.CurrentLevel == null || gridManager == null) return gridContainer;
        LevelData level = levelManager.CurrentLevel;
        LevelSolutionEntry entry = level.GetSolutionEntryByPieceIndex(0);
        if (entry == null) return gridContainer;
        Vector2Int[] cells = level.GetSolutionCells(entry);
        if (cells == null || cells.Length == 0) return gridContainer;
        GridCell cell = gridManager.GetCell(cells[0].x, cells[0].y);
        return cell != null ? cell.GetComponent<RectTransform>() : gridContainer;
    }

    private void SetTutorialInteraction(bool allowHeader, bool allowBoard, bool allowHintButtons, bool allowPieces)
    {
        SetGroup(headerGroup, allowHeader);
        SetGroup(boardGroup, allowBoard);
        SetGroup(hintButtonsGroup, allowHintButtons);
        SetGroup(piecePanelGroup, allowPieces);
        SetGroup(dragLayerGroup, allowPieces || allowBoard);
    }

    private static void SetGroup(CanvasGroup group, bool allowed)
    {
        if (group == null) return;
        group.interactable = allowed;
        group.blocksRaycasts = allowed;
    }

    [ContextMenu("Reset Tutorial For Testing")]
    private void ResetTutorialForTesting()
    {
        TutorialProgress.ResetForTesting();
        Debug.Log("Tutorial progress reset. Reload the level to start its lesson.");
    }
}
