using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Panel for the selected tower: name, level, stats, and the Upgrade and Sell buttons.
// It only shows while a built tower is selected (TowerBuilder.SelectedSpot).
public class TowerInfoPanel : MonoBehaviour
{
    [SerializeField] TowerBuilder builder;
    [SerializeField] MoneyManager money;
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text statsText;
    [SerializeField] Button upgradeButton;
    [SerializeField] Button sellButton;

    void Awake()
    {
        upgradeButton.onClick.AddListener(() => builder.UpgradeSelected());
        sellButton.onClick.AddListener(() => builder.SellSelected());
        panel.SetActive(false);
    }

    void OnEnable()
    {
        builder.SelectionChanged += Refresh;
        money.MoneyChanged += OnMoneyChanged;
    }

    void OnDisable()
    {
        builder.SelectionChanged -= Refresh;
        money.MoneyChanged -= OnMoneyChanged;
    }

    void OnMoneyChanged(int amount)
    {
        // The Upgrade button depends on the money.
        if (panel.activeSelf) Refresh();
    }

    void Refresh()
    {
        BuildSpot spot = builder.SelectedSpot;
        if (spot == null || !spot.IsOccupied)
        {
            panel.SetActive(false);
            return;
        }

        Tower tower = spot.Tower;
        panel.SetActive(true);
        titleText.text = tower.DisplayName.ToUpper() + "  LV " + tower.Level + "/" + tower.MaxLevel;
        statsText.text = "Damage  <color=#FFD54D>" + tower.Damage + "</color>\n" +
                         "Attack speed  <color=#FFD54D>" + tower.FireRate.ToString("0.0") + "/s</color>\n" +
                         "Range  <color=#FFD54D>" + tower.Range.ToString("0.0") + "</color>";

        TMP_Text upgradeLabel = upgradeButton.GetComponentInChildren<TMP_Text>();
        if (tower.CanUpgrade)
        {
            upgradeLabel.text = "Upgrade $" + tower.UpgradeCost;
            upgradeButton.interactable = money.Money >= tower.UpgradeCost;
        }
        else
        {
            upgradeLabel.text = "Max level";
            upgradeButton.interactable = false;
        }

        sellButton.GetComponentInChildren<TMP_Text>().text = "Sell $" + builder.SellValue(tower);
    }
}
