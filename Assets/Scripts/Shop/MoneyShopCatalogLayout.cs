using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Responsive vertical catalog with full-width feature items and equal-width regular cards.</summary>
[AddComponentMenu("Layout/Money Shop Catalog Layout")]
[DisallowMultipleComponent]
public sealed class MoneyShopCatalogLayout : LayoutGroup
{
    [SerializeField, Min(1)] private int maxColumns = 3;
    [SerializeField, Min(1f)] private float minCardWidth = 240f;
    [SerializeField, Min(0f)] private float horizontalSpacing = 16f;
    [SerializeField, Min(0f)] private float verticalSpacing = 24f;
    [SerializeField, Min(1f)] private float fallbackCardHeight = 380f;

    private readonly List<RectTransform> row = new List<RectTransform>();
    private readonly HashSet<RectTransform> fullWidthItems = new HashSet<RectTransform>();

    // The catalog owns the layout metadata, so it can compile even when the
    // project still has the original MoneyShopItemView.
    public void SetFullWidth(RectTransform child, bool fullWidth)
    {
        if (child == null || child.parent != transform) return;
        bool changed = fullWidth ? fullWidthItems.Add(child) : fullWidthItems.Remove(child);
        if (changed) LayoutRebuilder.MarkLayoutForRebuild(rectTransform);
    }

    public void ClearFullWidthItems()
    {
        if (fullWidthItems.Count == 0) return;
        fullWidthItems.Clear();
        LayoutRebuilder.MarkLayoutForRebuild(rectTransform);
    }

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
        SetLayoutInputForAxis(padding.horizontal, float.PositiveInfinity, padding.horizontal + minCardWidth, 1f, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        float height = Arrange(-1);
        SetLayoutInputForAxis(height, height, height, 0f, 1);
    }

    public override void SetLayoutHorizontal() => Arrange(0);
    public override void SetLayoutVertical() => Arrange(1);

    // axis -1 measures, 0 positions horizontally, 1 positions vertically.
    private float Arrange(int axis)
    {
        float available = Mathf.Max(0f, rectTransform.rect.width - padding.horizontal);
        float gapX = Mathf.Max(0f, horizontalSpacing);
        float gapY = Mathf.Max(0f, verticalSpacing);
        int columns = Mathf.Clamp(
            Mathf.FloorToInt((available + gapX) / (Mathf.Max(1f, minCardWidth) + gapX)),
            1, Mathf.Max(1, maxColumns));
        float cellWidth = Mathf.Max(0f, (available - (columns - 1) * gapX) / columns);
        float y = padding.top;
        bool hasRow = false;
        row.Clear();

        foreach (RectTransform child in rectChildren)
        {
            if (fullWidthItems.Contains(child))
            {
                FlushRow(axis, available, cellWidth, gapX, gapY, ref y, ref hasRow);
                if (hasRow) y += gapY;
                float h = HeightOf(child);
                Place(child, axis, padding.left, y, available, h);
                y += h;
                hasRow = true;
                continue;
            }
            row.Add(child);
            if (row.Count >= columns)
                FlushRow(axis, available, cellWidth, gapX, gapY, ref y, ref hasRow);
        }
        FlushRow(axis, available, cellWidth, gapX, gapY, ref y, ref hasRow);
        return y + padding.bottom;
    }

    private void FlushRow(int axis, float available, float cellWidth, float gapX, float gapY,
        ref float y, ref bool hasRow)
    {
        if (row.Count == 0) return;
        if (hasRow) y += gapY;
        float rowHeight = 0f;
        foreach (RectTransform child in row)
            rowHeight = Mathf.Max(rowHeight, HeightOf(child));
        float rowWidth = row.Count * cellWidth + (row.Count - 1) * gapX;
        float x = padding.left + Mathf.Max(0f, (available - rowWidth) * .5f);
        foreach (RectTransform child in row)
        {
            Place(child, axis, x, y, cellWidth, rowHeight);
            x += cellWidth + gapX;
        }
        y += rowHeight;
        hasRow = true;
        row.Clear();
    }

    private float HeightOf(RectTransform child)
    {
        float preferred = LayoutUtility.GetPreferredHeight(child);
        return preferred > 0f ? preferred : Mathf.Max(1f, fallbackCardHeight);
    }

    private void Place(RectTransform child, int axis, float x, float y, float width, float height)
    {
        if (axis == 0) SetChildAlongAxis(child, 0, x, width);
        if (axis == 1) SetChildAlongAxis(child, 1, y, height);
    }
}
