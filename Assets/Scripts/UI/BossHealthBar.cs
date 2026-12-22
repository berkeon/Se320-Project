using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Big health bar at the top of the screen while a boss is alive. It reads the health from the
// BossEnemy (the same Enemy health the towers damage), shows the name and the numbers, has a
// second "lag" bar that drains slowly, and flashes and shakes when the boss takes damage.
public class BossHealthBar : MonoBehaviour
{
    [SerializeField] CanvasGroup group;
    [SerializeField] RectTransform shakeRoot;
    [SerializeField] Image fill;
    [SerializeField] Image lagFill;
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text healthText;
    [SerializeField] Color normalColor = new Color(1f, 0.25f, 0.3f);
    [SerializeField] Color flashColor = Color.white;

    float shown = 1f;
    float lag = 1f;
    int lastHealth;
    float flash;
    float shake;
    Vector2 rest;
    BossEnemy currentBoss;

    void Awake()
    {
        if (shakeRoot != null) rest = shakeRoot.anchoredPosition;
        group.alpha = 0f;
    }

    void Update()
    {
        BossEnemy boss = BossEnemy.Active;
        if (boss != currentBoss)
        {
            currentBoss = boss;
            if (boss != null)
            {
                shown = lag = 1f;
                lastHealth = boss.Health;
                nameText.text = boss.DisplayName;
            }
        }

        float targetAlpha = boss != null ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.unscaledDeltaTime * 3f);
        if (boss == null) return;

        int max = Mathf.Max(1, boss.MaxHealth);
        int health = Mathf.Max(0, boss.Health);
        float target = Mathf.Clamp01((float)health / max);

        if (health < lastHealth)
        {
            flash = 1f;
            shake = 1f;
        }
        lastHealth = health;

        shown = Mathf.MoveTowards(shown, target, 3f * Time.unscaledDeltaTime);
        lag = Mathf.MoveTowards(lag, target, 0.35f * Time.unscaledDeltaTime);
        fill.fillAmount = shown;
        lagFill.fillAmount = Mathf.Max(lag, shown);
        healthText.text = health + " / " + max;

        flash = Mathf.MoveTowards(flash, 0f, 5f * Time.unscaledDeltaTime);
        fill.color = Color.Lerp(normalColor, flashColor, flash);

        shake = Mathf.MoveTowards(shake, 0f, 4f * Time.unscaledDeltaTime);
        if (shakeRoot != null)
            shakeRoot.anchoredPosition = rest + Random.insideUnitCircle * (10f * shake);
    }
}
