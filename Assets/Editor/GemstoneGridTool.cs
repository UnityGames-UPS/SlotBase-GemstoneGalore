#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-click conversion of the SlotBase (Jack-O'-Lantern) scene from a 5x4 grid
/// to the Gemstone Galore 5x3 grid with its 20 paylines.
/// Menu: Gemstone > Convert To 3 Rows. Safe to run once; it checks before changing.
/// </summary>
public static class GemstoneGridTool
{
    // Gemstone Galore paylines: row per reel, 0 = top, 1 = middle, 2 = bottom.
    public static readonly int[][] Paylines =
    {
        new[] {1,1,1,1,1}, new[] {0,0,0,0,0}, new[] {2,2,2,2,2}, new[] {0,1,2,1,0}, new[] {2,1,0,1,2},
        new[] {1,0,0,0,1}, new[] {1,2,2,2,1}, new[] {0,0,1,2,2}, new[] {2,2,1,0,0}, new[] {1,2,1,0,1},
        new[] {1,0,1,2,1}, new[] {0,1,1,1,0}, new[] {2,1,1,1,2}, new[] {0,1,0,1,0}, new[] {2,1,2,1,2},
        new[] {1,1,0,1,1}, new[] {1,1,2,1,1}, new[] {0,0,2,0,0}, new[] {2,2,0,2,2}, new[] {0,2,2,2,0},
    };

    const int Rows = 3;
    const float WindowHeight = 788.661f;                 // SlotHolder height (unchanged)
    const float Step = WindowHeight / Rows;              // 262.887 per row
    const float LayoutSpacing = -16f;                    // existing VerticalLayoutGroup spacing
    const float CellImageHeight = Step - LayoutSpacing;  // so one row = one step
    const int FirstResultIndex = 9;                      // strip images 9,10,11 are the visible rows
    static readonly float[] ReelX = { -490.2f, -245.1f, 0f, 245.1f, 490.2f };

    static float RowCenterY(int row) => Step * (1 - row); // holder space: +step, 0, -step

