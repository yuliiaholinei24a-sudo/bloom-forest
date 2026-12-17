using UnityEngine;

public class Projectile : MonoBehaviour
{
    ITargetable target;
    float damage;
    float speed = 9f;

    bool procedural;
    Color color;
    float size;
    float aimHeight;
    float trailTimer;
    ForestFx.Kind kind;

    public void Init(ITargetable target, float damage, float speed)
    {
        this.target = target;
        this.damage = damage;
        this.speed = speed;
    }

    public static Projectile Launch(Vector2 from, ITargetable target, float damage, float speed,
                                    Color color, float size, float height)
    {
        return Launch(from, target, damage, speed, color, size, height, ForestFx.Kind.None);
    }

    public static Projectile Launch(Vector2 from, ITargetable target, float damage, float speed,
                                    Color color, float size, float height, ForestFx.Kind kind)
    {
        GameObject go = new GameObject("Bolt");
        go.transform.position = new Vector3(from.x, from.y + height, 0f);

        if (!ForestFx.DressShot(go.transform, kind))
        {
            kind = ForestFx.Kind.None;
            PixelSprites.Spawn(go.transform, "Orb", PixelSprites.Orb(), color, size, 800);
            PixelSprites.Spawn(go.transform, "Core", PixelSprites.Orb(), Color.white, size * 0.5f, 801);
        }

        Projectile p = go.AddComponent<Projectile>();
        p.Init(target, damage, speed);
        p.procedural = true;
        p.color = color;
        p.size = size;
        p.aimHeight = height;
        p.kind = kind;
        SoundFx.PlayVaried(SoundId.Shoot, 0.8f, 0.1f);
        return p;
    }

    void Update()
    {
        if (target == null || target.IsDead)
        {
            if (kind != ForestFx.Kind.None) ForestFx.Hit(kind, transform.position, 3);
            else if (procedural) PixelFx.Burst(transform.position, color, 4, 2f, size * 0.4f, 0.25f);
            Destroy(gameObject);
            return;
        }

        Vector2 pos = transform.position;
        Vector2 aim = target.Position + Vector2.up * aimHeight;
        Vector2 toTarget = aim - pos;
        float step = speed * Time.deltaTime;

        if (toTarget.magnitude <= step + target.Radius * 0.5f)
        {
            target.TakeDamage(damage);
            if (kind != ForestFx.Kind.None) ForestFx.Hit(kind, pos, 8);
            else if (procedural) PixelFx.Burst(pos, color, 9, 3.5f, size * 0.45f, 0.4f);
            Destroy(gameObject);
            return;
        }

        if (procedural)
        {
            trailTimer -= Time.deltaTime;
            if (trailTimer <= 0f)
            {
                if (kind != ForestFx.Kind.None)
                {
                    trailTimer = 0.07f;
                    ForestFx.Trail(kind, pos);
                }
                else
                {
                    trailTimer = 0.03f;
                    PixelFx.Puff(pos, color, size * 0.7f, 0.25f);
                }
            }
        }

        transform.position = pos + toTarget.normalized * step;
        if (kind == ForestFx.Kind.None) transform.right = toTarget;
    }
}
