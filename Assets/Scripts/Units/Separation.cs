using System.Collections.Generic;
using UnityEngine;

public static class Separation
{
    const float Closeness = 0.85f;
    const float MaxPushSpeed = 2.5f;

    public static void Apply(Unit self, float dt, ITargetable ignore)
    {
        IReadOnlyList<ITargetable> all = UnitRegistry.All;
        Vector2 myPos = self.Position;
        bool flying = self.Data.isFlying;
        Vector2 push = Vector2.zero;

        for (int i = 0; i < all.Count; i++)
        {
            Unit other = all[i] as Unit;
            if (other == null || other == self || other.IsDead) continue;
            ITargetable asTarget = other;
            if (asTarget == ignore) continue;
            if (other.Data.isFlying != flying) continue;

            Vector2 away = myPos - other.Position;
            float minDistance = (self.Radius + other.Radius) * Closeness;
            float distance = away.magnitude;
            if (distance >= minDistance) continue;

            Vector2 direction;
            if (distance > 0.001f) direction = away / distance;
            else direction = self.Serial < other.Serial ? Vector2.up : Vector2.down;

            float share = 1f;
            if (other.State == UnitState.Moving || other.State == UnitState.Chasing)
            {
                float mine = Mass(self);
                float theirs = Mass(other);
                share = theirs / (mine + theirs);
            }

            push += direction * ((minDistance - distance) * share);
        }

        float length = push.magnitude;
        if (length < 0.0001f) return;

        float limit = MaxPushSpeed * dt;
        if (length > limit) push *= limit / length;
        self.Nudge(push);
    }

    static float Mass(Unit unit)
    {
        return Mathf.Sqrt(Mathf.Max(1f, unit.Data.maxHp));
    }
}
