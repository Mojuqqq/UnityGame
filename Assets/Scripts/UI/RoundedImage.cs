using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Sprite-free rounded uGUI graphic. Supports ordinary shapes and horizontal
/// Image.fillAmount progress, including a rounded moving end cap.
/// Radius, border width and feather are in local RectTransform units.
/// Use the inherited Image color as a tint (also compatible with Button tint).
/// </summary>
[AddComponentMenu("UI/Rounded Image")]
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RoundedImage : Image
{
    [SerializeField, Min(0f)] private float cornerRadius = 24f;
    [SerializeField, Min(0f)] private float borderWidth = 3f;
    [SerializeField] private Color borderColor = new Color32(57, 70, 84, 255);
    [SerializeField] private Color fillColor = new Color32(34, 43, 54, 255);
    [SerializeField] private bool useGradient;
    [SerializeField] private Color gradientTop = new Color32(82, 148, 208, 255);
    [SerializeField] private Color gradientBottom = new Color32(69, 183, 189, 255);
    [SerializeField, Min(0f)] private float edgeFeather = 1.5f;
    [SerializeField, Range(4, 32)] private int cornerSegments = 16;

    public float CornerRadius
    {
        get => cornerRadius;
        set { cornerRadius = Mathf.Max(0f, value); SetVerticesDirty(); }
    }
    public float BorderWidth
    {
        get => borderWidth;
        set { borderWidth = Mathf.Max(0f, value); SetVerticesDirty(); }
    }
    public Color BorderColor
    {
        get => borderColor;
        set { borderColor = value; SetVerticesDirty(); }
    }
    public Color FillColor
    {
        get => fillColor;
        set { fillColor = value; SetVerticesDirty(); }
    }
    public bool UseGradient
    {
        get => useGradient;
        set { useGradient = value; SetVerticesDirty(); }
    }
    public Color GradientTop
    {
        get => gradientTop;
        set { gradientTop = value; SetVerticesDirty(); }
    }
    public Color GradientBottom
    {
        get => gradientBottom;
        set { gradientBottom = value; SetVerticesDirty(); }
    }
    public float Progress
    {
        get => fillAmount;
        set
        {
            type = Type.Filled;
            fillMethod = FillMethod.Horizontal;
            fillAmount = Mathf.Clamp01(value);
        }
    }

    // No source sprite, external texture, custom shader or material is needed.
    public override Texture mainTexture => Texture2D.whiteTexture;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect shape = GetPixelAdjustedRect();
        if (shape.width <= 0f || shape.height <= 0f)
            return;

        // The existing LoadingScreenManager sets Image.type and fillAmount.
        // In Filled mode, resize the actual shape rather than clip the mesh;
        // both ends therefore remain rounded during progress.
        if (type == Type.Filled)
        {
            float amount = Mathf.Clamp01(fillAmount);
            if (amount <= 0f) return;
            float width = shape.width * amount;
            if (fillOrigin == (int)OriginHorizontal.Right)
                shape.x = shape.xMax - width;
            shape.width = width;
        }

        float half = Mathf.Min(shape.width, shape.height) * 0.5f;
        if (half <= 0.0001f) return;
        float radius = Mathf.Clamp(cornerRadius, 0f, half);
        float border = Mathf.Clamp(borderWidth, 0f, half);
        bool hasBorder = border > 0.0001f;
        // A transparent border is still a border (useful for outline-only shapes).
        float feather = Mathf.Clamp(edgeFeather, 0f, half * 0.5f);
        if (hasBorder) feather = Mathf.Min(feather, border * 0.5f);
        if (feather < 0.0001f) feather = 0f;
        int segments = Mathf.Clamp(cornerSegments, 4, 32);
        int count = 4 * (segments + 1);

        Rect core = Inset(shape, feather);
        float coreRadius = Mathf.Max(0f, radius - feather);

        // Outer antialiasing strip. No overlapping filled quads.
        if (feather > 0f)
            AddRing(vh, shape, radius, core, coreRadius, shape,
                    segments, count, hasBorder, true);

        if (!hasBorder)
        {
            AddFan(vh, core, coreRadius, shape, segments, count, false);
            return;
        }

        Rect inner = Inset(shape, border);
        if (inner.width <= 0.0001f || inner.height <= 0.0001f)
        {
            AddFan(vh, core, coreRadius, shape, segments, count, true);
            return;
        }

        float innerRadius = Mathf.Max(0f, radius - border);
        AddRing(vh, core, coreRadius, inner, innerRadius, shape,
                segments, count, true, false);
        AddFan(vh, inner, innerRadius, shape, segments, count, false);
    }

    private static Rect Inset(Rect rect, float amount)
    {
        return new Rect(rect.x + amount, rect.y + amount,
            Mathf.Max(0f, rect.width - amount * 2f),
            Mathf.Max(0f, rect.height - amount * 2f));
    }

    // Clockwise perimeter: TL, TR, BR, BL.
    private static Vector2 Point(Rect rect, float radius, int index, int segments)
    {
        radius = Mathf.Clamp(radius, 0f, Mathf.Min(rect.width, rect.height) * 0.5f);
        int corner = index / (segments + 1);
        int step = index % (segments + 1);
        Vector2 center;
        switch (corner)
        {
            case 0: center = new Vector2(rect.xMin + radius, rect.yMax - radius); break;
            case 1: center = new Vector2(rect.xMax - radius, rect.yMax - radius); break;
            case 2: center = new Vector2(rect.xMax - radius, rect.yMin + radius); break;
            default: center = new Vector2(rect.xMin + radius, rect.yMin + radius); break;
        }
        float angle = (180f - 90f * corner - 90f * step / segments) * Mathf.Deg2Rad;
        return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    private Color VertexColor(Vector2 point, Rect reference, bool isBorder, bool transparent)
    {
        Color c;
        if (isBorder) c = borderColor;
        else if (useGradient)
            c = Color.Lerp(gradientBottom, gradientTop,
                Mathf.InverseLerp(reference.yMin, reference.yMax, point.y));
        else c = fillColor;
        c *= color; // inherited Image tint, e.g. Button color transitions
        if (transparent) c.a = 0f;
        return c;
    }

    private void AddVertex(VertexHelper vh, Vector2 p, Rect reference,
                           bool isBorder, bool transparent = false)
    {
        vh.AddVert(new Vector3(p.x, p.y, 0f),
                   (Color32)VertexColor(p, reference, isBorder, transparent),
                   new Vector2(0.5f, 0.5f));
    }

    private void AddFan(VertexHelper vh, Rect rect, float radius, Rect reference,
                        int segments, int count, bool isBorder)
    {
        // Outline-only panels need no transparent center mesh.
        if (isBorder ? borderColor.a <= 0f :
            (useGradient ? gradientTop.a <= 0f && gradientBottom.a <= 0f : fillColor.a <= 0f))
            return;
        int start = vh.currentVertCount;
        AddVertex(vh, rect.center, reference, isBorder);
        for (int i = 0; i < count; i++)
            AddVertex(vh, Point(rect, radius, i, segments), reference, isBorder);
        for (int i = 0; i < count; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % count);
    }

    private void AddRing(VertexHelper vh, Rect outer, float outerRadius,
                         Rect inner, float innerRadius, Rect reference,
                         int segments, int count, bool isBorder, bool fadeOuter)
    {
        int start = vh.currentVertCount;
        for (int i = 0; i < count; i++)
        {
            AddVertex(vh, Point(outer, outerRadius, i, segments), reference, isBorder, fadeOuter);
            AddVertex(vh, Point(inner, innerRadius, i, segments), reference, isBorder);
        }
        for (int i = 0; i < count; i++)
        {
            int a = start + i * 2;
            int b = start + ((i + 1) % count) * 2;
            vh.AddTriangle(a, b, b + 1);
            vh.AddTriangle(a, b + 1, a + 1);
        }
    }
}

