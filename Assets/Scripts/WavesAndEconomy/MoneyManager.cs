using System;
using UnityEngine;

// Keeps track of the player's money. Killing an enemy gives that enemy's reward,
// and building a tower costs money.
public class MoneyManager : MonoBehaviour
{
    // Raised from 120: with 120 the player could only buy two Basic Towers before the first wave.
    // This value is stored in the Game scene, so changing it here only matters for new scenes.
    [SerializeField] int startMoney = 150;

    public int Money { get; private set; }

    public event Action<int> MoneyChanged;

    void Awake()
    {
        Money = startMoney;
    }

    void OnEnable()
    {
        Enemy.Died += OnEnemyDied;
        WaveManager.WaveCleared += OnWaveCleared;
    }

    void OnDisable()
    {
        Enemy.Died -= OnEnemyDied;
        WaveManager.WaveCleared -= OnWaveCleared;
    }

    void OnEnemyDied(Enemy enemy)
    {
        Add(enemy.Reward);
    }

    void OnWaveCleared(int wave, int bonus)
    {
        Add(bonus);
    }

    // Also used for the refund when a tower is sold.
    public void Add(int amount)
    {
        if (amount <= 0) return;   // nothing to add, and money can never go down through this method

        Money += amount;
        MoneyChanged?.Invoke(Money);
    }

    // Returns false (and spends nothing) if there isn't enough money.
    public bool TrySpend(int amount)
    {
        if (Money < amount) return false;

        Money -= amount;
        MoneyChanged?.Invoke(Money);
        return true;
    }
}
