using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scene-authored victory layout. Moves the real solved grid and its already
/// placed PieceViews together; never rebuilds the board or creates a second copy.
/// </summary>
public sealed class VictoryPresentation : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private RectTransform safeArea;
    [SerializeField] private RectTransform overlay;
    [SerializeField] private CanvasGroup overlayGroup;
    [SerializeField] private Image backdrop;
    [SerializeField] private AdaptiveBoardLayout adaptiveBoardLayout;
    [SerializeField] private AdaptiveGameplayLayout adaptiveGameplayLayout;
    [SerializeField] private AdaptivePiecePanelLayout adaptivePiecePanelLayout;
    [SerializeField] private RectTransform victoryBoard;
    [SerializeField] private RectTransform victoryPlacedPieces;
    [SerializeField] private VictoryPieceBurst burst;
    [SerializeField] private CanvasGroup resultsGroup;
    [SerializeField] private RectTransform title;
    [SerializeField] private RectTransform rewardRow;
    [SerializeField] private RectTransform continueButton;
    [SerializeField] private RectTransform tripleButton;

    [Header("Transition")]
    [SerializeField, Min(.1f)] private float moveDuration = .65f;
    [SerializeField, Min(.05f)] private float gameplayFadeDuration = .26f;
    [SerializeField, Range(1f, 1.4f)] private float boardEnlargement = 1.13f;
    [SerializeField, Range(0f, 1f)] private float backdropAlpha = .06f;
    [SerializeField, Min(.05f)] private float exitDuration = .22f;

    [Header("Adaptive composition (canvas units)")]
    [SerializeField, Min(0f)] private float screenMargin = 40f;
    [SerializeField, Min(0f)] private float boardToTitleGap = 36f;
    [SerializeField, Min(0f)] private float boardToRewardGap = 32f;
    [SerializeField, Min(0f)] private float rewardToButtonGap = 24f;
    [SerializeField, Min(0f)] private float buttonGap = 16f;
    [SerializeField, Min(50f)] private float titleHeight = 86f;
    [SerializeField, Min(40f)] private float rewardHeight = 76f;
    [SerializeField, Min(60f)] private float buttonHeight = 108f;
    [SerializeField, Min(150f)] private float buttonWidth = 660f;

    private readonly Vector3[] corners = new Vector3[4];
    private Vector2 sourceBoardSize;
    private Vector3 sourceBoardScale;
    private bool presenting;
    private bool moving;
    private bool exiting;
    private Canvas rootCanvas;
    private Vector2 lastOverlaySize, lastSafeSize;
    private Rect lastScreenSafe;
    private Vector3 lastSafePosition;

    public bool IsConfigured => safeArea != null && overlay != null && overlayGroup != null &&
        backdrop != null && adaptiveBoardLayout != null && victoryBoard != null &&
        victoryPlacedPieces != null && resultsGroup != null && title != null &&
        rewardRow != null && continueButton != null && tripleButton != null;

    public void HideImmediate()
    {
        if (overlay != null) overlay.gameObject.SetActive(false);
        presenting = moving = exiting = false;
    }

    public IEnumerator Play(GridManager gridManager, LevelManager levelManager,
        PieceSpawner spawner, CanvasGroup[] gameplayGroups)
    {
        if (!IsConfigured || gridManager == null) yield break;
        Canvas.ForceUpdateCanvases();

        // Preserve the original, fully solved grid before any layout can
        // recompute its anchors. The original objects stay alive on scene exit.
        RectTransform grid = gridManager.GetComponent<RectTransform>();
        gridManager.ClearPlacementPreview();
        for (int y = 0; y < gridManager.Rows; y++)
            for (int x = 0; x < gridManager.Columns; x++)
            {
                GridCell cell = gridManager.GetCell(x, y);
                if (cell != null) cell.ClearGameplayHints();
            }

        sourceBoardSize = grid.rect.size;
        Vector3 worldCenter = grid.TransformPoint(grid.rect.center);
        Vector3 worldX = grid.TransformVector(Vector3.right);
        Vector3 worldY = grid.TransformVector(Vector3.up);

        adaptiveBoardLayout.enabled = false;
        if (adaptiveGameplayLayout != null) adaptiveGameplayLayout.enabled = false;
        if (adaptivePiecePanelLayout != null) adaptivePiecePanelLayout.enabled = false;

        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        rootCanvas = overlay.GetComponentInParent<Canvas>();
        overlayGroup.alpha = 1f;
        overlayGroup.interactable = true;
        overlayGroup.blocksRaycasts = true;
        resultsGroup.alpha = 0f;
        resultsGroup.interactable = false;
        resultsGroup.blocksRaycasts = false;
        SetBackdrop(0f);
        Canvas.ForceUpdateCanvases();

        victoryBoard.anchorMin = victoryBoard.anchorMax = new Vector2(.5f, .5f);
        victoryBoard.pivot = new Vector2(.5f, .5f);
        victoryBoard.sizeDelta = sourceBoardSize;
        sourceBoardScale = new Vector3(overlay.InverseTransformVector(worldX).magnitude,
            overlay.InverseTransformVector(worldY).magnitude, 1f);
        victoryBoard.localScale = sourceBoardScale;
        victoryBoard.position = worldCenter;
        Vector3 startPosition = victoryBoard.localPosition;

        // Grid is first child; real pieces are a separate sibling so
        // GridLayoutGroup never attempts to lay out entire shapes as cells.
        grid.SetParent(victoryBoard, true);
        grid.anchorMin = grid.anchorMax = new Vector2(.5f, .5f);
        grid.pivot = new Vector2(.5f, .5f);
        grid.sizeDelta = sourceBoardSize;
        grid.anchoredPosition = Vector2.zero;
        grid.localRotation = Quaternion.identity;
        grid.localScale = Vector3.one;
        grid.SetAsFirstSibling();
        victoryPlacedPieces.SetAsLastSibling();

        IReadOnlyList<PieceView> pieces = spawner != null ? spawner.SpawnedPieces : null;
        if (pieces != null)
            foreach (PieceView piece in pieces)
            {
                if (piece == null) continue;
                PieceDragHandler handler = piece.GetComponent<PieceDragHandler>();
                if (handler == null) continue;
                bool placed = handler.IsPlaced;
                handler.FreezeForVictory();
                if (!placed) continue;

                RectTransform rect = piece.GetComponent<RectTransform>();
                Vector3 pivotWorld = rect.position;
                Vector2 size = rect.rect.size;
                rect.SetParent(victoryPlacedPieces, true);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.sizeDelta = size;
                rect.position = pivotWorld;
            }

        // Start particles behind the real board. All shape definitions come
        // from gameplay data and the color comes from live piece visuals.
        if (burst != null && levelManager != null)
            burst.PlayBurst(levelManager.CurrentLevel, levelManager.LevelDatabase,
                pieces, worldCenter, Vector2.Scale(sourceBoardSize,
                    new Vector2(sourceBoardScale.x, sourceBoardScale.y)));

        float[] startAlphas = new float[gameplayGroups != null ? gameplayGroups.Length : 0];
        for (int i = 0; i < startAlphas.Length; i++)
            if (gameplayGroups[i] != null) startAlphas[i] = gameplayGroups[i].alpha;

        presenting = moving = true;
        float elapsed = 0f;
        while (elapsed < moveDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / moveDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            ComputeTarget(out Vector3 center, out float scale);
            victoryBoard.localPosition = Vector3.Lerp(startPosition, center, eased);
            victoryBoard.localScale = Vector3.Lerp(sourceBoardScale, new Vector3(scale, scale, 1f), eased);

            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / gameplayFadeDuration));
            for (int i = 0; i < startAlphas.Length; i++)
                if (gameplayGroups[i] != null) gameplayGroups[i].alpha = Mathf.Lerp(startAlphas[i], 0f, fade);
            SetBackdrop(backdropAlpha * fade);
            // Let the board lead. Title and actions appear during the second half.
            resultsGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.40f, 1f, t));
            yield return null;
        }

        for (int i = 0; i < startAlphas.Length; i++)
            if (gameplayGroups[i] != null) gameplayGroups[i].alpha = 0f;
        SetBackdrop(backdropAlpha);
        resultsGroup.alpha = 1f;
        resultsGroup.interactable = true;
        resultsGroup.blocksRaycasts = true;
        moving = false;
        ApplySettledLayout();
    }

    private void LateUpdate()
    {
        if (!presenting || moving || exiting) return;
        if (lastOverlaySize != overlay.rect.size || lastSafeSize != safeArea.rect.size ||
            lastScreenSafe != Screen.safeArea || lastSafePosition != safeArea.position)
            ApplySettledLayout();
    }

    private void ApplySettledLayout()
    {
        ComputeTarget(out Vector3 center, out float scale);
        if (victoryBoard.localPosition != center) victoryBoard.localPosition = center;
        Vector3 targetScale = new Vector3(scale, scale, 1f);
        if (victoryBoard.localScale != targetScale) victoryBoard.localScale = targetScale;
        lastOverlaySize = overlay.rect.size;
        lastSafeSize = safeArea.rect.size;
        lastScreenSafe = Screen.safeArea;
        lastSafePosition = safeArea.position;
    }

    // Fit the grid in BOTH dimensions while preserving cell proportions.
    // The board center is the center of the safe viewport; result controls
    // are reserved around it before determining the maximum allowed scale.
    private void ComputeTarget(out Vector3 center, out float scale)
    {
        safeArea.GetWorldCorners(corners);
        Vector2 min = overlay.InverseTransformPoint(corners[0]);
        Vector2 max = overlay.InverseTransformPoint(corners[2]);
        // The current Canvas is Screen Space Overlay. Respect actual hardware
        // safe insets as well when SafeArea covers the entire canvas.
        if (rootCanvas != null && rootCanvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            Rect screenSafe = Screen.safeArea;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, screenSafe.min, null, out Vector2 smin) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, screenSafe.max, null, out Vector2 smax))
            {
                min = Vector2.Max(min, smin);
                max = Vector2.Min(max, smax);
            }
        }
        Vector2 viewport = max - min;
        if (viewport.x <= 1f || viewport.y <= 1f)
        {
            min = overlay.rect.min;
            max = overlay.rect.max;
            viewport = max - min;
        }
        Vector2 c = (min + max) * .5f;
        center = new Vector3(c.x, c.y, 0f);

        float ui = Mathf.Max(.25f, Mathf.Min(1f, Mathf.Min(viewport.x / 800f, viewport.y / 1500f)));
        float margin = screenMargin * ui;
        float topReserve = (boardToTitleGap + titleHeight) * ui + margin;
        float bottomReserve = (boardToRewardGap + rewardHeight + rewardToButtonGap +
            2f * buttonHeight + buttonGap) * ui + margin;
        float maxBoardWidth = Mathf.Max(1f, viewport.x - 2f * margin);
        float maxBoardHeight = Mathf.Max(1f, 2f * (viewport.y * .5f - Mathf.Max(topReserve, bottomReserve)));
        float fit = Mathf.Min(maxBoardWidth / Mathf.Max(1f, sourceBoardSize.x),
            maxBoardHeight / Mathf.Max(1f, sourceBoardSize.y));
        float natural = Mathf.Min(sourceBoardScale.x, sourceBoardScale.y) * boardEnlargement;
        scale = Mathf.Max(.001f, Mathf.Min(natural, fit));

        float halfBoard = sourceBoardSize.y * scale * .5f;
        float controlsWidth = Mathf.Min(maxBoardWidth, buttonWidth * ui);
        RectTransform resultRoot = resultsGroup.GetComponent<RectTransform>();
        Place(title, resultRoot, center.x, center.y + halfBoard + (boardToTitleGap + titleHeight * .5f) * ui,
            maxBoardWidth, titleHeight * ui, ui);

        float nextTop = center.y - halfBoard - boardToRewardGap * ui;
        Place(rewardRow, resultRoot, center.x, nextTop - rewardHeight * ui * .5f,
            controlsWidth, rewardHeight * ui, ui);
        nextTop -= (rewardHeight + rewardToButtonGap) * ui;
        Place(continueButton, resultRoot, center.x, nextTop - buttonHeight * ui * .5f,
            controlsWidth, buttonHeight * ui, ui);
        nextTop -= (buttonHeight + buttonGap) * ui;
        Place(tripleButton, resultRoot, center.x, nextTop - buttonHeight * ui * .5f,
            controlsWidth, buttonHeight * ui, ui);
    }

    private void Place(RectTransform rect, RectTransform resultRoot, float x, float y, float width, float height, float ui)
    {
        // Children keep their scene-authored dimensions in logical units;
        // uniform scale also fits their fonts and rounded corners.
        Vector2 size = new Vector2(width / ui, height / ui);
        Vector3 s = new Vector3(ui, ui, 1f);
        Vector3 pos = resultRoot.InverseTransformPoint(overlay.TransformPoint(new Vector3(x, y, 0f)));
        if (rect.sizeDelta != size) rect.sizeDelta = size;
        if (rect.localScale != s) rect.localScale = s;
        if (rect.localPosition != pos) rect.localPosition = pos;
    }

    private void SetBackdrop(float alpha)
    {
        Color c = backdrop.color;
        if (!Mathf.Approximately(c.a, alpha))
        {
            c.a = alpha;
            backdrop.color = c;
        }
    }

    public IEnumerator FadeOut()
    {
        if (!IsConfigured || !overlay.gameObject.activeSelf) yield break;
        exiting = true;
        resultsGroup.interactable = false;
        resultsGroup.blocksRaycasts = false;
        float start = overlayGroup.alpha;
        float elapsed = 0f;
        while (elapsed < exitDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            overlayGroup.alpha = Mathf.Lerp(start, 0f, Mathf.Clamp01(elapsed / exitDuration));
            yield return null;
        }
        if (burst != null) burst.StopBurst();
        overlayGroup.alpha = 0f;
        overlay.gameObject.SetActive(false);
        presenting = false;
    }
}
