using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class HintManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private RectTransform topHintsContainer;
    [SerializeField] private RectTransform rowHintsContainer;
    [SerializeField] private HintGroupView hintGroupPrefab;

    [Header("Line Feedback")]
    [SerializeField] private bool animateGridLines = true;
    [SerializeField] private Color successFlashColor = new Color(0.55f, 1f, 0.4f, 0.24f);
    [SerializeField] private Color overflowFlashColor = new Color(1f, 0.25f, 0.25f, 0.22f);
    [SerializeField, Min(0.01f)] private float lineFlashDuration = 0.28f;
    [SerializeField, Min(0f)] private float cellFlashInterval = 0.025f;

    private LevelData currentLevel;
    private readonly List<HintGroupView> columnHintGroups = new List<HintGroupView>();
    private readonly List<HintGroupView> rowHintGroups = new List<HintGroupView>();
    private readonly HashSet<Vector2Int> previewCells = new HashSet<Vector2Int>();
    private bool previewActive;
    private bool initialized;
    private readonly Dictionary<GridCell, Image> flashes = new Dictionary<GridCell, Image>();
    private Coroutine flashRoutine;

    private void OnEnable()
    {
        if (gridManager == null) return;
        gridManager.GridChanged += UpdateHints;
        gridManager.PlacementPreviewChanged += OnPlacementPreviewChanged;
    }

    private void OnDisable()
    {
        if (gridManager != null)
        {
            gridManager.GridChanged -= UpdateHints;
            gridManager.PlacementPreviewChanged -= OnPlacementPreviewChanged;
        }
        ClearFlashes();
    }

    public void Initialize(LevelData levelData)
    {
        initialized = false;
        ClearFlashes();
        currentLevel = levelData;
        if (currentLevel == null || gridManager == null || topHintsContainer == null || rowHintsContainer == null || hintGroupPrefab == null)
        {
            Debug.LogError("HintManager: references or LevelData are missing.");
            return;
        }
        previewCells.Clear();
        previewActive = false;
        Canvas.ForceUpdateCanvases();
        BuildHintGroups();
        RefreshLayout();
        initialized = true;
        UpdateHints();
    }

    public void RefreshLayout()
    {
        if (currentLevel == null || gridManager == null) return;
        ConfigureTopHintsLayout();
        ConfigureRowHintsLayout();
        Canvas.ForceUpdateCanvases();
    }

    private void ConfigureTopHintsLayout()
    {
        GridLayoutGroup layout = topHintsContainer.GetComponent<GridLayoutGroup>();
        if (layout == null) { Debug.LogError("HintManager: TopHintsContainer requires GridLayoutGroup."); return; }
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = currentLevel.Columns;
        layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
        layout.startAxis = GridLayoutGroup.Axis.Horizontal;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.cellSize = new Vector2(gridManager.CellSize, topHintsContainer.rect.height);
        layout.spacing = new Vector2(gridManager.Spacing, 0f);
    }

    private void ConfigureRowHintsLayout()
    {
        GridLayoutGroup layout = rowHintsContainer.GetComponent<GridLayoutGroup>();
        if (layout == null) { Debug.LogError("HintManager: RowHintsContainer requires GridLayoutGroup."); return; }
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 1;
        layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
        layout.startAxis = GridLayoutGroup.Axis.Horizontal;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.cellSize = new Vector2(rowHintsContainer.rect.width, gridManager.CellSize);
        layout.spacing = new Vector2(0f, gridManager.Spacing);
    }

    private void OnPlacementPreviewChanged(IReadOnlyList<Vector2Int> coordinates, bool placementValid)
    {
        previewCells.Clear();
        if (coordinates != null)
            foreach (Vector2Int coordinate in coordinates) previewCells.Add(coordinate);
        previewActive = previewCells.Count > 0;
        UpdateHintVisuals(previewActive, false);
    }

    private void BuildHintGroups()
    {
        ClearHintGroups();
        for (int x = 0; x < currentLevel.Columns; x++)
        {
            HintGroupView group = Instantiate(hintGroupPrefab, topHintsContainer);
            group.name = $"ColumnHint_{x}";
            group.Initialize(currentLevel.ColumnTargets[x], HintGroupVisualType.Column);
            columnHintGroups.Add(group);
        }
        for (int y = 0; y < currentLevel.Rows; y++)
        {
            HintGroupView group = Instantiate(hintGroupPrefab, rowHintsContainer);
            group.name = $"RowHint_{y}";
            group.Initialize(currentLevel.RowTargets[y], HintGroupVisualType.Row);
            rowHintGroups.Add(group);
        }
    }

    public void UpdateHints()
    {
        previewCells.Clear();
        previewActive = false;
        UpdateHintVisuals(false, true);
    }

    private struct FlashSpec
    {
        public int Feedback;
        public float Delay;
    }

    private void UpdateHintVisuals(bool includePreview, bool commit)
    {
        if (!initialized || currentLevel == null || gridManager == null) return;
        Dictionary<GridCell, FlashSpec> pending = commit && animateGridLines ? new Dictionary<GridCell, FlashSpec>() : null;
        for (int x = 0; x < currentLevel.Columns && x < columnHintGroups.Count; x++)
        {
            int occupied = GetOccupiedCountInColumn(x, includePreview);
            if (!commit) columnHintGroups[x].ShowPreviewProgress(occupied);
            else
            {
                int feedback = columnHintGroups[x].UpdateCommittedProgress(occupied);
                if (pending != null && feedback != 0)
                    for (int y = 0; y < currentLevel.Rows; y++) AddFlash(pending, gridManager.GetCell(x, y), feedback, y);
            }
        }
        for (int y = 0; y < currentLevel.Rows && y < rowHintGroups.Count; y++)
        {
            int occupied = GetOccupiedCountInRow(y, includePreview);
            if (!commit) rowHintGroups[y].ShowPreviewProgress(occupied);
            else
            {
                int feedback = rowHintGroups[y].UpdateCommittedProgress(occupied);
                if (pending != null && feedback != 0)
                    for (int x = 0; x < currentLevel.Columns; x++) AddFlash(pending, gridManager.GetCell(x, y), feedback, x);
            }
        }
        // A real grid change invalidates previous line flashes; preview changes never restart them.
        if (commit)
        {
            ClearFlashes();
            if (pending != null && pending.Count > 0 && isActiveAndEnabled)
                flashRoutine = StartCoroutine(PlayLineFlashes(pending));
        }
    }

    private void AddFlash(Dictionary<GridCell, FlashSpec> pending, GridCell cell, int feedback, int index)
    {
        if (cell == null || cell.IsBlocked()) return;
        float delay = index * cellFlashInterval;
        if (pending.TryGetValue(cell, out FlashSpec old))
        {
            if (old.Feedback < feedback) return; // overflow takes precedence at intersections
            if (old.Feedback == feedback) delay = Mathf.Min(delay, old.Delay);
        }
        pending[cell] = new FlashSpec { Feedback = feedback, Delay = delay };
    }

    private IEnumerator PlayLineFlashes(Dictionary<GridCell, FlashSpec> pending)
    {
        float duration = Mathf.Max(0.01f, lineFlashDuration);
        float total = duration;
        foreach (var entry in pending)
        {
            if (entry.Key == null) continue;
            GameObject obj = new GameObject("LineFlash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(entry.Key.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Image image = obj.GetComponent<Image>();
            Image source = entry.Key.GetComponent<Image>();
            if (source != null) { image.sprite = source.sprite; image.type = source.type; }
            image.raycastTarget = false;
            Color color = entry.Value.Feedback < 0 ? overflowFlashColor : successFlashColor;
            color.a = 0f;
            image.color = color;
            flashes[entry.Key] = image;
            total = Mathf.Max(total, entry.Value.Delay + duration);
        }
        float elapsed = 0f;
        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;
            foreach (var entry in pending)
            {
                if (entry.Key == null || !flashes.TryGetValue(entry.Key, out Image image) || image == null) continue;
                float t = Mathf.Clamp01((elapsed - entry.Value.Delay) / duration);
                Color color = entry.Value.Feedback < 0 ? overflowFlashColor : successFlashColor;
                color.a *= Mathf.Sin(t * Mathf.PI);
                image.color = color;
            }
            yield return null;
        }
        flashRoutine = null;
        RemoveFlashObjects();
    }

    private void ClearFlashes()
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = null;
        RemoveFlashObjects();
    }

    private void RemoveFlashObjects()
    {
        foreach (Image image in flashes.Values)
            if (image != null) { image.gameObject.SetActive(false); Destroy(image.gameObject); }
        flashes.Clear();
    }

    public bool IsSolved()
    {
        if (currentLevel == null || gridManager == null) return false;
        for (int x = 0; x < currentLevel.Columns; x++)
            if (GetOccupiedCountInColumn(x, false) != currentLevel.ColumnTargets[x]) return false;
        for (int y = 0; y < currentLevel.Rows; y++)
            if (GetOccupiedCountInRow(y, false) != currentLevel.RowTargets[y]) return false;
        return true;
    }

    private int GetOccupiedCountInRow(int rowIndex, bool includePreview)
    {
        int count = 0;
        for (int x = 0; x < currentLevel.Columns; x++)
        {
            GridCell cell = gridManager.GetCell(x, rowIndex);
            if ((cell != null && cell.IsOccupied()) || (includePreview && previewActive && previewCells.Contains(new Vector2Int(x, rowIndex)))) count++;
        }
        return count;
    }

    private int GetOccupiedCountInColumn(int columnIndex, bool includePreview)
    {
        int count = 0;
        for (int y = 0; y < currentLevel.Rows; y++)
        {
            GridCell cell = gridManager.GetCell(columnIndex, y);
            if ((cell != null && cell.IsOccupied()) || (includePreview && previewActive && previewCells.Contains(new Vector2Int(columnIndex, y)))) count++;
        }
        return count;
    }

    private void ClearHintGroups()
    {
        columnHintGroups.Clear();
        rowHintGroups.Clear();
        ClearChildren(topHintsContainer);
        ClearChildren(rowHintsContainer);
    }

    private void ClearChildren(RectTransform container)
    {
        if (container == null) return;
        for (int i = container.childCount - 1; i >= 0; i--)
        {
            GameObject child = container.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }
}
