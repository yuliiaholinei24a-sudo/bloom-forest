using System.Collections.Generic;
using UnityEngine;

public static class UnitRegistry
{
    static readonly List<ITargetable> all = new List<ITargetable>();

    public static IReadOnlyList<ITargetable> All { get { return all; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        all.Clear();
    }

    public static void Clear()
    {
        all.Clear();
    }

    public static void Register(ITargetable t)
    {
        if (!all.Contains(t)) all.Add(t);
    }

    public static void Unregister(ITargetable t)
    {
        all.Remove(t);
    }

    public static float EdgeDistance(Vector2 from, ITargetable t)
    {
        return Mathf.Max(0f, Vector2.Distance(from, t.Position) - t.Radius);
    }

    public static ITargetable FindNearest(Vector2 from, Team attacker, TargetMask mask, float radius,
                                          System.Func<ITargetable, bool> accept = null)
    {
        ITargetable best = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < all.Count; i++)
        {
            ITargetable t = all[i];
            if (t == null || t.IsDead || t.Team == attacker) continue;
            if ((mask & t.Kind) == 0) continue;
            if (accept != null && !accept(t)) continue;

            float d = EdgeDistance(from, t);
            if (d > radius) continue;

            bool closer = d < bestDist - 0.01f;
            bool tie = best != null && Mathf.Abs(d - bestDist) <= 0.01f && t.CurrentHp < best.CurrentHp;
            if (closer || tie)
            {
                best = t;
                bestDist = d;
            }
        }
        return best;
    }
}
