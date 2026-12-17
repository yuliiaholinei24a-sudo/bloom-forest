using UnityEngine;

public enum UnitState { Spawning, Moving, Chasing, Attacking, Dead }

[RequireComponent(typeof(Health), typeof(UnitMovement), typeof(UnitCombat))]
public class Unit : MonoBehaviour, ITargetable
{
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Animator animator;
    [SerializeField] float spawnDelay = 0.5f;
    [SerializeField] float corpseTime = 1.2f;

    Health health;
    UnitMovement movement;
    UnitCombat combat;
    UnitAnimator visual;
    float spawnTimer;
    float facing = 1f;

    public UnitData Data { get; private set; }
    public UnitState State { get; private set; }
    public int Lane { get; private set; }
    public int Serial { get; private set; }

    static int serialCounter;

    public Team Team { get; private set; }
    public TargetMask Kind
    {
        get { return Data != null && Data.isFlying ? TargetMask.AirUnit : TargetMask.GroundUnit; }
    }
    public Vector2 Position { get { return transform.position; } }
    public float Radius { get { return Data != null ? Data.bodyRadius : 0.4f; } }
    public float CurrentHp { get { return health.CurrentHp; } }
    public bool IsDead { get { return State == UnitState.Dead; } }

    public void TakeDamage(float amount) { health.TakeDamage(amount); }
    public void Heal(float amount) { health.Heal(amount); }
    public void ApplySlow(float multiplier, float duration) { movement.ApplySlow(multiplier, duration); }
    public Health Health { get { return health; } }
    public float Facing { get { return facing; } }

    void Awake()
    {
        health = GetComponent<Health>();
        movement = GetComponent<UnitMovement>();
        combat = GetComponent<UnitCombat>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    public void Setup(UnitData data, Team team, Vector2[] path, Vector2 finalPoint, int lane)
    {
        Data = data;
        Team = team;
        Lane = lane;
        Serial = serialCounter++;
        facing = team.Direction();

        health.Init(data.maxHp);
        health.Died += OnDied;
        movement.Init(team, data.moveSpeed, path, finalPoint);
        combat.Init(this, data, team);

        State = UnitState.Spawning;
        spawnTimer = spawnDelay;

        if (animator == null)
        {
            visual = gameObject.AddComponent<UnitAnimator>();
            spriteRenderer = visual.Init(this, spriteRenderer, data);
        }

        ApplyFacing();
    }

    void Update()
    {
        if (Data == null) return;
        float dt = Time.deltaTime;

        switch (State)
        {
            case UnitState.Spawning:
                spawnTimer -= dt;
                if (spawnTimer <= 0f)
                {
                    UnitRegistry.Register(this);
                    State = UnitState.Moving;
                }
                break;

            case UnitState.Dead:
                break;

            default:
                Think(dt);
                break;
        }
    }

    void Think(float dt)
    {
        combat.Tick(dt);
        combat.UpdateTarget(dt);

        ITargetable target = combat.Target;

        if (target == null)
        {
            if (State != UnitState.Moving)
            {
                State = UnitState.Moving;
                movement.RejoinPath();
            }
            facing = Team.Direction();
            movement.MoveAlongPath(dt);
        }
        else if (!combat.TargetInRange)
        {
            State = UnitState.Chasing;
            FaceTowards(target.Position);
            movement.MoveToward(target.Position, dt);
        }
        else
        {
            State = UnitState.Attacking;
            FaceTowards(target.Position);
            combat.TryStartAttack();
        }

        if (State == UnitState.Moving || State == UnitState.Chasing) Separation.Apply(this, dt, target);

        ApplyFacing();
        if (animator != null) animator.SetBool("Walking", State == UnitState.Moving || State == UnitState.Chasing);
    }

    void LateUpdate()
    {
        if (spriteRenderer != null) spriteRenderer.sortingOrder = 500 + Mathf.RoundToInt(-transform.position.y * 10f);
    }

    public void Nudge(Vector2 delta)
    {
        transform.position += new Vector3(delta.x, delta.y, 0f);
    }

    public void OnAttackStarted()
    {
        if (animator != null) animator.SetTrigger("Attack");
        if (visual != null) visual.PlayAttack();
        if (Data.attackSfx != null) AudioSource.PlayClipAtPoint(Data.attackSfx, transform.position);
    }

    void FaceTowards(Vector2 point)
    {
        float dx = point.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f) facing = Mathf.Sign(dx);
    }

    void ApplyFacing()
    {
        if (spriteRenderer != null) spriteRenderer.flipX = facing < 0f;
    }

    void OnDied()
    {
        State = UnitState.Dead;
        UnitRegistry.Unregister(this);
        if (animator != null) animator.SetTrigger("Die");

        foreach (Collider2D c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
        Destroy(gameObject, corpseTime);
    }

    void OnDestroy()
    {
        UnitRegistry.Unregister(this);
    }
}
