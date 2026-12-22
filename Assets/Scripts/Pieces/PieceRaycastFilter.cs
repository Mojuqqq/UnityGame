using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Larger, forgiving hit area in PiecePanel; precise cell hit testing on Grid.
/// The root transparent Image receives pointer events for the entire piece.
/// </summary>
public class PieceRaycastFilter : MonoBehaviour, ICanvasRaycastFilter
{
    [Header("Grid")]
    [SerializeField, Range(0.5f, 1f)]
    private float gapCoverage = 0.6f;

    [Header("PiecePanel")]
    [Tooltip("Расширение области нажатия вокруг фигуры в единицах Canvas. Ограничивается расстоянием до соседних фигур.")]
    [SerializeField, Min(0f)]
    private float panelHitPadding = 24f;

    private const float HitAreaGap = 1f;

    private PieceView pieceView;
    private RectTransform rectTransform;
    private Graphic rootGraphic;
    private Vector4 originalRaycastPadding;

    private RectTransform panelContainer;
    private Vector2 panelSlotSpacing;
    private Vector2 panelPadding;

    private bool IsInPanel =>
        panelContainer != null && transform.parent == panelContainer;

    private void Awake()
    {
        pieceView = GetComponent<PieceView>();
        rectTransform = GetComponent<RectTransform>();
        rootGraphic = GetComponent<Graphic>();
        if (rootGraphic != null)
            originalRaycastPadding = rootGraphic.raycastPadding;

        ApplyHitPadding();
    }

    // Assigned by the spawner so padding respects the actual row/column gaps.
    public void ConfigurePanelHitArea(RectTransform container, Vector2 slotSpacing)
    {
        panelContainer = container;
        panelSlotSpacing = slotSpacing;
        ApplyHitPadding();
    }

    private void OnTransformParentChanged()
    {
        // Returning to the panel restores the generous hit area automatically.
        // Moving to DragLayer/Grid immediately restores the original precision.
        ApplyHitPadding();
    }

    private void LateUpdate()
    {
        // Supports adjusting padding in the prefab/Inspector during Play Mode.
        // Only writes to Graphic if the calculated value changed.
        ApplyHitPadding();
    }

    private void ApplyHitPadding()
    {
        if (rootGraphic == null)
            return;

        if (IsInPanel)
        {
            // A 2-unit safety gap stays between the expanded neighboring areas.
            float desired = Mathf.Max(0f, panelHitPadding);
            panelPadding = new Vector2(
                Mathf.Min(desired, Mathf.Max(0f, panelSlotSpacing.x * 0.5f - HitAreaGap)),
                Mathf.Min(desired, Mathf.Max(0f, panelSlotSpacing.y * 0.5f - HitAreaGap)));

            // uGUI uses negative Raycast Padding to expand its hit rectangle.
            Vector4 expanded = new Vector4(
                -panelPadding.x, -panelPadding.y, -panelPadding.x, -panelPadding.y);
            if (rootGraphic.raycastPadding != expanded)
                rootGraphic.raycastPadding = expanded;
        }
        else
        {
            panelPadding = Vector2.zero;
            if (rootGraphic.raycastPadding != originalRaycastPadding)
                rootGraphic.raycastPadding = originalRaycastPadding;
        }
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (pieceView == null || pieceView.CurrentCells == null ||
            pieceView.CurrentCells.Length == 0 || rectTransform == null)
            return false;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform, screenPoint, eventCamera, out Vector2 localPoint))
            return false;

        Rect pieceRect = rectTransform.rect;

        if (IsInPanel)
        {
            // Do not allow rotation during the existing rotation animation.
            // PieceDragHandler also guards drag, reflow and victory states.
            if (pieceView.IsRotating)
                return false;

            // Include the holes of L-/T-/U-shaped pieces, plus soft rounded
            // padding outside their bounding rectangle. Exclude points outside
            // the available pieces container to avoid capturing other controls.
            if (!RectTransformUtility.RectangleContainsScreenPoint(
                    panelContainer, screenPoint, eventCamera))
                return false;

            return ContainsExpandedRect(pieceRect, localPoint, panelPadding);
        }

        // Original per-cell behavior on Grid: the empty spaces of a placed
        // piece do not steal touches intended for adjacent grid cells/pieces.
        float cellSize = pieceView.CellSize;
        float step = cellSize + pieceView.Spacing;
        float padding = pieceView.Spacing * gapCoverage;

        foreach (Vector2Int cell in pieceView.CurrentCells)
        {
            float left = pieceRect.xMin + cell.x * step - padding;
            float right = pieceRect.xMin + cell.x * step + cellSize + padding;
            float top = pieceRect.yMax - cell.y * step + padding;
            float bottom = pieceRect.yMax - cell.y * step - cellSize - padding;

            if (localPoint.x >= left && localPoint.x <= right &&
                localPoint.y >= bottom && localPoint.y <= top)
                return true;
        }
        return false;
    }

    // Rounded expansion of a rectangular silhouette: all points within the
    // original bounds are valid; the extra four corners are elliptical.
    private static bool ContainsExpandedRect(Rect rect, Vector2 point, Vector2 padding)
    {
        float dx = Mathf.Max(0f, Mathf.Max(rect.xMin - point.x, point.x - rect.xMax));
        float dy = Mathf.Max(0f, Mathf.Max(rect.yMin - point.y, point.y - rect.yMax));

        if (dx > padding.x || dy > padding.y)
            return false;

        float nx = padding.x > 0f ? dx / padding.x : 0f;
        float ny = padding.y > 0f ? dy / padding.y : 0f;
        return nx * nx + ny * ny <= 1f;
    }
}
