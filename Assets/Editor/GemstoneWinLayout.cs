using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Gemstone > Layout > Apply Win Layout
// Win presentation laid out on the reel frame art, like the live game:
//  - reels (symbols) centred in the frame's cells
//  - glow boxes fill their cell, neighbours meet on the divider, thin border (9-slice)
//  - dark cells over everything that is not part of the win
//  - one glowing payline through the cell centres, win amounts on top
//  - anticipation frames centred on their reels
// Records Undo; save the scene with File > Save.
public static class GemstoneWinLayout
{
    const float BorderScale = 1.6f; // pixelsPerUnitMultiplier: higher = thinner border
    // Visible reel cells in SlotObject units (left frame edge, dividers, right frame edge; top to bottom).
    static readonly float[] ColumnEdges = { -600.5f, -374.5f, -122.3f, 125.6f, 375.8f, 587.7f };
    static readonly float[] RowEdges = { 154.7f, -38.8f, -232.3f, -425.8f };
    const float AnticipationArtOffsetY = 4.3f; // the flame art sits slightly above the centre of its frame
    static readonly Color DimColor = new Color(0.04f, 0.04f, 0.05f, 0.78f);

    static float ColumnCentre(int c) => (ColumnEdges[c] + ColumnEdges[c + 1]) * 0.5f;
    static float RowCentre(int r) => (RowEdges[r] + RowEdges[r + 1]) * 0.5f;

