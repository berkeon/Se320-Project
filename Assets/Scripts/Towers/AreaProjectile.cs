using System.Collections.Generic;
using UnityEngine;

// Projectile of the area tower: on impact it damages every enemy within "radius".
// If the target dies on the way, it keeps flying to where the target was and explodes there,
// so the shot is not wasted on a group of enemies.
public class AreaProjectile : Projectile
{
    [SerializeField] float radius = 2f;
    [SerializeField] ExplosionEffect explosionEffect;

    public float Radius => radius;

    protected override bool KeepFlyingWithoutTarget => true;

    protected override void HitEnemy(Enemy enemyHit)
    {
        Vector3 center = transform.position;

        // An enemy has more than one collider, so collect each enemy only once.
        HashSet<Enemy> hit = new HashSet<Enemy>();
        foreach (Collider other in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Collide))
        {
            Enemy enemy = other.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead)
                hit.Add(enemy);
        }

        foreach (Enemy enemy in hit)
        {
            enemy.TakeDamage(Damage);
            ApplySlow(enemy);
        }

        if (explosionEffect != null)
            Instantiate(explosionEffect, center, Quaternion.identity).Play(radius);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
