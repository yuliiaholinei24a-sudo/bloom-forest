using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float MaxHp { get; private set; }
    public float CurrentHp { get; private set; }
    public bool IsDead { get; private set; }
    public float Fraction { get { return MaxHp > 0f ? CurrentHp / MaxHp : 0f; } }

    public event Action<float, float> Changed;
    public event Action<float> Damaged;
    public event Action<float> Healed;
    public event Action Died;

    public void Init(float maxHp)
    {
        MaxHp = maxHp;
        CurrentHp = maxHp;
        IsDead = false;
        if (Changed != null) Changed(CurrentHp, MaxHp);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;

        CurrentHp = Mathf.Max(0f, CurrentHp - amount);
        if (CurrentHp <= 0f) IsDead = true;

        if (Damaged != null) Damaged(amount);
        if (Changed != null) Changed(CurrentHp, MaxHp);
        if (IsDead && Died != null) Died();
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        float before = CurrentHp;
        CurrentHp = Mathf.Min(MaxHp, CurrentHp + amount);
        float healed = CurrentHp - before;
        if (healed <= 0f) return;

        if (Healed != null) Healed(healed);
        if (Changed != null) Changed(CurrentHp, MaxHp);
    }
}
