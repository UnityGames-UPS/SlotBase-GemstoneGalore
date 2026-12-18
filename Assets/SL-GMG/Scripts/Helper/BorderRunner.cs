using UnityEngine;

// Moves this object's children around the edge of its rectangle, evenly spaced, like the
// running lights around the pick box. Each child is turned to follow the side it is on.
[RequireComponent(typeof(RectTransform))]
public class BorderRunner : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float secondsPerLap = 4f;

    private void Update()
    {
        Rect r = ((RectTransform)transform).rect;
        float perimeter = 2f * (r.width + r.height);
        if (perimeter <= 0f || transform.childCount == 0) return;

        float lap = (Time.unscaledTime / secondsPerLap) % 1f;
        for (int i = 0; i < transform.childCount; i++)
        {
            float d = ((lap + i / (float)transform.childCount) % 1f) * perimeter;
            Vector2 p;
            float angle;
            if (d < r.width) { p = new Vector2(r.xMin + d, r.yMax); angle = 0f; }
            else if ((d -= r.width) < r.height) { p = new Vector2(r.xMax, r.yMax - d); angle = 90f; }
            else if ((d -= r.height) < r.width) { p = new Vector2(r.xMax - d, r.yMin); angle = 0f; }
            else { d -= r.width; p = new Vector2(r.xMin, r.yMin + d); angle = 90f; }

            var child = (RectTransform)transform.GetChild(i);
            child.anchoredPosition = p;
            child.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
