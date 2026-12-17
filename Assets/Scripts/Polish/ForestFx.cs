using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class ForestFx
{
    public enum Kind { None, Seed, Honey, Spore, Petal, Leaf, Venom }

    public const float Scale = 2f;
    const int ShotOrder = 800;

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { cache.Clear(); }

    public static Kind KindFor(UnitData d)
    {
        if (d == null) return Kind.None;
        Kind k;
        switch (d.framesFolder)
        {
            case "Puff":    k = Kind.Seed;  break;
            case "Buzz":    k = Kind.Honey; break;
            case "Gloom_Wisp":       k = Kind.Spore; break;
            case "Gloom_Flap":          k = Kind.Spore; break;
            case "Gloom_Shell":   k = Kind.Spore; break;
            case "Sprout":    k = Kind.Petal; break;
            case "Prickles": k = Kind.Leaf;  break;
            case "Gloom_Fang":        k = Kind.Venom; break;
            default: return Kind.None;
        }
        return Bit(k) != null ? k : Kind.None;
    }

    public static Sprite Bullet(Kind k)
    {
        switch (k)
        {
            case Kind.Seed:  return Get("seed");
            case Kind.Honey: return Get("honey");
            case Kind.Spore: return Get("spore");
            default: return null;
        }
    }

    public static bool DressShot(Transform shot, Kind k)
    {
        Sprite s = Bullet(k);
        if (s == null) return false;
        PixelSprites.Spawn(shot, "Shot", s, Color.white, Scale, ShotOrder);
        return true;
    }

    public static void Trail(Kind k, Vector2 pos)
    {
        Sprite s = Bit(k);
        if (s == null) return;
        Vector2 v = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.5f, -0.1f));
        PixelFx.SpriteBit(s, pos, Scale * 0.75f, 0.35f, v, 0f, 1.5f);
    }

    public static void Hit(Kind k, Vector2 pos, int count)
    {
        bool falls = k == Kind.Honey || k == Kind.Venom || k == Kind.Petal || k == Kind.Leaf;
        for (int i = 0; i < count; i++)
        {
            Sprite s = Bit(k);
            if (s == null) return;
            float angle = Random.value * Mathf.PI * 2f;
            Vector2 v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.8f + (falls ? 0.6f : 0.2f)) * Random.Range(1.2f, 3f);
            PixelFx.SpriteBit(s, pos, Scale, Random.Range(0.4f, 0.65f), v, falls ? 7f : 0f, falls ? 0.5f : 2.2f);
        }
    }

    public static void Cast(Kind k, Vector2 pos)
    {
        Hit(k, pos, 3);
    }

    static Sprite Bit(Kind k)
    {
        string name;
        switch (k)
        {
            case Kind.Seed:  name = "fluff_";     break;
            case Kind.Honey: name = "honey_bit_"; break;
            case Kind.Spore: name = "spore_bit_"; break;
            case Kind.Petal: name = "petal_";     break;
            case Kind.Leaf:  name = "leaf_";      break;
            case Kind.Venom: name = "venom_";     break;
            default: return null;
        }
        return Get(name + Random.Range(0, 2));
    }

    static Sprite Get(string file)
    {
        Sprite s;
        if (cache.TryGetValue(file, out s)) return s;

        s = null;
        string path = Path.Combine(Application.streamingAssetsPath, "Fx_px", file + ".png");
        if (File.Exists(path))
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (tex.LoadImage(File.ReadAllBytes(path), false))
            {
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                                  ArtStyle.PixelsPerUnit, 0, SpriteMeshType.FullRect);
                s.name = "fx_" + file;
            }
        }
        cache[file] = s;
        return s;
    }
}
