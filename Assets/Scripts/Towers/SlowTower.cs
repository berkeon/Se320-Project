using UnityEngine;

// Weak shots that slow the enemy they hit for a short time.
// Slows from several Slow Towers don't stack (see Enemy.ApplySlow).
public class SlowTower : Tower
{
    [Header("Slow")]
    [SerializeField, Range(0.1f, 1f)] float slowMultiplier = 0.5f; // 0.5 = half speed
    [SerializeField] float slowDuration = 2f;                     // seconds

    void Reset()
    {
        cost = 80;
        range = 4.5f;
        fireRate = 1f;
        damage = 1;
    }

    protected override void Shoot()
    {
        FireProjectile().AddSlow(slowMultiplier, slowDuration);
    }
}
