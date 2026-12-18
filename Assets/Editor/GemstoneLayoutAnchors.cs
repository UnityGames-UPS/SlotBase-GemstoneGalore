using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Gemstone > Layout > Apply Screen Anchors
// Sets the screen anchoring in the scene (one Undo step):
//  - full-screen containers stretch to the screen
//  - backgrounds cover the screen without stretching the art (Aspect Ratio Fitter, Envelope Parent)
//  - top bar sticks to the top, bottom bar to the bottom, each with a plain colour-matched
//    backing stretched across the full width so no black shows on wide screens
public static class GemstoneLayoutAnchors
{
    const string PlaceholderBg = "Assets/SL-GMG/Art/Backgrounds/background_main_placeholder.png";
    static readonly Color TopBackingColor = new Color32(2, 47, 138, 255);    // sampled from top_bar.png
    static readonly Color BottomBackingColor = new Color32(16, 14, 74, 255); // sampled from bottom_bar_landscape.png
    static readonly Color PortraitBottomColor = new Color32(6, 19, 68, 255);  // sampled from bottom_bar_portrait.png
    const float TopBarHeight = 70f;
    const float BottomBarHeight = 160f;
    // Inside SlotBG/GemstoneBonus (SlotBG is scaled 0.75 at y -300 in portrait).
    static readonly Vector2 PortraitBadgeLeft = new Vector2(-533f, 553f);
    static readonly Vector2 PortraitBadgeRight = new Vector2(533f, 553f);

    [MenuItem("Gemstone/Layout/Apply Screen Anchors")]
    static void Apply()
    {
        GameObject canvas = GameObject.Find("MainCanvas");
        Transform bg = canvas ? canvas.transform.Find("BG") : null;
        if (bg == null) { Debug.LogError("[GemstoneLayout] MainCanvas/BG not found"); return; }
        var log = new List<string>();
        Undo.SetCurrentGroupName("Gemstone screen anchors");
        int group = Undo.GetCurrentGroup();

        // 1:1 placeholder background as a sprite.
        var importer = AssetImporter.GetAtPath(PlaceholderBg) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
        Sprite placeholder = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderBg);

        // BG fills the screen through our ScreenFit component (fixed size only in rotated desktop portrait).
        // OCController is left as in the base game; it just no longer resizes BG or the info page.
        Stretch(Rt(bg), log);
        if (bg.GetComponent<ScreenFit>() == null) { Undo.AddComponent<ScreenFit>(bg.gameObject); log.Add("BG: added ScreenFit"); }
        var ocAll = Object.FindFirstObjectByType<OCController>(FindObjectsInactive.Include);
        if (ocAll)
        {
            var so = new SerializedObject(ocAll);
            so.FindProperty("resizedObjects").ClearArray();
            so.FindProperty("infoPageScrollObject").objectReferenceValue = null;
            so.ApplyModifiedProperties();
            log.Add("OCController: resizedObjects cleared, infoPageScrollObject cleared (Inspector only)");
        }

        // Full-screen containers inside BG.
        foreach (string p in new[] { "LandScapeObj", "PortraitObj", "InfoPageObject", "GuidepageObject", "SoundPanel",
                                     "PopupObject", "PopupObject/LoadingPopup", "TransitionFilm", "RayCastBlocker" })
            Stretch(Rt(bg.Find(p)), log);

