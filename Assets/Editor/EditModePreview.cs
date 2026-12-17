using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class EditModePreview
{
    const string SceneName = "MainArena";
    const string RootName = "~EditModePreview";

    static GameObject root;
    static readonly List<Renderer> hidden = new List<Renderer>();
    static readonly List<Object> owned = new List<Object>();

    static EditModePreview()
    {
        EditorSceneManager.sceneOpened += (s, m) => Schedule();
        EditorSceneManager.sceneClosing += (s, r) => Clear();
        EditorApplication.playModeStateChanged += OnPlayMode;
        AssemblyReloadEvents.beforeAssemblyReload += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Clear(); };

        if (EditorApplication.isPlayingOrWillChangePlaymode) DestroyLeftovers();
        else Schedule();
    }

    [MenuItem("BloomForest/Оновити превʼю в редакторі")]
    static void RefreshMenu() { Refresh(); }

    static void Schedule()
    {
        EditorApplication.delayCall -= Refresh;
        EditorApplication.delayCall += Refresh;
    }

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode) { DestroyLeftovers(); hidden.Clear(); owned.Clear(); root = null; }
        else if (state == PlayModeStateChange.EnteredEditMode) Schedule();
    }

    static void Clear()
    {
        foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
        hidden.Clear();
        if (root != null) Object.DestroyImmediate(root);
        root = null;
        foreach (Object o in owned) if (o != null) Object.DestroyImmediate(o);
        owned.Clear();
    }

    static void DestroyLeftovers()
    {
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go != null && go.name == RootName && go.transform.parent == null) Object.DestroyImmediate(go);
        foreach (Sprite sp in Resources.FindObjectsOfTypeAll<Sprite>())
            if (sp != null && sp.name == RootName) Object.DestroyImmediate(sp);
        foreach (Texture2D tx in Resources.FindObjectsOfTypeAll<Texture2D>())
            if (tx != null && tx.name == RootName) Object.DestroyImmediate(tx);
    }

    static void Refresh()
    {
        Clear();
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != SceneName) return;

        root = new GameObject(RootName);
        root.hideFlags = HideFlags.HideAndDontSave;

        try
        {
            ShowBackground();
            ShowTowers();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("EditModePreview: " + e.Message);
        }
        SceneView.RepaintAll();
    }

    static void ShowBackground()
    {
        SpriteRenderer bg = null;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>())
        {
            if (sr == null || sr.sprite == null || sr.gameObject.scene.name != SceneName) continue;
            if (sr.bounds.size.x < 25f) continue;
            if (bg == null || sr.sortingOrder < bg.sortingOrder) bg = sr;
        }
        if (bg == null) return;

        string dir = Path.Combine(Application.streamingAssetsPath, "Style");
        string png = Path.Combine(dir, "arena_px.png");
        if (!File.Exists(png)) return;
        float pivotY = 0.5f;
        string info = Path.Combine(dir, "arena_px.txt");
        if (File.Exists(info))
            foreach (KeyValuePair<string, float> kv in ReadInfo(info)) if (kv.Key == "pivoty") pivotY = kv.Value;

        Texture2D tex = LoadTexture(png);
        if (tex == null) return;
        float oldWidth = Mathf.Max(0.01f, bg.sprite.bounds.size.x);
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, pivotY), tex.width / oldWidth, 0, SpriteMeshType.FullRect);
        sp.hideFlags = HideFlags.HideAndDontSave; sp.name = RootName; owned.Add(sp);
        AddCopy(bg, sp, "Background");
    }

    static void ShowTowers()
    {
        BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        FieldInfo fFolder = typeof(Tower).GetField("ruinFramesFolder", F);
        FieldInfo fMain = typeof(Tower).GetField("isMainBuilding", F);
        FieldInfo fTeam = typeof(Tower).GetField("team", F);
        FieldInfo fRenderer = typeof(Tower).GetField("spriteRenderer", F);
        MethodInfo load = typeof(Tower).GetMethod("LoadFrames", BindingFlags.Static | BindingFlags.NonPublic);
        if (load == null) return;

        foreach (Tower t in Object.FindObjectsByType<Tower>())
        {
            if (t == null || t.gameObject.scene.name != SceneName) continue;
            SpriteRenderer sr = fRenderer != null ? fRenderer.GetValue(t) as SpriteRenderer : null;
            if (sr == null) sr = t.GetComponentInChildren<SpriteRenderer>();
            if (sr == null) continue;

            string folder = fFolder != null ? fFolder.GetValue(t) as string : "";
            bool main = fMain != null && (bool)fMain.GetValue(t);
            bool player = fTeam != null && fTeam.GetValue(t).ToString() == "Player";
            if (string.IsNullOrEmpty(folder) && main) folder = player ? "BloomHouse" : "GloomHouse";
            else if (string.IsNullOrEmpty(folder)) folder = t.gameObject.name;
            folder = ArtStyle.Folder(folder);
            if (string.IsNullOrEmpty(folder)) continue;

            object[] args = { folder, 0, 0f };
            Sprite[] frames = load.Invoke(null, args) as Sprite[];
            if (frames == null || frames.Length == 0) continue;

            Texture2D keep = frames[0].texture;
            for (int i = 1; i < frames.Length; i++)
            {
                if (frames[i] == null) continue;
                Texture2D tx = frames[i].texture;
                Object.DestroyImmediate(frames[i]);
                if (tx != null && tx != keep) Object.DestroyImmediate(tx);
            }
            frames[0].hideFlags = HideFlags.HideAndDontSave; frames[0].name = RootName; owned.Add(frames[0]);
            if (keep != null) { keep.hideFlags = HideFlags.HideAndDontSave; keep.name = RootName; owned.Add(keep); }
            AddCopy(sr, frames[0], t.gameObject.name);
        }
    }

    static void AddCopy(SpriteRenderer src, Sprite sprite, string name)
    {
        GameObject go = new GameObject(name);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.transform.SetParent(root.transform, false);
        go.transform.position = src.transform.position;
        go.transform.rotation = src.transform.rotation;
        go.transform.localScale = src.transform.lossyScale;
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.color = src.color;
        r.flipX = src.flipX;
        r.flipY = src.flipY;
        r.sharedMaterial = src.sharedMaterial;
        r.sortingLayerID = src.sortingLayerID;
        r.sortingOrder = src.sortingOrder;
        src.forceRenderingOff = true;
        hidden.Add(src);
    }

    static Texture2D LoadTexture(string path)
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), false)) { Object.DestroyImmediate(tex); return null; }
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.name = RootName;
        owned.Add(tex);
        return tex;
    }

    static IEnumerable<KeyValuePair<string, float>> ReadInfo(string path)
    {
        foreach (string line in File.ReadAllLines(path))
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            float v;
            if (float.TryParse(line.Substring(eq + 1).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                yield return new KeyValuePair<string, float>(line.Substring(0, eq).Trim(), v);
        }
    }
}
