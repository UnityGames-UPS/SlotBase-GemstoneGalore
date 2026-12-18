using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Gemstone > Layout > Apply Bonus Layout
// Bonus screens laid out like the live game:
//  - pick items (gems, then TNT) in an aligned 2 x 3 grid, bigger, inside the pick box
//  - congratulations / bonus game board at the live game's size
//  - rainbow rays as a round burst behind the board instead of covering the screen
//  - sparkles over the reels when the bonus is triggered (SlotView > Bonus Sparkles)
// Records Undo; save the scene with File > Save.
public static class GemstoneBonusLayout
{
    static readonly Vector2 PickItemSize = new Vector2(190f, 140f);
    static readonly float[] PickColumns = { -320f, 0f, 320f };
    static readonly float[] PickRows = { 172f, 22f };
    const float PickTableY = -112f;
    const float PickTitleY = -282f;
    const float BoardScale = 0.75f;
    const float RaysSize = 1300f;

    const string StarPath = "Assets/SL-GMG/Art/Bonus/sparkle_star.png";
    const string DotPath = "Assets/SL-GMG/Art/Bonus/sparkle_dot.png";
    const string RingPath = "Assets/SL-GMG/Art/Bonus/sparkle_ring.png";

    [MenuItem("Gemstone/Layout/Apply Bonus Layout")]
    static void Apply()
    {
        try { ApplyInner(); }
        catch (System.Exception e) { Log("ERROR " + e); throw; }
    }

    static void Log(string message)
    {
        Debug.Log(message);
        System.IO.Directory.CreateDirectory("Library/GemstoneTidy");
        System.IO.File.AppendAllText("Library/GemstoneTidy/bonus_layout_log.txt", System.DateTime.Now.ToString("T") + " " + message + "\n");
    }

