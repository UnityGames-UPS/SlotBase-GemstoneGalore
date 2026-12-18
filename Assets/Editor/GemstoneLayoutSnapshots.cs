using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Gemstone > Layout > Render Layout Snapshots
// Renders the scene camera at several screen sizes (landscape and mobile portrait, with the
// free games HUD on) to PNGs in Library/GemstoneTidy/Shots, then puts the scene back exactly
// as it was. Used to check anchoring without pressing Play.
public static class GemstoneLayoutSnapshots
{
    static readonly (string name, int w, int h, bool portrait)[] Sizes =
    {
        ("L_1920x1080", 1920, 1080, false),
        ("L_2560x1080_ultrawide", 2560, 1080, false),
        ("L_1440x1080_4x3", 1440, 1080, false),
        ("L_1920x1200_16x10", 1920, 1200, false),
        ("P_1080x1920", 1080, 1920, true),
        ("P_1080x2340_tall", 1080, 2340, true),
        ("P_1536x2048_tablet", 1536, 2048, true),
    };

    [MenuItem("Gemstone/Layout/Render Layout Snapshots")]
    static void Render()
    {
        GameObject canvasGo = GameObject.Find("MainCanvas");
        var canvas = canvasGo ? canvasGo.GetComponent<Canvas>() : null;
        var scaler = canvasGo ? canvasGo.GetComponent<CanvasScaler>() : null;
        Camera cam = canvas ? canvas.worldCamera : null;
        if (cam == null || scaler == null) { Debug.LogError("[Snapshots] Canvas camera or scaler missing"); return; }
        Transform bg = canvasGo.transform.Find("BG");
        string dir = "Library/GemstoneTidy/Shots";
        Directory.CreateDirectory(dir);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.RecordObject(scaler, "snap");
        MethodInfo handle = typeof(CanvasScaler).GetMethod("Handle", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        var oc = Object.FindFirstObjectByType<OCController>(FindObjectsInactive.Include);
        var ocSo = oc ? new SerializedObject(oc) : null;
        var bonus = Object.FindFirstObjectByType<GemstoneBonusUI>(FindObjectsInactive.Include);

        foreach (var s in Sizes)
        {
            SetActive(bg, "LandscapeBackdrop", !s.portrait);
            SetActive(bg, "LandScapeObj", !s.portrait);
            SetActive(bg, "PortraitBackdrop", s.portrait);
            SetActive(bg, "PortraitObj", s.portrait);
            SetActive(bg, "SlotBG/GemstoneBonus/FreeGamesHud", true);

            if (ocSo != null)
            {
                if (ocSo.FindProperty("slotObject").objectReferenceValue is Transform slot)
                {
                    Undo.RecordObject(slot, "snap");
                    slot.localScale = ocSo.FindProperty(s.portrait ? "portraitSlotScale" : "landscapeSlotScale").vector3Value;
                    slot.localPosition = ocSo.FindProperty(s.portrait ? "portraitSlotPosition" : "landscapeSlotPosition").vector3Value;
                }
                if (ocSo.FindProperty("gameLogo").objectReferenceValue is RectTransform logo)
                {
                    Undo.RecordObject(logo, "snap");
                    logo.localScale = ocSo.FindProperty(s.portrait ? "portraitGameLogoScale" : "landscapeGameLogoScale").vector3Value;
                    logo.anchoredPosition = ocSo.FindProperty(s.portrait ? "portraitGameLogoPosition" : "landscapeGameLogoPosition").vector2Value;
                }
            }
            if (bonus && s.portrait)
            {
                var bso = new SerializedObject(bonus);
                var pos = bso.FindProperty("portraitBadgePositions");
                var texts = bso.FindProperty("badgeTexts");
                for (int i = 0; i < texts.arraySize && i < pos.arraySize; i++)
                    if (texts.GetArrayElementAtIndex(i).objectReferenceValue is Component c && c.transform.parent is RectTransform b)
                    { Undo.RecordObject(b, "snap"); b.anchoredPosition = pos.GetArrayElementAtIndex(i).vector2Value; }
            }

            // Same "fit" rule as OrientationChange.
            Vector2 refRes = s.portrait ? new Vector2(1080, 1920) : new Vector2(1920, 1080);
            scaler.referenceResolution = refRes;
            scaler.matchWidthOrHeight = (s.w / refRes.x <= s.h / refRes.y) ? 0f : 1f;

            var rt = new RenderTexture(s.w, s.h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            for (int pass = 0; pass < 3; pass++)
            {
                handle?.Invoke(scaler, null);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(bg as RectTransform);
            }
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(s.w, s.h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, s.w, s.h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, s.name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        Undo.CollapseUndoOperations(group);
        Undo.RevertAllDownToGroup(group);
        handle?.Invoke(scaler, null);
        Canvas.ForceUpdateCanvases();
        Debug.Log("[Snapshots] Saved to " + Path.GetFullPath(dir));
    }

    // Shows a 3-symbol win on the middle row (glow boxes + payline 1) and renders it, then restores the scene.
    [MenuItem("Gemstone/Layout/Render Win Preview")]
    static void RenderWin()
    {
        GameObject canvasGo = GameObject.Find("MainCanvas");
        var canvas = canvasGo.GetComponent<Canvas>();
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        Camera cam = canvas.worldCamera;
        Transform slot = canvasGo.transform.Find("BG/SlotBG/SlotObject");
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Sprite[] frames = Resources.LoadAll<Sprite>("GemstoneWinBox");
        System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
        // A 3-symbol win on a V-shaped line: reel 1 middle, reels 2-3 bottom; the line goes on to reel 5.
        int[] pattern = { 1, 2, 2, 2, 1 };
        int winCount = 3;
        Transform winbox = slot.Find("Winbox");
        var cells = new RectTransform[5];
        for (int c = 0; c < 5; c++)
        {
            Transform box = winbox.GetChild(c).GetChild(pattern[c]);
            cells[c] = (RectTransform)box;
            if (c >= winCount) continue;
            Undo.RecordObject(box.gameObject, "win"); box.gameObject.SetActive(true);
            var img = box.GetComponent<Image>();
            if (img && frames.Length > 0) { Undo.RecordObject(img, "win"); img.sprite = frames[0]; img.color = Color.white; }
        }
        Transform dim = slot.Find("WinDim");
        if (dim)
        {
            Undo.RecordObject(dim.gameObject, "win"); dim.gameObject.SetActive(true);
            for (int i = 0; i < dim.childCount; i++)
            {
                GameObject cell = dim.GetChild(i).gameObject;
                Undo.RecordObject(cell, "win");
                cell.SetActive(!(i / 3 < winCount && pattern[i / 3] == i % 3));
            }
        }
        var payline = slot.Find("Payline") ? slot.Find("Payline").GetComponent<PaylineGraphic>() : null;
        if (payline)
        {
            Undo.RecordObject(payline.gameObject, "win");
            var space = payline.rectTransform;
            var pts = new System.Collections.Generic.List<Vector2>();
            var rects = new System.Collections.Generic.List<Rect>();
            var corners = new Vector3[4];
            for (int c = 0; c < 5; c++)
            {
                pts.Add(space.InverseTransformPoint(cells[c].TransformPoint(cells[c].rect.center)));
                if (c >= winCount) continue;
                cells[c].GetWorldCorners(corners);
                Vector2 min = space.InverseTransformPoint(corners[0]), max = space.InverseTransformPoint(corners[2]);
                rects.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
            }
            payline.Show(pts, rects);
        }

        Undo.RecordObject(scaler, "win");
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0f;
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = rt;
        MethodInfo handle = typeof(CanvasScaler).GetMethod("Handle", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        for (int pass = 0; pass < 3; pass++) { handle?.Invoke(scaler, null); Canvas.ForceUpdateCanvases(); }
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
        Directory.CreateDirectory("Library/GemstoneTidy/Shots");
        File.WriteAllBytes("Library/GemstoneTidy/Shots/WIN_1920x1080.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = prev;
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        Undo.CollapseUndoOperations(group);
        Undo.RevertAllDownToGroup(group);
        handle?.Invoke(scaler, null);
        Debug.Log("[Snapshots] Win preview saved");
    }

    static void SetActive(Transform root, string path, bool on)
    {
        Transform t = root.Find(path);
        if (t == null) return;
        Undo.RecordObject(t.gameObject, "snap");
        t.gameObject.SetActive(on);
    }
}
