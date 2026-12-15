#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gemstone > Build Info Page: turns the Jack-O'-Lantern pay table into the Gemstone Galore one
/// (texts from the Gemstone rules screens, 8 payout blocks + scatter, 20-line picture).
/// The payout numbers are placeholders from the rules; at runtime UIManager replaces them
/// with the values the server sends.
/// </summary>
public static class GemstoneInfoTool
{
    const string ContentPath = "BG/InfoPageObject/InfoPage/InfoPage/Viewport/Content";
    const string SymbolDir = "Assets/SL-JOL/Art/Symbol Rework/JackO Lantern_";

    // Block order must match UIManager.InfoPageMultiplierSymbolIds = { 2, 5, 3, 4, 10, 6, 7, 9, 1 }.
    static readonly (string name, string[] sprites, string pays)[] Blocks =
    {
        ("Red Gem",    new[] { "yellow mummy" },             "5X 300\n4X 80\n3X 20\n2X 3"),
        ("Orange Gem", new[] { "Blue troll bg" },            "5X 250\n4X 75\n3X 10\n2X 2"),
        ("Green Gem",  new[] { "green vampire bg" },         "5X 250\n4X 50\n3X 10"),
        ("Blue Gem",   new[] { "vampire bg" },               "5X 200\n4X 40\n3X 10"),
        ("Hammer",     new[] { "10 symbol bg" },             "5X 150\n4X 30\n3X 8"),
        ("A",          new[] { "A symbol bg" },              "5X 120\n4X 25\n3X 6"),
        ("K Q",        new[] { "K symbol bg", "Q symbol bg" },"5X 100\n4X 25\n3X 5"),
        ("J",          new[] { "J symbol bg" },              "5X 60\n4X 20\n3X 5"),
    };