    [MenuItem("Gemstone/Layout/Apply Win Layout")]
    static void Apply()
    {
        GameObject slotObject = GameObject.Find("SlotObject");
        if (slotObject == null) { Debug.LogError("[WinLayout] SlotObject not found"); return; }
        Transform root = slotObject.transform;

        // Reels centred in the frame cells (x per reel, middle row on the middle cell).
        var holder = root.Find("SlotHolder") as RectTransform;
        if (holder != null)
        {
            Undo.RecordObject(holder, "Win layout");
            holder.anchoredPosition = new Vector2(holder.anchoredPosition.x, RowCentre(1));
            for (int c = 0; c < holder.childCount && c < 5; c++)
            {
                var reel = (RectTransform)holder.GetChild(c);
                Undo.RecordObject(reel, "Win layout");
                reel.anchoredPosition = new Vector2(ColumnCentre(c) - holder.anchoredPosition.x, reel.anchoredPosition.y);
            }
        }

        // Glow boxes.
        Transform winbox = root.Find("Winbox");
        int boxes = 0;
        if (winbox != null)
        {
            for (int c = 0; c < winbox.childCount && c < 5; c++)
            {
                Transform reel = winbox.GetChild(c);
                for (int r = 0; r < reel.childCount && r < 3; r++)
                {
                    var image = reel.GetChild(r).GetComponent<Image>();
                    if (image == null) continue;
                    Undo.RecordObject(image, "Win layout");
                    image.type = Image.Type.Sliced;
                    image.fillCenter = true;
                    image.pixelsPerUnitMultiplier = BorderScale;
                    image.preserveAspect = false;
                    FitToCell(image.rectTransform, root, c, r);
                    boxes++;
                }
            }
        }

        // Dark cells for everything that is not part of the win (drawn over the symbols, under the boxes).
        Transform dim = root.Find("WinDim");
        if (dim == null)
        {
            var go = new GameObject("WinDim", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Win layout");
            go.layer = slotObject.layer;
            dim = go.transform;
            dim.SetParent(root, false);
        }
        var dimRt = (RectTransform)dim;
        dimRt.anchorMin = dimRt.anchorMax = dimRt.pivot = new Vector2(0.5f, 0.5f);
        dimRt.anchoredPosition = Vector2.zero;
        dimRt.sizeDelta = new Vector2(100f, 100f);
        for (int i = 0; i < 15; i++)
        {
            int c = i / 3, r = i % 3;
            string name = $"Reel{c + 1}Row{r + 1}";
            Transform cell = i < dim.childCount ? dim.GetChild(i) : null;
            if (cell == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = slotObject.layer;
                cell = go.transform;
                cell.SetParent(dim, false);
            }
            cell.name = name;
            var img = cell.GetComponent<Image>();
            img.sprite = null;
            img.color = DimColor;
            img.raycastTarget = false;
            FitToCell((RectTransform)cell, root, c, r);
            cell.gameObject.SetActive(true);
        }
        dim.gameObject.SetActive(false);

        // Payline graphic.
        Transform line = root.Find("Payline");
        if (line == null)
        {
            var go = new GameObject("Payline", typeof(RectTransform), typeof(CanvasRenderer), typeof(PaylineGraphic));
            Undo.RegisterCreatedObjectUndo(go, "Win layout");
            go.layer = slotObject.layer;
            line = go.transform;
            line.SetParent(root, false);
        }
        var lineRt = (RectTransform)line;
        lineRt.anchorMin = lineRt.anchorMax = lineRt.pivot = new Vector2(0.5f, 0.5f);
        lineRt.anchoredPosition = Vector2.zero;
        lineRt.sizeDelta = new Vector2(100f, 100f);
        var lineSo = new SerializedObject(line.GetComponent<PaylineGraphic>());
        lineSo.FindProperty("coreWidth").floatValue = 6.5f;
        lineSo.FindProperty("glowWidth").floatValue = 30f;
        lineSo.ApplyModifiedProperties();
        line.gameObject.SetActive(false);

        // Anticipation frames (reels 2-5) centred on their reels.
        Transform anticipation = root.Find("Anticipation");
        if (anticipation != null)
        {
            Vector2 a = ((RectTransform)anticipation).anchoredPosition;
            for (int i = 0; i < anticipation.childCount; i++)
            {
                var frame = (RectTransform)anticipation.GetChild(i);
                string digits = new string(frame.name.Where(char.IsDigit).ToArray());
                if (!int.TryParse(digits, out int reel) || reel < 1 || reel > 5) continue;
                Undo.RecordObject(frame, "Win layout");
                frame.anchoredPosition = new Vector2(ColumnCentre(reel - 1) - a.x, RowCentre(1) - a.y - AnticipationArtOffsetY);
            }
        }

        // Draw order: symbols, dark cells, glow boxes, payline, anticipation, info card, win amounts, logo.
        Transform winamounts = root.Find("Winamounts");
        Transform oldLines = root.Find("Winline");
        int index = holder != null ? holder.GetSiblingIndex() + 1 : 0;
        foreach (Transform t in new[] { root.Find("Divider"), dim, winbox, line })
            if (t != null) t.SetSiblingIndex(index++);
        if (oldLines != null && winamounts != null) oldLines.SetSiblingIndex(winamounts.GetSiblingIndex());

        var slotView = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (slotView != null)
        {
            var so = new SerializedObject(slotView);
            so.FindProperty("winDimCells").objectReferenceValue = dimRt;
            so.FindProperty("paylineGraphic").objectReferenceValue = line.GetComponent<PaylineGraphic>();
            so.ApplyModifiedProperties();
        }

        string order = string.Join(", ", Enumerable.Range(0, root.childCount).Select(i => root.GetChild(i).name));
        System.IO.File.WriteAllText("Library/GemstoneTidy/win_layout_log.txt", $"{boxes} boxes; order: {order}\n");
        Debug.Log($"[WinLayout] {boxes} glow boxes fitted to the reel cells. Order: {order}. Save the scene with File > Save.");
    }

    // Places a rect exactly on cell (c, r) of the reel frame, whatever its parent is.
    static void FitToCell(RectTransform rt, Transform root, int c, int r)
    {
        Undo.RecordObject(rt, "Win layout");
        Vector3 min = root.TransformPoint(new Vector3(ColumnEdges[c], RowEdges[r + 1], 0f));
        Vector3 max = root.TransformPoint(new Vector3(ColumnEdges[c + 1], RowEdges[r], 0f));
        var parent = (RectTransform)rt.parent;
        Vector3 lmin = parent.InverseTransformPoint(min);
        Vector3 lmax = parent.InverseTransformPoint(max);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        Vector2 parentCentreOffset = Vector2.Scale(parent.rect.size, new Vector2(0.5f, 0.5f) - parent.pivot);
        rt.anchoredPosition = (Vector2)((lmin + lmax) * 0.5f) - parentCentreOffset;
        rt.sizeDelta = new Vector2(lmax.x - lmin.x, lmax.y - lmin.y);
    }
}
