#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// Editor only (not in WebGL builds): on this Mac the new Input System does not get
// mouse clicks in the Unity editor, but the old input does. So in the editor the UI
// is switched to the old StandaloneInputModule. Builds keep InputSystemUIInputModule.
public static class EditorInputFallback
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Apply()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Swap();
    }

    static void OnLoaded(Scene s, LoadSceneMode m) => Swap();

    static void Swap()
    {
        foreach (var es in Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
        {
            if (es.GetComponent<StandaloneInputModule>() != null) continue;
            foreach (var module in es.GetComponents<BaseInputModule>()) module.enabled = false;
            es.gameObject.AddComponent<StandaloneInputModule>();
            Debug.Log("[EditorInputFallback] Editor: UI now uses StandaloneInputModule (old input).");
        }
    }
}
#endif
