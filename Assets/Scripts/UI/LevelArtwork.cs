using UnityEngine;
using UnityEngine.UI;

// Local vector artwork. The buttons keep their original events and hit targets.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LevelArtwork : MaskableGraphic
{
    public enum Kind { Back, Bulb, Eraser, Tray, Home }
    [SerializeField] private Kind kind;
    [SerializeField, Range(0, 1)] private float bottomOpacity = .68f;
    [SerializeField] private Color divider = new Color32(83, 221, 202, 230);
    private Vector2 origin;
    private float unit;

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
        Rect r = rectTransform.rect;
        if (r.width <= 0 || r.height <= 0) return;
        origin = r.center;
        unit = Mathf.Min(r.width, r.height) / 100f;
        switch (kind)
        {
            case Kind.Back:
                Box(vh, -4, 12, 12, 44, 6, -44, GameSettings.LightTheme && Application.isPlaying ? 0x8d7f73 : 0xffffff, GameSettings.LightTheme && Application.isPlaying ? 0x8d7f73 : 0xd6e7ea);
                Box(vh, -4, -12, 12, 44, 6, 44, GameSettings.LightTheme && Application.isPlaying ? 0x8d7f73 : 0xffffff, GameSettings.LightTheme && Application.isPlaying ? 0x8d7f73 : 0xd6e7ea);
                break;
            case Kind.Home:
                DrawHome(vh);
                break;
            case Kind.Bulb:
                for (int i = -1; i <= 1; ++i)
                    Box(vh, i * 28, i == 0 ? 40 : 29, 7, 17, 3.5f, -i * 44, 0xffef93, 0xfab82b);
                Box(vh, 0, -39, 16, 14, 7, 0, 0xe4f6ff, 0x7492a3);
                Box(vh, 0, -21, 31, 25, 8, 0, 0xffcd39, 0xe99006);
                Box(vh, 0, -2, 53, 53, 26.5f, 0, 0xffef77, 0xffb30e);
                Box(vh, -12, 10, 5, 11, 2.5f, -40, 0xfffce1, 0xffeb86);
                for (int i = 0; i < 2; ++i)
                    Box(vh, 0, -30 - i * 7, 29 - 3 * i, 6, 3, 0, 0xf1ffff, 0x8aa9ba);
                break;
            case Kind.Eraser:
                Box(vh, 0, -4, 47, 88, 13, -42, 0x32659d, 0x7598b0);
                Box(vh, 0, 1, 46, 86, 12, -42, 0xffffff, 0xb3d3ed);
                Box(vh, 8, 10, 47, 62, 12, -42, 0x91d4ff, 0x2372ca);
                Box(vh, -6, -6, 47, 20, 2, -42, 0x479def, 0x2879d1);
                Box(vh, -14, -15, 46, 5, 2, -42, 0xffffff, 0xddecff);
                Box(vh, 10, 32, 5, 11, 2.5f, -42, 0xd6f3ff, 0x91d0ff);
                break;
            case Kind.Tray:
                DrawTray(vh, r);
                break;
        }
    }

    private static Color Ink(int rgb) =>
        new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    // Rounded convex fan with a feathered outer ring.
    private void Box(VertexHelper vh, float x, float y, float width, float height,
        float radius, float degrees, int top, int bottom)
    {
        Vector2 center = origin + new Vector2(x, y) * unit;
        Quaternion q = Quaternion.Euler(0, 0, degrees);
        Color a = Ink(bottom) * color, b = Ink(top) * color;
        int start = vh.currentVertCount;
        vh.AddVert(center, Color.Lerp(a, b, .5f), Vector2.zero);
        const int count = 36;
        for (int j = 0; j < count; j++)
        {
            int corner = j / 9;
            float t = (corner + (j % 9) / 8f) * Mathf.PI * .5f;
            Vector2 n = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
            Vector2 p = new Vector2((corner == 0 || corner == 3 ? 1 : -1) * (width / 2 - radius),
                (corner < 2 ? 1 : -1) * (height / 2 - radius)) + n * radius;
            Color c = Color.Lerp(a, b, p.y / height + .5f);
            vh.AddVert(center + (Vector2)(q * (Vector3)(p * unit)), c, Vector2.zero);
            c.a = 0;
            vh.AddVert(center + (Vector2)(q * (Vector3)(p * unit + n * 1.35f)), c, Vector2.zero);
        }
        for (int j = 0; j < count; j++)
        {
            int i = start + 1 + j * 2, k = start + 1 + (j + 1) % count * 2;
            vh.AddTriangle(start, k, i);
            vh.AddTriangle(i, k, k + 1);
            vh.AddTriangle(i, k + 1, i + 1);
        }
    }

    // Original home silhouette with a transparent doorway. Same icon geometry
    // in both themes; light uses the established warm-grey Soft UI ink.
    private void DrawHome(VertexHelper vh)
    {
        bool light = Application.isPlaying && GameSettings.LightTheme;
        Color top = Ink(light ? 0x8d7f73 : 0xffffff) * color;
        Color bottom = Ink(light ? 0x8d7f73 : 0xcbdde4) * color;

        // Roof and three non-overlapping wall sections. No background or door fill.
        HomeTriangle(vh, new Vector2(0, 35), new Vector2(37, 3), new Vector2(-37, 3), top, bottom);
        HomeQuad(vh, -28, -9, 28, 3, top, bottom);
        HomeQuad(vh, -28, -31, -10, -9, top, bottom);
        HomeQuad(vh, 10, -31, 28, -9, top, bottom);

        // A one-unit transparent feather around the outside and the door opening.
        Vector2[] outline =
        {
            new Vector2(0, 35), new Vector2(37, 3), new Vector2(28, 3),
            new Vector2(28, -31), new Vector2(10, -31), new Vector2(10, -9),
            new Vector2(-10, -9), new Vector2(-10, -31), new Vector2(-28, -31),
            new Vector2(-28, 3), new Vector2(-37, 3)
        };
        int start = vh.currentVertCount;
        int n = outline.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 point = outline[i];
            Vector2 a = (point - outline[(i + n - 1) % n]).normalized;
            Vector2 b = (outline[(i + 1) % n] - point).normalized;
            Vector2 na = new Vector2(-a.y, a.x);
            Vector2 nb = new Vector2(-b.y, b.x);
            Vector2 bisector = (na + nb).normalized;
            float miter = Mathf.Min(2f, 1f / Mathf.Max(.5f, Vector2.Dot(bisector, nb)));
            Color c = HomeColor(point, top, bottom);
            vh.AddVert(origin + point * unit, c, Vector2.zero);
            c.a = 0f;
            vh.AddVert(origin + (point + bisector * miter) * unit, c, Vector2.zero);
        }
        for (int i = 0; i < n; i++)
        {
            int a = start + i * 2;
            int b = start + ((i + 1) % n) * 2;
            vh.AddTriangle(a, a + 1, b + 1);
            vh.AddTriangle(a, b + 1, b);
        }
    }

    private static Color HomeColor(Vector2 p, Color top, Color bottom) =>
        Color.Lerp(bottom, top, Mathf.InverseLerp(-31f, 35f, p.y));

    private void HomeTriangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color top, Color bottom)
    {
        int i = vh.currentVertCount;
        vh.AddVert(origin + a * unit, HomeColor(a, top, bottom), Vector2.zero);
        vh.AddVert(origin + b * unit, HomeColor(b, top, bottom), Vector2.zero);
        vh.AddVert(origin + c * unit, HomeColor(c, top, bottom), Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
    }

    private void HomeQuad(VertexHelper vh, float left, float bottomY, float right, float topY, Color top, Color bottom)
    {
        Vector2 a = new Vector2(left, topY);
        Vector2 b = new Vector2(right, topY);
        Vector2 c = new Vector2(right, bottomY);
        Vector2 d = new Vector2(left, bottomY);
        HomeTriangle(vh, a, b, c, top, bottom);
        HomeTriangle(vh, a, c, d, top, bottom);
    }

    private void DrawTray(VertexHelper vh, Rect r)
    {
        // Only the background bleeds past the safe area. Pieces stay inside.
        float bleed = r.height;
        bool light = Application.isPlaying && GameSettings.LightTheme;
        Color shade = Ink(light ? 0xf0ddd4 : 0x030a13);
        for (int i = 0; i <= 17; i++)
        {
            float t = Mathf.Min(1f, i / 16f);
            float y = r.yMax - t * r.height - (i == 17 ? bleed : 0);
            shade.a = bottomOpacity * Mathf.SmoothStep(0, 1, t);
            Pair(vh, new Vector2(r.xMin - bleed, y), new Vector2(r.xMax + bleed, y), shade, i);
        }
        for (int i = 0; i <= 24; i++)
        {
            float t = i / 24f;
            float x = Mathf.Lerp(r.xMin, r.xMax, .03f + .94f * t);
            Color c = light ? (Color)new Color32(133, 186, 155, 190) : divider;
            c.a *= Mathf.Sin(Mathf.PI * t);
            Pair(vh, new Vector2(x, r.yMax - 3), new Vector2(x, r.yMax + 1), c, i);
        }
    }

    private static void Pair(VertexHelper vh, Vector2 a, Vector2 b, Color c, int index)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, c, Vector2.zero);
        vh.AddVert(b, c, Vector2.zero);
        if (index == 0) return;
        vh.AddTriangle(i - 2, i - 1, i);
        vh.AddTriangle(i, i - 1, i + 1);
    }
}
