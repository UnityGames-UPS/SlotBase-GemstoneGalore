using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Gemstone Galore: builds the free games presentation in the scene and wires it to UIManager.
// Safe to run again: it deletes what it built before and builds it fresh.
//  - MainCanvas/BG/GemstoneFreeGamesBG         violet background (shown during free games)
//  - MainCanvas/BG/SlotBG/GemstoneBonus        board, pick screen, free games banner and badges
//  - Old Jack-O'-Lantern free games art (Mid label, End panel) is switched off, not deleted.
//  - The blue band of the jackpot bar is drawn behind the reels so the logo gems sit above it.
public static class GemstoneFreeGamesBuilder
{
    const string Art = "Assets/SL-JOL/Art/Gemstone/Bonus/";
    static TMP_FontAsset font;

    static readonly Color Brown = new Color(0.30f, 0.23f, 0.21f, 1f);
    static readonly Color GoldTop = new Color(1f, 0.93f, 0.45f, 1f);
    static readonly Color GoldBottom = new Color(1f, 0.55f, 0.08f, 1f);

    [MenuItem("Gemstone/Build Free Games UI")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Gemstone] Stop Play mode first."); return; }

        var canvas = GameObject.Find("MainCanvas");
        var bg = canvas ? canvas.transform.Find("BG") : null;
        var slotBG = bg ? bg.Find("SlotBG") : null;
        var landscapeImg = bg ? bg.Find("LandScapeIMG") as RectTransform : null;
        var top = bg ? bg.Find("LandScapeObj/TOP") : null;
        var ui = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
        var view = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        if (!bg || !slotBG || !landscapeImg || !top || !ui || !view)
        { Debug.LogError("[Gemstone] Could not find MainCanvas/BG, SlotBG, LandScapeIMG, TOP, UIManager or SlotView."); return; }

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/SL-JOL/Font/Anton-Regular SDF.asset");
        MakeSprites();

        // Remove the previous build.
        var oldRoot = slotBG.Find("GemstoneBonus"); if (oldRoot) Undo.DestroyObjectImmediate(oldRoot.gameObject);
        var oldBg = bg.Find("GemstoneFreeGamesBG"); if (oldBg) Undo.DestroyObjectImmediate(oldBg.gameObject);

        // ---- violet background, just above the normal background ----
        var fgBg = NewImage(bg, "GemstoneFreeGamesBG", Sprite("Assets/SL-JOL/Art/Gemstone/freegames_bg.png"), Vector2.zero, landscapeImg.sizeDelta);
        var fgRt = (RectTransform)fgBg.transform;
        fgRt.anchorMin = landscapeImg.anchorMin; fgRt.anchorMax = landscapeImg.anchorMax; fgRt.pivot = landscapeImg.pivot;
        fgRt.anchoredPosition = landscapeImg.anchoredPosition; fgRt.sizeDelta = landscapeImg.sizeDelta;
        fgBg.preserveAspect = false;
        fgRt.SetSiblingIndex(landscapeImg.GetSiblingIndex() + 1);
        fgBg.gameObject.SetActive(false);

        // ---- root ----
        var root = new GameObject("GemstoneBonus", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "GemstoneBonus");
        root.transform.SetParent(slotBG, false);
        root.layer = slotBG.gameObject.layer;
        var rootRt = (RectTransform)root.transform; rootRt.sizeDelta = new Vector2(1920f, 1080f);
        root.transform.SetAsLastSibling();
        var bonus = root.AddComponent<GemstoneBonusUI>();

        // Dim (blocks clicks on the reels while a board / pick screen is up).
        var dim = NewImage(rootRt, "Dim", null, Vector2.zero, new Vector2(4000f, 4000f));
        dim.color = new Color(0f, 0f, 0f, 0f); dim.raycastTarget = true;

        // Free games HUD: banner + two multiplier badges.
        var hud = new GameObject("FreeGamesHud", typeof(RectTransform)); hud.transform.SetParent(rootRt, false);
        var hudRt = (RectTransform)hud.transform; hudRt.sizeDelta = new Vector2(1920f, 1080f);
        var banner = NewText(hudRt, "Banner", "FREE GAME  0  OF  0", new Vector2(0f, 372f), new Vector2(1000f, 100f), 66f, Color.white);
        Gold(banner);
        var badgeTexts = new List<TMP_Text>();
        foreach (float x in new[] { -840f, 840f })
        {
            var badge = NewImage(hudRt, x < 0 ? "MultiplierLeft" : "MultiplierRight", Sprite(Art + "multiplier_blank.png"), new Vector2(x, 300f), new Vector2(210f, 174f));
            var num = NewText((RectTransform)badge.transform, "Value", "3", new Vector2(28f, -26f), new Vector2(80f, 70f), 58f, Color.white);
            Gold(num);
            badgeTexts.Add(num);
        }

