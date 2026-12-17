using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class FrameSet
{
    public Sprite[] idle = new Sprite[0];
    public Sprite[] move = new Sprite[0];
    public Sprite[] attack = new Sprite[0];
    public Sprite[] hit = new Sprite[0];
    public Sprite[] death = new Sprite[0];

    public bool HasAny
    {
        get { return idle.Length + move.Length + attack.Length + hit.Length + death.Length > 0; }
    }

    public Sprite First
    {
        get
        {
            if (idle.Length > 0) return idle[0];
            if (move.Length > 0) return move[0];
            if (attack.Length > 0) return attack[0];
            if (hit.Length > 0) return hit[0];
            return death.Length > 0 ? death[0] : null;
        }
    }
}

public static class FrameLibrary
{
    const int MaxFrames = 64;

    static readonly Dictionary<string, FrameSet> cache = new Dictionary<string, FrameSet>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        cache.Clear();
    }

    public static FrameSet Get(string folder, float spriteHeight, float pixelsPerUnit)
    {
        string key = folder + "@" + spriteHeight.ToString("F3") + "@" + pixelsPerUnit.ToString("F3");

        FrameSet set;
        if (cache.TryGetValue(key, out set) && IsAlive(set)) return set;

        string dir = Path.Combine(Application.streamingAssetsPath, folder);
        set = new FrameSet();
        set.idle = LoadSequence(dir, "idle", spriteHeight, pixelsPerUnit);
        set.move = LoadSequence(dir, "move", spriteHeight, pixelsPerUnit);
        set.attack = LoadSequence(dir, "attack", spriteHeight, pixelsPerUnit);
        set.hit = LoadSequence(dir, "hit", spriteHeight, pixelsPerUnit);
        set.death = LoadSequence(dir, "death", spriteHeight, pixelsPerUnit);

        if (!set.HasAny)
        {
            Debug.LogWarning("FrameLibrary: у папці " + dir + " немає кадрів (idle_0.png, move_0.png, attack_0.png ...). " +
                             "Юніт покаже звичайний спрайт з префаба.");
        }

        cache[key] = set;
        return set;
    }

    static bool IsAlive(FrameSet set)
    {
        Sprite first = set.First;
        return !set.HasAny || first != null;
    }

    static Sprite[] LoadSequence(string dir, string prefix, float spriteHeight, float fixedPixelsPerUnit)
    {
        List<Sprite> list = new List<Sprite>();

        for (int i = 0; i < MaxFrames; i++)
        {
            string path = Path.Combine(dir, prefix + "_" + i + ".png");
            if (!File.Exists(path)) break;

            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(File.ReadAllBytes(path)))
            {
                Debug.LogWarning("FrameLibrary: не вдалося прочитати " + path);
                Object.Destroy(texture);
                break;
            }

            texture.name = prefix + "_" + i;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;

            float pixelsPerUnit = fixedPixelsPerUnit > 0f
                ? fixedPixelsPerUnit
                : texture.height / Mathf.Max(0.01f, spriteHeight);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                                          new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = prefix + "_" + i;
            list.Add(sprite);
        }

        return list.ToArray();
    }
}
