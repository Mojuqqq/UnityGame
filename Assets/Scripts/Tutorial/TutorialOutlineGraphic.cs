using UnityEngine;
using UnityEngine.UI;

/// <summary>Theme-aware hollow outline, drawn as a mesh with no filled centre.
/// Works with the standard UI material; requires no sprite or rounded-image shader.</summary>
[AddComponentMenu("UI/Tutorial Outline Graphic")]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class TutorialOutlineGraphic : MaskableGraphic
{
    [SerializeField, Min(0f)] private float cornerRadius = 26f;
    [SerializeField, Min(.1f)] private float strokeWidth = 4f;
    [SerializeField, Min(0f)] private float edgeFeather = 1f;
    [SerializeField, Range(4, 32)] private int segmentsPerCorner = 16;
    [SerializeField] private Color darkColor = new Color32(88, 221, 197, 255);
    [SerializeField] private Color lightColor = new Color32(77, 150, 126, 255);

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
        Rect r = GetPixelAdjustedRect();
        float half = Mathf.Min(r.width, r.height) * .5f;
        if (half <= .01f) return;

        // Leave a real hole even on an unusually small rect.
        float width = Mathf.Min(Mathf.Max(.1f, strokeWidth), half * .75f);
        if (width <= .01f) return;
        float feather = Mathf.Min(Mathf.Max(0f, edgeFeather), width * .5f);
        float radius = Mathf.Clamp(cornerRadius, 0f, half);
        int segments = Mathf.Clamp(segmentsPerCorner, 4, 32);
        int count = 4 * (segments + 1);
        Color tint = (Application.isPlaying && GameSettings.LightTheme ? lightColor : darkColor) * color;
        Color transparent = tint;
        transparent.a = 0f;

        // Four nested perimeters. Only strips between neighbouring perimeters
        // are triangulated: the inside of the graphic has ZERO triangles.
        // Thus it cannot hide the highlighted icon, regardless of tint/material.
        AddPerimeter(vh, r, radius, 0f, segments, feather > .001f ? transparent : tint);
        AddPerimeter(vh, r, radius, feather, segments, tint);
        AddPerimeter(vh, r, radius, width - feather, segments, tint);
        AddPerimeter(vh, r, radius, width, segments, feather > .001f ? transparent : tint);

        for (int layer = 0; layer < 3; layer++)
        {
            int a = layer * count;
            int b = (layer + 1) * count;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                vh.AddTriangle(a + i, a + j, b + j);
                vh.AddTriangle(a + i, b + j, b + i);
            }
        }
    }

    private static void AddPerimeter(VertexHelper vh, Rect r, float radius, float inset,
        int segments, Color tint)
    {
        r = new Rect(r.xMin + inset, r.yMin + inset,
            r.width - inset * 2f, r.height - inset * 2f);
        radius = Mathf.Clamp(radius - inset, 0f, Mathf.Min(r.width, r.height) * .5f);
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
            for (int step = 0; step <= segments; step++)
            {
                float angle = (180f - corner * 90f - step * 90f / segments) * Mathf.Deg2Rad;
                Vector2 p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                vh.AddVert(p, tint, Vector2.zero);
            }
        }
    }
}
