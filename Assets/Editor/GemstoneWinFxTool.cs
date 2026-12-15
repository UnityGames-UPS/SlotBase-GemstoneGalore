using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Gemstone Galore win presentation setup (safe to run again):
// 1. Win boxes: replace the rounded ProceduralImage outlines with plain Images that show
//    glowing win frame sequence (Resources/GemstoneWinBox), sized so the glow wraps each cell.
// 2. Win amount texts: move Top / TopMid / LowerMid to the centre reel of rows 0-2.
public static class GemstoneWinFxTool
{
    const float Step = 195f;
    const float HolderY = -119.856f;
    static readonly Vector2 BoxSize = new Vector2(297f, 296f);

    [MenuItem("Gemstone/Setup Win Presentation")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Gemstone] Stop Play mode first."); return; }
        var view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (view == null) { Debug.LogError("[Gemstone] SlotView not found."); return; }
        var frame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SL-JOL/Resources/GemstoneWinBox/Slot winning_00000.png");

        var so = new SerializedObject(view);
        var reels = so.FindProperty("winBoxImages");
        int swapped = 0;
        for (int c = 0; c < reels.arraySize; c++)
        {
            var images = reels.GetArrayElementAtIndex(c).FindPropertyRelative("images");
            for (int r = 0; r < images.arraySize; r++)
            {
                var prop = images.GetArrayElementAtIndex(r);
                var old = prop.objectReferenceValue as Image;
                if (old == null) continue;
                GameObject go = old.gameObject;
                Image img = old;
                if (old.GetType() != typeof(Image))
                {
                    foreach (var mb in go.GetComponents<MonoBehaviour>())
                        if (mb != null && !(mb is Image) && mb.GetType().Name.Contains("Modifier"))
                            Undo.DestroyObjectImmediate(mb);
                    Undo.DestroyObjectImmediate(old);
                    img = Undo.AddComponent<Image>(go);
                    swapped++;
                }
                img.sprite = frame;
                img.type = Image.Type.Simple;
                img.preserveAspect = false;
                img.raycastTarget = false;
                img.color = Color.white;
                ((RectTransform)go.transform).sizeDelta = BoxSize;
                prop.objectReferenceValue = img;
                go.SetActive(false); // SlotView shows them only during wins
            }
        }
        so.ApplyModifiedProperties();

        string[] rows = { "Top", "TopMid", "LowerMid" };
        foreach (var t in Resources.FindObjectsOfTypeAll<RectTransform>())
        {
            if (t.name != "Winamounts" || !t.gameObject.scene.IsValid()) continue;
            for (int r = 0; r < rows.Length; r++)
            {
                var child = t.Find(rows[r]) as RectTransform;
                if (child == null) continue;
                Undo.RecordObject(child, "Move win amount");
                child.anchoredPosition = new Vector2(0f, HolderY + Step * (1 - r));
            }
        }

        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        EditorSceneManager.SaveScene(view.gameObject.scene);
        Debug.Log($"[Gemstone] Win presentation set up: {swapped} win boxes switched to glow images, win amounts moved to the centre reel. Scene saved.");
    }
}
