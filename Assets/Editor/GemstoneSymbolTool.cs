using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gemstone Galore: assigns reel symbol pictures to SlotView by server symbol id,
// and makes sure the info page starts hidden (otherwise it blocks all clicks).
public static class GemstoneSymbolTool
{
    const string Dir = "Assets/SL-JOL/Art/Symbol Rework/JackO Lantern_";

    // server id -> (SlotView field, picture file)
    static readonly (string field, string file)[] Map =
    {
        ("symbol00JackSprite",      "J symbol bg"),
        ("symbol01QueenSprite",     "Q symbol bg"),
        ("symbol02KingSprite",      "K symbol bg"),
        ("symbol03AceSprite",       "A symbol bg"),
        ("symbol04PickaxeSprite",   "10 symbol bg"),
        ("symbol05BlueGemSprite",   "vampire bg"),
        ("symbol06GreenGemSprite",  "green vampire bg"),
        ("symbol07OrangeGemSprite", "Blue troll bg"),
        ("symbol08RedGemSprite",    "yellow mummy"),
        ("symbol09WildSprite",      "bight vampire"),
        ("symbol10ScatterSprite",   "Pumpkin bg"),
        ("symbol11BonusSprite",     "9 symbol bg"),
    };

    [MenuItem("Gemstone/Assign Server Symbols")]
    public static void Assign()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Gemstone] Stop Play mode first."); return; }

        var view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (view == null) { Debug.LogError("[Gemstone] SlotView not found."); return; }

        var so = new SerializedObject(view);
        int ok = 0;
        foreach (var (field, file) in Map)
        {
            var prop = so.FindProperty(field);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + file + ".png");
            if (prop == null) { Debug.LogError("[Gemstone] Field missing: " + field); continue; }
            if (sprite == null) { Debug.LogError("[Gemstone] Picture missing: " + file); continue; }
            prop.objectReferenceValue = sprite;
            ok++;
        }
        so.ApplyModifiedProperties();

        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name == "InfoPageObject" && t.gameObject.scene.IsValid() && t.gameObject.activeSelf)
            {
                Undo.RecordObject(t.gameObject, "Hide info page");
                t.gameObject.SetActive(false);
                Debug.Log("[Gemstone] InfoPageObject switched off (it blocks clicks when on).");
            }
        }

        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        EditorSceneManager.SaveScene(view.gameObject.scene);
        Debug.Log($"[Gemstone] Assigned {ok}/12 symbol pictures and saved the scene.");
    }
}
