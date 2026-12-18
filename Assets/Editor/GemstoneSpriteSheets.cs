using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gemstone > Art > Pack Frame Animations into Sheets
// Packs every frame-by-frame animation folder into one sprite sheet per animation.
// Each frame becomes a slice with the same name, size and 9-slice border as before, so
// ImageAnimation lists and Resources.LoadAll keep the same frame order.
// References in the open scene and in prefabs are moved to the new slices; the old frame
// files go to the Trash only when nothing references them any more.
public static class GemstoneSpriteSheets
{
    static readonly string[] Folders =
    {
        "Assets/SL-GMG/Resources/GemstoneWinBox",
        "Assets/SL-GMG/Art/Reels/AnticipationFrames",
        "Assets/SL-GMG/Art/UI/Jackpot/Blue",
        "Assets/SL-GMG/Art/UI/Jackpot/Green",
        "Assets/SL-GMG/Art/UI/Jackpot/Pink",
        "Assets/SL-GMG/Art/UI/Jackpot/Red",
    };
    const int Padding = 2;
    const int MaxSheet = 4096;

    [MenuItem("Gemstone/Art/Pack Frame Animations into Sheets")]
    static void PackAll()
    {
        var map = new Dictionary<Sprite, Sprite>();
        var packed = new List<(string folder, List<string> frames)>();

        foreach (string folder in Folders)
        {
            if (!AssetDatabase.IsValidFolder(folder)) { Debug.LogWarning("[Sheets] Missing " + folder); continue; }
            string sheetName = Path.GetFileName(folder) + "_Sheet";
            List<string> frames = AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == folder && Path.GetFileNameWithoutExtension(p) != sheetName)
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .ToList();
            if (frames.Count < 2) { Debug.Log("[Sheets] Nothing to pack in " + folder); continue; }

            string sheetPath = folder + "/" + sheetName + ".png";
            if (!Pack(frames, sheetPath, map)) continue;
            packed.Add((folder, frames));
        }

        int sceneRefs = Remap(map);
        AssetDatabase.SaveAssets();

