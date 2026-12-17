using System.Collections.Generic;
using UnityEngine;

public class AIController : MonoBehaviour
{
    const int HandSize = 4;
    const float MaxSavingTime = 8f;

    [Header("Зв'язки")]
    [SerializeField] UnitSpawner spawner;

    [Header("Колода ворога: війська + закляття = 6 карт")]
    [SerializeField] UnitData[] deck;
    [SerializeField] SpellData[] spells;

    [Header("Енергія ворога (як у гравця)")]
    [SerializeField] float startEnergy = 5f;
    [SerializeField] float maxEnergy = 10f;
    [SerializeField] float regenRate = 0.5f;

    [Header("Поведінка")]
    [SerializeField] float firstPlayDelay = 6f;
    [SerializeField] float minThinkTime = 2f;
    [SerializeField] float maxThinkTime = 5f;
    [SerializeField] float warnTime = 0.9f;
    [SerializeField] int minTargets = 2;
    [SerializeField, Range(0.1f, 1f)] float healBelow = 0.65f;

    [Header("Оцінка ходів (score)")]
    [Tooltip("Наскільки близько ворожі юніти мають підійти до башти, щоб ШІ почав захищатися")]
    [SerializeField] float defendRadius = 6f;
    [SerializeField] float defendWeight = 30f;
    [SerializeField] float weakTowerWeight = 40f;
    [SerializeField] float costWeight = 4f;
    [SerializeField] float spellTargetWeight = 18f;
    [Tooltip("Наскільки сильніша має бути дорога карта, щоб ШІ чекав на неї енергію, а не грав дешеву")]
    [SerializeField] float saveMargin = 8f;
    [SerializeField] float randomness = 6f;

    readonly List<CardData> hand = new List<CardData>();
    readonly Queue<CardData> queue = new Queue<CardData>();

    float energy;
    float wastedEnergy;
    float timer;
    float savingTime;
    UnitData pendingCard;
    int pendingLane;
    float pendingTimer;
    GameManager game;

    public int EnergyInt { get { return Mathf.FloorToInt(energy); } }
    public float WastedEnergy { get { return wastedEnergy; } }
    public CardData NextCard { get { return queue.Count > 0 ? queue.Peek() : null; } }
    public int SpellsCast { get; private set; }

    struct Move
    {
        public int slot;
        public int lane;
        public Vector2 point;
        public float score;
    }

    void Start()
    {
        game = FindAnyObjectByType<GameManager>();

        if (spawner == null || deck == null || deck.Length == 0)
        {
            Debug.LogError("AIController: заповни Spawner і Deck в Inspector");
            enabled = false;
            return;
        }

        BuildDeck();
        energy = startEnergy;
        timer = firstPlayDelay;
    }

    void BuildDeck()
    {
        List<CardData> all = new List<CardData>();
        foreach (UnitData u in deck) if (u != null) all.Add(u);
        if (spells != null) foreach (SpellData s in spells) if (s != null) all.Add(s);

        for (int i = all.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            CardData tmp = all[i]; all[i] = all[j]; all[j] = tmp;
        }

        for (int i = 0; i < all.Count; i++)
        {
            if (i < HandSize) hand.Add(all[i]);
            else queue.Enqueue(all[i]);
        }
    }

    void Update()
    {
        float speed = game != null ? game.EnergyMultiplier : 1f;
        float total = energy + regenRate * speed * Time.deltaTime;
        if (total > maxEnergy)
        {
            wastedEnergy += total - maxEnergy;
            total = maxEnergy;
        }
        energy = total;
        timer -= Time.deltaTime;

        if (pendingCard != null)
        {
            pendingTimer -= Time.deltaTime;
            if (pendingTimer <= 0f) FinishPlay();
            return;
        }

        if (timer > 0f) return;
        Think();
    }

