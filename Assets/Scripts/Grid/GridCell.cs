using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public enum GridCellState
{
    Empty,
    Occupied,
    Blocked
}

[RequireComponent(typeof(Image))]
public class GridCell : MonoBehaviour
{
    public int X { get; private set; }
    public int Y { get; private set; }
    public GridCellState State { get; private set; }

    [Header("References")]
    [SerializeField] private GameObject blockedVisual;
    [SerializeField] private RoundedImage tile;
    private Color tileFill, tileTint;
    private bool tileUseGradient;
    private bool previewing;

    [Header("Gameplay Hint Visuals")]
    [SerializeField] private Image solutionHintOverlay;
    [SerializeField] private GameObject emptyHintVisual;

    [Header("Hint Animation")]
    [SerializeField, Min(0f)] private float hintShowDuration = 0.22f;
    [SerializeField, Min(0f)] private float hintHideDuration = 0.16f;
    [SerializeField, Min(0.01f)] private float hintPulseDuration = 0.45f;
    [SerializeField, Min(0)] private int hintPulseCount = 2;
    [SerializeField, Range(0f, 1f)] private float hintPulseMinAlpha = 0.65f;
    [SerializeField, Range(0.1f, 1f)] private float emptyHintStartScale = 0.75f;
    [SerializeField, Range(1f, 1.2f)] private float emptyHintPulseScale = 1.06f;

    [Header("Cell Colors")]
    [SerializeField] private Color emptyColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    [SerializeField] private Color occupiedColor = new Color(0.35f, 0.65f, 0.35f, 1f);
    [SerializeField] private Color blockedColor = new Color(0.15f, 0.15f, 0.15f, 1f);

    private Image cellImage;
    private Color currentOccupiedColor;

    private sealed class HintVisual
    {
        public GameObject Root;
        public CanvasGroup Group;
        public Vector3 BaseScale;
        public bool AnimateScale;
        public bool Visible;
        public Coroutine Routine;
    }

    private HintVisual solutionVisual;
    private HintVisual emptyVisual;

    private void Awake()
    {
        EnsureImage();
        currentOccupiedColor = occupiedColor;
        EnsureHintVisuals();
        UpdateBlockedVisual();
        ClearGameplayHints();
    }

    private void OnDisable()
    {
        // Unity stops coroutines on inactive objects. Restore a stable visual state.
        FinishHintImmediately(solutionVisual);
        FinishHintImmediately(emptyVisual);
    }

    public void Initialize(int x, int y)
    {
        X = x;
        Y = y;
        gameObject.name = $"Cell_{x}_{y}";
        SetState(GridCellState.Empty);
        ClearGameplayHints();
    }

    public void SetState(GridCellState newState)
    {
        State = newState;
        ApplyStateVisuals();
    }

    public void SetOccupied(Color pieceColor)
    {
        State = GridCellState.Occupied;
        currentOccupiedColor = pieceColor;
        ApplyStateVisuals();
    }

    public void SetEmpty()
    {
        State = GridCellState.Empty;
        ApplyStateVisuals();
    }

    public void SetBlocked()
    {
        State = GridCellState.Blocked;
        ApplyStateVisuals();
    }

    public void ShowPreview(Color previewColor)
    {
        EnsureImage();
        if (tile == null)
        {
            cellImage.color = previewColor;
            return;
        }

        // Store the skin once. A neutral fill lets the preview use the
        // caller's exact tint and alpha, even if Use Gradient is disabled.
        if (!previewing)
        {
            tileFill = tile.FillColor;
            tileTint = tile.color;
            tileUseGradient = tile.UseGradient;
            previewing = true;
            tile.UseGradient = false;
            tile.FillColor = Color.white;
        }
        tile.color = previewColor;
        tile.gameObject.SetActive(true);
    }

    public void ClearPreview()
    {
        ApplyStateVisuals();
    }

    // Existing gameplay API. Repeated Show calls do not restart the animation.
    public void ShowSolutionHint(Color color)
    {
        EnsureHintVisuals();
        if (solutionHintOverlay == null || solutionVisual == null)
            return;

        // Preserve the actual alpha supplied by GameplayHintController.
        solutionHintOverlay.color = tile == null ? color : new Color(1f, .78f, .13f, color.a);
        SetHintVisible(solutionVisual, true);
    }

    public void HideSolutionHint()
    {
        EnsureHintVisuals();
        SetHintVisible(solutionVisual, false);
    }

    public void ShowEmptyHint()
    {
        EnsureHintVisuals();
        SetHintVisible(emptyVisual, true);
    }

    public void HideEmptyHint()
    {
        EnsureHintVisuals();
        SetHintVisible(emptyVisual, false);
    }

    public void ClearGameplayHints()
    {
        EnsureHintVisuals();
        ClearHintImmediately(solutionVisual);
        ClearHintImmediately(emptyVisual);
    }

    private void EnsureHintVisuals()
    {
        if (solutionVisual == null && solutionHintOverlay != null)
            solutionVisual = CreateHintVisual(solutionHintOverlay.gameObject, false);

        if (emptyVisual == null && emptyHintVisual != null)
            emptyVisual = CreateHintVisual(emptyHintVisual, true);
    }

