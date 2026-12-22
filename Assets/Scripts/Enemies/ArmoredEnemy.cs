using UnityEngine;

// Tough enemy: every hit does less damage (armor), and slows only work half as well.
// Weak shots (Basic and Slow towers do 1 damage) are not reduced below 1, so they still work,
// but Heavy and Area towers are the better answer.
public class ArmoredEnemy : Enemy
{
    [SerializeField] int armor = 1;

    void Reset()
    {
        speed = 2f;
        maxHealth = 12;
        reward = 15;
        baseDamage = 1;
        slowResistance = 0.5f;
    }

    protected override int ModifyDamage(int amount)
    {
        // Never below 1, otherwise a weak tower could never kill it.
        return Mathf.Max(1, amount - armor);
    }
}
