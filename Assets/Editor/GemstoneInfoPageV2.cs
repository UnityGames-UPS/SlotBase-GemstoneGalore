using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Gemstone Galore: rebuilds the info page to match the live game's layout (safe to run again).
// Order: PAYTABLE (2 columns) > Wild > Bonus / free games rules > Rules > Scatter table > Win Lines.
// Old Jack-O'-Lantern sections are switched off, not deleted.
public static class GemstoneInfoPageV2
{
    const string ContentPath = "BG/InfoPageObject/InfoPage/InfoPage/Viewport/Content";
    const string ArtInfo = "Assets/SL-JOL/Art/Gemstone/Info/";
    const float W = 1080f;
    const float Body = 46f;
    static readonly Color Gold = new Color(0.93f, 0.78f, 0.28f, 1f);
    static TMP_FontAsset font;

    // name, icon, ruleSymbol index (0..8 = paytable, filled with server pays), fallback text
    static readonly (string name, string icon, string pays)[] Pay =
    {
        ("Hammer", "info_hammer", "5<pos=32%>150\n4<pos=32%>30\n3<pos=32%>8"),
        ("Ace",    "info_ace",    "5<pos=32%>120\n4<pos=32%>25\n3<pos=32%>6"),
        ("King",   "info_king",   "5<pos=32%>100\n4<pos=32%>25\n3<pos=32%>5"),
        ("Queen",  "info_queen",  "5<pos=32%>100\n4<pos=32%>25\n3<pos=32%>5"),
        ("Jack",   "info_jack",   "5<pos=32%>60\n4<pos=32%>20\n3<pos=32%>5"),
        ("Red",    "info_red",    "5<pos=32%>300\n4<pos=32%>80\n3<pos=32%>20\n2<pos=32%>3"),
        ("Orange", "info_orange", "5<pos=32%>250\n4<pos=32%>75\n3<pos=32%>10\n2<pos=32%>2"),
        ("Green",  "info_green",  "5<pos=32%>250\n4<pos=32%>50\n3<pos=32%>10"),
        ("Blue",   "info_blue",   "5<pos=32%>200\n4<pos=32%>40\n3<pos=32%>10"),
    };

    [MenuItem("Gemstone/Build Info Page (Live Layout)")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Gemstone] Stop Play mode first."); return; }
        var canvas = GameObject.Find("MainCanvas");
        var content = canvas ? canvas.transform.Find(ContentPath) as RectTransform : null;
        var ui = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
        if (content == null || ui == null) { Debug.LogError("[Gemstone] Info page Content or UIManager not found."); return; }

        // Text can only be measured while the page is switched on, so turn it on for the build.
        var pageRoot = canvas.transform.Find("BG/InfoPageObject").gameObject;
        pageRoot.SetActive(true);
        Canvas.ForceUpdateCanvases();

        foreach (var t in content.GetComponentsInChildren<TextMeshProUGUI>(true)) { if (t.font != null) { font = t.font; break; } }
        MakeSprites();

        // Remove anything this tool built before, switch off the old sections.
        var keep = new HashSet<string> { "Title", "Procedural Image" };
        var children = new List<Transform>(); foreach (Transform c in content) children.Add(c);
        foreach (var c in children)
        {
            if (c.name.StartsWith("GG ")) { Undo.DestroyObjectImmediate(c.gameObject); continue; }
            if (!keep.Contains(c.name)) { Undo.RecordObject(c.gameObject, "hide"); c.gameObject.SetActive(false); }
        }
        var title = content.Find("Title/TItleTxt")?.GetComponent<TMP_Text>();
        if (title) { Undo.RecordObject(title, "title"); title.text = "PAYTABLE"; }

        var uiSo = new SerializedObject(ui);

        // 1. Paytable, 2 columns.
        float rowH = 290f;
        var pay = Section(content, "GG Paytable", rowH * 5 + 30f);
        for (int i = 0; i < Pay.Length; i++)
        {
            int col = i % 2, row = i / 2;
            float x = col == 0 ? -270f : 270f;
            float y = pay.sizeDelta.y / 2f - 30f - rowH * row - rowH / 2f;
            Img(pay, "Icon " + Pay[i].name, Pay[i].icon, new Vector2(x - 120f, y), 210f);
            var txt = Text(pay, "Pays " + Pay[i].name, Pay[i].pays, new Vector2(x + 115f, y), new Vector2(240f, 260f), Body, TextAlignmentOptions.Left);
            txt.lineSpacing = -8f;
            uiSo.FindProperty("ruleSymbol" + i + "Text").objectReferenceValue = txt;
        }