#if UNITY_EDITOR
// Same file, editor-only. The ordinary Image inspector hides fill controls
// when no sprite is assigned, so we expose only supported modes explicitly.
[CustomEditor(typeof(RoundedImage))]
[CanEditMultipleObjects]
public sealed class RoundedImageEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.LabelField("Shape", EditorStyles.boldLabel);
        Field("cornerRadius", "Corner Radius");
        Field("fillColor", "Fill Color");
        Field("borderWidth", "Border Width");
        Field("borderColor", "Border Color");
        Field("useGradient", "Use Gradient");
        SerializedProperty gradient = serializedObject.FindProperty("useGradient");
        if (gradient.boolValue || gradient.hasMultipleDifferentValues)
        {
            EditorGUI.indentLevel++;
            Field("gradientTop", "Gradient Top");
            Field("gradientBottom", "Gradient Bottom");
            EditorGUI.indentLevel--;
        }
        Field("edgeFeather", "Edge Feather");
        Field("cornerSegments", "Corner Segments");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Progress", EditorStyles.boldLabel);
        SerializedProperty imageType = serializedObject.FindProperty("m_Type");
        if (imageType != null)
        {
            EditorGUI.showMixedValue = imageType.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int current = imageType.enumValueIndex == (int)Image.Type.Filled ? 1 : 0;
            int mode = EditorGUILayout.Popup("Mode", current, new[] { "Shape", "Progress" });
            if (EditorGUI.EndChangeCheck())
                imageType.enumValueIndex = mode == 1 ? (int)Image.Type.Filled : (int)Image.Type.Simple;
            EditorGUI.showMixedValue = false;
            if (mode == 1 || imageType.hasMultipleDifferentValues)
            {
                SerializedProperty method = serializedObject.FindProperty("m_FillMethod");
                if (method != null && !imageType.hasMultipleDifferentValues)
                    method.enumValueIndex = (int)Image.FillMethod.Horizontal;
                SerializedProperty origin = serializedObject.FindProperty("m_FillOrigin");
                if (origin != null)
                {
                    EditorGUI.showMixedValue = origin.hasMultipleDifferentValues;
                    EditorGUI.BeginChangeCheck();
                    int direction = EditorGUILayout.Popup("Fill Origin", origin.intValue == 1 ? 1 : 0,
                        new[] { "Left", "Right" });
                    if (EditorGUI.EndChangeCheck()) origin.intValue = direction;
                    EditorGUI.showMixedValue = false;
                }
                Field("m_FillAmount", "Progress (0-1)");
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Interaction / Rendering", EditorStyles.boldLabel);
        Field("m_Color", "Tint (Image Color)");
        Field("m_Material", "Material");
        Field("m_RaycastTarget", "Raycast Target");
        SerializedProperty raycast = serializedObject.FindProperty("m_RaycastTarget");
        if (raycast != null && raycast.boolValue) Field("m_RaycastPadding", "Raycast Padding");
        Field("m_Maskable", "Maskable");
        EditorGUILayout.HelpBox("No sprite needed. Radius and border are local UI units. " +
            "Progress uses Image.fillAmount; its moving end is rounded. " +
            "Keep Tint white for exact colors. Use the default UI material.", MessageType.Info);

        if (serializedObject.ApplyModifiedProperties())
        {
            foreach (Object obj in targets)
                if (obj is RoundedImage rounded) rounded.SetAllDirty();
        }
    }

    private void Field(string propertyName, string label)
    {
        SerializedProperty p = serializedObject.FindProperty(propertyName);
        if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label));
    }
}
#endif
