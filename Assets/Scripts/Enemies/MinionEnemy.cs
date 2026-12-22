// Small fast enemy that a SplitterEnemy leaves behind. All the behaviour is in Enemy.
public class MinionEnemy : Enemy
{
    void Reset()
    {
        speed = 3.2f;
        maxHealth = 3;
        reward = 4;
        baseDamage = 1;
    }
}