        // Rays + board (Bonus Game / Congratulations).
        // Round rays texture, larger than the screen diagonal, so no edge shows while it turns.
        var rays = NewImage(rootRt, "Rays", Sprite(Art + "rays.png"), new Vector2(0f, 10f), new Vector2(2400f, 2400f));
        rays.color = new Color(1f, 1f, 1f, 0.6f); rays.preserveAspect = false;
        var board = NewImage(rootRt, "Board", Sprite(Art + "bonus_board.png"), new Vector2(0f, 0f), new Vector2(846f, 607f));
        board.raycastTarget = true;
        var boardButton = board.gameObject.AddComponent<Button>(); boardButton.transition = Selectable.Transition.None;
        var ribbon = NewImage((RectTransform)board.transform, "Ribbon", Sprite("Assets/SL-JOL/Art/Gemstone/congratulations_ribbon.png"), new Vector2(0f, 300f), new Vector2(1100f, 254f));
        var boardTitle = NewText((RectTransform)board.transform, "Title", "BONUS GAME", new Vector2(0f, 95f), new Vector2(760f, 130f), 96f, Color.white);
        Outline(boardTitle, new Color(0.18f, 0.16f, 0.15f, 1f), 0.22f);
        var boardValue = NewText((RectTransform)board.transform, "Value", "", new Vector2(0f, -90f), new Vector2(760f, 170f), 110f, Color.white);
        Gold(boardValue);

        // Pick screen.
        var pick = NewImage(rootRt, "PickScreen", Sprite(Art + "pick_screen.png"), new Vector2(0f, 8f), new Vector2(1398f, 865f));
        pick.raycastTarget = true;
        var pickRt = (RectTransform)pick.transform;
        // Scaled so its wooden posts line up with the main reel frame behind it.
        pickRt.anchoredPosition = new Vector2(0f, -60f);
        pickRt.localScale = Vector3.one * 1.1f;
        var pickTitle = NewText(pickRt, "Title", "PICK A GEMSTONE TO REVEAL\nNUMBER OF FREE SPINS", new Vector2(8f, -282f), new Vector2(1150f, 150f), 58f, Brown);
        pickTitle.lineSpacing = -8f;
        Vector2 box = new Vector2(8f, 31f);
        float[] xs = { -375f, -225f, -75f, 75f, 225f, 375f };
        float[] ys = { 70f, 110f, 70f, 110f, 70f, 110f };
        var items = new List<Button>();
        for (int i = 0; i < 6; i++)
        {
            var item = NewImage(pickRt, "Pick " + (i + 1), Sprite(Art + "pick_gem.png"), box + new Vector2(xs[i], ys[i] - 40f), new Vector2(165f, 150f));
            item.raycastTarget = true;
            var b = item.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            var v = NewText((RectTransform)item.transform, "Value", "6", Vector2.zero, new Vector2(170f, 110f), 90f, Color.white);
            Outline(v, new Color(0.25f, 0.08f, 0.02f, 1f), 0.25f);
            v.gameObject.SetActive(false);
            items.Add(b);
        }
        var table = NewImage(pickRt, "Table", null, box + new Vector2(0f, -150f), new Vector2(440f, 110f));
        table.color = new Color(0.12f, 0.09f, 0.08f, 0.85f);
        var tableSpins = NewText((RectTransform)table.transform, "Spins", "?", new Vector2(-105f, 18f), new Vector2(200f, 60f), 52f, Color.white);
        var tableMult = NewText((RectTransform)table.transform, "Multiplier", "?", new Vector2(105f, 18f), new Vector2(200f, 60f), 52f, Color.white);
        var l1 = NewText((RectTransform)table.transform, "SpinsLabel", "FREE SPINS", new Vector2(-105f, -30f), new Vector2(200f, 40f), 28f, new Color(0.35f, 1f, 0.55f, 1f));
        var l2 = NewText((RectTransform)table.transform, "MultiplierLabel", "MULTIPLIER", new Vector2(105f, -30f), new Vector2(200f, 40f), 28f, new Color(0.35f, 1f, 0.55f, 1f));

