using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One UGUI mesh for the whole background burst. No physics or per-tile objects.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class VictoryPieceBurst : MaskableGraphic
{
    [Header("Burst")]
    [SerializeField, Range(4, 48)] private int pieceCount = 24;
    [SerializeField, Range(0.005f, 0.045f)] private float minCellWidthRatio = 0.014f;
    [SerializeField, Range(0.005f, 0.05f)] private float maxCellWidthRatio = 0.024f;
    [SerializeField, Min(0.1f)] private float minFlightDuration = 1.25f;
    [SerializeField, Min(0.1f)] private float maxFlightDuration = 1.75f;
    [SerializeField, Min(0f)] private float stagger = 0.20f;
    [SerializeField, Range(0f, 1f)] private float opacity = 0.86f;
    [SerializeField, Range(0.05f, 0.35f)] private float cornerRatio = 0.18f;

    private sealed class Flight
    {
        public Vector2Int[] shape;
        public Vector2 shapeCenter;
        public Vector2 origin, direction;
        public Color color;
        public float cell, radius, delay, duration, spin, angle, startDistance, bend;
    }

    private readonly List<Flight> flights = new List<Flight>(48);
    private readonly List<PieceDefinition> catalog = new List<PieceDefinition>();
    private readonly List<Color> palette = new List<Color>();
    private float elapsed;
    private float maxTime;
    private bool playing;

    protected override void OnEnable()
    {
        base.OnEnable();
        raycastTarget = false;
    }

    public void PlayBurst(LevelData level, LevelDatabase database,
        IReadOnlyList<PieceView> pieces, Vector3 launchWorld, Vector2 boardSize)
    {
        StopBurst();
        catalog.Clear();
        palette.Clear();
        var unique = new HashSet<PieceDefinition>();
        if (level != null) AddDefinitions(level.Pieces, unique);
        if (database != null && database.Levels != null)
            foreach (LevelData entry in database.Levels)
                if (entry != null) AddDefinitions(entry.Pieces, unique);
        // Use the actual appearance of spawned figures, not a hard-coded
        // yellow/rainbow palette. Skins may change the colors later.
        if (pieces != null)
            foreach (PieceView piece in pieces)
            {
                if (piece == null) continue;
                Color sample = SampleColor(piece);
                sample.a = opacity;
                palette.Add(sample);
            }
        if (catalog.Count == 0 || palette.Count == 0) return;

        Vector2 origin = rectTransform.InverseTransformPoint(launchWorld);
        float shortSide = Mathf.Max(1f, Mathf.Min(rectTransform.rect.width, rectTransform.rect.height));
        float initialRadius = Mathf.Min(boardSize.x, boardSize.y) * .27f;
        // Independent RNG: visual randomness must not change gameplay RNG.
        var random = new System.Random(unchecked(EnvironmentSeed()));
        float rotation = Range(random, 0f, Mathf.PI * 2f);
        for (int i = 0; i < pieceCount; i++)
        {
            PieceDefinition def = catalog[random.Next(catalog.Count)];
            Vector2Int[] cells = def.Cells;
            Vector2Int min = cells[0], max = cells[0];
            foreach (Vector2Int cell in cells)
            {
                min = Vector2Int.Min(min, cell);
                max = Vector2Int.Max(max, cell);
            }
            float theta = rotation + (i + Range(random, -.35f, .35f)) * (2f * Mathf.PI / pieceCount);
            float cellSize = shortSide * Range(random, minCellWidthRatio, Mathf.Max(minCellWidthRatio, maxCellWidthRatio));
            // Radius includes whole rotated shape so the last tile leaves the screen.
            float radius = new Vector2(max.x - min.x + 1, max.y - min.y + 1).magnitude * cellSize * .6f;
            var flight = new Flight
            {
                shape = cells,
                shapeCenter = ((Vector2)min + (Vector2)max) * .5f,
                direction = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)),
                origin = origin,
                color = palette[random.Next(palette.Count)],
                cell = cellSize,
                radius = radius,
                delay = Range(random, 0f, stagger),
                duration = Range(random, minFlightDuration, Mathf.Max(minFlightDuration, maxFlightDuration)),
                spin = Range(random, -250f, 250f),
                angle = Range(random, 0f, 360f),
                startDistance = initialRadius * Range(random, .35f, 1f),
                bend = shortSide * Range(random, -.065f, .065f)
            };
            maxTime = Mathf.Max(maxTime, flight.delay + flight.duration);
            flights.Add(flight);
        }
        elapsed = 0f;
        playing = flights.Count > 0;
        SetVerticesDirty();
    }

    private static int EnvironmentSeed() => System.Environment.TickCount ^ (int)(Time.unscaledTime * 1000f);

    private static float Range(System.Random random, float a, float b) =>
        Mathf.Lerp(a, b, (float)random.NextDouble());

    private void AddDefinitions(PieceDefinition[] definitions, HashSet<PieceDefinition> unique)
    {
        if (definitions == null) return;
        foreach (PieceDefinition def in definitions)
            if (def != null && def.Cells != null && def.Cells.Length > 0 && unique.Add(def))
                catalog.Add(def);
    }

    private static Color SampleColor(PieceView piece)
    {
        Image image = piece.CurrentAppearanceCell;
        if (image is RoundedImage rounded)
        {
            Color fill = rounded.UseGradient ?
                Color.Lerp(rounded.GradientTop, rounded.GradientBottom, .5f) : rounded.FillColor;
            return fill * rounded.color;
        }
        if (image != null) return image.color;
        return piece.Definition != null ? piece.Definition.Color : Color.white;
    }

    private void Update()
    {
        if (!playing) return;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= maxTime)
        {
            StopBurst();
            return;
        }
        SetVerticesDirty();
    }

    public void StopBurst()
    {
        playing = false;
        flights.Clear();
        elapsed = maxTime = 0f;
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        StopBurst();
        base.OnDisable();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!playing) return;
        Rect viewport = rectTransform.rect;
        foreach (Flight f in flights)
        {
            float t = (elapsed - f.delay) / f.duration;
            if (t < 0f || t >= 1f) continue;

            // Ray to the first edge; the margin ensures every cell is outside
            // even when a long shape is rotating. No disappearing mid-screen.
            float travel = DistanceBeyondViewport(viewport, f.origin, f.direction, f.radius + 24f);
            float distance = Mathf.Lerp(f.startDistance, Mathf.Max(f.startDistance, travel), 1f - (1f - t) * (1f - t));
            Vector2 perpendicular = new Vector2(-f.direction.y, f.direction.x);
            Vector2 center = f.origin + f.direction * distance + perpendicular * (Mathf.Sin(t * Mathf.PI) * f.bend);
            float angle = (f.angle + f.spin * t) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            Color32 tint = f.color;
            float tileSize = f.cell * .90f;
            foreach (Vector2Int cell in f.shape)
            {
                Vector2 offset = new Vector2(cell.x - f.shapeCenter.x, -(cell.y - f.shapeCenter.y)) * f.cell;
                Vector2 tileCenter = center + Rotate(offset, sin, cos);
                AddRoundedSquare(vh, tileCenter, tileSize, tileSize * cornerRatio, sin, cos, tint);
            }
        }
    }

    private static float DistanceBeyondViewport(Rect rect, Vector2 origin, Vector2 direction, float margin)
    {
        float x = direction.x > .0001f ? (rect.xMax + margin - origin.x) / direction.x :
            direction.x < -.0001f ? (rect.xMin - margin - origin.x) / direction.x : float.PositiveInfinity;
        float y = direction.y > .0001f ? (rect.yMax + margin - origin.y) / direction.y :
            direction.y < -.0001f ? (rect.yMin - margin - origin.y) / direction.y : float.PositiveInfinity;
        return Mathf.Max(1f, Mathf.Min(x, y));
    }

    private static Vector2 Rotate(Vector2 v, float sin, float cos) =>
        new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);

    // Four rounded corners, three segments per corner, one shared color.
    private static void AddRoundedSquare(VertexHelper vh, Vector2 center, float size, float radius,
        float sin, float cos, Color32 tint)
    {
        int start = vh.currentVertCount;
        vh.AddVert(center, tint, Vector2.zero);
        float half = size * .5f;
        float inner = half - radius;
        const int steps = 3;
        int edgeCount = 4 * (steps + 1);
        for (int corner = 0; corner < 4; corner++)
        {
            float startAngle = corner * Mathf.PI * .5f;
            Vector2 c = new Vector2(corner == 0 || corner == 3 ? inner : -inner,
                corner < 2 ? inner : -inner);
            for (int k = 0; k <= steps; k++)
            {
                float a = startAngle + k * Mathf.PI * .5f / steps;
                Vector2 point = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                vh.AddVert(center + Rotate(point, sin, cos), tint, Vector2.zero);
            }
        }
        for (int i = 0; i < edgeCount; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % edgeCount);
    }
}
