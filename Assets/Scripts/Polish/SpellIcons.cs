using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public static class SpellIcons
{
    const int WaterIconFrame = 2;

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { cache.Clear(); }

    public static Sprite For(SpellData spell)
    {
        if (spell == null) return null;
        bool fire = spell.effect == SpellEffect.Damage;
        string key = fire ? "fire" : "water";
        Sprite s;
        if (cache.TryGetValue(key, out s) && s != null) return s;

        string dir = Path.Combine(Application.streamingAssetsPath, "Spells_px");
        s = fire
            ? Cut(Path.Combine(dir, "fireball_fall.png"), Read(Path.Combine(dir, "fireball.txt"), "fallcellw"), 0)
            : Cut(Path.Combine(dir, "water.png"), Read(Path.Combine(dir, "water.txt"), "cellw"), WaterIconFrame);
        cache[key] = s;
        return s;
    }

    static int Read(string path, string key)
    {
        if (!File.Exists(path)) return 0;
        foreach (string line in File.ReadAllLines(path))
        {
            int eq = line.IndexOf('=');
            if (eq <= 0 || line.Substring(0, eq).Trim() != key) continue;
            float v;
            if (float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return (int)v;
        }
        return 0;
    }

    static Sprite Cut(string png, int cellW, int index)
    {
        if (cellW <= 0 || !File.Exists(png)) return null;
        Texture2D sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!sheet.LoadImage(File.ReadAllBytes(png), false)) { Object.Destroy(sheet); return null; }
        int x0 = index * cellW, h = sheet.height;
        if (x0 + cellW > sheet.width) { Object.Destroy(sheet); return null; }

        Color32[] px = sheet.GetPixels32();
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = x0; x < x0 + cellW; x++)
            {
                if (px[y * sheet.width + x].a < 40) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        if (maxX < 0) { Object.Destroy(sheet); return null; }

        int w = maxX - minX + 1, hh = maxY - minY + 1;
        Texture2D tex = new Texture2D(w, hh, TextureFormat.RGBA32, false);
        tex.SetPixels(sheet.GetPixels(minX, minY, w, hh));
        tex.Apply(false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = "spell_icon";
        Object.Destroy(sheet);

        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, hh), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        s.name = "spell_icon";
        return s;
    }
}