    static void ApplyInner()
    {
        var bonus = Object.FindFirstObjectByType<GemstoneBonusUI>(FindObjectsInactive.Include);
        if (bonus == null) { Debug.LogError("[BonusLayout] GemstoneBonusUI not found"); return; }
        var so = new SerializedObject(bonus);

        // Pick grid
        SerializedProperty items = so.FindProperty("pickItems");
        for (int i = 0; i < items.arraySize; i++)
        {
            var button = items.GetArrayElementAtIndex(i).objectReferenceValue as Button;
            if (button == null) continue;
            var rt = (RectTransform)button.transform;
            Undo.RecordObject(rt, "Bonus layout");
            rt.sizeDelta = PickItemSize;
            rt.anchoredPosition = new Vector2(PickColumns[i % 3], PickRows[(i / 3) % 2]);
            var image = button.GetComponent<Image>();
            if (image != null) { Undo.RecordObject(image, "Bonus layout"); image.preserveAspect = true; }
        }

        // Pick board covers the reel frame exactly (same width, same top), like the live game,
        // so the reel frame behind it is not visible. The free spins / multiplier table sits under the grid.
        var pickPanel = so.FindProperty("pickPanel").objectReferenceValue as RectTransform;
        if (pickPanel != null)
        {
            Undo.RecordObject(pickPanel, "Bonus layout");
            float k = FitOver(pickPanel, FindFrameImage());
            // Children keep their shape; their heights in the board follow the board's height.
            for (int i = 0; i < items.arraySize; i++)
            {
                var button = items.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                if (button == null) continue;
                var rt = (RectTransform)button.transform;
                rt.anchoredPosition = new Vector2(PickColumns[i % 3], PickRows[(i / 3) % 2] * k);
            }
            SetY(pickPanel.Find("Table"), PickTableY * k);
            SetY(pickPanel.Find("Title"), PickTitleY * k);
        }

        // Board and rays
        var board = so.FindProperty("boardGroup").objectReferenceValue as RectTransform;
        if (board != null) { Undo.RecordObject(board, "Bonus layout"); board.localScale = Vector3.one * BoardScale; }
        var rays = so.FindProperty("rays").objectReferenceValue as RectTransform;
        if (rays != null)
        {
            Undo.RecordObject(rays, "Bonus layout");
            rays.sizeDelta = new Vector2(RaysSize, RaysSize);
            rays.anchoredPosition = new Vector2(0f, 40f);
            var raysImage = rays.GetComponent<Image>();
            if (raysImage != null) { Undo.RecordObject(raysImage, "Bonus layout"); raysImage.preserveAspect = true; }
        }

        // Sparkles for the bonus trigger (over the reels).
        Sprite star = ImportAsSprite(StarPath);
        Sprite dot = ImportAsSprite(DotPath);
        Sprite ring = ImportAsSprite(RingPath);
        var slotView = Object.FindFirstObjectByType<SlotView>(FindObjectsInactive.Include);
        GameObject slotObject = GameObject.Find("SlotObject");
        if (slotView != null && slotObject != null)
        {
            SparkleBurst burst = Sparkles(slotObject.transform, "BonusSparkles", new Vector2(1250f, 640f), star, dot, ring);
            burst.transform.SetAsLastSibling();
            var vso = new SerializedObject(slotView);
            vso.FindProperty("bonusSparkles").objectReferenceValue = burst;
            vso.ApplyModifiedProperties();
        }

        // Bonus screens: glitter for the board and the picks, a black film for the fades, the table reference.
        Transform bonusRoot = bonus.transform;
        SparkleBurst pickBurst = Sparkles(bonusRoot, "Sparkles", new Vector2(1920f, 1080f), star, dot, ring);
        Transform fade = bonusRoot.Find("Fade");
        if (fade == null)
        {
            var go = new GameObject("Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Undo.RegisterCreatedObjectUndo(go, "Bonus layout");
            go.layer = bonus.gameObject.layer;
            fade = go.transform;
            fade.SetParent(bonusRoot, false);
        }
        var fadeRt = (RectTransform)fade;
        fadeRt.anchorMin = fadeRt.anchorMax = fadeRt.pivot = new Vector2(0.5f, 0.5f);
        fadeRt.anchoredPosition = Vector2.zero;
        fadeRt.sizeDelta = new Vector2(4000f, 4000f);
        var fadeImage = fade.GetComponent<Image>();
        fadeImage.sprite = null;
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;
        // Draw order: pick screen, rays, board (so the You Won board shows over the pick screen), glitter, fade.
        if (rays != null) rays.SetAsLastSibling();
        if (board != null) board.SetAsLastSibling();
        pickBurst.transform.SetAsLastSibling();
        fade.SetAsLastSibling();
        fade.gameObject.SetActive(false);

        // Running lights around the inner pick box.
        if (pickPanel != null)
        {
            Transform lights = pickPanel.Find("BoxLights");
            if (lights == null)
            {
                var go = new GameObject("BoxLights", typeof(RectTransform), typeof(BorderRunner));
                Undo.RegisterCreatedObjectUndo(go, "Bonus layout");
                go.layer = bonus.gameObject.layer;
                lights = go.transform;
                lights.SetParent(pickPanel, false);
                for (int i = 0; i < 2; i++)
                {
                    var light = new GameObject("Light" + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    light.layer = bonus.gameObject.layer;
                    light.transform.SetParent(lights, false);
                }
            }
            var lightsRt = (RectTransform)lights;
            // Inner box of the board art, as fractions of the art.
            lightsRt.anchorMin = new Vector2(0.171f, 0.296f);
            lightsRt.anchorMax = new Vector2(0.840f, 0.781f);
            lightsRt.pivot = new Vector2(0.5f, 0.5f);
            lightsRt.offsetMin = lightsRt.offsetMax = Vector2.zero;
            lights.SetSiblingIndex(0);
            foreach (Transform light in lights)
            {
                var img = light.GetComponent<Image>();
                img.sprite = dot;
                img.color = new Color(1f, 0.82f, 0.25f, 1f);
                img.raycastTarget = false;
                var lrt = (RectTransform)light;
                lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0.5f, 0.5f);
                lrt.sizeDelta = new Vector2(260f, 16f);
            }
        }

        so.Update();
        so.FindProperty("fade").objectReferenceValue = fadeImage;
        so.FindProperty("sparkles").objectReferenceValue = pickBurst;
        Transform tableT = pickPanel != null ? pickPanel.Find("Table") : null;
        so.FindProperty("pickTable").objectReferenceValue = tableT ? tableT.gameObject : null;
        so.ApplyModifiedProperties();

        Debug.Log("[BonusLayout] Pick grid 2x3, board scale " + BoardScale + ", rays " + RaysSize + ", sparkles set. Save the scene with File > Save.");
    }

    static SparkleBurst Sparkles(Transform parent, string name, Vector2 size, Sprite star, Sprite dot, Sprite ring)
    {
        Transform existing = parent.Find(name);
        GameObject go = existing ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(SparkleBurst));
        if (!existing)
        {
            Undo.RegisterCreatedObjectUndo(go, "Bonus layout");
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
        }
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        var burst = go.GetComponent<SparkleBurst>();
        var bso = new SerializedObject(burst);
        bso.FindProperty("starSprite").objectReferenceValue = star;
        bso.FindProperty("dotSprite").objectReferenceValue = dot;
        bso.FindProperty("ringSprite").objectReferenceValue = ring;
        bso.ApplyModifiedProperties();
        return burst;
    }

