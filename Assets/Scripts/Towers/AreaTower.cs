using UnityEngine;

// Slow, long-range tower whose shots explode and damage every enemy around the impact.
// The explosion itself is in AreaProjectile. This tower also picks its target differently:
// instead of the closest enemy it shoots at the one with the most other enemies around it,
// so every shot hits as many enemies as possible.
// It then stays locked on that enemy until it dies or leaves the range. Without the lock the
// "best" enemy changed every frame while the group moved, and the head kept turning around.
public class AreaTower : Tower
{
    void Reset()
    {
        cost = 150;
        range = 7f;
        fireRate = 0.4f;
        damage = 3;
    }

    Enemy lockedTarget;

    protected override Enemy ChooseTarget()
    {
        // Keep the current target while it is still alive and inside the range.
        if (lockedTarget != null && !lockedTarget.IsDead && IsInRange(lockedTarget))
            return lockedTarget;

        lockedTarget = FindBestTarget();
        return lockedTarget;
    }

    bool IsInRange(Enemy enemy)
    {
        foreach (Enemy inRange in EnemiesInRange)
            if (inRange == enemy) return true;
        return false;
    }

    // The enemy with the most enemies (itself included) inside one explosion radius.
    Enemy FindBestTarget()
    {
        // Use the explosion radius of our own projectile, so the count matches what a shot really hits.
        AreaProjectile shot = ProjectilePrefab as AreaProjectile;
        float radius = shot != null ? shot.Radius : 2f;
        float radiusSqr = radius * radius;

        Enemy best = null;
        int bestCount = 0;
        float bestDistance = Mathf.Infinity;

        foreach (Enemy candidate in EnemiesInRange)
        {
            if (candidate == null || candidate.IsDead) continue;

            // How many enemies (including itself) would an explosion on this one hit?
            int count = 0;
            foreach (Enemy other in EnemiesInRange)
            {
                if (other == null || other.IsDead) continue;
                if ((other.transform.position - candidate.transform.position).sqrMagnitude <= radiusSqr)
                    count++;
            }

            // Most enemies wins. On a tie the one closer to the tower wins, like the other towers.
            float distance = (candidate.transform.position - transform.position).sqrMagnitude;
            if (count > bestCount || (count == bestCount && distance < bestDistance))
            {
                best = candidate;
                bestCount = count;
                bestDistance = distance;
            }
        }
        return best;
    }
}