        // Landscape backdrop: background art + top/bottom backings + top band, toggled together for landscape.
        Transform landImg = bg.Find("LandScapeIMG");
        Transform backdrop = bg.Find("LandscapeBackdrop");
        if (backdrop == null && landImg != null)
        {
            var go = new GameObject("LandscapeBackdrop", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Backdrop");
            backdrop = go.transform;
            backdrop.SetParent(bg, false);
            backdrop.SetSiblingIndex(landImg.GetSiblingIndex());
            go.layer = bg.gameObject.layer;
            Stretch(Rt(backdrop), log);
            Undo.SetTransformParent(landImg, backdrop, "Backdrop");
            log.Add("created BG/LandscapeBackdrop and moved LandScapeIMG into it");

            // OCController toggles the whole backdrop for landscape.
            var oc = Object.FindFirstObjectByType<OCController>(FindObjectsInactive.Include);
            if (oc)
            {
                var so = new SerializedObject(oc);
                so.FindProperty("landscapeBackground").objectReferenceValue = go;
                so.ApplyModifiedProperties();
                log.Add("OCController: landscapeBackground = LandscapeBackdrop");
            }
        }

        // Backgrounds cover the screen without distortion.
        if (landImg != null)
        {
            var img = landImg.GetComponent<Image>();
            if (img && placeholder) { Undo.RecordObject(img, "Bg"); img.sprite = placeholder; log.Add("LandScapeIMG sprite = 1:1 placeholder"); }
            Envelope(landImg, log);
        }
        Envelope(bg.Find("PortraitIMG"), log);
        Envelope(bg.Find("GemstoneFreeGamesBG"), log);

        // Top band (top bar art) sits in LandScapeObj/TOP, behind the jackpot plates but in front of the
        // reels, so the logo gems show through its see-through middle part like the live game.
        Transform topBar = bg.Find("LandScapeObj/TOP");
        Transform topBand = (landImg ? landImg.Find("TopBand") : null) ?? (backdrop ? backdrop.Find("TopBand") : null) ?? (topBar ? topBar.Find("TopBand") : null);
        if (topBand != null && topBar != null)
        {
            if (topBand.parent != topBar) Undo.SetTransformParent(topBand, topBar, "TopBand");
            topBand.SetAsFirstSibling();
            Pin(Rt(topBand), top: true, new Vector2(1920f, TopBarHeight), log);
            log.Add("TopBand in LandScapeObj/TOP (first child)");
        }
        if (backdrop != null)
        {
            // The band art is 1920 wide; on wider screens plain colour continues it on both sides only,
            // so nothing sits behind the band's see-through middle.
            Transform old = backdrop.Find("TopBarBacking");
            if (old != null) { Undo.RecordObject(old.gameObject, "Backing"); old.name = "TopBarBackingLeft"; }
            Transform left = Backing(backdrop, "TopBarBackingLeft", TopBackingColor, top: true, TopBarHeight, log);
            Transform right = Backing(backdrop, "TopBarBackingRight", TopBackingColor, top: true, TopBarHeight, log);
            SideOnly(Rt(left), leftSide: true);
            SideOnly(Rt(right), leftSide: false);
            Transform bottomBacking = Backing(backdrop, "BottomBarBacking", BottomBackingColor, top: false, BottomBarHeight, log);
            if (landImg) landImg.SetSiblingIndex(0);
            left.SetSiblingIndex(1);
            right.SetSiblingIndex(2);
            bottomBacking.SetSiblingIndex(3);
        }

        // Landscape bars inside LandScapeObj.
        Pin(Rt(bg.Find("LandScapeObj/TOP")), top: true, new Vector2(1920f, TopBarHeight), log);
        Pin(Rt(bg.Find("LandScapeObj/BottomBar")), top: false, new Vector2(1920f, BottomBarHeight), log);

        // Portrait backdrop: background + full-width bottom backing; the bar art keeps its 1080 width.
        Transform portImg = bg.Find("PortraitIMG");
        Transform pBackdrop = bg.Find("PortraitBackdrop");
        if (pBackdrop == null && portImg != null)
        {
            var go = new GameObject("PortraitBackdrop", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "PortraitBackdrop");
            pBackdrop = go.transform;
            pBackdrop.SetParent(bg, false);
            pBackdrop.SetSiblingIndex(portImg.GetSiblingIndex());
            go.layer = bg.gameObject.layer;
            go.SetActive(portImg.gameObject.activeSelf);
            Undo.SetTransformParent(portImg, pBackdrop, "PortraitBackdrop");
            Undo.RecordObject(portImg.gameObject, "PortraitBackdrop");
            portImg.gameObject.SetActive(true);
            var ocP = Object.FindFirstObjectByType<OCController>(FindObjectsInactive.Include);
            if (ocP)
            {
                var so = new SerializedObject(ocP);
                so.FindProperty("portraitBackground").objectReferenceValue = go;
                so.ApplyModifiedProperties();
            }
            log.Add("created BG/PortraitBackdrop (PortraitIMG inside), OCController.portraitBackground = PortraitBackdrop");
        }
        if (pBackdrop != null)
        {
            Stretch(Rt(pBackdrop), log);
            Transform pBack = Backing(pBackdrop, "BottomBarBacking", PortraitBottomColor, top: false, 290f, log);
            pBack.SetAsLastSibling();
        }
        Pin(Rt(bg.Find("PortraitObj/BottomBar")), top: false, new Vector2(1080f, 290f), log);

        // Paytable: full screen height (scrolls like a phone page), fixed width.
        RectTransform infoPage = Rt(bg.Find("InfoPageObject/InfoPage"));
        if (infoPage)
        {
            Undo.RecordObject(infoPage, "Info height");
            infoPage.anchorMin = new Vector2(0.5f, 0f);
            infoPage.anchorMax = new Vector2(0.5f, 1f);
            infoPage.pivot = new Vector2(0.5f, 0.5f);
            infoPage.sizeDelta = new Vector2(1080f, 0f);
            infoPage.anchoredPosition = Vector2.zero;
            log.Add("InfoPage: full height, 1080 wide");
        }

        // Portrait: jackpot block sticks to the top.
        RectTransform pTop = Rt(bg.Find("PortraitObj/Top"));
        if (pTop) Pin(pTop, top: true, pTop.sizeDelta, log);

        // Menu and autoplay panels open from the bottom bar, so they stick to the bottom like the bar.
        foreach (var (panel, refHeight) in new[] { ("LandScapeObj/SettingPanel", 1080f), ("LandScapeObj/AutoPlayPanel", 1080f),
                                                   ("PortraitObj/SettingPanel", 1920f), ("PortraitObj/AutoPlayPanel", 1920f) })
        {
            Transform p = bg.Find(panel);
            if (p == null) continue;
            Stretch(Rt(p), log);
            foreach (Transform child in p)
            {
                var r = Rt(child);
                if (r == null || r.anchorMin != new Vector2(0.5f, 0.5f) || r.anchorMax != new Vector2(0.5f, 0.5f)) continue;
                Undo.RecordObject(r, "Pin bottom");
                Vector2 pos = r.anchoredPosition;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
                r.anchoredPosition = new Vector2(pos.x, pos.y + refHeight / 2f);
                log.Add("bottom-centre: " + panel + "/" + child.name);
            }
        }

        // Portrait multipliers: in the band between the Minor/Mini jackpots and the top of the reels.
        var bonusUi = Object.FindFirstObjectByType<GemstoneBonusUI>(FindObjectsInactive.Include);
        if (bonusUi)
        {
            var bso = new SerializedObject(bonusUi);
            var arr = bso.FindProperty("portraitBadgePositions");
            arr.arraySize = 2;
            arr.GetArrayElementAtIndex(0).vector2Value = PortraitBadgeLeft;
            arr.GetArrayElementAtIndex(1).vector2Value = PortraitBadgeRight;
            bso.ApplyModifiedProperties();
            log.Add($"portrait multipliers: {PortraitBadgeLeft} / {PortraitBadgeRight}");
        }

        // Portrait: menu button, its close arrow and the menu panel line up with the bet minus button.
        RectTransform minus = Rt(bg.Find("PortraitObj/BottomBar/BetMinusBtn"));
        if (minus)
        {
            foreach (string path in new[] { "PortraitObj/BottomBar/OptionPanelOpenBtn", "PortraitObj/SettingPanel/OptionPanelCloseBtn",
                                            "PortraitObj/SettingPanel/SettingObject" })
            {
                RectTransform r = Rt(bg.Find(path));
                if (r == null) continue;
                Undo.RecordObject(r, "Align menu");
                r.anchoredPosition = new Vector2(minus.anchoredPosition.x, r.anchoredPosition.y);
                log.Add($"x = {minus.anchoredPosition.x}: {path}");
            }
        }

        // Paytable / info page: dark see-through backdrop over the game.
        Transform info = bg.Find("InfoPageObject");
        var infoImg = info ? info.GetComponent<Graphic>() : null;
        if (infoImg != null)
        {
            Undo.RecordObject(infoImg, "Info backdrop");
            infoImg.color = new Color(0f, 0f, 0f, 0.9f);
            log.Add("InfoPageObject backdrop: black, 90%");
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[GemstoneLayout] Applied (scene not saved) (" + log.Count + "):\n" + string.Join("\n", log));
    }

    static RectTransform Rt(Transform t) => t as RectTransform;

    static void Stretch(RectTransform r, List<string> log)
    {
        if (r == null) return;
        Undo.RecordObject(r, "Stretch");
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        log.Add("stretch: " + r.name);
    }

    static void Pin(RectTransform r, bool top, Vector2 size, List<string> log)
    {
        if (r == null) return;
        Undo.RecordObject(r, "Pin");
        float y = top ? 1f : 0f;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, y);
        r.pivot = new Vector2(0.5f, y);
        r.sizeDelta = size;
        r.anchoredPosition = Vector2.zero;
        log.Add((top ? "top-centre: " : "bottom-centre: ") + r.name);
    }

