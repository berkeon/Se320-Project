using System;
using UnityEngine;

// The boss: very slow, very tough, gives a big reward and takes a lot of base health if it gets through.
// Comes at the end of every 5th wave (see WaveManager). All the behaviour is in Enemy.
// "Active" is the boss that is alive right now, so the boss health bar can find it.
public class BossEnemy : Enemy
{
    public static BossEnemy Active { get; private set; }
    public static event Action<BossEnemy> BossSpawned;

    public override string DisplayName => "THE OVERLORD";

    void Reset()
    {
        speed = 1.1f;
        maxHealth = 120;
        reward = 100;
        baseDamage = 5;
    }

    protected override void Awake()
    {
        base.Awake();
        Active = this;
        BossSpawned?.Invoke(this);
    }

    void OnDestroy()
    {
        if (Active == this) Active = null;
    }
}
