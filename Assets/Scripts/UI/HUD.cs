using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// In-game HUD: shows the base health, the player's money, the current wave and the wave clear bonus.
public class HUD : MonoBehaviour
{
    [SerializeField] PlayerBase playerBase;
    [SerializeField] MoneyManager money;
    [SerializeField] WaveManager waves;
    [SerializeField] TMP_Text healthText;
    [SerializeField] TMP_Text moneyText;
    [SerializeField] TMP_Text waveText;
    [SerializeField] TMP_Text bonusText;   // short message when a wave is cleared (optional, the wave announcer does this now)
    [SerializeField] UIPunch moneyPunch;   // optional: the money number pops when it changes
    [SerializeField] UIPunch healthPunch;
    [SerializeField] Image damageFlash;    // optional: red screen flash when the base is hit
    [SerializeField] TMP_Text bossBadge;   // optional: pulsing "BOSS" label on boss waves

    int lastHealth = -1;
    float flashAlpha;
    bool bossWave;

    Coroutine bonusRoutine;

    void OnEnable()
    {
        if (playerBase != null) playerBase.HealthChanged += ShowHealth;
        if (money != null) money.MoneyChanged += ShowMoney;
        if (waves != null) waves.WaveStarted += ShowWave;
        WaveManager.WaveCleared += ShowBonus;
    }

    void OnDisable()
    {
        if (playerBase != null) playerBase.HealthChanged -= ShowHealth;
        if (money != null) money.MoneyChanged -= ShowMoney;
        if (waves != null) waves.WaveStarted -= ShowWave;
        WaveManager.WaveCleared -= ShowBonus;
    }

    void Start()
    {
        lastHealth = playerBase.Health;
        ShowHealth(playerBase.Health);
        ShowMoney(money.Money);
        if (bossBadge != null) bossBadge.gameObject.SetActive(false);
        if (waveText != null) waveText.text = "GET READY";
        if (bonusText != null) bonusText.text = "";
    }

    void ShowHealth(int health)
    {
        healthText.text = health.ToString();
        if (lastHealth >= 0 && health < lastHealth)
        {
            if (healthPunch != null) healthPunch.Punch();
            flashAlpha = 0.45f;
        }
        lastHealth = health;
    }

    void ShowMoney(int amount)
    {
        bool gained = moneyText.text != "$" + amount && amount > shownMoney;
        shownMoney = amount;
        moneyText.text = "$" + amount;
        if (gained && moneyPunch != null) moneyPunch.Punch();
    }

    int shownMoney;

    void Update()
    {
        if (damageFlash != null && flashAlpha > 0f)
        {
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.unscaledDeltaTime * 0.9f);
            Color c = damageFlash.color;
            c.a = flashAlpha;
            damageFlash.color = c;
        }
        if (bossBadge != null && bossWave)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);
            bossBadge.alpha = pulse;
        }
    }

    void ShowWave(int wave)
    {
        if (waveText == null) return;
        bossWave = waves.IsBossWave(wave);
        waveText.text = "WAVE " + wave;
        waveText.color = bossWave ? new Color(1f, 0.4f, 0.35f) : Color.white;
        if (bossBadge != null) bossBadge.gameObject.SetActive(bossWave);
    }

    // "Wave 3 cleared! +$30" for a short time. Realtime, so it also disappears when the game is paused or fast.
    void ShowBonus(int wave, int bonus)
    {
        if (bonusText == null) return;
        if (bonusRoutine != null) StopCoroutine(bonusRoutine);
        bonusRoutine = StartCoroutine(BonusRoutine(wave, bonus));
    }

    IEnumerator BonusRoutine(int wave, int bonus)
    {
        bonusText.text = "Wave " + wave + " cleared!  +$" + bonus;
        yield return new WaitForSecondsRealtime(2.5f);
        bonusText.text = "";
        bonusRoutine = null;
    }
}
