using TMPro;
using UnityEngine;

// In-game HUD: shows the base health, the player's money and the current wave.
public class HUD : MonoBehaviour
{
    [SerializeField] PlayerBase playerBase;
    [SerializeField] MoneyManager money;
    [SerializeField] WaveManager waves;
    [SerializeField] TMP_Text healthText;
    [SerializeField] TMP_Text moneyText;
    [SerializeField] TMP_Text waveText;

    void OnEnable()
    {
        if (playerBase != null) playerBase.HealthChanged += ShowHealth;
        if (money != null) money.MoneyChanged += ShowMoney;
        if (waves != null) waves.WaveStarted += ShowWave;
    }

    void OnDisable()
    {
        if (playerBase != null) playerBase.HealthChanged -= ShowHealth;
        if (money != null) money.MoneyChanged -= ShowMoney;
        if (waves != null) waves.WaveStarted -= ShowWave;
    }

    void Start()
    {
        ShowHealth(playerBase.Health);
        ShowMoney(money.Money);
        if (waveText != null) waveText.text = "Get ready...";
    }

    void ShowHealth(int health)
    {
        healthText.text = "Base Health: " + health;
    }

    void ShowMoney(int amount)
    {
        moneyText.text = "Money: $" + amount;
    }

    void ShowWave(int wave)
    {
        if (waveText == null) return;
        waveText.text = "Wave " + wave + (waves.IsBossWave(wave) ? "  <color=#FF6A5A>BOSS</color>" : "");
    }
}