        // Wire the component.
        var so = new SerializedObject(bonus);
        so.FindProperty("dim").objectReferenceValue = dim;
        so.FindProperty("boardGroup").objectReferenceValue = board.transform;
        so.FindProperty("rays").objectReferenceValue = rays.transform;
        so.FindProperty("ribbon").objectReferenceValue = ribbon.gameObject;
        so.FindProperty("boardTitle").objectReferenceValue = boardTitle;
        so.FindProperty("boardValue").objectReferenceValue = boardValue;
        so.FindProperty("boardButton").objectReferenceValue = boardButton;
        so.FindProperty("pickPanel").objectReferenceValue = pickRt;
        so.FindProperty("pickTitle").objectReferenceValue = pickTitle;
        SetList(so.FindProperty("pickItems"), items.ConvertAll(x => (Object)x));
        so.FindProperty("gemSprite").objectReferenceValue = Sprite(Art + "pick_gem.png");
        so.FindProperty("tntSprite").objectReferenceValue = Sprite(Art + "tnt_crate.png");
        so.FindProperty("tableSpins").objectReferenceValue = tableSpins;
        so.FindProperty("tableMultiplier").objectReferenceValue = tableMult;
        so.FindProperty("freeGamesBackground").objectReferenceValue = fgBg.gameObject;
        so.FindProperty("freeGamesHud").objectReferenceValue = hud;
        so.FindProperty("bannerText").objectReferenceValue = banner;
        SetList(so.FindProperty("badgeTexts"), badgeTexts.ConvertAll(x => (Object)x));

        // Payline drawn on top of the glowing win boxes, like the live game.
        var winlineT = slotBG.Find("SlotObject/Winline");
        var winboxT = slotBG.Find("SlotObject/Winbox");
        if (winlineT && winboxT && winlineT.GetSiblingIndex() < winboxT.GetSiblingIndex())
        {
            Undo.RecordObject(winlineT, "Winline above Winbox");
            winlineT.SetSiblingIndex(winboxT.GetSiblingIndex());
        }

        // Live game order: jackpot band < logo gems < logo text.
        // Logo and gems stay in SlotObject (OCController moves the logo for portrait), and the
        // blue band of TOP is redrawn behind the reels instead, as a child of the landscape background.
        var hide = new List<Object>();
        var slotObject = slotBG.Find("SlotObject");
        var gems = top.Find("LogoGems") ?? slotObject.Find("LogoGems") ?? slotObject.Find("GameLogo/LogoGems");
        var logo = top.Find("GameLogo") ?? slotObject.Find("GameLogo");
        if (logo && logo.parent != slotObject) Undo.SetTransformParent(logo, slotObject, "Logo back to SlotObject");
        if (gems && gems.parent != slotObject) Undo.SetTransformParent(gems, slotObject, "Gems back to SlotObject");
        if (logo)
        {
            // The logo picture moves into a child, so the gems can sit inside GameLogo behind it.
            // Then the gems follow the logo when OCController moves/scales it for portrait.
            var logoImg = logo.GetComponent<Image>();
            if (logo.Find("LogoText") == null && logoImg != null)
            {
                var ti = NewImage(logo, "LogoText", logoImg.sprite, Vector2.zero, Vector2.zero);
                ti.preserveAspect = logoImg.preserveAspect; ti.color = logoImg.color;
                var trt = (RectTransform)ti.transform;
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
                Undo.RecordObject(logoImg, "Logo image to child");
                logoImg.enabled = false;
            }
            if (gems)
            {
                if (gems.parent != logo) Undo.SetTransformParent(gems, logo, "Gems follow logo");
                gems.SetSiblingIndex(0);
            }
            hide.Add(logo.gameObject);

            // OCController puts the logo back to this position when the screen turns to landscape.
            var oc = Object.FindFirstObjectByType<OCController>(FindObjectsInactive.Include);
            if (oc)
            {
                var oso = new SerializedObject(oc);
                oso.FindProperty("landscapeGameLogoPosition").vector2Value = ((RectTransform)logo).anchoredPosition;
                oso.ApplyModifiedProperties();
            }
        }

