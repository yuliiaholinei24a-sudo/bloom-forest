using UnityEngine;

public enum CardKind { Unit, Spell }

public abstract class CardData : ScriptableObject
{
    public abstract CardKind Kind { get; }

    [Header("Загальне")]
    public string displayName = "Нова карта";
    [Tooltip("Назва дзеркальної карти Gloom, напр. Fang")]
    public string enemyDisplayName = "";
    [Min(0)] public int cost = 3;
    public Sprite portrait;
}
