using UnityEngine;

public class UnitAnimator : MonoBehaviour
{
    const float HoverAmp = 0.035f;
    const float HoverHz = 0.55f;
    const float StepAmp = 0.025f;
    const float BreathAmp = 0.022f;
    const float LeanDeg = 7f;
    const float WindupAmp = 0.035f;
    const float LungeAmp = 0.10f;
    const float RecoilAmp = 0.045f;
    const float AttackRecover = 0.25f;
    const float AttackPose = 0.15f;
    const float AppearTime = 0.4f;
    const float DeathTime = 1.0f;
    const float HitFlashTime = 0.12f;
    const float HealFlashTime = 0.3f;

    static readonly Color HitTint = new Color(1f, 0.45f, 0.45f, 1f);
    static readonly Color HealTint = new Color(0.6f, 1f, 0.7f, 1f);

    Unit unit;
    UnitData data;
    Health health;
    Transform visual;
    SpriteRenderer sr;
    Color baseColor;
    FrameSet frames;
    float frameClock;

    float spriteH;
    float bottom;
    float phase;
    float age;
    float moveBlend;
    float lean;

    float attackT = -1f;
    float hitTime;
    bool released;
    bool ranged;

    float flashT;
    float flashLen = HitFlashTime;
    Color flashColor;

    bool dying;
    float deathT;

