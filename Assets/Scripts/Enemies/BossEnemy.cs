// The boss: very slow, very tough, gives a big reward and takes a lot of base health if it gets through.
// Comes at the end of every 5th wave (see WaveManager). All the behaviour is in Enemy.
public class BossEnemy : Enemy
{
    void Reset()
    {
        speed = 1.1f;
        maxHealth = 120;
        reward = 100;
        baseDamage = 5;
    }
}