    static Sprite ImportAsSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogError("[BonusLayout] Missing " + path); return null; }
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void SetY(Transform t, float y)
    {
        if (!(t is RectTransform rt)) return;
        Undo.RecordObject(rt, "Bonus layout");
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
    }

    static Image FindFrameImage()
    {
        foreach (var image in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (image.sprite != null && AssetDatabase.GetAssetPath(image.sprite).EndsWith("/reel_frame.png")) return image;
        Log("[BonusLayout] Reel frame image (reel_frame) not found");
        return null;
    }

    // Visible (non-transparent) part of an Image's sprite, as world-space corners (bottom-left, top-right).
    static void VisibleWorldRect(Image image, out Vector3 bl, out Vector3 tr)
    {
        Sprite sprite = image.sprite;
        Rect r = image.rectTransform.rect;
        Rect draw = r;
        if (image.preserveAspect)
        {
            float sa = sprite.rect.width / sprite.rect.height, ra = r.width / r.height;
            if (sa > ra) { float h = r.width / sa; draw = new Rect(r.x, r.center.y - h / 2f, r.width, h); }
            else { float w = r.height * sa; draw = new Rect(r.center.x - w / 2f, r.y, w, r.height); }
        }
        Rect vis = VisibleTexels(sprite);
        Vector2 min = new Vector2(draw.x + draw.width * vis.xMin, draw.y + draw.height * vis.yMin);
        Vector2 max = new Vector2(draw.x + draw.width * vis.xMax, draw.y + draw.height * vis.yMax);
        bl = image.rectTransform.TransformPoint(min);
        tr = image.rectTransform.TransformPoint(max);
    }

    // Non-transparent bounds of a sprite as 0..1 fractions of its rect (bottom-up).
    static Rect VisibleTexels(Sprite sprite)
    {
        string path = AssetDatabase.GetAssetPath(sprite);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(System.IO.File.ReadAllBytes(path));
        Rect sr = sprite.rect;
        int x0 = (int)sr.x, y0 = (int)sr.y, w = (int)sr.width, h = (int)sr.height;
        Color32[] px = tex.GetPixels32();
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[(y0 + y) * tex.width + x0 + x].a > 10)
                {
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
        Object.DestroyImmediate(tex);
        if (maxX < 0) return new Rect(0, 0, 1, 1);
        return Rect.MinMaxRect(minX / (float)w, minY / (float)h, (maxX + 1) / (float)w, (maxY + 1) / (float)h);
    }

    // Scales and moves the panel so its visible art covers the reel frame exactly: same width, same top,
    // same bottom. The board art is a little taller than the frame, so its height is reduced and the
    // children (picks, table, title) are moved by the same proportion; they keep their own shape.
    const float DesignPanelHeight = 865f;

    static float FitOver(RectTransform panel, Image frame)
    {
        var panelImage = panel.GetComponent<Image>();
        if (frame == null || panelImage == null || panelImage.sprite == null) { Log($"[BonusLayout] FitOver skipped: frame {frame}, panel image {panelImage}"); return 1f; }
        VisibleWorldRect(frame, out Vector3 fbl, out Vector3 ftr);

        // Start from the original design size so repeated runs give the same result.
        float designWidth = panel.sizeDelta.x;
        panelImage.preserveAspect = false;
        panel.sizeDelta = new Vector2(designWidth, DesignPanelHeight);
        panel.localScale = Vector3.one;
        VisibleWorldRect(panelImage, out Vector3 pbl, out Vector3 ptr);
        float scale = (ftr.x - fbl.x) / (ptr.x - pbl.x);
        float k = ((ftr.y - fbl.y) / scale) / (ptr.y - pbl.y);

        panel.localScale = Vector3.one * scale;
        panel.sizeDelta = new Vector2(designWidth, DesignPanelHeight * k);

        VisibleWorldRect(panelImage, out pbl, out ptr);
        panel.position += new Vector3((fbl.x + ftr.x) / 2f - (pbl.x + ptr.x) / 2f, ftr.y - ptr.y, 0f);
        Log($"[BonusLayout] Pick board scale {scale:0.###}, height x{k:0.###}, fitted over the reel frame");
        return k;
    }
}
