using UnityEngine;
using UnityEngine.UI;
using TMPro;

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
    public enum GradientMode { Linear = 0, CenterToEdge = 1 }
    [SerializeField] private GradientMode fillGradientMode = GradientMode.Linear;
    [SerializeField] private Color gradientTop = new Color32(82, 148, 208, 255);
    [SerializeField] private Color gradientBottom = new Color32(69, 183, 189, 255);
    [SerializeField, Min(0f)] private float edgeFeather = 1.5f;
    [SerializeField, Range(4, 32)] private int cornerSegments = 16;

    public enum ShadowKind { Outer, Inner }

    [System.Serializable]
    public sealed class ShadowLayer
    {
        public bool enabled = true;
        public ShadowKind kind = ShadowKind.Outer;
        public Color color = Color.black;
        [Range(0f, 100f)] public float opacity = 35f;
        [Min(0f)] public float distance = 8f;
        [Range(0f, 360f)] public float angle = 270f;
        [Min(0f)] public float blur = 12f;
        public float spread = 0f;
        [Range(0f, 100f)] public float visibility = 100f;
        [Range(0f, 360f)] public float revealAngle = 0f;
        [Min(0f)] public float revealFeather = 0f;
        public ShadowLayer Copy() => (ShadowLayer)MemberwiseClone();
    }

    [SerializeField] private bool forceAdvancedRenderer;
    [SerializeField] private bool individualCorners;
    [SerializeField] private Vector4 cornerRadii = new Vector4(24f, 24f, 24f, 24f); // TL, TR, BR, BL
    [SerializeField, Range(0f, 360f)] private float fillGradientAngle = 90f;
    [SerializeField, Range(0f, 100f)] private float borderOpacity = 100f;
    [SerializeField, Min(0f)] private float borderSoftness;
    [SerializeField] private bool borderGradient;
    [SerializeField] private Color borderGradientStart = new Color32(57, 70, 84, 255);
    [SerializeField] private Color borderGradientEnd = new Color32(130, 150, 170, 255);
    [SerializeField, Range(0f, 360f)] private float borderGradientAngle = 90f;
    [SerializeField, Range(0f, 100f)] private float borderVisibility = 100f;
    [SerializeField, Range(0f, 360f)] private float borderRevealAngle;
    [SerializeField, Min(0f)] private float borderRevealFeather;
    [SerializeField] private ShadowLayer[] shadows = new ShadowLayer[0];
    [SerializeField] private RoundedImageStyle darkStyle;
    [SerializeField] private RoundedImageStyle lightStyle;
    [SerializeField, Tooltip("TextMeshPro elements recolored when an assigned style overrides text color.")]
    private TMP_Text[] linkedTexts = new TMP_Text[0];

    [SerializeField, Tooltip("Apply only palette colors on enable and when the theme changes; retain authored geometry and live progress.")]
    private bool automaticThemePalette;
    private Appearance authoredDarkPalette;
    private Color[] authoredLinkedTextColors;

    public TMP_Text[] LinkedTexts => linkedTexts;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (!Application.isPlaying || !automaticThemePalette) return;
        if (authoredDarkPalette == null)
        {
            authoredDarkPalette = CaptureAppearance();
            if (linkedTexts != null)
            {
                authoredLinkedTextColors = new Color[linkedTexts.Length];
                for (int i = 0; i < linkedTexts.Length; i++)
                    if (linkedTexts[i] != null) authoredLinkedTextColors[i] = linkedTexts[i].color;
            }
        }
        GameSettings.ThemeChanged += RefreshThemePalette;
        RefreshThemePalette();
    }

    public void RefreshThemePalette()
    {
        if (!automaticThemePalette || authoredDarkPalette == null) return;
        Appearance palette = GameSettings.LightTheme && lightStyle != null && lightStyle.appearance != null
            ? lightStyle.appearance : authoredDarkPalette;
        // Only recolor. Do not change corner radii, shadow geometry, gradient mode or fillAmount.
        fillColor = palette.fillColor;
        gradientTop = palette.gradientTop;
        gradientBottom = palette.gradientBottom;
        borderColor = palette.borderColor;
        borderGradientStart = palette.borderGradientStart;
        borderGradientEnd = palette.borderGradientEnd;
        if (shadows != null)
        {
            for (int i = 0; i < shadows.Length; i++)
            {
                if (shadows[i] == null) continue;
                ShadowLayer source = palette.shadows != null && i < palette.shadows.Length
                    ? palette.shadows[i] : null;
                if (source != null)
                {
                    shadows[i].color = source.color;
                    shadows[i].opacity = source.opacity;
                }
                else if (GameSettings.LightTheme && authoredDarkPalette.shadows != null &&
                    i < authoredDarkPalette.shadows.Length && authoredDarkPalette.shadows[i] != null)
                {
                    ShadowLayer original = authoredDarkPalette.shadows[i];
                    Color replacement = original.kind == ShadowKind.Outer
                        ? (Color)new Color32(132, 100, 81, 255) : Color.white;
                    replacement.a = original.color.a;
                    shadows[i].color = replacement;
                    shadows[i].opacity = original.kind == ShadowKind.Outer
                        ? Mathf.Min(original.opacity, 25f) : Mathf.Min(original.opacity, 65f);
                }
            }
        }
        // Explicit ThemeGraphic bindings win. Other Linked Texts use the style's
        // text override (or the original authored text color) automatically.
        if (linkedTexts != null && authoredLinkedTextColors != null)
        {
            RoundedImageStyle textStyle = GameSettings.LightTheme ? lightStyle : darkStyle;
            for (int i = 0; i < linkedTexts.Length && i < authoredLinkedTextColors.Length; i++)
            {
                TMP_Text text = linkedTexts[i];
                if (text == null || text.GetComponent<ThemeGraphic>() != null) continue;
                text.color = textStyle != null && textStyle.overrideTextColor
                    ? textStyle.textColor : authoredLinkedTextColors[i];
            }
        }
        RefreshAppearance();
    }

    public const int MaxShadowLayers = 6;
    private const string ShaderResource = "RoundedImageAdvanced";
    private Material advancedMaterial;
    private bool missingShaderLogged;
    private readonly Vector4[] shadowColors = new Vector4[MaxShadowLayers];
    private readonly Vector4[] shadowGeometry = new Vector4[MaxShadowLayers];
    private readonly Vector4[] shadowReveal = new Vector4[MaxShadowLayers];
    private readonly Vector4[] shadowSettings = new Vector4[MaxShadowLayers];

    public float BorderVisibility { get => borderVisibility; set { borderVisibility = Mathf.Clamp(value, 0f, 100f); RefreshAppearance(); } }
    public float BorderRevealAngle { get => borderRevealAngle; set { borderRevealAngle = Mathf.Repeat(value, 360f); RefreshAppearance(); } }
    public float BorderOpacity { get => borderOpacity; set { borderOpacity = Mathf.Clamp(value, 0f, 100f); RefreshAppearance(); } }
    public float BorderSoftness { get => borderSoftness; set { borderSoftness = Mathf.Max(0f, value); RefreshAppearance(); } }
    public bool IndividualCorners { get => individualCorners; set { individualCorners = value; RefreshAppearance(); } }
    public Vector4 CornerRadii { get => cornerRadii; set { cornerRadii = value; RefreshAppearance(); } }
    public ShadowLayer[] Shadows { get => shadows; set { shadows = CloneShadows(value); RefreshAppearance(); } }

    // Call after editing the fields of an individual ShadowLayer at runtime.
    public void RefreshAppearance() { SetVerticesDirty(); SetMaterialDirty(); }

    public bool ApplyTheme(bool light)
    {
        RoundedImageStyle style = light ? lightStyle : darkStyle;
        if (style == null) return false;
        ApplyStyle(style);
        return true;
    }

    public void ApplyStyle(RoundedImageStyle style)
    {
        if (style == null || style.appearance == null) return;
        Appearance a = style.appearance;
        cornerRadius = a.cornerRadius; individualCorners = a.individualCorners; cornerRadii = a.cornerRadii;
        fillColor = a.fillColor; useGradient = a.useGradient; gradientTop = a.gradientTop;
        gradientBottom = a.gradientBottom; fillGradientAngle = a.fillGradientAngle;
        fillGradientMode = a.fillGradientMode;
        borderWidth = a.borderWidth; borderColor = a.borderColor; borderOpacity = a.borderOpacity;
        borderSoftness = a.borderSoftness; borderGradient = a.borderGradient;
        borderGradientStart = a.borderGradientStart; borderGradientEnd = a.borderGradientEnd;
        borderGradientAngle = a.borderGradientAngle; borderVisibility = a.borderVisibility;
        borderRevealAngle = a.borderRevealAngle; borderRevealFeather = a.borderRevealFeather;
        edgeFeather = a.edgeFeather; cornerSegments = a.cornerSegments; shadows = CloneShadows(a.shadows);

        if (style.overrideTextColor && linkedTexts != null)
        {
            foreach (TMP_Text text in linkedTexts)
            {
                if (text != null)
                    text.color = style.textColor;
            }
        }

        RefreshAppearance();
    }

    public Appearance CaptureAppearance() => new Appearance
    {
        cornerRadius = cornerRadius, individualCorners = individualCorners, cornerRadii = cornerRadii,
        fillColor = fillColor, useGradient = useGradient, gradientTop = gradientTop,
        gradientBottom = gradientBottom, fillGradientAngle = fillGradientAngle,
        fillGradientMode = fillGradientMode,
        borderWidth = borderWidth, borderColor = borderColor, borderOpacity = borderOpacity,
        borderSoftness = borderSoftness, borderGradient = borderGradient,
        borderGradientStart = borderGradientStart, borderGradientEnd = borderGradientEnd,
        borderGradientAngle = borderGradientAngle, borderVisibility = borderVisibility,
        borderRevealAngle = borderRevealAngle, borderRevealFeather = borderRevealFeather,
        edgeFeather = edgeFeather, cornerSegments = cornerSegments, shadows = CloneShadows(shadows)
    };

    private static ShadowLayer[] CloneShadows(ShadowLayer[] source)
    {
        if (source == null) return new ShadowLayer[0];
        var copy = new ShadowLayer[source.Length];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i] == null ? new ShadowLayer { enabled = false } : source[i].Copy();
        return copy;
    }

    [System.Serializable]
    public sealed class Appearance
    {
        [Min(0f)] public float cornerRadius = 24f;
        public bool individualCorners;
        public Vector4 cornerRadii = new Vector4(24f, 24f, 24f, 24f);
        public Color fillColor = new Color32(34, 43, 54, 255);
        public bool useGradient;
        public GradientMode fillGradientMode = GradientMode.Linear;
        public Color gradientTop = new Color32(82, 148, 208, 255);
        public Color gradientBottom = new Color32(69, 183, 189, 255);
        [Range(0f, 360f)] public float fillGradientAngle = 90f;
        [Min(0f)] public float borderWidth = 3f;
        public Color borderColor = new Color32(57, 70, 84, 255);
        [Range(0f, 100f)] public float borderOpacity = 100f;
        [Min(0f)] public float borderSoftness;
        public bool borderGradient;
        public Color borderGradientStart = new Color32(57, 70, 84, 255);
        public Color borderGradientEnd = new Color32(130, 150, 170, 255);
        [Range(0f, 360f)] public float borderGradientAngle = 90f;
        [Range(0f, 100f)] public float borderVisibility = 100f;
        [Range(0f, 360f)] public float borderRevealAngle;
        [Min(0f)] public float borderRevealFeather;
        [Min(0f)] public float edgeFeather = 1.5f;
        [Range(4, 32)] public int cornerSegments = 16;
        public ShadowLayer[] shadows = new ShadowLayer[0];
    }

    private bool NeedsAdvanced()
    {
        if (forceAdvancedRenderer || individualCorners || (useGradient && (fillGradientMode == GradientMode.CenterToEdge || Mathf.Abs(Mathf.DeltaAngle(fillGradientAngle, 90f)) > 0.001f))) return true;
        if (borderWidth > 0f && (borderGradient || borderOpacity < 99.999f || borderVisibility < 99.999f || borderSoftness > 0f)) return true;
        if (shadows != null)
            for (int i = 0; i < shadows.Length; i++)
                if (shadows[i] != null && shadows[i].enabled && shadows[i].opacity > 0f && shadows[i].visibility > 0f && shadows[i].color.a > 0f) return true;
        return false;
    }

    private Material GetAdvancedMaterial()
    {
        if (!NeedsAdvanced()) return null;
        if (advancedMaterial != null) return advancedMaterial;
        Shader shader = Resources.Load<Shader>(ShaderResource);
        if (shader == null) shader = Shader.Find("TwistIQ/UI/RoundedImageAdvanced");
        if (shader == null || !shader.isSupported)
        {
            if (!missingShaderLogged)
            {
                Debug.LogWarning("RoundedImage: advanced shader missing or unsupported. Install Assets/Resources/RoundedImageAdvanced.shader. Using legacy rendering.", this);
                missingShaderLogged = true;
            }
            return null;
        }
        missingShaderLogged = false;
        advancedMaterial = new Material(shader) { name = "RoundedImage (Runtime)", hideFlags = HideFlags.HideAndDontSave };
        return advancedMaterial;
    }

    public override Material material
    {
        get => GetAdvancedMaterial() ?? base.material;
        set => base.material = value;
    }

    public override void SetVerticesDirty()
    {
        base.SetVerticesDirty();
        // Image.fillAmount only dirties geometry. Advanced rendering also needs new bounds uniforms.
        if (NeedsAdvanced()) base.SetMaterialDirty();
    }

    public override void SetMaterialDirty()
    {
        base.SetMaterialDirty();
        // Adding/removing a Mask changes the padding needed by advanced geometry.
        if (NeedsAdvanced()) base.SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        GameSettings.ThemeChanged -= RefreshThemePalette;
        base.OnDisable(); // releases uGUI's stencil material before we destroy its base material
        ReleaseAdvancedMaterial();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        ReleaseAdvancedMaterial();
    }

    private void ReleaseAdvancedMaterial()
    {
        if (advancedMaterial == null) return;
        if (Application.isPlaying) Destroy(advancedMaterial); else DestroyImmediate(advancedMaterial);
        advancedMaterial = null;
    }

    private bool IsShapeMask()
    {
        Mask mask = GetComponent<Mask>();
        return mask != null && mask.isActiveAndEnabled;
    }

    private Rect ShapeRect()
    {
        Rect r = GetPixelAdjustedRect();
        if (type == Type.Filled)
        {
            float width = r.width * Mathf.Clamp01(fillAmount);
            if (fillOrigin == (int)OriginHorizontal.Right) r.x = r.xMax - width;
            r.width = width;
        }
        return r;
    }

    private static Vector2 Direction(float angle)
    {
        float rad = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
    }

    private static Vector4 ShaderColor(Color c)
    {
        if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
        return new Vector4(c.r, c.g, c.b, c.a);
    }

    private int PackShadows(out float padding, bool shapeMask)
    {
        int count = 0;
        padding = shapeMask ? 0f : Mathf.Max(edgeFeather, borderWidth > 0f ? borderSoftness : 0f) + 2f;
        if (shapeMask || shadows == null) return 0;
        for (int i = 0; i < shadows.Length && count < MaxShadowLayers; i++)
        {
            ShadowLayer s = shadows[i];
            if (s == null || !s.enabled || s.opacity <= 0f || s.visibility <= 0f || s.color.a <= 0f) continue;
            Vector2 off = Direction(s.angle) * Mathf.Max(0f, s.distance);
            Vector2 dir = Direction(s.revealAngle);
            Color c = s.color; c.a *= Mathf.Clamp01(s.opacity / 100f);
            shadowColors[count] = ShaderColor(c);
            shadowGeometry[count] = new Vector4(off.x, off.y, Mathf.Max(0f, s.blur), s.spread);
            shadowReveal[count] = new Vector4(dir.x, dir.y, Mathf.Clamp01(s.visibility / 100f), Mathf.Max(0f, s.revealFeather));
            shadowSettings[count] = new Vector4(s.kind == ShadowKind.Inner ? 1f : 0f, 0f, 0f, 0f);
            if (s.kind == ShadowKind.Outer)
                padding = Mathf.Max(padding, Mathf.Max(Mathf.Abs(off.x), Mathf.Abs(off.y)) + Mathf.Max(0f, s.spread) + Mathf.Max(0f, s.blur) + Mathf.Max(0f, edgeFeather) + 2f);
            count++;
        }
        return count;
    }

    private void ApplyUniforms(Material mat, Rect r, bool shapeMask)
    {
        if (mat == null || advancedMaterial == null || mat.shader != advancedMaterial.shader) return;
        float half = Mathf.Max(0f, Mathf.Min(r.width, r.height) * 0.5f);
        Vector4 radii = individualCorners ? cornerRadii : Vector4.one * cornerRadius;
        for (int i = 0; i < 4; i++) radii[i] = Mathf.Clamp(radii[i], 0f, half);
        Vector2 fd = Direction(fillGradientAngle), bd = Direction(borderGradientAngle), rd = Direction(borderRevealAngle);
        mat.SetVector("_HalfSize", new Vector4(Mathf.Max(0f, r.width * 0.5f), Mathf.Max(0f, r.height * 0.5f), 0f, 0f));
        mat.SetVector("_Radii", radii);
        mat.SetVector("_FillStart", ShaderColor(useGradient ? gradientBottom : fillColor));
        mat.SetVector("_FillEnd", ShaderColor(useGradient ? gradientTop : fillColor));
        mat.SetVector("_BorderStart", ShaderColor(borderGradient ? borderGradientStart : borderColor));
        mat.SetVector("_BorderEnd", ShaderColor(borderGradient ? borderGradientEnd : borderColor));
        mat.SetFloat("_FillGradientMode", useGradient && fillGradientMode == GradientMode.CenterToEdge ? 1f : 0f);
        mat.SetVector("_GradientDirs", new Vector4(fd.x, fd.y, bd.x, bd.y));
        mat.SetVector("_BorderParams", new Vector4(Mathf.Clamp(borderWidth, 0f, half), Mathf.Max(0f, borderSoftness), Mathf.Clamp01(borderOpacity / 100f), Mathf.Max(0f, edgeFeather)));
        mat.SetVector("_BorderReveal", new Vector4(rd.x, rd.y, Mathf.Clamp01(borderVisibility / 100f), Mathf.Max(0f, borderRevealFeather)));
        mat.SetFloat("_IsShapeMask", shapeMask ? 1f : 0f);
        int count = PackShadows(out _, shapeMask);
        mat.SetFloat("_ShadowCount", count);
        mat.SetVectorArray("_ShadowColors", shadowColors);
        mat.SetVectorArray("_ShadowGeometry", shadowGeometry);
        mat.SetVectorArray("_ShadowReveal", shadowReveal);
        mat.SetVectorArray("_ShadowSettings", shadowSettings);
    }

    protected override void UpdateMaterial()
    {
        if (!IsActive()) return;
        Material mat = GetAdvancedMaterial();
        Rect r = ShapeRect();
        bool shapeMask = mat != null && IsShapeMask();
        if (mat != null) ApplyUniforms(mat, r, shapeMask);
        base.UpdateMaterial();
        if (mat == null) return;
        // Mask and MaskableGraphic can cache stencil copies of the source material.
        // Refresh those copies too, including the pop material for a Mask writer.
        for (int i = 0; i < canvasRenderer.materialCount; i++)
        {
            Material rendered = canvasRenderer.GetMaterial(i);
            if (rendered != mat) ApplyUniforms(rendered, r, shapeMask);
        }
        for (int i = 0; i < canvasRenderer.popMaterialCount; i++)
            ApplyUniforms(canvasRenderer.GetPopMaterial(i), r, shapeMask);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        if (GetAdvancedMaterial() == null)
        {
            PopulateLegacyMesh(vh);
            return;
        }
        vh.Clear();
        Rect r = ShapeRect();
        if (r.width <= 0.0001f || r.height <= 0.0001f) return;
        bool shapeMask = IsShapeMask();
        PackShadows(out float pad, shapeMask);
        Vector2 center = r.center;
        Color32 tint = color;
        AddQuadVertex(vh, new Vector2(r.xMin - pad, r.yMin - pad), center, tint);
        AddQuadVertex(vh, new Vector2(r.xMin - pad, r.yMax + pad), center, tint);
        AddQuadVertex(vh, new Vector2(r.xMax + pad, r.yMax + pad), center, tint);
        AddQuadVertex(vh, new Vector2(r.xMax + pad, r.yMin - pad), center, tint);
        vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
    }

    private static void AddQuadVertex(VertexHelper vh, Vector2 p, Vector2 center, Color32 tint)
    {
        vh.AddVert(new Vector3(p.x, p.y, 0f), tint, p - center);
    }

    public float CornerRadius
    {
        get => cornerRadius;
        set { cornerRadius = Mathf.Max(0f, value); RefreshAppearance(); }
    }
    public float BorderWidth
    {
        get => borderWidth;
        set { borderWidth = Mathf.Max(0f, value); RefreshAppearance(); }
    }
    public Color BorderColor
    {
        get => borderColor;
        set { borderColor = value; RefreshAppearance(); }
    }
    public Color FillColor
    {
        get => fillColor;
        set { fillColor = value; RefreshAppearance(); }
    }
    public bool UseGradient
    {
        get => useGradient;
        set { useGradient = value; RefreshAppearance(); }
    }
    public Color GradientTop
    {
        get => gradientTop;
        set { gradientTop = value; RefreshAppearance(); }
    }
    public Color GradientBottom
    {
        get => gradientBottom;
        set { gradientBottom = value; RefreshAppearance(); }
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

    private void PopulateLegacyMesh(VertexHelper vh)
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

    private float ContourGradient(Vector2 point, Rect reference)
    {
        Vector2 p = point - reference.center;
        float len = p.magnitude;
        if (len <= .000001f) return 0f;

        Vector2 h = reference.size * .5f;
        float r = Mathf.Clamp(cornerRadius, 0f, Mathf.Min(h.x, h.y));
        Vector2 dir = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) / len;
        float edge = Mathf.Min(h.x / Mathf.Max(dir.x, .000001f), h.y / Mathf.Max(dir.y, .000001f));
        Vector2 core = h - Vector2.one * r;
        Vector2 hit = dir * edge;
        if (r > 0f && hit.x > core.x && hit.y > core.y)
        {
            float along = Vector2.Dot(dir, core);
            Vector2 offset = core - dir * along;
            edge = along + Mathf.Sqrt(Mathf.Max(r * r - offset.sqrMagnitude, 0f));
        }
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(len / Mathf.Max(edge, .000001f)));
    }

    private Color VertexColor(Vector2 point, Rect reference, bool isBorder, bool transparent)
    {
        Color c;
        if (isBorder) c = borderColor;
        else if (useGradient)
        {
            float t;
            if (fillGradientMode == GradientMode.CenterToEdge)
            {
                // Same ray/outline intersection as the advanced shader.
                t = ContourGradient(point, reference);
            }
            else
                t = Mathf.InverseLerp(reference.yMin, reference.yMax, point.y);

            c = Color.Lerp(gradientBottom, gradientTop, t);
        }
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
        if (!isBorder && useGradient && fillGradientMode == GradientMode.CenterToEdge)
        {
            AddContourFan(vh, rect, radius, reference, segments, count);
            return;
        }

        int start = vh.currentVertCount;
        AddVertex(vh, rect.center, reference, isBorder);
        for (int i = 0; i < count; i++)
            AddVertex(vh, Point(rect, radius, i, segments), reference, isBorder);
        for (int i = 0; i < count; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % count);
    }

    // Legacy-only fallback. Subdivide from the center so the gradient remains
    // smooth even without the per-pixel advanced renderer.
    private void AddContourFan(VertexHelper vh, Rect rect, float radius, Rect reference,
                               int segments, int count)
    {
        const int rings = 8;
        int start = vh.currentVertCount;
        AddVertex(vh, rect.center, reference, false);
        for (int j = 1; j <= rings; j++)
        {
            float t = j / (float)rings;
            int ring = vh.currentVertCount;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = Vector2.Lerp(rect.center, Point(rect, radius, i, segments), t);
                AddVertex(vh, p, reference, false);
            }

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                if (j == 1)
                    vh.AddTriangle(start, ring + i, ring + next);
                else
                {
                    int inner = ring - count;
                    vh.AddTriangle(inner + i, ring + i, ring + next);
                    vh.AddTriangle(inner + i, ring + next, inner + next);
                }
            }
        }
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
[CustomEditor(typeof(RoundedImage))]
[CanEditMultipleObjects]
public sealed class RoundedImageEditor : Editor
{
    private bool shapeOpen = true, borderOpen = true, shadowsOpen = true, progressOpen = false, themesOpen = true, renderingOpen = false;
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        if (shapeOpen = EditorGUILayout.Foldout(shapeOpen, "Shape / Fill", true))
        {
            Field("individualCorners", "Individual Corners");
            var individual = serializedObject.FindProperty("individualCorners");
            if (individual.boolValue || individual.hasMultipleDifferentValues) DrawCorners();
            if (!individual.boolValue || individual.hasMultipleDifferentValues) Field("cornerRadius", "Corner Radius");
            Field("fillColor", "Fill Color");
            Field("useGradient", "Use Gradient");
            if (Enabled("useGradient"))
            {
                Field("fillGradientMode", "Gradient Mode");
                var mode = serializedObject.FindProperty("fillGradientMode");
                bool centerToEdge = !mode.hasMultipleDifferentValues &&
                    mode.enumValueIndex == (int)RoundedImage.GradientMode.CenterToEdge;
                Field("gradientBottom", centerToEdge ? "Center Color" : "Gradient Start");
                Field("gradientTop", centerToEdge ? "Edge Color" : "Gradient End");
                if (!centerToEdge) Field("fillGradientAngle", "Gradient Angle");
            }
            Field("edgeFeather", "Edge Feather");
        }
        if (borderOpen = EditorGUILayout.Foldout(borderOpen, "Border", true))
        {
            Field("borderWidth", "Width"); Field("borderColor", "Color");
            Field("borderOpacity", "Opacity (%)"); Field("borderSoftness", "Softness");
            Field("borderGradient", "Use Gradient");
            if (Enabled("borderGradient"))
            {
                Field("borderGradientStart", "Gradient Start"); Field("borderGradientEnd", "Gradient End");
                Field("borderGradientAngle", "Gradient Angle");
            }
            Field("borderVisibility", "Visibility (%)"); Field("borderRevealAngle", "Reveal Angle");
            Field("borderRevealFeather", "Reveal Feather");
            EditorGUILayout.HelpBox("0° left to right, 90° bottom to top, 180° right to left, 270° top to bottom. Visibility reveals a projected part of the border, not its perimeter length.", MessageType.None);
        }
        if (shadowsOpen = EditorGUILayout.Foldout(shadowsOpen, "Shadows", true))
        {
            EditorGUILayout.HelpBox("Up to 6 active layers. Outer layers are behind the shape; Inner layers are inside it. Within each group, later layers are on top. Distance/Angle controls offset, not rotation of the button. Blur and Spread are UI units.", MessageType.None);
            var s = serializedObject.FindProperty("shadows");
            EditorGUILayout.PropertyField(s, true);
            if (s.arraySize > RoundedImage.MaxShadowLayers)
                EditorGUILayout.HelpBox("Only the first 6 active, visible layers are rendered.", MessageType.Warning);
            if (!serializedObject.isEditingMultipleObjects && GUILayout.Button("Add Shadow Layer"))
            {
                int i = s.arraySize; s.InsertArrayElementAtIndex(i);
                var e = s.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("enabled").boolValue = true;
                e.FindPropertyRelative("kind").enumValueIndex = 0;
                e.FindPropertyRelative("color").colorValue = Color.black;
                e.FindPropertyRelative("opacity").floatValue = 35f;
                e.FindPropertyRelative("distance").floatValue = 8f;
                e.FindPropertyRelative("angle").floatValue = 270f;
                e.FindPropertyRelative("blur").floatValue = 12f;
                e.FindPropertyRelative("spread").floatValue = 0f;
                e.FindPropertyRelative("visibility").floatValue = 100f;
                e.FindPropertyRelative("revealAngle").floatValue = 0f;
                e.FindPropertyRelative("revealFeather").floatValue = 0f;
            }
            if (((RoundedImage)target).GetComponent<Mask>() != null)
                EditorGUILayout.HelpBox("Shadows are suppressed when this graphic is an active stencil Mask.", MessageType.Info);
        }
        if (progressOpen = EditorGUILayout.Foldout(progressOpen, "Progress", true))
        {
            var type = serializedObject.FindProperty("m_Type");
            EditorGUI.showMixedValue = type.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int mode = EditorGUILayout.Popup("Mode", type.enumValueIndex == (int)Image.Type.Filled ? 1 : 0, new[] { "Shape", "Progress" });
            if (EditorGUI.EndChangeCheck()) type.enumValueIndex = mode == 1 ? (int)Image.Type.Filled : (int)Image.Type.Simple;
            EditorGUI.showMixedValue = false;
            if (mode == 1 || type.hasMultipleDifferentValues)
            {
                var method = serializedObject.FindProperty("m_FillMethod");
                if (!type.hasMultipleDifferentValues) method.enumValueIndex = (int)Image.FillMethod.Horizontal;
                var origin = serializedObject.FindProperty("m_FillOrigin");
                EditorGUI.showMixedValue = origin.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                int direction = EditorGUILayout.Popup("Fill Origin", origin.intValue == 1 ? 1 : 0, new[] { "Left", "Right" });
                if (EditorGUI.EndChangeCheck()) origin.intValue = direction;
                EditorGUI.showMixedValue = false;
                Field("m_FillAmount", "Progress (0-1)");
            }
        }
        if (renderingOpen = EditorGUILayout.Foldout(renderingOpen, "Interaction / Rendering", true))
        {
            Field("forceAdvancedRenderer", "Force Advanced Renderer");
            Field("m_Color", "Tint (Image Color)"); Field("m_Material", "Legacy Material");
            Field("m_RaycastTarget", "Raycast Target");
            if (Enabled("m_RaycastTarget")) Field("m_RaycastPadding", "Raycast Padding");
            Field("m_Maskable", "Maskable"); Field("cornerSegments", "Legacy Corner Segments");
            EditorGUILayout.HelpBox("Advanced effects use the included shader and a material instance. Basic legacy shapes still use the original mesh renderer. Enable Force Advanced Renderer for animated effects that might otherwise switch renderers. Leave Legacy Material empty.", MessageType.None);
        }
        if (themesOpen = EditorGUILayout.Foldout(themesOpen, "Theme Presets", true))
        {
            Field("darkStyle", "Dark Style"); Field("lightStyle", "Light Style");
            var texts = serializedObject.FindProperty("linkedTexts");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("automaticThemePalette"));
            EditorGUILayout.PropertyField(texts, new GUIContent("Linked Texts"), true);
        }
        if (serializedObject.ApplyModifiedProperties())
            foreach (Object obj in targets) if (obj is RoundedImage image) image.RefreshAppearance();
        if (themesOpen)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Apply Dark")) ApplyTheme(false);
                if (GUILayout.Button("Apply Light")) ApplyTheme(true);
            }
            if (!serializedObject.isEditingMultipleObjects)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Save to Dark Style")) SaveStyle("darkStyle");
                    if (GUILayout.Button("Save to Light Style")) SaveStyle("lightStyle");
                }
            }
            EditorGUILayout.HelpBox("Apply copies the preset and recolors Linked Texts if Override Text Color is enabled in the style asset. Save writes only the shape appearance to the shared style asset. Theme changes do not alter progress, tint, Raycast Target, or RectTransform.", MessageType.None);
        }
    }

    private bool Enabled(string name)
    {
        var p = serializedObject.FindProperty(name);
        return p != null && (p.boolValue || p.hasMultipleDifferentValues);
    }
    private void Field(string name, string label)
    {
        var p = serializedObject.FindProperty(name);
        if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label));
    }
    private void DrawCorners()
    {
        var p = serializedObject.FindProperty("cornerRadii");
        Vector4 v = p.vector4Value;
        string[] labels = { "Top Left", "Top Right", "Bottom Right", "Bottom Left" };
        string[] names = { "x", "y", "z", "w" };
        for (int i = 0; i < 4; i++)
        {
            var sub = p.FindPropertyRelative(names[i]);
            EditorGUI.showMixedValue = sub != null ? sub.hasMultipleDifferentValues : p.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            float value = EditorGUILayout.FloatField(labels[i], sub != null ? sub.floatValue : v[i]);
            if (EditorGUI.EndChangeCheck())
            {
                if (sub != null) sub.floatValue = Mathf.Max(0f, value);
                else { v[i] = Mathf.Max(0f, value); p.vector4Value = v; }
            }
            EditorGUI.showMixedValue = false;
        }
    }
    private void ApplyTheme(bool light)
    {
        Undo.RecordObjects(targets, "Apply RoundedImage Theme");
        foreach (Object obj in targets)
        {
            var image = (RoundedImage)obj;
            var texts = image.LinkedTexts;
            if (texts != null)
            {
                foreach (TMP_Text text in texts)
                    if (text != null) Undo.RecordObject(text, "Apply Text Theme");
            }

            if (!image.ApplyTheme(light)) continue;
            EditorUtility.SetDirty(image);
            PrefabUtility.RecordPrefabInstancePropertyModifications(image);

            if (texts != null)
            {
                foreach (TMP_Text text in texts)
                {
                    if (text == null) continue;
                    EditorUtility.SetDirty(text);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(text);
                }
            }
        }
        serializedObject.Update();
    }
    private void SaveStyle(string field)
    {
        var image = (RoundedImage)target;
        var style = serializedObject.FindProperty(field).objectReferenceValue as RoundedImageStyle;
        if (style == null)
        {
            EditorUtility.DisplayDialog("RoundedImage", "Assign a RoundedImageStyle asset to this field first.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Overwrite shared style?", "This updates the shared asset: " + style.name, "Save", "Cancel")) return;
        Undo.RecordObject(style, "Save RoundedImage Style");
        style.appearance = image.CaptureAppearance();
        EditorUtility.SetDirty(style);
        AssetDatabase.SaveAssets();
    }
}
#endif