        // 2. Wild.
        var wild = Section(content, "GG Wild", 0f);
        float yy = 0f;
        Img(wild, "Icon Wild", "info_wild", new Vector2(-330f, 0f), 220f, top: true, yTop: yy);
        Text(wild, "Wild Title", "SUBSTITUTES FOR ALL\nSYMBOLS EXCEPT", new Vector2(110f, 0f), new Vector2(620f, 200f), Body + 4f, TextAlignmentOptions.Left, top: true, yTop: yy + 20f);
        yy += 240f;
        Img(wild, "Icon Scatter", null, new Vector2(-170f, 0f), 220f, top: true, yTop: yy, path: "Assets/SL-JOL/Art/ui/JackO Lantern_Pumpkin.png");
        Img(wild, "Icon Bonus", "info_bonus", new Vector2(130f, 0f), 220f, top: true, yTop: yy);
        yy += 240f;
        yy += Para(wild, "Wild Text", "ONE OR MORE WILD SUBSTITUTING ON A PAYLINE MULTIPLIES THE WIN 2X.\n3 OR MORE BONUS AWARDS THE FREE GAMES FEATURE.\nSEE GAME RULES FOR MORE INFORMATION.", yy) + 40f;
        wild.sizeDelta = new Vector2(W, yy);
        Relayout(wild);

        // 3. Bonus / free games.
        var bonus = Section(content, "GG Free Games", 0f);
        yy = 0f;
        Img(bonus, "Icon Bonus", "info_bonus", new Vector2(-330f, 0f), 240f, top: true, yTop: yy);
        yy += 260f;
        yy += Para(bonus, "Free Games Text",
            "1. FREE GAMES ARE AWARDED WHEN 3 OR MORE BONUS SYMBOLS APPEAR ON THE REELS.\n" +
            "2. PLAYERS WILL PICK 1 OF 6 GEMSTONES TO DETERMINE THE NUMBER OF GAMES AWARDED. THE GEMSTONES WILL AWARD 4 TO 7 FREE GAMES.\n" +
            "3. PLAYERS WILL ALSO PICK 1 OF 6 TNT TO AWARD A MULTIPLIER FOR THE FREE GAMES. THE TNT WILL AWARD A MULTIPLIER FROM 3X TO 6X.\n" +
            "4. ONE OR MORE WILD SUBSTITUTING ON A WINNING LINE PAYS 2X THE WIN IN FREE GAMES, IN ADDITION TO THE FREE GAMES MULTIPLIER.\n" +
            "5. FREE GAMES ARE PLAYED AT THE PAYLINES AND BET OF THE TRIGGER GAME.\n" +
            "6. THE FREE GAMES FEATURE CAN BE AWARDED DURING FREE GAMES, AWARDING THE SAME NUMBER OF GAMES AND MULTIPLIER AS THE FREE GAMES.", yy) + 40f;
        bonus.sizeDelta = new Vector2(W, yy);
        Relayout(bonus);

        Separator(content, "GG Line 1");

        // 4. Rules.
        var rules = Section(content, "GG Rules", 0f);
        yy = 20f;
        Text(rules, "Rules Title", "RULES", Vector2.zero, new Vector2(W, 80f), 60f, TextAlignmentOptions.Center, top: true, yTop: yy).color = Gold;
        yy += 100f;
        yy += Para(rules, "Rules Text",
            "1. PLAY 20 LINES FOR 20 COINS.\n2. PAYOUTS ARE MADE ACCORDING TO THE PAYTABLE.\n3. PAYLINE WINS ARE MULTIPLIED BY THE BET.\n" +
            "4. HIGHEST WIN ONLY ON EACH SELECTED PAYLINE.\n5. WINS ON DIFFERENT PAYLINES ARE ADDED.\n" +
            "6. ALL WINS BEGIN WITH THE LEFTMOST REEL AND PAY LEFT TO RIGHT ON CONSECUTIVE REELS, EXCEPT SCATTER AND BONUS.\n" +
            "7. ONE OR MORE WILD SUBSTITUTING ON A WINNING LINE PAYS 2X THE WIN.\n8. MALFUNCTION VOIDS ALL PAYS AND PLAYS.\n" +
            "9. SCATTER WINS ARE MULTIPLIED BY THE TOTAL BET.\n10. SCATTER WINS ARE ADDED TO PAYLINE WINS.", yy) + 30f;
        rules.sizeDelta = new Vector2(W, yy);
        Relayout(rules);

        // 5. Scatter table.
        var scat = Section(content, "GG Scatter", 0f);
        yy = 0f;
        Img(scat, "Icon Scatter", null, new Vector2(-300f, 0f), 240f, top: true, yTop: yy, path: "Assets/SL-JOL/Art/ui/JackO Lantern_Pumpkin.png");
        Img(scat, "Icon Wild", "info_wild", new Vector2(300f, 0f), 220f, top: true, yTop: yy);
        yy += 250f;
        var st = Text(scat, "Scatter Pays", "5<pos=20%>TOTAL BET<pos=62%>x 200\n4<pos=20%>TOTAL BET<pos=62%>x 15\n3<pos=20%>TOTAL BET<pos=62%>x 2\n2<pos=20%>TOTAL BET<pos=62%>x 1",
            new Vector2(40f, 0f), new Vector2(620f, 260f), Body, TextAlignmentOptions.Left, top: true, yTop: yy);
        uiSo.FindProperty("ruleSymbol9Text").objectReferenceValue = st;
        yy += 290f;
        scat.sizeDelta = new Vector2(W, yy);
        Relayout(scat);

