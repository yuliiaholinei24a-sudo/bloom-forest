using System;
using UnityEngine;

[Flags]
public enum TargetMask
{
    None = 0,
    GroundUnit = 1,
    AirUnit = 2,
    Building = 4
}

public enum Team
{
    Player = 0,
    Enemy = 1
}

public static class TeamExtensions
{
    public static Team Opponent(this Team team)
    {
        return team == Team.Player ? Team.Enemy : Team.Player;
    }

    public static float Direction(this Team team)
    {
        return team == Team.Player ? 1f : -1f;
    }
}

public interface ITargetable
{
    TargetMask Kind { get; }
    Team Team { get; }
    Vector2 Position { get; }
    float Radius { get; }
    float CurrentHp { get; }
    bool IsDead { get; }
    void TakeDamage(float amount);
}
