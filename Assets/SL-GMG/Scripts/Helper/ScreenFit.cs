using UnityEngine;

// Gemstone Galore: keeps a full-screen container (MainCanvas/BG) the size of the screen.
// Desktop portrait rotates the whole UI by 90 degrees, so there the container keeps a fixed
// landscape size instead. Works alongside OCController / OrientationChange without changing them.
[RequireComponent(typeof(RectTransform))]
public class ScreenFit : MonoBehaviour
{
    [Tooltip("Size used in desktop portrait, where the UI is rotated.")]
    [SerializeField] private Vector2 desktopPortraitSize = new Vector2(1920f, 1080f);

    private void OnEnable()
    {
        OrientationChange.OnOrientationChanged += Apply;
        var orientation = Object.FindFirstObjectByType<OrientationChange>();
        Apply(orientation != null ? orientation.CurrentMode : OrientationChange.OrientationMode.Landscape, 0, 0);
    }

    private void OnDisable()
    {
        OrientationChange.OnOrientationChanged -= Apply;
    }

    private void Apply(OrientationChange.OrientationMode mode, int width, int height)
    {
        var rect = (RectTransform)transform;
        if (mode == OrientationChange.OrientationMode.DesktopPortrait)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = desktopPortraitSize;
        }
        else
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }
        rect.anchoredPosition = Vector2.zero;
    }
}
