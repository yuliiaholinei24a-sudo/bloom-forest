using UnityEngine;

public class UnitMovement : MonoBehaviour
{
    Vector2[] path = new Vector2[0];
    Vector2 finalPoint;
    int index;
    float direction = 1f;
    float baseSpeed;

    Tower laneTower;
    bool hasLaneTower;

    public void SetLaneTower(Tower tower)
    {
        laneTower = tower;
        hasLaneTower = tower != null;
    }

    float slowMultiplier = 1f;
    float slowTimer;

    public float Speed
    {
        get { return baseSpeed * (slowTimer > 0f ? slowMultiplier : 1f); }
    }

    public void Init(Team team, float speed, Vector2[] path, Vector2 finalPoint)
    {
        this.direction = team.Direction();
        this.baseSpeed = speed;
        this.path = path != null ? path : new Vector2[0];
        this.finalPoint = finalPoint;
        this.index = 0;
        this.slowTimer = 0f;
    }

    public void ApplySlow(float multiplier, float duration)
    {
        slowMultiplier = multiplier;
        slowTimer = duration;
    }

    void Update()
    {
        if (slowTimer > 0f) slowTimer -= Time.deltaTime;
    }

    public void MoveAlongPath(float dt)
    {
        if (index == path.Length - 1 && hasLaneTower && (laneTower == null || laneTower.IsDead)) index = path.Length;

        bool onPath = index < path.Length;
        Vector2 goal = onPath ? path[index] : finalPoint;

        MoveToward(goal, dt);

        if (onPath && Vector2.Distance(transform.position, goal) < 0.15f) index++;
    }

    public void MoveToward(Vector2 point, float dt)
    {
        transform.position = Vector2.MoveTowards(transform.position, point, Speed * dt);
    }

    public void RejoinPath()
    {
        float x = transform.position.x;
        for (int i = index; i < path.Length; i++)
        {
            if ((path[i].x - x) * direction >= 0f)
            {
                index = i;
                return;
            }
        }
        index = path.Length;
    }
}
