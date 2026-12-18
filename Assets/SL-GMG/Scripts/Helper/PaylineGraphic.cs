using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Draws one winning payline as a thin glowing line through the cell centres.
// The parts of the line that cross a winning cell are drawn faint, so the line seems to
// pass behind the glow boxes and continue brightly across the rest of the reels.
[RequireComponent(typeof(CanvasRenderer))]
public class PaylineGraphic : MaskableGraphic
{
    [SerializeField] private Color glowColor = new Color(1f, 0.22f, 0.03f, 1f);
    [SerializeField] private Color coreColor = new Color(1f, 0.80f, 0.62f, 1f);
    [SerializeField, Min(0.5f)] private float coreWidth = 4.5f;
    [SerializeField, Min(0.5f)] private float glowWidth = 20f;
    [SerializeField, Range(0f, 1f)] private float insideAlpha = 0.28f;
    [SerializeField, Range(4, 60)] private int stepsPerSegment = 24;

    private readonly List<Vector2> points = new List<Vector2>();
    private readonly List<Rect> fadedRects = new List<Rect>();

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    // Points and rects are in this object's local space.
    public void Show(IList<Vector2> linePoints, IList<Rect> winningCells)
    {
        points.Clear();
        fadedRects.Clear();
        if (linePoints != null) points.AddRange(linePoints);
        if (winningCells != null) fadedRects.AddRange(winningCells);
        gameObject.SetActive(true);
        SetVerticesDirty();
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (points.Count < 2) return;

        Color glow = glowColor * color;
        Color core = coreColor * color;
        Ribbon(vh, glowWidth, new Color(glow.r, glow.g, glow.b, glow.a * 0.55f), true);
        Ribbon(vh, coreWidth, glow, false);
        Ribbon(vh, coreWidth * 0.4f, core, false);
    }

    private void Ribbon(VertexHelper vh, float width, Color tint, bool soft)
    {
        float half = width * 0.5f;
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 a = points[i], b = points[i + 1];
            Vector2 dir = (b - a).normalized;
            if (dir == Vector2.zero) continue;
            Vector2 normal = new Vector2(-dir.y, dir.x) * half;
            // Overlap the joints a little so bends have no gaps.
            if (i > 0) a -= dir * half * 0.6f;
            if (i < points.Count - 2) b += dir * half * 0.6f;

            for (int s = 0; s < stepsPerSegment; s++)
            {
                Vector2 p0 = Vector2.Lerp(a, b, s / (float)stepsPerSegment);
                Vector2 p1 = Vector2.Lerp(a, b, (s + 1) / (float)stepsPerSegment);
                Color c = tint;
                if (Inside((p0 + p1) * 0.5f)) c.a *= insideAlpha;
                Color edge = soft ? new Color(c.r, c.g, c.b, 0f) : c;

                int start = vh.currentVertCount;
                vh.AddVert(p0 + normal, edge, Vector2.zero);
                vh.AddVert(p1 + normal, edge, Vector2.zero);
                vh.AddVert(p0, c, Vector2.zero);
                vh.AddVert(p1, c, Vector2.zero);
                vh.AddVert(p0 - normal, edge, Vector2.zero);
                vh.AddVert(p1 - normal, edge, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 3);
                vh.AddTriangle(start, start + 3, start + 2);
                vh.AddTriangle(start + 2, start + 3, start + 5);
                vh.AddTriangle(start + 2, start + 5, start + 4);
            }
        }
    }

    private bool Inside(Vector2 p)
    {
        for (int i = 0; i < fadedRects.Count; i++)
            if (fadedRects[i].Contains(p)) return true;
        return false;
    }
}
