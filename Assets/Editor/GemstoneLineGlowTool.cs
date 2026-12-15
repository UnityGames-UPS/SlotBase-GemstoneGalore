using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gemstone Galore (safe to run again):
// 1. Moves the reel area 9 units down so the top row has the same gap to the frame as the bottom row.
// 2. Turns the payline art back on and styles it like the live game: bright core + orange glow edge.
public static class GemstoneLineGlowTool
{
    const float Offset = -9f;          // reel area shift
    const float HolderY = -119.856f;   // original reel area y

    [MenuItem("Gemstone/Apply Line Glow + Reel Offset")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Gemstone] Stop Play mode first."); return; }
        var view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (view == null) { Debug.LogError("[Gemstone] SlotView not found."); return; }

        Transform slotObject = null;
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t.name == "SlotObject" && t.gameObject.scene.IsValid() && t.Find("SlotHolder") != null) slotObject = t;
        if (slotObject == null) { Debug.LogError("[Gemstone] SlotObject not found."); return; }

        SetY(slotObject, "SlotHolder", HolderY + Offset);
        SetY(slotObject, "Divider", HolderY + Offset);
        SetY(slotObject, "Winline", HolderY + Offset);
        SetY(slotObject, "SlotAnimHolderTest", HolderY + Offset);
        SetY(slotObject, "Winbox", Offset);
        SetY(slotObject, "Anticipation", -15f + Offset);
        SetY(slotObject, "Winamounts", Offset);

        int styled = 0;
        foreach (var line in Resources.FindObjectsOfTypeAll<UILineConnector>())
        {
            if (!line.gameObject.scene.IsValid()) continue;
            var so = new SerializedObject(line);
            so.FindProperty("thickness").floatValue = 9f;
            so.FindProperty("lineColor").colorValue = new Color(1f, 0.86f, 0.55f, 1f);
            so.FindProperty("useBorder").boolValue = true;
            so.FindProperty("borderColor").colorValue = new Color(1f, 0.42f, 0.06f, 0.9f);
            so.FindProperty("borderWidth").floatValue = 5f;
            so.ApplyModifiedProperties();
            styled++;
        }

        var vso = new SerializedObject(view);
        vso.FindProperty("showWinLineArt").boolValue = true;
        vso.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        EditorSceneManager.SaveScene(view.gameObject.scene);
        Debug.Log($"[Gemstone] Reel area moved {Offset} units, {styled} paylines restyled with glow and switched on. Scene saved.");
    }

    static void SetY(Transform parent, string child, float y)
    {
        var rt = parent.Find(child) as RectTransform;
        if (rt == null) { Debug.LogWarning("[Gemstone] Missing " + child); return; }
        Undo.RecordObject(rt, "Gemstone layout");
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
    }
}
