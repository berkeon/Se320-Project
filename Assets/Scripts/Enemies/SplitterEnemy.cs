using UnityEngine;

// When it is killed it breaks into a few small, fast enemies that continue from the same point of the path.
// If it reaches the base it does not split.
public class SplitterEnemy : Enemy
{
    [SerializeField] Enemy minionPrefab;
    [SerializeField] int minionCount = 2;

    void Reset()
    {
        speed = 2f;
        maxHealth = 10;
        reward = 12;
        baseDamage = 1;
    }

    protected override void OnDeath()
    {
        if (minionPrefab == null || CurrentPath == null) return;

        for (int i = 0; i < minionCount; i++)
        {
            // A small offset along the sideways direction so they do not sit exactly on top of each other.
            float side = (i - (minionCount - 1) / 2f) * 0.5f;
            Vector3 position = transform.position + transform.right * side;

            Enemy minion = Instantiate(minionPrefab, position, transform.rotation);
            minion.ScaleHealth(HealthMultiplier);
            minion.SetPath(CurrentPath, CurrentWaypointIndex);
            AnnounceChild(minion);
        }
    }
}