        Separator(content, "GG Line 2");

        // 6. Win Lines: heading + existing payline picture + existing 20-ways footer.
        var lines = Section(content, "GG Win Lines", 0f);
        yy = 20f;
        Text(lines, "Win Lines Title", "Win Lines", Vector2.zero, new Vector2(W, 80f), 60f, TextAlignmentOptions.Center, top: true, yTop: yy, caps: false).color = Gold;
        yy += 100f;
        var linesImg = Img(lines, "Paylines", null, Vector2.zero, 0f, top: true, yTop: yy, path: "Assets/SL-JOL/Art/Gemstone/paylines_info.png");
        ((RectTransform)linesImg.transform).sizeDelta = new Vector2(960f, 640f);
        ((RectTransform)linesImg.transform).anchoredPosition = new Vector2(0f, lines.sizeDelta.y / 2f - yy - 320f);
        yy += 660f;
        lines.sizeDelta = new Vector2(W, yy);
        Relayout(lines);
        var footer = content.Find("TextObject (4)");
        if (footer) { footer.gameObject.SetActive(true); footer.SetAsLastSibling(); }

        uiSo.ApplyModifiedProperties();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        pageRoot.SetActive(false); // must be off in the saved scene, or it blocks every click
        EditorSceneManager.MarkSceneDirty(content.gameObject.scene);
        EditorSceneManager.SaveScene(content.gameObject.scene);
        Debug.Log("[Gemstone] Info page rebuilt in the live-game layout. Scene saved.");
    }

    // ---------- helpers ----------
    static void MakeSprites()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/SL-JOL/Art/Gemstone/Info" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            { imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.alphaIsTransparency = true; imp.SaveAndReimport(); }
        }
    }

    static RectTransform Section(Transform content, string name, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, name);
        go.transform.SetParent(content, false);
        go.layer = content.gameObject.layer;
        var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(W, h);
        var le = go.AddComponent<LayoutElement>(); le.preferredHeight = h; le.preferredWidth = W;
        return rt;
    }

    static void Separator(Transform content, string name)
    {
        var src = content.Find("Procedural Image");
        if (src == null) return;
        var copy = Object.Instantiate(src.gameObject, content);
        copy.name = name; copy.SetActive(true);
        Undo.RegisterCreatedObjectUndo(copy, name);
    }

    // Children placed with "top" use yTop measured from the section top; fixed up by Relayout once the height is known.
    static readonly Dictionary<RectTransform, float> topOffsets = new Dictionary<RectTransform, float>();

    static void Relayout(RectTransform section)
    {
        section.GetComponent<LayoutElement>().preferredHeight = section.sizeDelta.y;
        foreach (RectTransform c in section)
            if (topOffsets.TryGetValue(c, out float top))
                c.anchoredPosition = new Vector2(c.anchoredPosition.x, section.sizeDelta.y / 2f - top - c.sizeDelta.y / 2f);
    }

    static Image Img(RectTransform parent, string name, string icon, Vector2 pos, float size, bool top = false, float yTop = 0f, string path = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer;
        var img = go.GetComponent<Image>();
        img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path ?? (ArtInfo + icon + ".png"));
        img.preserveAspect = true; img.raycastTarget = false;
        var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = pos;
        if (top) topOffsets[rt] = yTop;
        return img;
    }

    static TextMeshProUGUI Text(RectTransform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize,
        TextAlignmentOptions align, bool top = false, float yTop = 0f, bool caps = true)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.text = text; t.fontSize = fontSize; t.alignment = align; t.color = Color.white;
        t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false; t.richText = true;
        if (caps) t.fontStyle = FontStyles.UpperCase;
        var rt = (RectTransform)go.transform; rt.sizeDelta = size; rt.anchoredPosition = pos;
        if (top) topOffsets[rt] = yTop;
        return t;
    }

    // Full-width paragraph; returns its height.
    static float Para(RectTransform parent, string name, string text, float yTop)
    {
        var t = Text(parent, name, text, Vector2.zero, new Vector2(W - 120f, 100f), Body, TextAlignmentOptions.TopLeft, top: true, yTop: yTop);
        t.paragraphSpacing = 12f;
        // Measure the real wrapped height: give the text plenty of room, build its mesh, read what was drawn.
        var rt = (RectTransform)t.transform;
        rt.sizeDelta = new Vector2(W - 120f, 6000f);
        t.ForceMeshUpdate(true, true);
        float h = Mathf.Max(t.renderedHeight, t.preferredHeight) + 24f;
        rt.sizeDelta = new Vector2(W - 120f, h);
        return h;
    }
}