    [MenuItem("Gemstone/Convert To 3 Rows")]
    public static void ConvertTo3Rows()
    {
        SlotView view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (view == null) { Debug.LogError("[Gemstone] No SlotView in the open scene. Open GameScene first."); return; }

        var so = new SerializedObject(view);
        if (so.FindProperty("reel1ResultImages").FindPropertyRelative("bottom").objectReferenceValue == null)
        {
            Debug.LogWarning("[Gemstone] This scene is already converted to 3 rows. Nothing changed.");
            return;
        }
        var log = new List<string>();
        Undo.SetCurrentGroupName("Gemstone: Convert To 3 Rows");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Spin strips: taller cells so 3 rows fill the window.
        SerializedProperty reels = so.FindProperty("reelTransforms");
        for (int c = 0; c < reels.arraySize; c++)
        {
            var reel = reels.GetArrayElementAtIndex(c).objectReferenceValue as Transform;
            if (reel == null) continue;
            for (int i = 0; i < reel.childCount; i++)
            {
                var r = reel.GetChild(i) as RectTransform;
                if (r == null) continue;
                Undo.RecordObject(r, "resize cell");
                r.sizeDelta = new Vector2(r.sizeDelta.x, CellImageHeight);
            }
            // Strip centre so that image (FirstResultIndex + 1) sits on the middle row.
            int n = reel.childCount;
            float content = n * CellImageHeight + (n - 1) * LayoutSpacing;
            float top = CellImageHeight / 2f + (FirstResultIndex + 1) * Step;
            var rt = reel as RectTransform;
            Undo.RecordObject(rt, "move reel");
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, top - content / 2f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

            // 2. Result cells: rows 0..2 = strip images 9..11, 4th row unused.
            var res = so.FindProperty($"reel{c + 1}ResultImages");
            res.FindPropertyRelative("top").objectReferenceValue = reel.GetChild(FirstResultIndex).GetComponent<Image>();
            res.FindPropertyRelative("upperMiddle").objectReferenceValue = reel.GetChild(FirstResultIndex + 1).GetComponent<Image>();
            res.FindPropertyRelative("lowerMiddle").objectReferenceValue = reel.GetChild(FirstResultIndex + 2).GetComponent<Image>();
            res.FindPropertyRelative("bottom").objectReferenceValue = null;
            if (c == 0) log.Add($"Reel y = {rt.anchoredPosition.y:F2} (put this in SlotView ReelStartY)");
        }

        // 3. Win boxes: keep 3 per reel, move and resize to the new rows.
        SerializedProperty boxes = so.FindProperty("winBoxImages");
        float firstBoxY = float.NaN;
        for (int c = 0; c < boxes.arraySize; c++)
        {
            SerializedProperty imgs = boxes.GetArrayElementAtIndex(c).FindPropertyRelative("images");
            if (imgs.arraySize < Rows) continue;
            var first = imgs.GetArrayElementAtIndex(0).objectReferenceValue as Image;
            if (float.IsNaN(firstBoxY) && first != null)
                firstBoxY = first.rectTransform.anchoredPosition.y - (295.5f - RowCenterY(0)); // old row-0 centre was 295.5
            for (int r = 0; r < imgs.arraySize; r++)
            {
                var img = imgs.GetArrayElementAtIndex(r).objectReferenceValue as Image;
                if (img == null) continue;
                if (r >= Rows) { Undo.DestroyObjectImmediate(img.gameObject); continue; }
                var t = img.rectTransform;
                Undo.RecordObject(t, "move winbox");
                t.anchoredPosition = new Vector2(t.anchoredPosition.x, firstBoxY - r * Step);
                t.sizeDelta = new Vector2(t.sizeDelta.x, t.sizeDelta.y * Step / 195f);
            }
            while (imgs.arraySize > Rows) imgs.DeleteArrayElementAtIndex(imgs.arraySize - 1);
        }

        // 4. Animation layer: 3 row containers per column (drop the topmost one).
        var holder = so.FindProperty("slotAnimHolder").objectReferenceValue as Transform;
        if (holder != null)
        {
            for (int c = 0; c < holder.childCount; c++)
            {
                Transform col = holder.GetChild(c);
                while (col.childCount > Rows) Undo.DestroyObjectImmediate(col.GetChild(0).gameObject);
            }
        }

        // 5. Win lines: Line1..Line20 follow the Gemstone paylines, the rest are removed.
        SerializedProperty lines = so.FindProperty("winLineObjects");
        int kept = 0;
        for (int i = 0; i < lines.arraySize; i++)
        {
            var go = lines.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
            if (go == null) continue;
            if (i >= Paylines.Length) { Undo.DestroyObjectImmediate(go); continue; }
            var connector = go.GetComponent<UILineConnector>();
            if (connector == null) continue;
            var cso = new SerializedObject(connector);
            var pts = cso.FindProperty("localPoints");
            pts.arraySize = 5;
            for (int reel = 0; reel < 5; reel++)
                pts.GetArrayElementAtIndex(reel).vector2Value = new Vector2(ReelX[reel], RowCenterY(Paylines[i][reel]));
            cso.ApplyModifiedProperties();
            connector.RebuildLine();
            kept++;
        }
        while (lines.arraySize > Paylines.Length) lines.DeleteArrayElementAtIndex(lines.arraySize - 1);

        so.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        log.Add($"Win lines rebuilt: {kept}. Row step {Step:F2}, cell height {CellImageHeight:F2}.");
        Debug.Log("[Gemstone] Converted to 3 rows.\n" + string.Join("\n", log));
    }
    // ---------------------------------------------------------------------------------
    // Gemstone > Fit Grid To Frame: square-ish 3-row cells that match the Gemstone frame,
    // centred reels, hidden jackpot bar, bigger logo. Sets absolute values, so it is safe
    // to run more than once.
    // ---------------------------------------------------------------------------------
    public const float FitStep = 231f;                          // row height (matches SlotView)
    const float FitCellImageHeight = FitStep - LayoutSpacing;   // 247
    const float FitWindowHeight = FitStep * Rows;               // 693
    const float OldHolderX = 8.989f;                            // JOL reels sat 9px right of the frame centre