        var oldBand = landscapeImg.Find("TopBand"); if (oldBand) Undo.DestroyObjectImmediate(oldBand.gameObject);
        var topImg = top.GetComponent<Image>();
        if (topImg && topImg.sprite)
        {
            var band = NewImage(landscapeImg, "TopBand", topImg.sprite, Vector2.zero, Vector2.zero);
            band.type = topImg.type; band.color = topImg.color; band.preserveAspect = false;
            var brt = (RectTransform)band.transform;
            var corners = new Vector3[4]; ((RectTransform)top).GetWorldCorners(corners);
            Vector3 bl = landscapeImg.InverseTransformPoint(corners[0]);
            Vector3 tr = landscapeImg.InverseTransformPoint(corners[2]);
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = (Vector2)((bl + tr) * 0.5f);
            brt.sizeDelta = new Vector2(tr.x - bl.x, tr.y - bl.y);
            Undo.RecordObject(topImg, "Hide TOP band");
            topImg.enabled = false;
            hide.Add(band.gameObject);
        }
        foreach (Transform side in top)
            if (side.name == "Left" || side.name == "Right") hide.Add(side.gameObject);
        SetList(so.FindProperty("hideDuringFreeGames"), hide);
        so.ApplyModifiedProperties();

        // Switch off the old Jack-O'-Lantern free games art.
        var fgPanel = slotBG.Find("FreeGamesPanel");
        if (fgPanel)
        {
            Off(fgPanel.Find("Mid/FreeGames"));
            Off(fgPanel.Find("Mid/RemainingFreeGames (1)"));
            Off(fgPanel.Find("End/FreeGamesPanel"));
            Off(fgPanel.Find("End/BigWin"));
        }

        // Everything starts hidden; GemstoneBonusUI shows the parts it needs.
        foreach (var go in new GameObject[] { dim.gameObject, hud, rays.gameObject, board.gameObject, pick.gameObject })
            go.SetActive(false);

        // Wire UIManager.
        var uso = new SerializedObject(ui);
        uso.FindProperty("gemstoneBonus").objectReferenceValue = bonus;
        var vso = new SerializedObject(view);
        var topText = vso.FindProperty("winAmountTopText").objectReferenceValue as TMP_Text;
        if (topText) uso.FindProperty("winAmountSpriteAsset").objectReferenceValue = topText.spriteAsset;
        uso.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("[Gemstone] Free games UI built and wired. Scene saved.");
    }

    // ---------- helpers ----------
    static void MakeSprites()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/SL-JOL/Art/Gemstone/Bonus" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single))
            { imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport(); }
        }
    }

    static Sprite Sprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    static void Off(Transform t) { if (t) { Undo.RecordObject(t.gameObject, "off"); t.gameObject.SetActive(false); } }

    static void SetList(SerializedProperty list, List<Object> values)
    {
        list.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer;
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.preserveAspect = sprite != null; img.raycastTarget = false;
        var rt = (RectTransform)go.transform; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return img;
    }

    static TextMeshProUGUI NewText(RectTransform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false); go.layer = parent.gameObject.layer;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.text = text; t.fontSize = fontSize; t.color = color; t.richText = true;
        t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        var rt = (RectTransform)go.transform; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return t;
    }

    static void Gold(TMP_Text t)
    {
        t.color = Color.white;
        t.enableVertexGradient = true;
        t.colorGradient = new VertexGradient(GoldTop, GoldTop, GoldBottom, GoldBottom);
        Outline(t, new Color(0.32f, 0.12f, 0.02f, 1f), 0.2f);
    }

    static void Outline(TMP_Text t, Color c, float width)
    {
        // A material copy so the shared font material is not changed for every text.
        if (t.font == null) return;
        var mat = new Material(t.font.material) { name = t.font.material.name + " (Gemstone outline)" };
        mat.EnableKeyword("OUTLINE_ON");
        mat.SetColor("_OutlineColor", c);
        mat.SetFloat("_OutlineWidth", width);
        string path = "Assets/SL-JOL/Art/Gemstone/Bonus/" + "Anton Outline " + ColorUtility.ToHtmlStringRGB(c) + " " + width.ToString("0.00") + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mat, path); existing = mat; }
        t.fontSharedMaterial = existing;
    }
}
