using UnityEngine;

public class UnitCombat : MonoBehaviour
{
    const float ScanInterval = 0.2f;
    const float SwitchMargin = 0.5f;
    const float LeashMultiplier = 1.5f;
    const float HitTolerance = 0.3f;

    Unit owner;
    UnitData data;
    Team team;

    float scanTimer;
    float attackCooldown;
    bool hitPending;
    float hitTimer;
    ITargetable hitTarget;
    System.Func<ITargetable, bool> laneFilter;

    public ITargetable Target { get; private set; }

    public void Init(Unit owner, UnitData data, Team team)
    {
        this.owner = owner;
        this.data = data;
        this.team = team;
        laneFilter = SameLane;

        Target = null;
        attackCooldown = 0f;
        hitPending = false;
        hitTarget = null;
        scanTimer = Random.Range(0f, ScanInterval);
    }

    public bool TargetInRange
    {
        get
        {
            return Target != null &&
                   UnitRegistry.EdgeDistance(owner.Position, Target) <= data.attackRange;
        }
    }

    public void Tick(float dt)
    {
        attackCooldown = Mathf.Max(0f, attackCooldown - dt);

        if (!hitPending) return;
        hitTimer -= dt;
        if (hitTimer <= 0f)
        {
            hitPending = false;
            ApplyHit();
        }
    }

    public void UpdateTarget(float dt)
    {
        if (Target != null && !StillValid(Target))
        {
            Target = null;
            scanTimer = 0f;
        }

        scanTimer -= dt;
        if (scanTimer > 0f) return;
        scanTimer = ScanInterval;

        Vector2 pos = owner.Position;
        ITargetable candidate = UnitRegistry.FindNearest(pos, team, data.canTarget, data.detectionRadius, laneFilter);

        if (Target == null)
        {
            Target = candidate;
            return;
        }
        if (candidate == null || candidate == Target) return;

        float current = UnitRegistry.EdgeDistance(pos, Target);
        float fresh = UnitRegistry.EdgeDistance(pos, candidate);
        if (fresh < current - SwitchMargin) Target = candidate;
    }

    bool SameLane(ITargetable t)
    {
        if (data.isFlying) return true;
        Unit other = t as Unit;
        return other == null || other.Lane == owner.Lane;
    }

    bool StillValid(ITargetable t)
    {
        if (t.IsDead) return false;
        return UnitRegistry.EdgeDistance(owner.Position, t) <= data.detectionRadius * LeashMultiplier;
    }

    public void TryStartAttack()
    {
        if (hitPending || attackCooldown > 0f || Target == null) return;

        hitPending = true;
        hitTarget = Target;
        hitTimer = data.hitDelay;
        attackCooldown = data.attackInterval;
        owner.OnAttackStarted();
    }

    void ApplyHit()
    {
        ITargetable t = hitTarget;
        hitTarget = null;

        if (owner.IsDead || t == null || t.IsDead) return;
        if (UnitRegistry.EdgeDistance(owner.Position, t) > data.attackRange + HitTolerance) return;

        if (data.projectilePrefab != null)
        {
            Projectile p = Instantiate(data.projectilePrefab, owner.Position, Quaternion.identity);
            p.Init(t, data.damage, data.projectileSpeed);
        }
        else if (data.shootsBolt)
        {
            Projectile.Launch(owner.Position, t, data.damage, data.projectileSpeed,
                              data.boltColor, data.boltSize, data.boltHeight, ForestFx.KindFor(data));
        }
        else
        {
            t.TakeDamage(data.damage);
        }
    }
}
