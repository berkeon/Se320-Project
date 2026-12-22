using UnityEngine;

// Follows its target every frame (so it doesn't miss fast enemies) and damages
// the first enemy it touches. Needs a trigger collider and a kinematic Rigidbody.
public class Projectile : MonoBehaviour
{
    [SerializeField] float speed = 18f;
    [SerializeField] AudioClip hitSound;
    [SerializeField] GameObject impactEffect;   // small particle burst where the shot lands (destroys itself)
    [SerializeField, Range(0f, 1f)] float hitVolume = 0.15f; // quiet on purpose, it plays a lot

    Enemy target;
    int damage;
    bool hasHit;
    Vector3 lastAimPoint;

    // Set by SlowTower. 1 = no slow.
    float slowMultiplier = 1f;
    float slowDuration;

    protected int Damage => damage;

    // A normal projectile disappears when its target is gone. AreaProjectile overrides this
    // and keeps flying to the last known position instead.
    protected virtual bool KeepFlyingWithoutTarget => false;

    public void Launch(Enemy newTarget, int newDamage)
    {
        target = newTarget;
        damage = newDamage;
        if (target != null) lastAimPoint = AimPoint(target);
    }

    public void AddSlow(float multiplier, float duration)
    {
        slowMultiplier = multiplier;
        slowDuration = duration;
    }

    static Vector3 AimPoint(Enemy enemy)
    {
        return enemy.transform.position + Vector3.up * 0.4f;
    }

    void Update()
    {
        if (hasHit) return;

        // The target can die (or reach the base) before the projectile gets there.
        bool targetAlive = target != null && !target.IsDead;
        if (targetAlive)
        {
            lastAimPoint = AimPoint(target);
        }
        else if (!KeepFlyingWithoutTarget)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = Vector3.MoveTowards(transform.position, lastAimPoint, speed * Time.deltaTime);

        Vector3 direction = lastAimPoint - transform.position;
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(direction);
        else if (!targetAlive)
            Finish(null); // reached the spot where the target was
    }

    void OnTriggerEnter(Collider other)
    {
        if (hasHit) return; // could touch two enemies in the same physics step

        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy == null || enemy.IsDead) return;

        Finish(enemy);
    }

    void Finish(Enemy enemyHit)
    {
        hasHit = true;
        HitEnemy(enemyHit);
        SoundEffects.Play(hitSound, hitVolume);
        if (impactEffect != null) Instantiate(impactEffect, transform.position, Quaternion.identity);
        Destroy(gameObject);
    }

    // What happens on impact. enemyHit can be null when an AreaProjectile lands on an empty spot.
    protected virtual void HitEnemy(Enemy enemyHit)
    {
        if (enemyHit == null) return;
        enemyHit.TakeDamage(damage);
        ApplySlow(enemyHit);
    }

    protected void ApplySlow(Enemy enemy)
    {
        if (slowDuration > 0f)
            enemy.ApplySlow(slowMultiplier, slowDuration);
    }
}