    public SpriteRenderer Init(Unit owner, SpriteRenderer original, UnitData unitData)
    {
        unit = owner;
        data = unitData;

        if (original == null || original.sprite == null || data.animationStrength <= 0f)
        {
            enabled = false;
            return original;
        }

        GameObject go = new GameObject("Visual");
        visual = go.transform;
        visual.SetParent(transform, false);

        sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = original.sprite;
        sr.color = original.color;
        sr.flipX = original.flipX;
        sr.flipY = original.flipY;
        sr.sharedMaterial = original.sharedMaterial;
        sr.sortingLayerID = original.sortingLayerID;
        sr.sortingOrder = original.sortingOrder;
        sr.maskInteraction = original.maskInteraction;
        original.enabled = false;

        if (!string.IsNullOrEmpty(data.framesFolder))
        {
            float scale = Mathf.Max(0.01f, data.framesScale);
            float height = original.sprite.bounds.size.y * scale;
            float ppu = 0f;
            if (data.framesPixelsPerUnit > 0f)
                ppu = data.framesPixelsPerUnit * Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y)) / scale;
            FrameSet set = FrameLibrary.Get(data.framesFolder, height, ppu);
            if (set.HasAny)
            {
                frames = set;
                sr.sprite = set.First;
            }
        }

        baseColor = sr.color;
        Bounds bounds = sr.sprite.bounds;
        spriteH = bounds.size.y;
        bottom = bounds.min.y;
        phase = Random.Range(0f, 6.28f);

        health = owner.Health;
        health.Damaged += OnDamaged;
        health.Healed += OnHealed;

        UnitShadow.Attach(transform, sr, data.isFlying);
        return sr;
    }

    void OnDestroy()
    {
        if (health == null) return;
        health.Damaged -= OnDamaged;
        health.Healed -= OnHealed;
    }

    public void PlayAttack()
    {
        if (sr == null) return;
        attackT = 0f;
        released = false;
        hitTime = Mathf.Max(0.05f, data.hitDelay);
        ranged = data.attackRange >= 2.5f;
    }

    void OnDamaged(float amount)
    {
        flashColor = HitTint;
        flashLen = HitFlashTime;
        flashT = flashLen;
    }

    void OnHealed(float amount)
    {
        if (flashT > 0f) return;
        flashColor = HealTint;
        flashLen = HealFlashTime;
        flashT = flashLen;
    }

    void Update()
    {
        if (sr == null) return;

        float dt = Time.deltaTime;
        age += dt;

        if (unit.IsDead)
        {
            UpdateDeath(dt);
            return;
        }

        float f = unit.Facing;
        float time = Time.time + phase;
        float flying = data.isFlying ? 1f : 0f;

        Color color = baseColor;
        float flashK = 0f;
        if (flashT > 0f)
        {
            flashT -= dt;
            flashK = Mathf.Clamp01(flashT / flashLen);
            color = Color.Lerp(baseColor, flashColor, flashK);
        }
        color.a = baseColor.a * Mathf.Clamp01(age / 0.15f);
        sr.color = color;

        bool moving = unit.State == UnitState.Moving || unit.State == UnitState.Chasing;
        moveBlend = Mathf.MoveTowards(moveBlend, moving ? 1f : 0f, dt * 5f);
        float idle = 1f - moveBlend;

        if (frames != null) UpdateFrame(moving, dt);
        float hopK = (frames != null && frames.move.Length > 0) ? 0f : 1f;

        float breath = Mathf.Sin(time * Mathf.PI * 2f * HoverHz);
        float offY = idle * flying * HoverAmp * breath;
        float dSy = idle * BreathAmp * breath;
        float dSx = -idle * BreathAmp * 0.5f * breath;
        float sway = idle * 1.4f * Mathf.Sin(time * Mathf.PI * 2f * 0.37f);

        float leanTarget = 0f;
        if (moveBlend > 0.001f)
        {
            if (flying > 0f)
            {
                offY += moveBlend * HoverAmp * 1.3f * Mathf.Sin(time * Mathf.PI * 2f * HoverHz * 1.8f);
                leanTarget = LeanDeg;
            }
            else
            {
                float stepRate = 0.8f + 0.35f * data.moveSpeed;
                float stride = Mathf.Sin(time * Mathf.PI * stepRate);
                float hop = Mathf.Abs(stride);
                offY += moveBlend * StepAmp * hop * hopK;
                dSy += moveBlend * 0.03f * (hop - 0.5f);
                dSx -= moveBlend * 0.015f * (hop - 0.5f);
                sway += moveBlend * 2.5f * stride;
                leanTarget = LeanDeg * 0.45f;
            }
        }
        lean = Mathf.Lerp(lean, leanTarget, 1f - Mathf.Exp(-8f * dt));

        float forward = 0f;
        float attackLean = 0f;
        if (attackT >= 0f)
        {
            attackT += dt;
            float windup = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(attackT / hitTime));
            float afterHit = attackT - hitTime;
            float release = Mathf.Clamp01(afterHit / 0.08f);
            float pull = windup * (1f - release);
            float punch = afterHit > 0f ? Mathf.Sin(Mathf.Clamp01(afterHit / AttackRecover) * Mathf.PI) : 0f;

            forward = -WindupAmp * pull + (ranged ? -RecoilAmp : LungeAmp) * punch;
            attackLean = -4f * pull + (ranged ? 6f : 9f) * punch;
            dSx += 0.06f * punch;
            dSy -= 0.04f * punch;

            if (!released && attackT >= hitTime)
            {
                released = true;
                CastFlash();
            }
            if (afterHit >= AttackRecover) attackT = -1f;
        }

        float shake = flashColor == HitTint ? flashK * 0.02f * Mathf.Sin(age * 90f) : 0f;

        float k = data.animationStrength;
        float pop = Pop(age / AppearTime);
        float shapeK = frames != null ? 0f : 1f;
        float scaleX = (1f + dSx * k * shapeK) * pop;
        float scaleY = (1f + dSy * k * shapeK) * pop;
        float angle = ((-lean - attackLean) * f + sway) * shapeK;

        float x = (forward * f + shake) * k * spriteH;
        float y = offY * k * spriteH + bottom * (1f - scaleY);

        visual.localPosition = new Vector3(x, y, 0f);
        visual.localScale = new Vector3(scaleX, scaleY, 1f);
        visual.localRotation = Quaternion.Euler(0f, 0f, angle * k);
    }

    void UpdateFrame(bool moving, float dt)
    {
        Sprite next = null;
        bool hurt = flashT > 0f && flashColor == HitTint;
        float poseStart = hitTime - AttackPose;

        if (hurt && frames.hit.Length > 0)
        {
            next = frames.hit[0];
        }
        else if (attackT >= 0f && frames.attack.Length > 0 && attackT >= poseStart)
        {
            int last = frames.attack.Length - 1;
            int index = last;
            if (last > 0 && attackT < hitTime)
            {
                float windup = Mathf.Clamp01((attackT - poseStart) / AttackPose);
                index = Mathf.Min(last - 1, (int)(windup * last));
            }
            next = frames.attack[index];
        }
        else
        {
            bool walk = moving && frames.move.Length > 0;
            Sprite[] loop = walk ? frames.move : frames.idle;
            if (loop.Length == 0) loop = frames.move.Length > 0 ? frames.move : frames.attack;
            if (loop.Length > 0)
            {
                float fps = data.framesPerSecond;
                if (!walk && loop == frames.idle && data.idleFramesPerSecond > 0f) fps = data.idleFramesPerSecond;
                frameClock += dt * Mathf.Max(0.1f, fps);
                next = loop[(int)frameClock % loop.Length];
            }
        }

        if (next != null && sr.sprite != next) sr.sprite = next;
    }

    void UpdateDeath(float dt)
    {
        if (!dying)
        {
            dying = true;
            deathT = 0f;
            ForestFx.Kind fk = ForestFx.KindFor(data);
            if (fk != ForestFx.Kind.None) ForestFx.Hit(fk, visual.position, 10);
            else
            {
                Color burst = data.shootsBolt ? data.boltColor : new Color(1f, 0.95f, 0.8f);
                PixelFx.Burst(visual.position, burst, 10, 3.5f, 0.16f, 0.5f);
            }
        }

        deathT += dt;
        float t = Mathf.Clamp01(deathT / DeathTime);
        float f = unit.Facing;

        bool drawnDeath = frames != null && frames.death.Length > 0;
        if (drawnDeath)
        {
            int last = frames.death.Length - 1;
            sr.sprite = frames.death[Mathf.Min(last, (int)(t * frames.death.Length))];
        }

        float scaleX;
        float scaleY;
        float y;
        float angle;

        if (drawnDeath)
        {
            y = 0f;
            angle = 0f;
            scaleX = 1f;
            scaleY = 1f;
        }
        else if (data.isFlying)
        {
            y = -0.9f * t * t * spriteH;
            angle = -f * 160f * Mathf.SmoothStep(0f, 1f, t);
            scaleX = 1f - 0.2f * t;
            scaleY = scaleX;
        }
        else
        {
            scaleY = Mathf.Lerp(1f, 0.12f, Mathf.SmoothStep(0f, 1f, t));
            scaleX = Mathf.Lerp(1f, 1.2f, t);
            y = bottom * (1f - scaleY);
            angle = 0f;
        }

        visual.localPosition = new Vector3(0f, y, 0f);
        visual.localScale = new Vector3(scaleX, scaleY, 1f);
        visual.localRotation = Quaternion.Euler(0f, 0f, angle);

        Color c = baseColor;
        c.a = baseColor.a * (1f - Mathf.SmoothStep(0.4f, 1f, t));
        sr.color = c;
    }

    void CastFlash()
    {
        float f = unit.Facing;
        ForestFx.Kind fk = ForestFx.KindFor(data);
        if (fk != ForestFx.Kind.None)
        {
            if (data.shootsBolt) ForestFx.Cast(fk, unit.Position + new Vector2(f * 0.4f, data.boltHeight));
            else ForestFx.Hit(fk, unit.Position + new Vector2(f * 0.6f, 0.4f), 6);
        }
        else if (data.shootsBolt)
        {
            Vector2 hand = unit.Position + new Vector2(f * 0.4f, data.boltHeight);
            PixelFx.Burst(hand, data.boltColor, 7, 3f, 0.13f, 0.3f);
            PixelFx.Puff(hand, Color.white, 0.4f, 0.14f);
        }
        else
        {
            Vector2 front = unit.Position + new Vector2(f * 0.6f, 0.4f);
            PixelFx.Burst(front, Color.white, 4, 2.5f, 0.12f, 0.2f);
        }
    }

    static float Pop(float x)
    {
        x = Mathf.Clamp01(x);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float t = x - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }
}