    static void Envelope(Transform t, List<string> log)
    {
        if (t == null) return;
        var img = t.GetComponent<Image>();
        var r = Rt(t);
        Undo.RecordObject(r, "Envelope");
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        var fitter = t.GetComponent<AspectRatioFitter>();
        if (fitter == null) fitter = Undo.AddComponent<AspectRatioFitter>(t.gameObject);
        Undo.RecordObject(fitter, "Envelope");
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = img && img.sprite ? img.sprite.rect.width / img.sprite.rect.height : 16f / 9f;
        log.Add($"cover screen (Envelope {fitter.aspectRatio:0.###}): {t.name}");
    }

    // Keeps a top backing only outside the 1920-wide band (from the screen edge to 960 from the centre).
    static void SideOnly(RectTransform r, bool leftSide)
    {
        r.anchorMin = new Vector2(leftSide ? 0f : 0.5f, 1f);
        r.anchorMax = new Vector2(leftSide ? 0.5f : 1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.offsetMin = new Vector2(leftSide ? 0f : 960f, -TopBarHeight);
        r.offsetMax = new Vector2(leftSide ? -960f : 0f, 0f);
    }

    static Transform Backing(Transform parent, string name, Color color, bool top, float height, List<string> log)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Undo.RegisterCreatedObjectUndo(go, name);
            go.layer = parent.gameObject.layer;
            t = go.transform;
            t.SetParent(parent, false);
        }
        var img = t.GetComponent<Image>();
        img.sprite = null;
        img.color = color;
        img.raycastTarget = false;
        var r = Rt(t);
        float y = top ? 1f : 0f;
        r.anchorMin = new Vector2(0f, y);
        r.anchorMax = new Vector2(1f, y);
        r.pivot = new Vector2(0.5f, y);
        r.sizeDelta = new Vector2(0f, height);
        r.anchoredPosition = Vector2.zero;
        log.Add($"{name}: full width, {height}px, pinned to {(top ? "top" : "bottom")}");
        return t;
    }
}