    private HintVisual CreateHintVisual(GameObject root, bool animateScale)
    {
        // The prefab already has separate hint objects. No extra UI hierarchy needed.
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        if (group == null)
            group = root.AddComponent<CanvasGroup>();

        group.interactable = false;
        group.blocksRaycasts = false;
        group.ignoreParentGroups = false;
        foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        HintVisual visual = new HintVisual
        {
            Root = root,
            Group = group,
            BaseScale = root.transform.localScale,
            AnimateScale = animateScale
        };
        group.alpha = 0f;
        root.SetActive(false);
        return visual;
    }

    private void SetHintVisible(HintVisual visual, bool visible)
    {
        if (visual == null || visual.Root == null || visual.Group == null)
            return;

        if (visual.Visible == visible)
            return;

        visual.Visible = visible;
        StopHintRoutine(visual);

        if (!isActiveAndEnabled)
        {
            FinishHintImmediately(visual);
            return;
        }

        if (visible && !visual.Root.activeSelf)
        {
            visual.Group.alpha = 0f;
            visual.Root.transform.localScale = visual.AnimateScale
                ? visual.BaseScale * emptyHintStartScale
                : visual.BaseScale;
            visual.Root.SetActive(true);
        }

        if (!visible && !visual.Root.activeSelf)
        {
            FinishHintImmediately(visual);
            return;
        }

        visual.Routine = StartCoroutine(AnimateHint(visual, visible));
    }

    private IEnumerator AnimateHint(HintVisual visual, bool show)
    {
        // Always yield at least once so the coroutine handle is assigned before completion.
        yield return null;

        if (visual.Root == null || visual.Group == null)
        {
            visual.Routine = null;
            yield break;
        }

        float startAlpha = visual.Group.alpha;
        Vector3 startScale = visual.Root.transform.localScale;
        float targetAlpha = show ? 1f : 0f;
        Vector3 targetScale = !show && visual.AnimateScale
            ? visual.BaseScale * emptyHintStartScale
            : visual.BaseScale;
        float duration = show ? hintShowDuration : hintHideDuration;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            visual.Group.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            visual.Root.transform.localScale = Vector3.Lerp(startScale, targetScale, t);
            yield return null;
        }

        visual.Group.alpha = targetAlpha;
        visual.Root.transform.localScale = targetScale;

        if (show)
        {
            float pulseDuration = Mathf.Max(0.01f, hintPulseDuration);
            for (int pulse = 0; pulse < hintPulseCount; pulse++)
            {
                elapsed = 0f;
                while (elapsed < pulseDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / pulseDuration);
                    float wave = Mathf.Sin(t * Mathf.PI);
                    visual.Group.alpha = Mathf.Lerp(1f, hintPulseMinAlpha, wave);
                    if (visual.AnimateScale)
                        visual.Root.transform.localScale = visual.BaseScale *
                            Mathf.Lerp(1f, emptyHintPulseScale, wave);
                    yield return null;
                }
            }
        }

        visual.Routine = null;
        FinishHintImmediately(visual);
    }

    private void StopHintRoutine(HintVisual visual)
    {
        if (visual == null || visual.Routine == null)
            return;
        StopCoroutine(visual.Routine);
        visual.Routine = null;
    }

    private void FinishHintImmediately(HintVisual visual)
    {
        if (visual == null)
            return;
        StopHintRoutine(visual);
        if (visual.Group == null || visual.Root == null)
            return;
        visual.Group.alpha = visual.Visible ? 1f : 0f;
        visual.Root.transform.localScale = visual.BaseScale;
        visual.Root.SetActive(visual.Visible);
    }

    private void ClearHintImmediately(HintVisual visual)
    {
        if (visual == null)
            return;
        visual.Visible = false;
        FinishHintImmediately(visual);
    }

    private void ApplyStateVisuals()
    {
        EnsureImage();
        if (tile != null)
        {
            if (previewing)
            {
                tile.FillColor = tileFill;
                tile.UseGradient = tileUseGradient;
                tile.color = tileTint;
                previewing = false;
            }
            tile.gameObject.SetActive(State == GridCellState.Occupied);
        }
        switch (State)
        {
            case GridCellState.Empty:
                cellImage.color = emptyColor;
                break;
            case GridCellState.Occupied:
                cellImage.color = tile != null ? emptyColor : currentOccupiedColor;
                break;
            case GridCellState.Blocked:
                cellImage.color = blockedColor;
                break;
        }
        UpdateBlockedVisual();
    }

    private void UpdateBlockedVisual()
    {
        if (blockedVisual != null)
            blockedVisual.SetActive(State == GridCellState.Blocked);
    }

    private void EnsureImage()
    {
        if (cellImage == null)
            cellImage = GetComponent<Image>();
    }

    public bool IsEmpty() => State == GridCellState.Empty;
    public bool IsOccupied() => State == GridCellState.Occupied;
    public bool IsBlocked() => State == GridCellState.Blocked;
}