    [MenuItem("Gemstone/Build Info Page")]
    public static void BuildInfoPage()
    {
        var ui = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
        var view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (ui == null || view == null) { Debug.LogError("[Gemstone] Open GameScene first."); return; }
        Transform root = view.transform.root.Find("MainCanvas") ?? FindCanvas();
        Transform content = root != null ? root.Find(ContentPath) : null;
        if (content == null) { Debug.LogError("[Gemstone] Info page content not found at " + ContentPath); return; }

        Undo.SetCurrentGroupName("Gemstone: Build Info Page");
        int group = Undo.GetCurrentGroup();
        var log = new List<string>();
        Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(SymbolDir + n + ".png");
        Sprite bonus = S("9 symbol bg"), scatter = S("Pumpkin bg");

        // ---- Wild ----
        Text(content, "Wild/Text (TMP) (1)", "SUBSTITUTES FOR ALL SYMBOLS\nEXCEPT SCATTER AND BONUS.\nONE OR MORE WILD ON A WINNING\nLINE PAYS 2X THE WIN.",
             new Vector2(230f, 40f), new Vector2(560f, 300f), log);
        Place(content, "Wild/Scatter", new Vector2(150f, -190f), new Vector2(150f, 150f), scatter, log);
        Transform wildBonus = content.Find("Wild/Bonus");
        if (wildBonus == null)
        {
            Transform src = content.Find("Wild/Scatter");
            if (src != null)
            {
                wildBonus = Object.Instantiate(src.gameObject, src.parent).transform;
                wildBonus.name = "Bonus";
                Undo.RegisterCreatedObjectUndo(wildBonus.gameObject, "wild bonus");
            }
        }
        if (wildBonus != null) Place(content, "Wild/Bonus", new Vector2(320f, -190f), new Vector2(150f, 150f), bonus, log);

        // ---- Scatter ----
        Text(content, "Scatter/Multiplier", "5X 200\n4X 15\n3X 2\n2X 1", new Vector2(178f, 40f), new Vector2(450f, 260f), log);
        Text(content, "Scatter/Text (TMP) (1)", "SCATTER PAYS ANYWHERE:\nWINS X TOTAL BET,\nADDED TO LINE WINS.", new Vector2(178f, -170f), new Vector2(450f, 160f), log);

        // ---- Symbol payouts: 8 blocks, one row each ----
        Transform icons = content.Find("IconMultiPlayer");
        Transform template = icons != null ? icons.Find("Icon (2)") : null;
        var multiplierTexts = new List<TMP_Text>();
        if (template != null)
        {
            var old = new List<GameObject>();
            foreach (Transform t in icons) if (!t.name.StartsWith("Gem Block")) old.Add(t.gameObject);
            for (int i = 0; i < Blocks.Length; i++)
            {
                string blockName = "Gem Block " + (i + 1) + " - " + Blocks[i].name;
                Transform block = icons.Find(blockName);
                if (block == null)
                {
                    block = Object.Instantiate(template.gameObject, icons).transform;
                    block.name = blockName;
                    Undo.RegisterCreatedObjectUndo(block.gameObject, "gem block");
                }
                ((RectTransform)block).anchoredPosition = new Vector2(0f, 1040f - i * 270f);
                var spritesForBlock = Blocks[i].sprites;
                SetIcon(block.Find("Icon"), S(spritesForBlock[0]), new Vector2(-330f, 0f));
                Transform second = block.Find("Icon (1)");
                if (second != null)
                {
                    second.gameObject.SetActive(spritesForBlock.Length > 1);
                    if (spritesForBlock.Length > 1) SetIcon(second, S(spritesForBlock[1]), new Vector2(-110f, 0f));
                }
                Transform ofAKind = block.Find("Text (2)");
                if (ofAKind != null) ofAKind.gameObject.SetActive(false);
                var mt = block.Find("Multiplier (1)")?.GetComponent<TMP_Text>();
                if (mt != null)
                {
                    Undo.RecordObject(mt, "pays"); Undo.RecordObject(mt.rectTransform, "pays");
                    mt.text = Blocks[i].pays;
                    mt.rectTransform.anchoredPosition = new Vector2(230f, 0f);
                    mt.rectTransform.sizeDelta = new Vector2(420f, 240f);
                    mt.enableAutoSizing = true; mt.fontSizeMin = 18f; mt.fontSizeMax = Mathf.Max(mt.fontSize, 50f);
                    mt.alignment = TextAlignmentOptions.MidlineLeft;
                }
                multiplierTexts.Add(mt);
            }
            foreach (var go in old) Undo.DestroyObjectImmediate(go);
        }
        else log.Add("payout template 'IconMultiPlayer/Icon (2)' not found (already built?)");
        if (multiplierTexts.Count == 0 && icons != null)
            foreach (Transform t in icons) multiplierTexts.Add(t.Find("Multiplier (1)")?.GetComponent<TMP_Text>());

        // Wire the server-driven payout texts: ruleSymbol0..7 = blocks, ruleSymbol8 = scatter.
        var uso = new SerializedObject(ui);
        for (int i = 0; i < 10; i++)
        {
            var prop = uso.FindProperty("ruleSymbol" + i + "Text");
            if (prop == null) continue;
            Object value = null;
            if (i < multiplierTexts.Count) value = multiplierTexts[i];
            else if (i == 8) value = content.Find("Scatter/Multiplier")?.GetComponent<TMP_Text>();
            prop.objectReferenceValue = value;
        }
        uso.ApplyModifiedProperties();

        // ---- Free games (bonus) ----
        foreach (string n in new[] { "Free Games/Scatter", "Free Games/Scatter (1)", "Free Games/Scatter (2)" })
            Place(content, n, null, null, bonus, log);
        SetActive(content, "Free Games/Freegames", false, log);
        SetActive(content, "Free Games/Text (TMP) (1)/Scatter", false, log);
        SetActive(content, "Free Games/Text (TMP) (1)/Wild", false, log);
        Text(content, "Free Games/Text (TMP) (1)",
            "1. FREE GAMES ARE AWARDED WHEN 3 OR MORE BONUS SYMBOLS APPEAR ON THE REELS.\n" +
            "2. PICK 1 OF 6 GEMSTONES TO REVEAL THE NUMBER OF FREE GAMES: 4 TO 7.\n" +
            "3. PICK 1 OF 6 TNT TO REVEAL A MULTIPLIER FOR THE FREE GAMES: 3X TO 6X.\n" +
            "4. ONE OR MORE WILD ON A WINNING LINE PAYS 2X THE WIN IN FREE GAMES, IN ADDITION TO THE FREE GAMES MULTIPLIER.\n" +
            "5. FREE GAMES ARE PLAYED AT THE LINES AND BET OF THE TRIGGERING GAME.\n" +
            "6. FREE GAMES CAN BE WON AGAIN DURING FREE GAMES, WITH THE SAME NUMBER OF GAMES AND MULTIPLIER.",
            new Vector2(0f, -150f), new Vector2(1000f, 900f), log);

        // ---- Paylines + rules ----
        Place(content, "Paylines/Paylines", new Vector2(0f, 150f), new Vector2(960f, 640f),
              AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SL-JOL/Art/Gemstone/paylines_info.png"), log);
        SetActive(content, "Paylines/Text (TMP)/Scatter", false, log);
        Text(content, "Paylines/Text (TMP)",
            "PLAY 20 LINES. LINE WINS ARE MULTIPLIED BY THE BET.\n" +
            "ONLY THE HIGHEST WIN PAYS ON EACH LINE.\n" +
            "WINS ON DIFFERENT LINES ARE ADDED.\n" +
            "ALL WINS PAY LEFT TO RIGHT ON CONSECUTIVE REELS, EXCEPT SCATTER AND BONUS.\n" +
            "SCATTER WINS ARE MULTIPLIED BY THE TOTAL BET AND ADDED TO LINE WINS.\n" +
            "MALFUNCTION VOIDS ALL PAYS AND PLAYS.",
            new Vector2(11f, -330f), new Vector2(1000f, 420f), log);

        // ---- Ways ----
        Text(content, "TextObject (4)/Text (TMP)", "20 WAYS TO WIN", null, null, log);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        Debug.Log("[Gemstone] Info page built." + (log.Count > 0 ? "\n" + string.Join("\n", log) : ""));
    }

    static Transform FindCanvas()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.name == "MainCanvas") return c.transform;
        return null;
    }

    static void Text(Transform content, string path, string text, Vector2? pos, Vector2? size, List<string> log)
    {
        var t = content.Find(path);
        var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
        if (tmp == null) { log.Add("missing text " + path); return; }
        Undo.RecordObject(tmp, "text"); Undo.RecordObject(tmp.rectTransform, "text");
        tmp.text = text;
        if (pos.HasValue) tmp.rectTransform.anchoredPosition = pos.Value;
        if (size.HasValue)
        {
            tmp.rectTransform.sizeDelta = size.Value;
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 16f; tmp.fontSizeMax = Mathf.Max(tmp.fontSize, 40f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
        }
    }

    static void Place(Transform content, string path, Vector2? pos, Vector2? size, Sprite sprite, List<string> log)
    {
        var t = content.Find(path) as RectTransform;
        if (t == null) { log.Add("missing " + path); return; }
        Undo.RecordObject(t, "place");
        if (pos.HasValue) t.anchoredPosition = pos.Value;
        if (size.HasValue) t.sizeDelta = size.Value;
        var img = t.GetComponent<Image>();
        if (img != null && sprite != null) { Undo.RecordObject(img, "sprite"); img.sprite = sprite; img.preserveAspect = true; }
        else if (sprite == null) log.Add("sprite missing for " + path);
    }

    static void SetIcon(Transform t, Sprite sprite, Vector2 pos)
    {
        if (t == null) return;
        var rt = (RectTransform)t;
        Undo.RecordObject(rt, "icon");
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(240f, 240f);
        var img = t.GetComponent<Image>();
        if (img != null) { Undo.RecordObject(img, "icon"); img.sprite = sprite; img.preserveAspect = true; }
    }

    static void SetActive(Transform content, string path, bool active, List<string> log)
    {
        var t = content.Find(path);
        if (t == null) { log.Add("missing " + path); return; }
        Undo.RecordObject(t.gameObject, "active");
        t.gameObject.SetActive(active);
    }
}
#endif
