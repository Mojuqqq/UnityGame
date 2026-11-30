using System.Collections.Generic;
using UnityEngine;

public enum HintGroupVisualType { Column, Row }

public class HintGroupView : MonoBehaviour
{
    [Header("Prefab")]
    [SerializeField] private HintIndicatorView indicatorPrefab;
    [Header("Sizes")]
    [SerializeField] private Vector2 columnIndicatorSize = new Vector2(32f, 12f);
    [SerializeField] private Vector2 rowIndicatorSize = new Vector2(12f, 32f);
    [Header("Spacing")]
    [SerializeField] private float indicatorSpacing = 7f;
    [SerializeField] private float laneSpacing = 8f;
    [Header("Edge Alignment")]
    [SerializeField] private float edgePadding = 0f;

    private readonly List<HintIndicatorView> indicators = new List<HintIndicatorView>();
    private int targetCount;
    private int committedCount;
    private HintGroupVisualType visualType;

    public void Initialize(int newTargetCount, HintGroupVisualType newVisualType)
    {
        targetCount = Mathf.Max(0, newTargetCount);
        committedCount = 0;
        visualType = newVisualType;
        BuildIndicators();
        RenderProgress(0, false);
    }

    public void UpdateProgress(int currentCount) => UpdateCommittedProgress(currentCount);

    // 1 = newly satisfied, -1 = newly exceeded, 0 = no new line feedback.
    public int UpdateCommittedProgress(int currentCount)
    {
        int previous = committedCount;
        committedCount = currentCount;
        RenderProgress(currentCount, true);
        int feedback = currentCount > targetCount && previous <= targetCount ? -1
            : currentCount == targetCount && previous != targetCount ? 1 : 0;
        if (feedback != 0)
            foreach (HintIndicatorView indicator in indicators)
                if (indicator != null) indicator.PlayFeedback(feedback < 0);
        return feedback;
    }

    public void ShowPreviewProgress(int currentCount) => RenderProgress(currentCount, true);

    private void RenderProgress(int count, bool animate)
    {
        for (int i = 0; i < indicators.Count; i++)
        {
            if (indicators[i] == null) continue;
            HintIndicatorState state = count > targetCount ? HintIndicatorState.Overflow
                : i < count ? HintIndicatorState.Filled : HintIndicatorState.Empty;
            indicators[i].SetState(state, animate);
        }
    }

    private void BuildIndicators()
    {
        ClearIndicators();
        if (indicatorPrefab == null || targetCount <= 0) return;
        if (visualType == HintGroupVisualType.Column)
        {
            if (targetCount <= 5) BuildVerticalLane(targetCount, 0f);
            else
            {
                int left = targetCount / 2;
                float offset = (columnIndicatorSize.x + laneSpacing) * 0.5f;
                BuildVerticalLane(left, -offset);
                BuildVerticalLane(targetCount - left, offset);
            }
        }
        else
        {
            if (targetCount <= 5) BuildHorizontalLane(targetCount, 0f);
            else
            {
                int top = targetCount / 2;
                float offset = (rowIndicatorSize.y + laneSpacing) * 0.5f;
                BuildHorizontalLane(top, offset);
                BuildHorizontalLane(targetCount - top, -offset);
            }
        }
    }

    private void BuildVerticalLane(int count, float x)
    {
        float firstY = edgePadding + columnIndicatorSize.y * 0.5f;
        for (int i = 0; i < count; i++)
            CreateIndicator(columnIndicatorSize, new Vector2(0.5f, 0f),
                new Vector2(x, firstY + i * (columnIndicatorSize.y + indicatorSpacing)));
    }

    private void BuildHorizontalLane(int count, float y)
    {
        float firstX = edgePadding + rowIndicatorSize.x * 0.5f;
        for (int i = 0; i < count; i++)
            CreateIndicator(rowIndicatorSize, new Vector2(0f, 0.5f),
                new Vector2(firstX + i * (rowIndicatorSize.x + indicatorSpacing), y));
    }

    private void CreateIndicator(Vector2 size, Vector2 anchor, Vector2 position)
    {
        HintIndicatorView indicator = Instantiate(indicatorPrefab, transform);
        indicator.name = $"HintIndicator_{indicators.Count}";
        RectTransform rect = indicator.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        indicator.SetSize(size);
        rect.anchoredPosition = position;
        indicator.SetState(HintIndicatorState.Empty, false);
        indicators.Add(indicator);
    }

    private void ClearIndicators()
    {
        indicators.Clear();
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }
}
