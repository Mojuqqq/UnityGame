using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Sprite-free, segmented horizontal progress bar for uGUI.
/// Compatible with Image.fillAmount and LoadingScreenManager.
/// All dimensions are local RectTransform units.
/// </summary>
[AddComponentMenu("UI/Segmented Loading Bar")]
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SegmentedLoadingBar : Image
{
    public enum FillStyle { Stepped, Smooth }

    [Header("Segments")]
    [SerializeField, Range(1, 32)] private int segmentCount = 5;
    [SerializeField, Min(0f)] private float spacing = 8f;
    [SerializeField, Min(0f)] private float cornerRadius = 16f;
    [SerializeField, Range(-60f, 60f)] private float slantAngle = 20f;
    [SerializeField, Range(3, 24)] private int cornerSegments = 12;
    [Header("Colors")]
    [SerializeField] private Color filledTop = new Color32(102, 226, 206, 255);
    [SerializeField] private Color filledBottom = new Color32(50, 182, 167, 255);
    [SerializeField] private Color emptyTop = new Color32(76, 91, 109, 255);
    [SerializeField] private Color emptyBottom = new Color32(55, 67, 82, 255);
    [Header("Progress")]
    [SerializeField] private FillStyle fillStyle = FillStyle.Stepped;

    private readonly List<Vector2> perimeter = new List<Vector2>(100);
    private readonly List<Vector2> clipped = new List<Vector2>(102);

    public override Texture mainTexture => Texture2D.whiteTexture;

    public float Progress
    {
        get => fillAmount;
        set => fillAmount = Mathf.Clamp01(value);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (Application.isPlaying) GameSettings.ThemeChanged += SetVerticesDirty;
    }

    protected override void OnDisable()
    {
        GameSettings.ThemeChanged -= SetVerticesDirty;
        base.OnDisable();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        bool light = Application.isPlaying && GameSettings.LightTheme;
        Color trackTop = light ? (Color)new Color32(229, 220, 217, 255) : emptyTop;
        Color trackBottom = light ? (Color)new Color32(213, 201, 198, 255) : emptyBottom;
        Color accentTop = light ? (Color)new Color32(131, 206, 176, 255) : filledTop;
        Color accentBottom = light ? (Color)new Color32(117, 189, 160, 255) : filledBottom;
        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 0.001f || rect.height <= 0.001f) return;

        int count = Mathf.Clamp(segmentCount, 1, 32);
        int steps = Mathf.Clamp(cornerSegments, 3, 24);
        // Reserve horizontal space for the shear, including both end caps.
        float shear = Mathf.Tan(Mathf.Clamp(slantAngle, -60f, 60f) * Mathf.Deg2Rad) * rect.height;
        shear = Mathf.Clamp(shear, -rect.width * 0.35f, rect.width * 0.35f);
        float available = rect.width - Mathf.Abs(shear);
        float gap = count > 1 ? Mathf.Clamp(spacing, 0f, available * 0.8f / (count - 1)) : 0f;
        float segmentWidth = (available - gap * (count - 1)) / count;
        if (segmentWidth <= 0.001f) return;

        float firstX = rect.xMin + Mathf.Abs(shear) * 0.5f;
        float radius = Mathf.Clamp(cornerRadius, 0f, Mathf.Min(segmentWidth, rect.height) * 0.5f);
        float total = Mathf.Clamp01(fillAmount) * count;
        bool reverse = fillOrigin == (int)OriginHorizontal.Right;

        for (int i = 0; i < count; i++)
        {
            Rect segment = new Rect(firstX + i * (segmentWidth + gap), rect.yMin,
                segmentWidth, rect.height);
            BuildPerimeter(segment, radius, steps);
            int order = reverse ? count - 1 - i : i;
            float amount = Mathf.Clamp01(total - order);
            if (fillStyle == FillStyle.Stepped)
                amount = amount >= 0.99999f ? 1f : 0f;

            if (amount >= 1f)
            {
                AddPolygon(vh, perimeter, rect, shear, accentBottom, accentTop);
            }
            else
            {
                AddPolygon(vh, perimeter, rect, shear, trackBottom, trackTop);
                if (amount > 0f)
                {
                    float cut = reverse ? segment.xMax - segment.width * amount
                                        : segment.xMin + segment.width * amount;
                    ClipAtX(perimeter, clipped, cut, reverse);
                    AddPolygon(vh, clipped, rect, shear, accentBottom, accentTop);
                }
            }
        }
    }

    private void BuildPerimeter(Rect r, float radius, int steps)
    {
        perimeter.Clear();
        // Clockwise perimeter, starting at the top-left corner.
        if (radius <= 0.0001f)
        {
            perimeter.Add(new Vector2(r.xMin, r.yMax));
            perimeter.Add(new Vector2(r.xMax, r.yMax));
            perimeter.Add(new Vector2(r.xMax, r.yMin));
            perimeter.Add(new Vector2(r.xMin, r.yMin));
            return;
        }
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 center;
            switch (corner)
            {
                case 0: center = new Vector2(r.xMin + radius, r.yMax - radius); break;
                case 1: center = new Vector2(r.xMax - radius, r.yMax - radius); break;
                case 2: center = new Vector2(r.xMax - radius, r.yMin + radius); break;
                default: center = new Vector2(r.xMin + radius, r.yMin + radius); break;
            }
            for (int j = 0; j <= steps; j++)
            {
                float angle = (180f - 90f * corner - 90f * j / steps) * Mathf.Deg2Rad;
                perimeter.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }
    }

    // Clip in unskewed coordinates so the moving edge follows the slant.
    private static void ClipAtX(List<Vector2> input, List<Vector2> output, float cut, bool keepRight)
    {
        output.Clear();
        if (input.Count == 0) return;
        Vector2 prev = input[input.Count - 1];
        bool prevInside = keepRight ? prev.x >= cut : prev.x <= cut;
        for (int i = 0; i < input.Count; i++)
        {
            Vector2 curr = input[i];
            bool inside = keepRight ? curr.x >= cut : curr.x <= cut;
            if (inside != prevInside)
            {
                float t = (cut - prev.x) / (curr.x - prev.x);
                output.Add(new Vector2(cut, Mathf.LerpUnclamped(prev.y, curr.y, t)));
            }
            if (inside) output.Add(curr);
            prev = curr;
            prevInside = inside;
        }
    }

    private void AddPolygon(VertexHelper vh, List<Vector2> points, Rect reference,
        float shear, Color bottom, Color top)
    {
        if (points.Count < 3) return;
        Vector2 center = Vector2.zero;
        for (int i = 0; i < points.Count; i++) center += points[i];
        center /= points.Count;
        int start = vh.currentVertCount;
        AddPoint(vh, center, reference, shear, bottom, top);
        for (int i = 0; i < points.Count; i++)
            AddPoint(vh, points[i], reference, shear, bottom, top);
        for (int i = 0; i < points.Count; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % points.Count);
    }

    private void AddPoint(VertexHelper vh, Vector2 p, Rect reference, float shear, Color bottom, Color top)
    {
        float y = Mathf.InverseLerp(reference.yMin, reference.yMax, p.y);
        p.x += (y - 0.5f) * shear;
        Color tint = Color.Lerp(bottom, top, y) * color;
        vh.AddVert(new Vector3(p.x, p.y, 0f), (Color32)tint, new Vector2(0.5f, 0.5f));
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(SegmentedLoadingBar))]
[CanEditMultipleObjects]
public sealed class SegmentedLoadingBarEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.LabelField("Segments", EditorStyles.boldLabel);
        Field("segmentCount", "Segment Count");
        Field("spacing", "Spacing");
        Field("cornerRadius", "Corner Radius");
        Field("slantAngle", "Slant Angle");
        Field("cornerSegments", "Corner Segments");
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Colors", EditorStyles.boldLabel);
        Field("filledTop", "Filled Top");
        Field("filledBottom", "Filled Bottom");
        Field("emptyTop", "Empty Top");
        Field("emptyBottom", "Empty Bottom");
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Progress", EditorStyles.boldLabel);
        Field("fillStyle", "Fill Style");
        SerializedProperty progress = serializedObject.FindProperty("m_FillAmount");
        if (progress != null) EditorGUILayout.Slider(progress, 0f, 1f, new GUIContent("Progress (0-1)"));
        EditorGUILayout.Space();
        Field("m_Color", "Tint (Image Color)");
        Field("m_Material", "Material");
        Field("m_RaycastTarget", "Raycast Target");
        Field("m_Maskable", "Maskable");
        EditorGUILayout.HelpBox("No sprite needed. Connect this component to LoadingScreenManager.Loading Fill. " +
            "Stepped fills whole segments; Smooth also displays a partially filled segment.", MessageType.Info);
        if (serializedObject.ApplyModifiedProperties())
        {
            foreach (Object obj in targets)
                if (obj is SegmentedLoadingBar bar) bar.SetAllDirty();
        }
    }

    private void Field(string name, string label)
    {
        SerializedProperty p = serializedObject.FindProperty(name);
        if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label));
    }
}
#endif
