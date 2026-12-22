using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The tower selection cards at the bottom of the screen.
// Clicking a card tells the tower builder which tower to place next. The selected card gets a bright
// frame, and the price turns red when the player cannot afford the tower.
public class TowerPanel : MonoBehaviour
{
    [Serializable]
    public class TowerOption
    {
        public string displayName;
        public Tower towerPrefab;
        public Button button;
        [Tooltip("Optional: the name, price and frame of a card. Without them the button text is used.")]
        public TMP_Text nameText;
        public TMP_Text costText;
        public Image frame;
    }

    [SerializeField] TowerBuilder builder;
    [SerializeField] MoneyManager money;
    [SerializeField] TowerOption[] options;
    [SerializeField] Color normalColor = new Color(0.10f, 0.16f, 0.26f, 0.95f);
    [SerializeField] Color selectedColor = new Color(0.12f, 0.42f, 0.62f, 1f);
    [SerializeField] Color normalFrame = new Color(0.25f, 0.5f, 0.75f, 0.6f);
    [SerializeField] Color selectedFrame = new Color(0.4f, 1f, 1f, 1f);
    [SerializeField] Color affordColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] Color tooExpensiveColor = new Color(1f, 0.35f, 0.35f);

    void Start()
    {
        foreach (TowerOption option in options)
        {
            if (option.nameText != null) option.nameText.text = option.displayName;
            if (option.costText != null) option.costText.text = "$" + option.towerPrefab.Cost;
            if (option.nameText == null)
            {
                TMP_Text label = option.button.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = option.displayName + "\n$" + option.towerPrefab.Cost;
            }

            TowerOption clicked = option;
            option.button.onClick.AddListener(() => Select(clicked));
        }
        RefreshColors();
    }

    void OnEnable()
    {
        if (money != null) money.MoneyChanged += OnMoneyChanged;
    }

    void OnDisable()
    {
        if (money != null) money.MoneyChanged -= OnMoneyChanged;
    }

    void OnMoneyChanged(int amount)
    {
        RefreshColors();
    }

    void Select(TowerOption option)
    {
        builder.SelectTower(option.towerPrefab);
        RefreshColors();
    }

    // Selected card: bright colours. Price: red when the tower costs more than the money we have.
    void RefreshColors()
    {
        foreach (TowerOption option in options)
        {
            bool selected = builder.SelectedTower == option.towerPrefab;
            Image image = option.button.GetComponent<Image>();
            if (image != null) image.color = selected ? selectedColor : normalColor;
            if (option.frame != null) option.frame.color = selected ? selectedFrame : normalFrame;

            if (option.costText != null && money != null)
                option.costText.color = money.Money >= option.towerPrefab.Cost ? affordColor : tooExpensiveColor;
        }
    }
}
