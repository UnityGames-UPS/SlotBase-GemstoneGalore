using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Gemstone Galore debug helper: logs every mouse press for 60 seconds
// (where it was, and which UI object is under it). Remove when done.
public class GemstoneClickLogger : MonoBehaviour
{
    float endTime;
    void OnEnable() { endTime = Time.realtimeSinceStartup + 60f; Debug.Log("[ClickLog] Started. Click buttons in the Game view for 60 seconds."); }

    void Update()
    {
        if (Time.realtimeSinceStartup > endTime) { Debug.Log("[ClickLog] Finished."); Destroy(this); return; }
        var mouse = Mouse.current;
        bool newPress = mouse != null && mouse.leftButton.wasPressedThisFrame;
        bool oldPress = false;
        try { oldPress = Input.GetMouseButtonDown(0); } catch { }
        var touch = Touchscreen.current;
        bool touchPress = touch != null && touch.primaryTouch.press.wasPressedThisFrame;
        if (!newPress && !oldPress && !touchPress) return;

        Vector2 pos = mouse != null ? mouse.position.ReadValue() : (Vector2)Input.mousePosition;
        string top = "nothing";
        var es = EventSystem.current;
        if (es != null)
        {
            var hits = new List<RaycastResult>();
            es.RaycastAll(new PointerEventData(es) { position = pos }, hits);
            if (hits.Count > 0) top = hits[0].gameObject.name;
        }
        Debug.Log($"[ClickLog] newInput={newPress} oldInput={oldPress} touch={touchPress} pos={pos} screen={Screen.width}x{Screen.height} under={top} pressedByES={(es && es.currentSelectedGameObject ? es.currentSelectedGameObject.name : "none")}");
    }
}