        // Trash old frames only where nothing still points at them.
        // The open scene is checked in memory (it is not saved by this tool); other assets on disk.
        string scenePath = EditorSceneManager.GetActiveScene().path;
        string[] users = AssetDatabase.FindAssets("t:Scene t:Prefab t:ScriptableObject t:AnimationClip", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => p != scenePath).ToArray();
        var sceneObjects = new HashSet<Object>(EditorUtility.CollectDependencies(EditorSceneManager.GetActiveScene().GetRootGameObjects()));
        var toTrash = new List<string>();
        foreach (var (folder, frames) in packed)
        {
            var guids = new HashSet<string>(frames.Select(AssetDatabase.AssetPathToGUID));
            if (frames.Any(f => AssetDatabase.LoadAllAssetsAtPath(f).Any(sceneObjects.Contains)))
            { Debug.LogWarning($"[Sheets] {folder}: old frames still used in the open scene; kept."); continue; }
            string user = users.FirstOrDefault(u => AssetDatabase.GetDependencies(u, false).Any(d => guids.Contains(AssetDatabase.AssetPathToGUID(d))));
            if (user != null) { Debug.LogWarning($"[Sheets] {folder}: old frames still used by {user}; kept."); continue; }
            toTrash.AddRange(frames);
        }
        var failed = new List<string>();
        if (toTrash.Count > 0) AssetDatabase.MoveAssetsToTrash(toTrash.ToArray(), failed);
        Debug.Log($"[Sheets] Packed {packed.Count} animations, moved {sceneRefs} references, trashed {toTrash.Count - failed.Count} old frames. Save the scene with File > Save.");
    }

    static bool Pack(List<string> frames, string sheetPath, Dictionary<Sprite, Sprite> map)
    {
        var textures = new List<Texture2D>();
        var importers = new List<TextureImporter>();
        int cellW = 0, cellH = 0;
        foreach (string p in frames)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(p));
            textures.Add(tex);
            importers.Add((TextureImporter)AssetImporter.GetAtPath(p));
            cellW = Mathf.Max(cellW, tex.width);
            cellH = Mathf.Max(cellH, tex.height);
        }

        // Pick the column count that keeps the sheet smallest and within MaxSheet.
        int best = -1; long bestArea = long.MaxValue;
        for (int c = 1; c <= frames.Count; c++)
        {
            int r = Mathf.CeilToInt(frames.Count / (float)c);
            int w = c * (cellW + Padding), h = r * (cellH + Padding);
            if (w > MaxSheet || h > MaxSheet) continue;
            long area = (long)Mathf.Max(w, h) * Mathf.Max(w, h);
            if (area < bestArea) { bestArea = area; best = c; }
        }
        if (best < 0) { Debug.LogError($"[Sheets] {sheetPath}: frames too big for a {MaxSheet} sheet"); return false; }
        int cols = best, rows = Mathf.CeilToInt(frames.Count / (float)cols);
        int sheetW = cols * (cellW + Padding), sheetH = rows * (cellH + Padding);

        var sheet = new Texture2D(sheetW, sheetH, TextureFormat.RGBA32, false);
        sheet.SetPixels32(new Color32[sheetW * sheetH]);
        var metas = new List<SpriteMetaData>();
        for (int i = 0; i < frames.Count; i++)
        {
            Texture2D tex = textures[i];
            int x = (i % cols) * (cellW + Padding);
            int y = sheetH - ((i / cols) + 1) * (cellH + Padding); // top row first
            sheet.SetPixels(x, y, tex.width, tex.height, tex.GetPixels());
            TextureImporter imp = importers[i];
            metas.Add(new SpriteMetaData
            {
                name = Path.GetFileNameWithoutExtension(frames[i]),
                rect = new Rect(x, y, tex.width, tex.height),
                alignment = (int)SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = imp != null ? imp.spriteBorder : Vector4.zero,
            });
            Object.DestroyImmediate(tex);
        }
        sheet.Apply();
        File.WriteAllBytes(sheetPath, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport);

        var sheetImp = (TextureImporter)AssetImporter.GetAtPath(sheetPath);
        TextureImporter first = importers[0];
        sheetImp.textureType = TextureImporterType.Sprite;
        sheetImp.spriteImportMode = SpriteImportMode.Multiple;
        sheetImp.spritePixelsPerUnit = first != null ? first.spritePixelsPerUnit : 100f;
        sheetImp.mipmapEnabled = false;
        sheetImp.alphaIsTransparency = true;
        sheetImp.maxTextureSize = MaxSheet;
        sheetImp.textureCompression = first != null ? first.textureCompression : TextureImporterCompression.Compressed;
#pragma warning disable 618
        sheetImp.spritesheet = metas.ToArray();
#pragma warning restore 618
        sheetImp.SaveAndReimport();

        var slices = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToDictionary(s => s.name);
        foreach (string p in frames)
        {
            var old = AssetDatabase.LoadAssetAtPath<Sprite>(p);
            if (old != null && slices.TryGetValue(Path.GetFileNameWithoutExtension(p), out Sprite slice)) map[old] = slice;
        }
        Debug.Log($"[Sheets] {sheetPath}: {frames.Count} frames, {cols}x{rows}, {sheetW}x{sheetH}");
        return true;
    }

    static int Remap(Dictionary<Sprite, Sprite> map)
    {
        if (map.Count == 0) return 0;
        int count = 0;

        // Open scene
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<Component>(true))
                count += RemapObject(c, map);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        // Prefabs
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/SL-GMG" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            int n = 0;
            foreach (var c in contents.GetComponentsInChildren<Component>(true)) n += RemapObject(c, map);
            if (n > 0) PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            count += n;
        }
        return count;
    }

    static int RemapObject(Component c, Dictionary<Sprite, Sprite> map)
    {
        if (c == null) return 0;
        var so = new SerializedObject(c);
        SerializedProperty it = so.GetIterator();
        int n = 0;
        while (it.Next(true))
        {
            if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
            if (it.objectReferenceValue is Sprite s && map.TryGetValue(s, out Sprite slice))
            {
                it.objectReferenceValue = slice;
                n++;
            }
        }
        if (n > 0) so.ApplyModifiedPropertiesWithoutUndo();
        return n;
    }
}