    void Think()
    {
        Move bestAffordable = new Move { slot = -1, score = float.MinValue };
        Move bestAny = bestAffordable;
        int energyNow = Mathf.FloorToInt(energy);

        for (int slot = 0; slot < hand.Count; slot++)
        {
            CardData card = hand[slot];
            if (card == null) continue;

            if (card is SpellData spell)
            {
                Vector2 point;
                int targets = FindSpellTarget(spell, out point);
                if (targets < Mathf.Max(1, minTargets)) continue;
                float score = targets * spellTargetWeight + spell.cost * costWeight + Random.Range(0f, randomness);
                Consider(new Move { slot = slot, lane = -1, point = point, score = score }, card.cost <= energyNow,
                    ref bestAffordable, ref bestAny);
            }
            else if (card is UnitData)
            {
                for (int lane = 0; lane < spawner.LaneCount; lane++)
                {
                    float score = ScoreMove(card, lane);
                    Consider(new Move { slot = slot, lane = lane, score = score }, card.cost <= energyNow,
                        ref bestAffordable, ref bestAny);
                }
            }
        }

        bool saving = bestAny.slot >= 0 && bestAny.slot != bestAffordable.slot &&
                      bestAny.score > bestAffordable.score + saveMargin && savingTime < MaxSavingTime;
        if (saving || bestAffordable.slot < 0)
        {
            timer = 0.3f;
            savingTime += 0.3f;
            return;
        }

        savingTime = 0f;
        Play(bestAffordable);
    }

    static void Consider(Move move, bool affordable, ref Move bestAffordable, ref Move bestAny)
    {
        if (move.score > bestAny.score) bestAny = move;
        if (affordable && move.score > bestAffordable.score) bestAffordable = move;
    }

    float ScoreMove(CardData card, int lane)
    {
        float score = card.cost * costWeight + Random.Range(0f, randomness);

        Tower ownTower = spawner.GetLaneTower(lane, Team.Enemy);
        if (ownTower != null && !ownTower.IsDead)
            score += ThreatNear(ownTower.Position, lane) * defendWeight;

        Tower playerTower = spawner.GetLaneTower(lane, Team.Player);
        if (playerTower != null)
        {
            float hpLeft = playerTower.IsDead ? 0f : playerTower.Health.Fraction;
            score += (1f - hpLeft) * weakTowerWeight;
        }

        return score;
    }

    int ThreatNear(Vector2 towerPos, int lane)
    {
        int count = 0;
        IReadOnlyList<ITargetable> all = UnitRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            Unit unit = all[i] as Unit;
            if (unit == null || unit.IsDead || unit.Team != Team.Player || unit.Lane != lane) continue;
            if (Vector2.Distance(unit.Position, towerPos) <= defendRadius) count++;
        }
        return count;
    }

    void Play(Move move)
    {
        CardData card = hand[move.slot];
        energy -= card.cost;
        CycleCard(move.slot);
        timer = Random.Range(minThinkTime, maxThinkTime);

        if (card is SpellData spell)
        {
            SoundFx.PlaySpell(spell, 0.8f);
            SpellInstance.Cast(spell, Team.Enemy, move.point);
            SpellsCast++;
            return;
        }

        pendingCard = (UnitData)card;
        pendingLane = move.lane;
        pendingTimer = Mathf.Max(0f, warnTime);
        if (pendingTimer > 0f) LaneGuide.Telegraph(pendingLane, pendingTimer);
        else FinishPlay();
    }

    void CycleCard(int slot)
    {
        if (queue.Count == 0) return;
        queue.Enqueue(hand[slot]);
        hand[slot] = queue.Dequeue();
    }

    void FinishPlay()
    {
        UnitData card = pendingCard;
        pendingCard = null;
        spawner.SpawnAtLaneStart(card, Team.Enemy, pendingLane);
    }

    int FindSpellTarget(SpellData spell, out Vector2 point)
    {
        point = Vector2.zero;
        bool heal = spell.effect == SpellEffect.Heal;
        Team side = heal ? Team.Enemy : Team.Player;

        IReadOnlyList<ITargetable> all = UnitRegistry.All;
        int bestCount = 0;

        for (int i = 0; i < all.Count; i++)
        {
            Unit center = all[i] as Unit;
            if (!IsSpellTarget(center, side, heal)) continue;

            int count = 0;
            for (int j = 0; j < all.Count; j++)
            {
                Unit other = all[j] as Unit;
                if (IsSpellTarget(other, side, heal) &&
                    UnitRegistry.EdgeDistance(center.Position, other) <= spell.radius) count++;
            }

            if (count > bestCount)
            {
                bestCount = count;
                point = center.Position;
            }
        }

        return bestCount;
    }

    bool IsSpellTarget(Unit unit, Team side, bool heal)
    {
        if (unit == null || unit.IsDead || unit.Team != side) return false;
        return !heal || unit.Health.Fraction < healBelow;
    }
}