    [MenuItem("Gemstone/Fit Grid To Frame")]
    public static void FitGridToFrame()
    {
        SlotView view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (view == null) { Debug.LogError("[Gemstone] No SlotView in the open scene."); return; }
        var so = new SerializedObject(view);
        if (so.FindProperty("reel1ResultImages").FindPropertyRelative("bottom").objectReferenceValue != null)
        { Debug.LogError("[Gemstone] Run Gemstone > Convert To 3 Rows first."); return; }

        Undo.SetCurrentGroupName("Gemstone: Fit Grid To Frame");
        int group = Undo.GetCurrentGroup();
        var log = new List<string>();

        Transform holder = (so.FindProperty("reelTransforms").GetArrayElementAtIndex(0).objectReferenceValue as Transform).parent;
        Transform slotObject = holder.parent;

        // 1. Reel window + overlays: centred on the frame, 3 rows of FitStep.
        foreach (string name in new[] { "SlotHolder", "Divider", "Winline", "SlotAnimHolderTest" })
        {
            var t = slotObject.Find(name) as RectTransform;
            if (t == null) { log.Add("missing " + name); continue; }
            Undo.RecordObject(t, "fit");
            t.anchoredPosition = new Vector2(0f, t.anchoredPosition.y);
            t.sizeDelta = new Vector2(t.sizeDelta.x, FitWindowHeight);
        }
        foreach (string name in new[] { "Winbox", "Anticipation" })
        {
            var t = slotObject.Find(name) as RectTransform;
            if (t == null) { log.Add("missing " + name); continue; }
            Undo.RecordObject(t, "fit");
            t.anchoredPosition = new Vector2(-OldHolderX, t.anchoredPosition.y);
        }

        // 2. Spin strips.
        SerializedProperty reels = so.FindProperty("reelTransforms");
        for (int c = 0; c < reels.arraySize; c++)
        {
            var reel = reels.GetArrayElementAtIndex(c).objectReferenceValue as RectTransform;
            if (reel == null) continue;
            for (int i = 0; i < reel.childCount; i++)
            {
                var r = reel.GetChild(i) as RectTransform;
                Undo.RecordObject(r, "cell");
                r.sizeDelta = new Vector2(r.sizeDelta.x, FitCellImageHeight);
            }
            int n = reel.childCount;
            float content = n * FitCellImageHeight + (n - 1) * LayoutSpacing;
            float top = FitCellImageHeight / 2f + (FirstResultIndex + 1) * FitStep;
            Undo.RecordObject(reel, "reel");
            reel.anchoredPosition = new Vector2(reel.anchoredPosition.x, top - content / 2f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(reel);
            if (c == 0) log.Add($"Reel y = {reel.anchoredPosition.y:F2}");
        }

        // 3. Win boxes (holder-space row centre + fixed -121.25 offset of the Winbox layer).
        SerializedProperty boxes = so.FindProperty("winBoxImages");
        for (int c = 0; c < boxes.arraySize; c++)
        {
            SerializedProperty imgs = boxes.GetArrayElementAtIndex(c).FindPropertyRelative("images");
            for (int r = 0; r < imgs.arraySize; r++)
            {
                var img = imgs.GetArrayElementAtIndex(r).objectReferenceValue as Image;
                if (img == null) continue;
                var t = img.rectTransform;
                Undo.RecordObject(t, "box");
                t.anchoredPosition = new Vector2(t.anchoredPosition.x, FitStep * (1 - r) - 121.25f);
                t.sizeDelta = new Vector2(t.sizeDelta.x, 190f * FitStep / 195f);
            }
        }

        // 4. Anticipation glow columns: same proportion of the shorter window.
        var anticipation = slotObject.Find("Anticipation");
        if (anticipation != null)
            foreach (RectTransform t in anticipation)
            { Undo.RecordObject(t, "glow"); t.sizeDelta = new Vector2(t.sizeDelta.x, 932f * FitWindowHeight / WindowHeight); }

        // 5. Win lines.
        SerializedProperty lines = so.FindProperty("winLineObjects");
        for (int i = 0; i < lines.arraySize && i < Paylines.Length; i++)
        {
            var go = lines.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
            var connector = go != null ? go.GetComponent<UILineConnector>() : null;
            if (connector == null) continue;
            var cso = new SerializedObject(connector);
            var pts = cso.FindProperty("localPoints");
            pts.arraySize = 5;
            for (int reel = 0; reel < 5; reel++)
                pts.GetArrayElementAtIndex(reel).vector2Value = new Vector2(ReelX[reel], FitStep * (1 - Paylines[i][reel]));
            cso.ApplyModifiedProperties();
            connector.RebuildLine();
        }

        // 6. Jackpot bar (Grand/Major/Minor/Mini) is not part of Gemstone Galore.
        var canvasRoot = slotObject.root;
        foreach (string path in new[] { "BG/LandScapeObj/TOP/Left", "BG/LandScapeObj/TOP/Right" })
        {
            var t = canvasRoot.Find(path);
            if (t == null) { log.Add("missing " + path); continue; }
            Undo.RecordObject(t.gameObject, "hide jackpot");
            t.gameObject.SetActive(false);
        }

        // 7. Logo: bigger, centred on the frame's top beam.
        var logo = slotObject.Find("GameLogo") as RectTransform;
        if (logo != null)
        {
            Undo.RecordObject(logo, "logo");
            logo.anchoredPosition = new Vector2(0f, 300f);
            logo.sizeDelta = new Vector2(520f, 520f);
        }

        so.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        Debug.Log("[Gemstone] Grid fitted to frame.\n" + string.Join("\n", log));
    }
    // ---------------------------------------------------------------------------------
    // Gemstone > Match Live Layout: matches the live Gemstone Galore screenshot.
    // Columns 266 px, rows 211 px on screen (= 245.1 x 195 inside SlotObject, scaled 1.0853),
    // reel window centred, jackpot bar shown, logo text + gem cluster on the top beam.
    // Absolute values: safe to run again.
    // ---------------------------------------------------------------------------------
    public const float LiveStep = 195f;
    const float LiveCellImageHeight = LiveStep - LayoutSpacing;  // 211
    const float LiveWindowHeight = LiveStep * Rows;              // 585
    const float LiveScale = 1.0853f;
    static readonly Vector2 LiveSlotObjectPos = new Vector2(1.7f, 138.1f);

    [MenuItem("Gemstone/Match Live Layout")]
    public static void MatchLiveLayout()
    {
        SlotView view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (view == null) { Debug.LogError("[Gemstone] No SlotView in the open scene."); return; }
        var so = new SerializedObject(view);
        if (so.FindProperty("reel1ResultImages").FindPropertyRelative("bottom").objectReferenceValue != null)
        { Debug.LogError("[Gemstone] Run Gemstone > Convert To 3 Rows first."); return; }

        Undo.SetCurrentGroupName("Gemstone: Match Live Layout");
        int group = Undo.GetCurrentGroup();
        var log = new List<string>();
        Transform holder = (so.FindProperty("reelTransforms").GetArrayElementAtIndex(0).objectReferenceValue as Transform).parent;
        var slotObject = holder.parent as RectTransform;

        // Whole slot block: position + uniform scale.
        Undo.RecordObject(slotObject, "slot block");
        slotObject.anchoredPosition = LiveSlotObjectPos;
        slotObject.localScale = new Vector3(LiveScale, LiveScale, 1f);

        foreach (string name in new[] { "SlotHolder", "Divider", "Winline", "SlotAnimHolderTest" })
        {
            var t = slotObject.Find(name) as RectTransform;
            if (t == null) { log.Add("missing " + name); continue; }
            Undo.RecordObject(t, "window");
            t.anchoredPosition = new Vector2(0f, t.anchoredPosition.y);
            t.sizeDelta = new Vector2(t.sizeDelta.x, LiveWindowHeight);
        }

        SerializedProperty reels = so.FindProperty("reelTransforms");
        for (int c = 0; c < reels.arraySize; c++)
        {
            var reel = reels.GetArrayElementAtIndex(c).objectReferenceValue as RectTransform;
            if (reel == null) continue;
            for (int i = 0; i < reel.childCount; i++)
            {
                var r = reel.GetChild(i) as RectTransform;
                Undo.RecordObject(r, "cell");
                r.sizeDelta = new Vector2(r.sizeDelta.x, LiveCellImageHeight);
            }
            int n = reel.childCount;
            float content = n * LiveCellImageHeight + (n - 1) * LayoutSpacing;
            float top = LiveCellImageHeight / 2f + (FirstResultIndex + 1) * LiveStep;
            Undo.RecordObject(reel, "reel");
            reel.anchoredPosition = new Vector2(reel.anchoredPosition.x, top - content / 2f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(reel);
            if (c == 0) log.Add($"Reel y = {reel.anchoredPosition.y:F2}");
        }

        SerializedProperty boxes = so.FindProperty("winBoxImages");
        for (int c = 0; c < boxes.arraySize; c++)
        {
            SerializedProperty imgs = boxes.GetArrayElementAtIndex(c).FindPropertyRelative("images");
            for (int r = 0; r < imgs.arraySize; r++)
            {
                var img = imgs.GetArrayElementAtIndex(r).objectReferenceValue as Image;
                if (img == null) continue;
                Undo.RecordObject(img.rectTransform, "box");
                img.rectTransform.anchoredPosition = new Vector2(img.rectTransform.anchoredPosition.x, LiveStep * (1 - r) - 121.25f);
                img.rectTransform.sizeDelta = new Vector2(img.rectTransform.sizeDelta.x, 190f);
            }
        }

        var anticipation = slotObject.Find("Anticipation");
        if (anticipation != null)
            foreach (RectTransform t in anticipation)
            { Undo.RecordObject(t, "glow"); t.sizeDelta = new Vector2(t.sizeDelta.x, 932f * LiveWindowHeight / WindowHeight); }

        SerializedProperty lines = so.FindProperty("winLineObjects");
        for (int i = 0; i < lines.arraySize && i < Paylines.Length; i++)
        {
            var go = lines.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
            var connector = go != null ? go.GetComponent<UILineConnector>() : null;
            if (connector == null) continue;
            var cso = new SerializedObject(connector);
            var pts = cso.FindProperty("localPoints");
            pts.arraySize = 5;
            for (int reel = 0; reel < 5; reel++)
                pts.GetArrayElementAtIndex(reel).vector2Value = new Vector2(ReelX[reel], LiveStep * (1 - Paylines[i][reel]));
            cso.ApplyModifiedProperties();
            connector.RebuildLine();
        }

        // Jackpot bar is part of Gemstone Galore (see live screenshot): make sure it is shown.
        var canvasRoot = slotObject.root;
        foreach (string path in new[] { "BG/LandScapeObj/TOP/Left", "BG/LandScapeObj/TOP/Right" })
        {
            var t = canvasRoot.Find(path);
            if (t == null) { log.Add("missing " + path); continue; }
            Undo.RecordObject(t.gameObject, "show jackpot");
            t.gameObject.SetActive(true);
        }

        // Logo text on the top beam, gem cluster above it.
        var logo = slotObject.Find("GameLogo") as RectTransform;
        if (logo != null)
        {
            Undo.RecordObject(logo, "logo");
            logo.anchoredPosition = new Vector2(0f, 211f);
            logo.sizeDelta = new Vector2(440f, 440f);
            var gemsSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SL-JOL/Art/Gemstone/logo_gems.png");
            Transform gems = slotObject.Find("LogoGems") ?? logo.Find("LogoGems");
            bool gemsInsideLogo = gems != null && gems.parent == logo;
            if (gems == null && gemsSprite != null)
            {
                var go = new GameObject("LogoGems", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(go, "logo gems");
                go.transform.SetParent(slotObject, false);
                go.transform.SetSiblingIndex(logo.GetSiblingIndex());   // just behind the logo text
                gems = go.transform;
            }
            if (gems != null)
            {
                var img = gems.GetComponent<Image>();
                img.sprite = gemsSprite; img.preserveAspect = true; img.raycastTarget = false;
                var gt = gems as RectTransform;
                // Inside GameLogo (after Build Free Games UI) the position is relative to the logo.
                gt.anchoredPosition = gemsInsideLogo ? new Vector2(0f, 99f) : new Vector2(0f, 310f);
                gt.sizeDelta = new Vector2(250f, 250f);
            }
            else log.Add("logo_gems.png not found");
        }

        so.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        Debug.Log("[Gemstone] Live layout applied.\n" + string.Join("\n", log));
    }
}
#endif
