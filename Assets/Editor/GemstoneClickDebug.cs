using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Gemstone Galore: in Play mode, checks every visible button and logs what is
// actually under its centre (the object that would receive the click).
public static class GemstoneClickDebug
{
    [MenuItem("Gemstone/Debug Button Clicks")]
    public static void Run()
    {
        if (!EditorApplication.isPlaying) { Debug.LogError("[ClickDebug] Press Play first."); return; }
        var es = EventSystem.current;
        var sb = new StringBuilder();
        sb.AppendLine($"[ClickDebug] EventSystem={(es ? es.name : "NONE")} enabled={(es && es.isActiveAndEnabled)} module={(es && es.currentInputModule ? es.currentInputModule.GetType().Name : "NONE")} timeScale={Time.timeScale}");
        if (es == null) { Debug.Log(sb.ToString()); return; }

        foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
        {
            if (!b.isActiveAndEnabled) continue;
            var rt = (RectTransform)b.transform;
            var canvas = b.GetComponentInParent<Canvas>();
            Camera cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            var data = new PointerEventData(es) { position = sp };
            var hits = new List<RaycastResult>();
            es.RaycastAll(data, hits);
            string top = hits.Count > 0 ? Path(hits[0].gameObject.transform) : "nothing";
            bool ok = hits.Count > 0 && (hits[0].gameObject == b.gameObject || hits[0].gameObject.transform.IsChildOf(b.transform));
            bool groupsOk = true;
            foreach (var g in b.GetComponentsInParent<CanvasGroup>()) if (!g.interactable || !g.blocksRaycasts) groupsOk = false;
            sb.AppendLine($"{(ok ? "OK  " : "BLOCKED")} {Path(b.transform)} interactable={b.interactable} canvasGroupOk={groupsOk} screen={sp} top={top}");
        }
        Debug.Log(sb.ToString());
    }

    static string Path(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }
}

public static class GemstoneClickLoggerMenu
{
    [UnityEditor.MenuItem("Gemstone/Start Click Logger (60s)")]
    public static void Start()
    {
        if (!UnityEditor.EditorApplication.isPlaying) { Debug.LogError("[ClickLog] Press Play first."); return; }
        var go = new GameObject("ClickLogger");
        go.AddComponent<GemstoneClickLogger>();
    }
}
