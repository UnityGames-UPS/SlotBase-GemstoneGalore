using UnityEditor;
using UnityEngine;

// Gemstone Galore: edit-mode preview of the free games screens (nothing is saved).
// Run a preview item, look at the Game view, then run "Preview Off" before saving.
public static class GemstoneBonusPreview
{
    static Transform Root() { var c = GameObject.Find("MainCanvas"); return c ? c.transform.Find("BG/SlotBG/GemstoneBonus") : null; }
    static void Show(params string[] names)
    {
        var r = Root(); if (!r) return;
        foreach (Transform t in r) t.gameObject.SetActive(System.Array.IndexOf(names, t.name) >= 0);
        var bg = GameObject.Find("MainCanvas").transform.Find("BG/GemstoneFreeGamesBG");
        if (bg) bg.gameObject.SetActive(System.Array.IndexOf(names, "FreeGamesHud") >= 0);
        SceneView.RepaintAll(); UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }
    [MenuItem("Gemstone/Preview/Pick Screen")] static void Pick() => Show("Dim", "PickScreen");
    [MenuItem("Gemstone/Preview/Congratulations")] static void Board() => Show("Dim", "Rays", "Board", "FreeGamesHud");
    [MenuItem("Gemstone/Preview/Free Games Mode")] static void Mode() => Show("FreeGamesHud");
    [MenuItem("Gemstone/Preview/Preview Off")] static void Off() => Show();
}
