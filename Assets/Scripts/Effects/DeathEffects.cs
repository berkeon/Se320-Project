using UnityEngine;

// Plays a small effect and shows the reward as a floating text where an enemy is killed.
// It listens to the static Enemy.Died event, like MoneyManager does, so enemies don't know about it.
// The boss gets a bigger explosion.
public class DeathEffects : MonoBehaviour
{
    [SerializeField] GameObject deathEffect;      // particles, they destroy themselves
    [SerializeField] FloatingText rewardText;
    [SerializeField] AudioClip deathSound;
    [SerializeField, Range(0f, 1f)] float deathVolume = 0.25f;
    [SerializeField] Color rewardColor = new Color(1f, 0.85f, 0.3f);

    void OnEnable()
    {
        Enemy.Died += OnEnemyDied;
    }

    void OnDisable()
    {
        Enemy.Died -= OnEnemyDied;
    }

    void OnEnemyDied(Enemy enemy)
    {
        if (enemy == null) return;
        bool boss = enemy is BossEnemy;
        Vector3 position = enemy.transform.position + Vector3.up * 0.5f;

        if (deathEffect != null)
        {
            GameObject effect = Instantiate(deathEffect, position, Quaternion.identity);
            if (boss) effect.transform.localScale *= 2.2f;
        }

        if (rewardText != null && enemy.Reward > 0)
        {
            FloatingText text = Instantiate(rewardText, position + Vector3.up * 0.8f, Quaternion.identity);
            text.Show("+$" + enemy.Reward, rewardColor);
        }

        SoundEffects.Play(deathSound, boss ? deathVolume * 1.6f : deathVolume, 0.12f);
    }
}
