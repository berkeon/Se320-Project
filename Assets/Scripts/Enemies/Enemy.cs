using System;
using UnityEngine;

// Shared code for every enemy type: walking along the path, health and dying.
// The enemy types only differ in the numbers below, which are set per prefab in the Inspector.
public abstract class Enemy : MonoBehaviour
{
    // Other systems listen to these, so the enemy doesn't need to know about money or the base.
    public static event Action<Enemy> Died;          // killed by a tower
    public static event Action<Enemy> ReachedBase;   // walked all the way to the end of the path
    // An enemy that spawns other enemies (SplitterEnemy) announces them here (parent, child),
    // so the wave manager can count the children as part of the same wave.
    public static event Action<Enemy, Enemy> ChildSpawned;
    // Every time an enemy takes damage (enemy, damage that really went off its health). The health bars use it.
    public static event Action<Enemy, int> Damaged;

    [Header("Stats (set per prefab)")]
    [SerializeField] protected float speed = 2.5f;
    [SerializeField] protected int maxHealth = 6;
    [SerializeField] protected int reward = 10;      // money the player gets for a kill
    [SerializeField] protected int baseDamage = 1;   // base health lost when this enemy gets through
    [Tooltip("0 = slows work fully, 1 = immune to slows.")]
    [SerializeField, Range(0f, 1f)] protected float slowResistance = 0f;

    [Header("Movement")]
    [SerializeField] float turnSpeed = 10f;

    int health;
    float healthMultiplier = 1f;
    bool isDead;
    float speedMultiplier = 1f;   // below 1 while slowed
    float slowTimer;
    EnemyPath path;
    int waypointIndex;

    public bool IsDead => isDead;
    public int Health => health;
    // Full health of this enemy, including the growth per wave (ScaleHealth).
    public int MaxHealth => Mathf.Max(1, Mathf.RoundToInt(maxHealth * healthMultiplier));
    public virtual string DisplayName => name.Replace("(Clone)", "").Replace("Enemy", "");
    public int Reward => reward;
    public int BaseDamage => baseDamage;
    public float SpeedMultiplier => speedMultiplier;
    public bool IsSlowed => slowTimer > 0f;

    // For enemy types that spawn children where they die.
    protected EnemyPath CurrentPath => path;
    protected int CurrentWaypointIndex => waypointIndex;
    protected float HealthMultiplier => healthMultiplier;

    protected virtual void Awake()
    {
        health = maxHealth;
    }

    // Called by the wave manager right after the enemy is spawned.
    public void SetPath(EnemyPath newPath)
    {
        SetPath(newPath, 0);
    }

    // Starts at a later waypoint (used by the children of a SplitterEnemy).
    public void SetPath(EnemyPath newPath, int startWaypoint)
    {
        path = newPath;
        waypointIndex = startWaypoint;
    }

    // Called by the wave manager right after spawning, so later waves have tougher enemies.
    public void ScaleHealth(float multiplier)
    {
        healthMultiplier = multiplier;
        health = Mathf.Max(1, Mathf.RoundToInt(maxHealth * multiplier));
    }

    // Slows the enemy to "multiplier" of its speed for "duration" seconds.
    // Slows don't stack: only the strongest one counts, and hitting again only restarts the timer.
    public void ApplySlow(float multiplier, float duration)
    {
        if (isDead || duration <= 0f) return;
        // Resistant enemies (armored) only feel part of the slow.
        multiplier = 1f - (1f - multiplier) * (1f - slowResistance);
        multiplier = Mathf.Clamp(multiplier, 0.1f, 1f);

        if (!IsSlowed || multiplier < speedMultiplier)
        {
            speedMultiplier = multiplier;
            slowTimer = duration;
        }
        else if (Mathf.Approximately(multiplier, speedMultiplier))
        {
            slowTimer = Mathf.Max(slowTimer, duration);
        }
        // A weaker slow while a stronger one is running is ignored.
    }

    void Update()
    {
        if (isDead || path == null || path.Count == 0) return;
        UpdateSlow();
        MoveAlongPath();
    }

    void UpdateSlow()
    {
        if (slowTimer <= 0f) return;
        slowTimer -= Time.deltaTime;
        if (slowTimer <= 0f)
            speedMultiplier = 1f; // the slow ran out
    }

    void MoveAlongPath()
    {
        Vector3 target = path.GetWaypoint(waypointIndex).position;
        target.y = transform.position.y; // only move on the ground, keep our own height

        Vector3 direction = target - transform.position;
        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion lookRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, turnSpeed * Time.deltaTime);
        }

        // MoveTowards never goes past the target point. Before this we moved by direction * speed and
        // checked "distance < 0.1", and the enemy kept stepping over the waypoint and jittering around it.
        transform.position = Vector3.MoveTowards(transform.position, target, speed * speedMultiplier * Time.deltaTime);

        if (transform.position == target)
        {
            waypointIndex++;
            if (waypointIndex >= path.Count)
                ReachEnd();
        }
    }

    void ReachEnd()
    {
        if (isDead) return;
        isDead = true; // towers and projectiles ignore it from now on
        ReachedBase?.Invoke(this);
        Destroy(gameObject);
    }

    public void TakeDamage(int amount)
    {
        // Two projectiles can hit the enemy in the same frame. Without this check the second one
        // killed it again and it was counted twice.
        if (isDead) return;

        int dealt = ModifyDamage(amount);
        health -= dealt;
        Damaged?.Invoke(this, dealt);
        if (health <= 0)
            Die();
    }

    // Enemy types can change how much damage they take (see ArmoredEnemy).
    protected virtual int ModifyDamage(int amount)
    {
        return amount;
    }

    // Called when the enemy is killed, before the Died event. Children spawned here are counted
    // for the wave before the parent is, so a wave never looks finished while children are alive.
    protected virtual void OnDeath()
    {
    }

    protected void AnnounceChild(Enemy child)
    {
        ChildSpawned?.Invoke(this, child);
    }

    void Die()
    {
        isDead = true;
        OnDeath();
        Died?.Invoke(this);
        Destroy(gameObject);
    }
}
