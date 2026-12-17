using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public class ChimneySmoke : MonoBehaviour
{
    const float SpawnEvery = 0.45f;
    const float Life = 2.8f;
    const float RiseSpeed = 0.55f;
    const float Wind = 0.18f;
    const float StartSize = 0.22f;
    const float EndSize = 0.75f;

    class Puff
    {
        public SpriteRenderer sr;
        public Vector2 pos;
        public float age;
        public float drift;
        public float shade;
    }

    Tower tower;
    Vector2 offset;
    Transform anchor;
    float until;
    Color tint = Color.white;
    int sortingLayer;
    int sortingOrder;
    float timer;
    readonly List<Puff> puffs = new List<Puff>();

    static Sprite puffSprite;

    public static void TryAttach(Tower tower, SpriteRenderer reference, string folder)
    {
        if (tower == null || string.IsNullOrEmpty(folder)) return;
        string info = Path.Combine(Path.Combine(Application.streamingAssetsPath, folder), "info.txt");
        if (!File.Exists(info)) return;

        float ppu = 100f, sx = float.NaN, sy = float.NaN, until = 0f;
        Color tint = Color.white;
        foreach (string line in File.ReadAllLines(info))
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            float value;
            if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) continue;
            if (key == "ppu") ppu = Mathf.Max(1f, value);
            else if (key == "smokex") sx = value;
            else if (key == "smokey") sy = value;
            else if (key == "smokeuntil") until = value;
            else if (key == "smoker") tint.r = value;
            else if (key == "smokeg") tint.g = value;
            else if (key == "smokeb") tint.b = value;
        }
        if (float.IsNaN(sx) || float.IsNaN(sy)) return;

        ChimneySmoke smoke = tower.gameObject.AddComponent<ChimneySmoke>();
        smoke.tower = tower;
        smoke.offset = new Vector2(sx / ppu, sy / ppu);
        smoke.anchor = reference != null ? reference.transform : tower.transform;
        smoke.until = until;
        smoke.tint = tint;
        smoke.sortingLayer = reference != null ? reference.sortingLayerID : 0;
        smoke.sortingOrder = (reference != null ? reference.sortingOrder : 0) + 5;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float hp = tower != null && tower.Health != null ? tower.Health.Fraction : 0f;
        bool alive = tower != null && !tower.IsDead && hp > until;

        if (alive)
        {
            float damage = 1f - hp;
            timer -= dt;
            if (timer <= 0f)
            {
                timer = SpawnEvery * Mathf.Lerp(1f, 0.55f, damage) * Random.Range(0.8f, 1.2f);
                Spawn(damage);
            }
        }

        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            Puff p = puffs[i];
            p.age += dt;
            if (p.age >= Life || p.sr == null)
            {
                if (p.sr != null) Destroy(p.sr.gameObject);
                puffs.RemoveAt(i);
                continue;
            }

            float t = p.age / Life;
            p.pos += new Vector2((Wind + p.drift) * dt, RiseSpeed * (1f - 0.4f * t) * dt);
            float wobble = Mathf.Sin(p.age * 2.3f + p.drift * 20f) * 0.04f;
            p.sr.transform.position = new Vector3(p.pos.x + wobble, p.pos.y, 0f);
            float size = Mathf.Lerp(StartSize, EndSize, Mathf.Sqrt(t));
            p.sr.transform.localScale = new Vector3(size, size, 1f);
            float fade = Mathf.Min(t / 0.15f, 1f) * (1f - t);
            p.sr.color = new Color(p.shade * tint.r, p.shade * tint.g, Mathf.Min(1f, p.shade * 1.02f * tint.b), 0.75f * fade);
        }
    }

    void Spawn(float damage)
    {
        GameObject go = new GameObject("SmokePuff");
        go.transform.SetParent(transform, true);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSprite();
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder;

        Puff p = new Puff();
        p.sr = sr;
        p.pos = anchor != null ? (Vector2)anchor.TransformPoint(offset) : (Vector2)transform.position + offset;
        p.drift = Random.Range(-0.06f, 0.06f);
        p.shade = Mathf.Lerp(0.92f, 0.45f, damage) * Random.Range(0.94f, 1f);
        go.transform.position = new Vector3(p.pos.x, p.pos.y, 0f);
        go.transform.localScale = Vector3.one * StartSize;
        puffs.Add(p);
    }

    static Sprite GetSprite()
    {
        if (puffSprite != null) return puffSprite;
        const int N = 12;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[N * N];
        float c = (N - 1) / 2f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                if (d > N / 2f - 0.3f) { px[y * N + x] = Color.clear; continue; }
                float light = y > c + 1 ? 1f : (d > N / 2f - 1.6f ? 0.8f : 0.9f);
                px[y * N + x] = new Color(light, light, light, 1f);
            }
        tex.SetPixels(px);
        tex.Apply();
        puffSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);
        return puffSprite;
    }

    void OnDestroy()
    {
        foreach (Puff p in puffs) if (p.sr != null) Destroy(p.sr.gameObject);
        puffs.Clear();
    }
}
