using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public class SpellInstance : MonoBehaviour
{
    const int OrderFill = 900;
    const int OrderMain = 910;
    const int OrderBits = 920;

    const int VortexArms = 3;
    const int VortexPerArm = 10;

    class Bit
    {
        public SpriteRenderer sr;
        public Vector2 velocity;
        public float gravity;
        public float age;
        public float life;
        public Color color;
        public float size;
        public float blink;
    }

    static readonly Color GloomDamageMain = new Color(0.88f, 0.27f, 0.50f);
    static readonly Color GloomDamageAccent = new Color(0.98f, 0.74f, 0.90f);
    static readonly Color GloomHealMain = new Color(0.60f, 0.42f, 0.95f);
    static readonly Color GloomHealAccent = new Color(0.90f, 0.72f, 1f);

    SpellData data;
    Team caster;
    Vector2 center;
    bool dark;
    Color mainColor;
    Color accentColor;
    readonly List<Bit> bits = new List<Bit>();

    public static void Cast(SpellData data, Team caster, Vector2 center)
    {
        if (data == null) return;

        GameObject go = new GameObject("Spell_" + data.name);
        go.transform.position = new Vector3(center.x, center.y, 0f);
        go.AddComponent<SpellInstance>().Begin(data, caster, center);
    }

    void Begin(SpellData spell, Team casterTeam, Vector2 point)
    {
        data = spell;
        caster = casterTeam;
        center = point;

        dark = casterTeam == Team.Enemy;
        bool heal = spell.effect == SpellEffect.Heal;
        mainColor = dark ? (heal ? GloomHealMain : GloomDamageMain) : spell.mainColor;
        accentColor = dark ? (heal ? GloomHealAccent : GloomDamageAccent) : spell.accentColor;

        StartCoroutine(data.effect == SpellEffect.Heal ? RunHeal() : RunDamage());
    }

    IEnumerator RunDamage()
    {
        if (LoadFire() && (!dark || fireFallE != null))
        {
            yield return StartCoroutine(RunFireball());
            yield break;
        }

        float diameter = data.radius * 2f;
        float delay = Mathf.Max(0.1f, data.hitDelay);

        SpriteRenderer ring = PixelSprites.Spawn(transform, "Ring", dark ? PixelSprites.ThornRing() : PixelSprites.Ring(false), mainColor, diameter, OrderMain);
        SpriteRenderer fill = PixelSprites.Spawn(transform, "Fill", PixelSprites.Disc(), WithAlpha(mainColor, 0.12f), diameter, OrderFill);

        int count = VortexArms * VortexPerArm;
        SpriteRenderer[] vortex = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
            vortex[i] = PixelSprites.Spawn(transform, "Vortex", dark ? PixelSprites.Shard() : PixelSprites.Square(), mainColor, 0.2f, OrderBits);

        float t = 0f;
        while (t < delay)
        {
            t += Time.deltaTime;
            UpdateVortex(vortex, Mathf.Clamp01(t / delay), t);
            ring.color = WithAlpha(mainColor, 0.6f + 0.3f * Mathf.Sin(t * 14f));
            yield return null;
        }

        ApplyDamage();

        for (int i = 0; i < count; i++) Destroy(vortex[i].gameObject);
        Destroy(fill.gameObject);

        yield return StartCoroutine(Splash(ring, diameter));
        Destroy(gameObject);
    }

    void ApplyDamage()
    {
        List<ITargetable> hit = new List<ITargetable>();
        IReadOnlyList<ITargetable> all = UnitRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            ITargetable t = all[i];
            if (t == null || t.IsDead || t.Team == caster) continue;
            if (UnitRegistry.EdgeDistance(center, t) > data.radius) continue;
            hit.Add(t);
        }

        for (int i = 0; i < hit.Count; i++)
        {
            bool building = (hit[i].Kind & TargetMask.Building) != 0;
            float damage = building ? data.amount * data.buildingMultiplier : data.amount;
            hit[i].TakeDamage(damage);
        }
    }

    void UpdateVortex(SpriteRenderer[] vortex, float k, float time)
    {
        float grow = Mathf.SmoothStep(0.1f, 1f, Mathf.Clamp01(k * 2.2f));
        float appear = Mathf.Clamp01(k * 5f);

        for (int i = 0; i < vortex.Length; i++)
        {
            int arm = i % VortexArms;
            float s = (float)(i / VortexArms + 1) / VortexPerArm;
            float angle = arm * Mathf.PI * 2f / VortexArms + s * 2.8f - time * 7f;
            float radius = s * data.radius * 0.95f * grow;

            SpriteRenderer sr = vortex[i];
            sr.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;

            float size = Mathf.Lerp(0.3f, 0.12f, s);
            if (dark)
            {
                size *= 1.6f;
                sr.transform.rotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
            }
            sr.transform.localScale = new Vector3(size, size, 1f);

            Color c = Color.Lerp(accentColor, mainColor, s);
            c.a = appear;
            sr.color = c;
        }
    }

    IEnumerator Splash(SpriteRenderer wave, float diameter)
    {
        for (int i = 0; i < 18; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector2 velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2.5f, 6f) + Vector2.up * 2f;
            Vector2 start = center + Random.insideUnitCircle * data.radius * 0.5f;
            Color color = i % 3 == 0 ? accentColor : mainColor;
            AddBit(start, dark ? PixelSprites.Shard() : PixelSprites.Square(), color, Random.Range(0.14f, 0.24f) * (dark ? 1.5f : 1f), velocity, -12f, Random.Range(0.45f, 0.8f));
        }

        const float life = 0.45f;
        float t = 0f;
        while (t < life || bits.Count > 0)
        {
            float dt = Time.deltaTime;
            t += dt;
            UpdateBits(dt);

            float k = Mathf.Clamp01(t / life);
            float size = Mathf.Lerp(diameter * 0.35f, diameter * 1.15f, 1f - (1f - k) * (1f - k));
            wave.transform.localScale = new Vector3(size, size, 1f);
            wave.color = WithAlpha(accentColor, 1f - k);
            yield return null;
        }
    }

    IEnumerator RunHeal()
    {
        if (LoadWater() && (!dark || waterOrbE != null))
        {
            yield return StartCoroutine(RunWater());
            yield break;
        }

        float diameter = data.radius * 2f;
        float duration = Mathf.Max(0.5f, data.healDuration);
        const float tickTime = 0.5f;
        int ticks = Mathf.Max(1, Mathf.RoundToInt(duration / tickTime));
        float perTick = data.amount / ticks;

        SpriteRenderer fill = PixelSprites.Spawn(transform, "Fill", PixelSprites.Disc(), WithAlpha(mainColor, 0.15f), diameter, OrderFill);
        SpriteRenderer seal = PixelSprites.Spawn(transform, "Seal", dark ? PixelSprites.EyeSeal() : PixelSprites.Seal(), mainColor, diameter, OrderMain);

        SpriteRenderer eye = null;
        float eyeSize = diameter * 0.3f;
        if (dark) eye = PixelSprites.Spawn(transform, "Eye", PixelSprites.Eye(), accentColor, eyeSize, OrderMain + 1);

        float total = duration + 0.5f;
        float t = 0f;
        float nextTick = 0.3f;
        float sparkTimer = 0f;
        float pulse = 0f;
        int done = 0;

        while (t < total)
        {
            float dt = Time.deltaTime;
            t += dt;

            float appear = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f));
            float fade = Mathf.Clamp01((total - t) / 0.5f);
            pulse = Mathf.Max(0f, pulse - dt * 4f);

            float size = diameter * appear * (1f + 0.06f * pulse);
            seal.transform.localScale = new Vector3(size, size, 1f);
            seal.transform.rotation = Quaternion.Euler(0f, 0f, dark ? t * 22f : -t * 30f);
            seal.color = WithAlpha(mainColor, fade);
            if (eye != null)
            {
                float blink = Mathf.Repeat(t, 2.4f) < 0.12f ? 0.15f : 1f;
                float eyeScale = eyeSize * appear * (1f + 0.06f * pulse);
                eye.transform.localScale = new Vector3(eyeScale, eyeScale * blink, 1f);
                eye.color = WithAlpha(accentColor, fade);
            }
            fill.transform.localScale = new Vector3(size, size, 1f);
            fill.color = WithAlpha(mainColor, 0.15f * fade);

            sparkTimer -= dt;
            if (sparkTimer <= 0f && fade > 0.2f)
            {
                sparkTimer = 0.08f;
                Vector2 p = center + Random.insideUnitCircle * data.radius * 0.9f;
                AddBit(p, dark ? PixelSprites.Shard() : PixelSprites.Spark(), accentColor, 0.28f, new Vector2(0f, Random.Range(0.8f, 1.6f)), 0f, 0.8f);
            }

            if (done < ticks && t >= nextTick)
            {
                HealTick(perTick);
                done++;
                nextTick += tickTime;
                pulse = 1f;
            }

            UpdateBits(dt);
            yield return null;
        }

        Destroy(seal.gameObject);
        Destroy(fill.gameObject);
        if (eye != null) Destroy(eye.gameObject);

        while (bits.Count > 0)
        {
            UpdateBits(Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    void HealTick(float amount)
    {
        List<Unit> healed = new List<Unit>();
        IReadOnlyList<ITargetable> all = UnitRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            Unit u = all[i] as Unit;
            if (u == null || u.IsDead || u.Team != caster) continue;
            if (UnitRegistry.EdgeDistance(center, u) > data.radius) continue;
            healed.Add(u);
        }

        for (int i = 0; i < healed.Count; i++)
        {
            healed[i].Heal(amount);
            Vector2 p = healed[i].Position + new Vector2(Random.Range(-0.3f, 0.3f), 0.4f);
            AddBit(p, dark ? PixelSprites.Shard() : PixelSprites.Spark(), accentColor, 0.3f, new Vector2(0f, 1.4f), 0f, 0.6f);
        }
    }

    Bit AddBit(Vector2 position, Sprite sprite, Color color, float size, Vector2 velocity, float gravity, float life)
    {
        SpriteRenderer sr = PixelSprites.Spawn(transform, "Bit", sprite, color, size, OrderBits);
        sr.transform.position = new Vector3(position.x, position.y, 0f);
        if (dark) sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 180f));

        Bit b = new Bit();
        b.sr = sr;
        b.velocity = velocity;
        b.gravity = gravity;
        b.life = life;
        b.color = color;
        b.size = size;
        bits.Add(b);
        return b;
    }

    void UpdateBits(float dt)
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            b.age += dt;

            if (b.sr == null || b.age >= b.life)
            {
                if (b.sr != null) Destroy(b.sr.gameObject);
                bits.RemoveAt(i);
                continue;
            }

            float k = b.age / b.life;
            b.velocity.y += b.gravity * dt;
            b.sr.transform.position += new Vector3(b.velocity.x, b.velocity.y, 0f) * dt;

            float size = b.size * (1f - 0.5f * k);
            b.sr.transform.localScale = new Vector3(size, size, 1f);

            Color c = b.color;
            c.a = 1f - k * k;
            if (b.blink > 0f) c.a *= 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(b.age * b.blink));
            b.sr.color = c;
        }
    }

    static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    const float FirePpu = 16f;
    const float FireFallHeight = 7f;
    const float FireHitFrameTime = 0.1f;
    static Sprite[] fireFall, fireHit;
    static Sprite[] fireFallE, fireHitE;
    static float fireRingUnits;
    static bool fireTried;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetArt()
    {
        fireTried = false; fireFall = null; fireHit = null; fireFallE = null; fireHitE = null;
        waterTried = false; waterOrb = null; waterSplash = null; waterLoop = null;
        waterOrbE = null; waterSplashE = null; waterLoopE = null;
    }

    static bool LoadFire()
    {
        if (fireTried && (fireFall == null || fireFall[0] == null)) fireTried = false;
        if (fireTried) return fireFall != null && fireHit != null;
        fireTried = true;
        string dir = Path.Combine(Application.streamingAssetsPath, "Spells_px");
        string info = Path.Combine(dir, "fireball.txt");
        if (!File.Exists(info)) return false;

        Dictionary<string, float> v = new Dictionary<string, float>();
        foreach (string line in File.ReadAllLines(info))
        {
            int eq = line.IndexOf('=');
            float x;
            if (eq > 0 && float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x))
                v[line.Substring(0, eq).Trim()] = x;
        }
        float fallCount, fallW, hitCount, hitW, ringW, px, py;
        if (!v.TryGetValue("fallcount", out fallCount) || !v.TryGetValue("fallcellw", out fallW) || !v.TryGetValue("hitcount", out hitCount) ||
            !v.TryGetValue("hitcellw", out hitW) || !v.TryGetValue("ringwidth", out ringW)) return false;
        if (!v.TryGetValue("pivotx", out px)) px = 0.5f;
        if (!v.TryGetValue("pivoty", out py)) py = 0.4f;

        fireFall = Slice(Path.Combine(dir, "fireball_fall.png"), (int)fallCount, (int)fallW, new Vector2(0.5f, 0.05f));
        fireHit = Slice(Path.Combine(dir, "fireball_hit.png"), (int)hitCount, (int)hitW, new Vector2(px, py));
        fireFallE = Slice(Path.Combine(dir, "enemy_fireball_fall.png"), (int)fallCount, (int)fallW, new Vector2(0.5f, 0.05f));
        fireHitE = Slice(Path.Combine(dir, "enemy_fireball_hit.png"), (int)hitCount, (int)hitW, new Vector2(px, py));
        if (fireFallE == null || fireHitE == null) { fireFallE = null; fireHitE = null; }
        fireRingUnits = ringW / FirePpu;
        return fireFall != null && fireHit != null;
    }

    static Sprite[] Slice(string path, int count, int cellW, Vector2 pivot)
    {
        if (!File.Exists(path) || count < 1 || cellW < 1) return null;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(path), true)) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Sprite[] list = new Sprite[count];
        for (int i = 0; i < count; i++)
            list[i] = Sprite.Create(tex, new Rect(i * cellW, 0, cellW, tex.height), pivot, FirePpu, 0, SpriteMeshType.FullRect);
        return list;
    }

    IEnumerator RunFireball()
    {
        Sprite[] fFall = dark && fireFallE != null ? fireFallE : fireFall;
        Sprite[] fHit = dark && fireHitE != null ? fireHitE : fireHit;
        float diameter = data.radius * 2f;
        float delay = Mathf.Max(0.1f, data.hitDelay);
        float scale = diameter / Mathf.Max(0.1f, fireRingUnits);

        Sprite[] glowFrames = SpellPreview.Glow(false, mainColor, accentColor);
        SpriteRenderer ring = PixelSprites.Spawn(transform, "Glow", glowFrames[0], Color.white, diameter, OrderFill + 1);

        SpriteRenderer ball = PixelSprites.Spawn(transform, "Fireball", fFall[0], Color.white, 1f, OrderBits);
        ball.transform.localScale = new Vector3(scale, scale, 1f);

        Vector2 start = center + Vector2.up * FireFallHeight;
        float t = 0f;
        float emberTimer = 0f;
        while (t < delay)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / delay);
            Vector2 p = Vector2.Lerp(start, center, k * k);
            ball.transform.position = new Vector3(p.x, p.y, 0f);
            ball.sprite = fFall[Mathf.FloorToInt(t * 14f) % fFall.Length];
            ring.sprite = glowFrames[Mathf.FloorToInt(t * 8f) % glowFrames.Length];
            float breath = 0.88f + 0.12f * Mathf.Sin(t * 6f);
            ring.color = new Color(1f, 1f, 1f, breath * Mathf.Clamp01(t / 0.12f));

            emberTimer -= Time.deltaTime;
            if (emberTimer <= 0f)
            {
                emberTimer = 0.07f;
                AddBit(center + Random.insideUnitCircle * data.radius * 0.8f, PixelSprites.Square(),
                       Random.value < 0.5f ? accentColor : mainColor, 0.12f,
                       new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(1.2f, 2f)), 0f, Random.Range(0.45f, 0.75f));
            }
            UpdateBits(Time.deltaTime);
            yield return null;
        }

        ApplyDamage();
        Destroy(ball.gameObject);

        for (int i = 0; i < 14; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector2 velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * Random.Range(2f, 5f) + Vector2.up * 2.5f;
            AddBit(center + Random.insideUnitCircle * data.radius * 0.4f, PixelSprites.Square(), i % 3 == 0 ? accentColor : mainColor,
                   Random.Range(0.12f, 0.2f), velocity, -11f, Random.Range(0.4f, 0.7f));
        }

        SpriteRenderer hit = PixelSprites.Spawn(transform, "FireRing", fHit[0], Color.white, 1f, OrderMain);
        hit.transform.localScale = new Vector3(scale, scale, 1f);
        hit.transform.position = new Vector3(center.x, center.y, 0f);
        float total = FireHitFrameTime * fHit.Length;
        t = 0f;
        while (t < total || bits.Count > 0)
        {
            float dt = Time.deltaTime;
            t += dt;
            int f = Mathf.Min(fHit.Length - 1, Mathf.FloorToInt(t / FireHitFrameTime));
            hit.sprite = fHit[f];
            hit.enabled = t < total;
            ring.sprite = glowFrames[Mathf.FloorToInt((t + delay) * 8f) % glowFrames.Length];
            ring.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - t / total));
            UpdateBits(dt);
            yield return null;
        }

        Destroy(hit.gameObject);
        Destroy(ring.gameObject);
        Destroy(gameObject);
    }

    const float WaterOrbTime = 0.13f;
    const float WaterOrbLift = 1.1f;
    const float WaterOrbShare = 0.6f;
    static Sprite[] waterOrb, waterSplash, waterLoop;
    static Sprite[] waterOrbE, waterSplashE, waterLoopE;
    const float WaterLoopFps = 8f;
    static float waterOrbUnits, waterPuddleUnits;
    static bool waterTried;

    static Dictionary<string, float> ReadInfo(string path)
    {
        Dictionary<string, float> v = new Dictionary<string, float>();
        foreach (string line in File.ReadAllLines(path))
        {
            int eq = line.IndexOf('=');
            float x;
            if (eq > 0 && float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x))
                v[line.Substring(0, eq).Trim()] = x;
        }
        return v;
    }

    static bool LoadWater()
    {
        if (waterTried && (waterOrb == null || waterOrb[0] == null)) waterTried = false;
        if (waterTried) return waterOrb != null && waterSplash != null;
        waterTried = true;
        string dir = Path.Combine(Application.streamingAssetsPath, "Spells_px");
        string info = Path.Combine(dir, "water.txt");
        string png = Path.Combine(dir, "water.png");
        if (!File.Exists(info) || !File.Exists(png)) return false;

        Dictionary<string, float> v = ReadInfo(info);
        float count, cellW, orbCount, orbW, puddleW, opx, opy, spx, spy, loopCount;
        if (!v.TryGetValue("loopcount", out loopCount)) loopCount = 0f;
        if (!v.TryGetValue("count", out count) || !v.TryGetValue("cellw", out cellW) || !v.TryGetValue("orbcount", out orbCount) ||
            !v.TryGetValue("orbwidth", out orbW) || !v.TryGetValue("puddlewidth", out puddleW)) return false;
        if (!v.TryGetValue("orbpivotx", out opx)) opx = 0.5f;
        if (!v.TryGetValue("orbpivoty", out opy)) opy = 0.5f;
        if (!v.TryGetValue("splashpivotx", out spx)) spx = 0.5f;
        if (!v.TryGetValue("splashpivoty", out spy)) spy = 0.05f;

        int main = (int)count;
        int loops = Mathf.Max(0, (int)loopCount);
        Sprite[] asOrb = Slice(png, main, (int)cellW, new Vector2(opx, opy));
        Sprite[] asSplash = Slice(png, main + loops, (int)cellW, new Vector2(spx, spy));
        int n = (int)orbCount;
        if (asOrb == null || asSplash == null || n < 1 || n >= main) return false;

        waterOrb = new Sprite[n];
        System.Array.Copy(asOrb, waterOrb, n);
        waterSplash = new Sprite[main - n];
        System.Array.Copy(asSplash, n, waterSplash, 0, waterSplash.Length);
        waterLoop = new Sprite[loops];
        System.Array.Copy(asSplash, main, waterLoop, 0, loops);
        string pngE = Path.Combine(dir, "enemy_water.png");
        Sprite[] eOrb = Slice(pngE, main, (int)cellW, new Vector2(opx, opy));
        Sprite[] eSplash = Slice(pngE, main + loops, (int)cellW, new Vector2(spx, spy));
        if (eOrb != null && eSplash != null)
        {
            waterOrbE = new Sprite[n];
            System.Array.Copy(eOrb, waterOrbE, n);
            waterSplashE = new Sprite[main - n];
            System.Array.Copy(eSplash, n, waterSplashE, 0, waterSplashE.Length);
            waterLoopE = new Sprite[loops];
            System.Array.Copy(eSplash, main, waterLoopE, 0, loops);
        }
        waterOrbUnits = orbW / FirePpu;
        waterPuddleUnits = puddleW / FirePpu;
        return true;
    }

    IEnumerator RunWater()
    {
        Sprite[] wOrb = dark && waterOrbE != null ? waterOrbE : waterOrb;
        Sprite[] wSplash = dark && waterSplashE != null ? waterSplashE : waterSplash;
        Sprite[] wLoop = dark && waterLoopE != null ? waterLoopE : waterLoop;
        float diameter = data.radius * 2f;
        float duration = Mathf.Max(0.5f, data.healDuration);
        const float tickTime = 0.5f;
        int ticks = Mathf.Max(1, Mathf.RoundToInt(duration / tickTime));
        float perTick = data.amount / ticks;

        float orbScale = diameter * WaterOrbShare / Mathf.Max(0.1f, waterOrbUnits);
        float splashScale = diameter / Mathf.Max(0.1f, waterPuddleUnits);
        float orbEnd = WaterOrbTime * wOrb.Length;
        float total = orbEnd + duration + 0.5f;
        int last = wSplash.Length - 1;

        Sprite[] glowFrames = SpellPreview.Glow(true, mainColor, accentColor);
        SpriteRenderer fill = PixelSprites.Spawn(transform, "Glow", glowFrames[0], new Color(1f, 1f, 1f, 0f), diameter, OrderFill);
        float twinkleTimer = 0f;
        SpriteRenderer fx = PixelSprites.Spawn(transform, "Water", wOrb[0], Color.white, 1f, OrderMain);

        float t = 0f;
        float nextTick = orbEnd;
        float bubbleTimer = 0f;
        int done = 0;
        while (t < total)
        {
            float dt = Time.deltaTime;
            t += dt;

            if (t < orbEnd)
            {
                int f = Mathf.Min(wOrb.Length - 1, Mathf.FloorToInt(t / WaterOrbTime));
                fx.sprite = wOrb[f];
                float bob = Mathf.Sin(t * 9f) * 0.08f;
                fx.transform.position = new Vector3(center.x, center.y + WaterOrbLift + bob, 0f);
                fx.transform.localScale = new Vector3(orbScale, orbScale, 1f);
                fill.sprite = glowFrames[Mathf.FloorToInt(t * 8f) % glowFrames.Length];
                fill.color = new Color(1f, 1f, 1f, 0.9f * (t / orbEnd));
            }
            else
            {
                float s = t - orbEnd;
                int f;
                bool looping = false;
                if (s < 0.2f) f = 0;
                else if (s < 0.45f) f = Mathf.Min(1, last);
                else f = last;
                fx.sprite = looping ? wLoop[Mathf.FloorToInt((s - 0.2f) * WaterLoopFps) % wLoop.Length] : wSplash[f];
                fx.transform.position = new Vector3(center.x, center.y, 0f);
                fx.transform.localScale = new Vector3(splashScale, splashScale, 1f);

                float fade = Mathf.Clamp01((total - t) / 0.45f);
                float shimmer = 0.85f + 0.15f * Mathf.Sin(t * 6f);
                float twinkle = 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(t * 4.5f));
                fx.color = new Color(1f, 1f, 1f, f == last ? fade * twinkle : (looping ? 1f : shimmer));
                fill.sprite = glowFrames[Mathf.FloorToInt(t * 8f) % glowFrames.Length];
                float breath = 0.82f + 0.18f * Mathf.Sin(t * 3f);
                fill.color = new Color(1f, 1f, 1f, breath * fade);

                twinkleTimer -= dt;
                if (twinkleTimer <= 0f && fade > 0.2f && s >= 0.45f)
                {
                    twinkleTimer = 0.11f;
                    Vector2 tp = center + Random.insideUnitCircle * data.radius * 0.8f;
                    Bit tw = AddBit(tp, PixelSprites.Spark(), Random.value < 0.6f ? accentColor : Color.white, Random.Range(0.18f, 0.3f),
                                    new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0.1f, 0.5f)), 0f, Random.Range(1f, 1.6f));
                    tw.blink = Random.Range(5f, 9f);
                }

                bubbleTimer -= dt;
                if (bubbleTimer <= 0f && fade > 0.2f)
                {
                    bubbleTimer = 0.16f;
                    Vector2 p = center + Random.insideUnitCircle * data.radius * 0.85f;
                    bool bubble = Random.value < 0.5f;
                    AddBit(p, bubble ? PixelSprites.Orb() : PixelSprites.Spark(), bubble ? mainColor : accentColor,
                           bubble ? 0.22f : 0.26f, new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.8f, 1.6f)), 0f, 0.9f);
                }

                if (done < ticks && t >= nextTick)
                {
                    HealTick(perTick);
                    done++;
                    nextTick += tickTime;
                }
            }

            UpdateBits(dt);
            yield return null;
        }

        while (bits.Count > 0)
        {
            UpdateBits(Time.deltaTime);
            yield return null;
        }

        Destroy(fx.gameObject);
        Destroy(fill.gameObject);
        Destroy(gameObject);
    }
}
