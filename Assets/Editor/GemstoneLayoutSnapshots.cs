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
            SetActive(bg, "PortraitIMG", s.portrait);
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

    static void SetActive(Transform root, string path, bool on)
    {
        Transform t = root.Find(path);
        if (t == null) return;
        Undo.RecordObject(t.gameObject, "snap");
        t.gameObject.SetActive(on);
    }
}
