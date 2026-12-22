using System.Collections.Generic;
using UnityEngine;

// Shared code for every tower: finding enemies in range, turning the head and shooting.
// The range is a trigger SphereCollider on the tower itself. A trigger only fires when one of the
// two objects has a Rigidbody, so the enemy prefabs have a kinematic Rigidbody on them.
[RequireComponent(typeof(SphereCollider))]
public abstract class Tower : MonoBehaviour
{
    [Header("Stats (set per prefab)")]
    [SerializeField] protected int cost = 50;
    [SerializeField] protected float range = 5f;
    [SerializeField] protected float fireRate = 2f;   // shots per second
    [SerializeField] protected int damage = 1;

    // Upgrades: every level costs more and makes the tower stronger. Money spent on upgrades also
    // counts when the tower is sold (see TowerBuilder.SellValue).
    [Header("Upgrades")]
    [SerializeField] int maxLevel = 3;
    [Tooltip("Upgrade price = cost x this x current level (0.8 on a 50 tower: 40 for level 2, 80 for level 3).")]
    [SerializeField] float upgradeCostFactor = 0.8f;
    [Tooltip("Damage is multiplied by this per level (and rounded up, so it always goes up).")]
    [SerializeField] float damageGrowth = 1.5f;
    [Tooltip("Fire rate is multiplied by this per level.")]
    [SerializeField] float fireRateGrowth = 1.2f;
    [Tooltip("Range grows by this much per level.")]
    [SerializeField] float rangeGrowth = 0.5f;

    [Header("Parts")]
    [SerializeField] Transform head;                  // the part that rotates
    [SerializeField] Transform firePoint;             // end of the barrel
    [SerializeField] Projectile projectilePrefab;
    [SerializeField] float turnSpeed = 8f;

    [Header("Sound")]
    [SerializeField] AudioClip placeSound;            // played once when the tower is built
    [SerializeField, Range(0f, 1f)] float placeVolume = 0.3f;

    readonly List<Enemy> enemiesInRange = new List<Enemy>();
    Enemy target;
    float fireCooldown;

    int investedMoney;   // build cost + every upgrade paid so far
    TowerEffects effects;   // optional visual feedback (placing, recoil, upgrade)

    public int Cost => cost;
    public int Level { get; private set; } = 1;
    public int MaxLevel => maxLevel;
    public bool CanUpgrade => Level < maxLevel;
    public int UpgradeCost => Mathf.RoundToInt(cost * upgradeCostFactor * Level);
    public int InvestedMoney => investedMoney;
    public float Range => range;
    public int Damage => damage;
    public float FireRate => fireRate;
    public string DisplayName => name.Replace("(Clone)", "").Replace("Tower", " Tower");

    // For tower types that pick their target in a different way.
    protected IReadOnlyList<Enemy> EnemiesInRange => enemiesInRange;
    protected Projectile ProjectilePrefab => projectilePrefab;

    void Awake()
    {
        investedMoney = cost;
        effects = GetComponent<TowerEffects>();
        SphereCollider rangeTrigger = GetComponent<SphereCollider>();
        rangeTrigger.isTrigger = true;
        rangeTrigger.radius = range;
    }

    // Called by TowerBuilder after the player paid UpgradeCost. Does nothing at the highest level.
    public void Upgrade()
    {
        if (!CanUpgrade) return;

        investedMoney += UpgradeCost;   // before Level goes up, the price belongs to the current level
        Level++;
        damage = Mathf.CeilToInt(damage * damageGrowth);
        fireRate *= fireRateGrowth;
        range += rangeGrowth;
        GetComponent<SphereCollider>().radius = range;

        // A slightly bigger head shows the level without any extra art.
        if (head != null) head.localScale *= 1.08f;
        if (effects != null) effects.OnUpgrade(Level);
    }

    void OnTriggerEnter(Collider other)
    {
        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null && !enemiesInRange.Contains(enemy))
            enemiesInRange.Add(enemy);
    }

    void OnTriggerExit(Collider other)
    {
        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null)
            enemiesInRange.Remove(enemy);
    }

    void Start()
    {
        SoundEffects.Play(placeSound, placeVolume);
        if (effects != null) effects.OnPlaced();
    }

    void Update()
    {
        // Enemies that die inside the range never call OnTriggerExit, so remove them here.
        enemiesInRange.RemoveAll(e => e == null || e.IsDead);

        fireCooldown -= Time.deltaTime;

        target = ChooseTarget();
        if (target == null) return;

        TurnHeadTowards(target.transform.position);

        // Fire rate delay, so the tower doesn't shoot every frame.
        if (fireCooldown <= 0f)
        {
            Shoot();
            fireCooldown = 1f / fireRate;
        }
    }

    // Which enemy to shoot at. Every tower uses the closest one unless it overrides this (see AreaTower).
    protected virtual Enemy ChooseTarget()
    {
        return FindClosestEnemy();
    }

    protected Enemy FindClosestEnemy()
    {
        Enemy closest = null;
        float closestDistance = Mathf.Infinity;

        foreach (Enemy enemy in enemiesInRange)
        {
            float distance = (enemy.transform.position - transform.position).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = enemy;
            }
        }
        return closest;
    }

    void TurnHeadTowards(Vector3 point)
    {
        Vector3 direction = point - head.position;
        direction.y = 0f; // only turn left and right
        if (direction.sqrMagnitude < 0.001f) return;

        Quaternion lookRotation = Quaternion.LookRotation(direction);
        head.rotation = Quaternion.Slerp(head.rotation, lookRotation, turnSpeed * Time.deltaTime);
    }

    // Tower types can override this to change what a shot does (see SlowTower).
    protected virtual void Shoot()
    {
        FireProjectile();
    }

    // Spawns one projectile aimed at the current target and returns it.
    protected Projectile FireProjectile()
    {
        Projectile projectile = Instantiate(projectilePrefab, firePoint.position, firePoint.rotation);
        projectile.Launch(target, damage);
        if (effects != null) effects.OnFire();
        return projectile;
    }

    // Shows the range in the Scene view when the tower is selected.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, range);
    }
}
