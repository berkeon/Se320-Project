using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

// Buying, placing, upgrading and selling towers.
// The tower panel picks which tower to build, then the player clicks a build spot.
// Left click on a spot that already has a tower selects it (the TowerInfoPanel then offers Upgrade and Sell),
// right click on it sells it right away. A raycast from the camera only looks at the build spot layer.
public class TowerBuilder : MonoBehaviour
{
    [SerializeField] Camera cam;
    [SerializeField] LayerMask buildSpotLayer;
    [SerializeField] MoneyManager money;

    // Part of the money put into a tower (cost + upgrades) that the player gets back when selling it.
    // Below 100% so building and selling again always loses some money.
    [Header("Selling")]
    [SerializeField, Range(0f, 1f)] float sellRefundPercent = 0.6f;

    [Header("Feedback")]
    [SerializeField] RangeRing rangeRing;       // circle that shows the range of the selected tower
    [SerializeField] AudioClip upgradeSound;
    [SerializeField] AudioClip sellSound;
    [SerializeField, Range(0f, 1f)] float soundVolume = 0.4f;

    public Tower SelectedTower { get; private set; }     // the tower type that will be built next
    public BuildSpot SelectedSpot { get; private set; }  // the built spot whose tower is selected (or null)

    // Fired when the selected spot changes, or when its tower was upgraded. The info panel listens.
    public event Action SelectionChanged;

    // Called by the tower selection panel.
    public void SelectTower(Tower towerPrefab)
    {
        SelectedTower = towerPrefab;
        SelectSpot(null);
    }

    public int SellValue(Tower tower)
    {
        return Mathf.RoundToInt(tower.InvestedMoney * sellRefundPercent);
    }

    void Update()
    {
        // The selected tower can disappear in other ways too, so keep the selection honest.
        if (SelectedSpot != null && !SelectedSpot.IsOccupied)
            SelectSpot(null);

        bool leftClick = LeftClickThisFrame();
        bool rightClick = RightClickThisFrame();
        if (!leftClick && !rightClick) return;

        // The game over screen pauses the game (timeScale 0), but Update still runs.
        // Without this check the player could keep buying (or selling) towers after losing.
        if (Time.timeScale == 0f) return;

        // Clicking a UI button should not also click the build spot behind it.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        if (!TryGetSpotUnderMouse(out BuildSpot spot))
        {
            if (leftClick) SelectSpot(null);   // clicking empty ground closes the info panel
            return;
        }

        if (rightClick)
            SellTower(spot);
        else if (spot.IsOccupied)
            SelectSpot(spot);
        else
            BuildTower(spot);
    }

    // Raycast from the camera. It only looks at the build spot layer.
    bool TryGetSpotUnderMouse(out BuildSpot spot)
    {
        spot = null;

        Ray ray = cam.ScreenPointToRay(MousePosition());
        if (!Physics.Raycast(ray, out RaycastHit hit, 500f, buildSpotLayer)) return false;

        spot = hit.collider.GetComponent<BuildSpot>();
        return spot != null;
    }

    void BuildTower(BuildSpot spot)
    {
        if (SelectedTower == null)
        {
            SelectSpot(null);
            return;
        }

        if (!money.TrySpend(SelectedTower.Cost))
        {
            Debug.Log("Not enough money for " + SelectedTower.name);
            return;
        }

        Tower tower = Instantiate(SelectedTower, spot.BuildPosition, Quaternion.identity);
        spot.PlaceTower(tower);
    }

    // Used by the Upgrade button of the info panel. Returns false if nothing was upgraded.
    public bool UpgradeSelected()
    {
        if (SelectedSpot == null || !SelectedSpot.IsOccupied) return false;

        Tower tower = SelectedSpot.Tower;
        if (!tower.CanUpgrade) return false;

        // TrySpend checks and spends in one step, so money cannot go below zero.
        if (!money.TrySpend(tower.UpgradeCost)) return false;

        tower.Upgrade();
        SoundEffects.Play(upgradeSound, soundVolume);
        ShowRange(tower);
        SelectionChanged?.Invoke();
        return true;
    }

    // Used by the Sell button and by the right click.
    public void SellSelected()
    {
        if (SelectedSpot != null) SellTower(SelectedSpot);
    }

    // The tower is taken off the spot first, so a second click in the same frame cannot sell it twice.
    void SellTower(BuildSpot spot)
    {
        if (!spot.IsOccupied) return;

        Tower tower = spot.RemoveTower();
        int refund = SellValue(tower);
        money.Add(refund);
        SoundEffects.Play(sellSound, soundVolume);
        Destroy(tower.gameObject);
        Debug.Log("Sold " + tower.name + " for " + refund);

        if (SelectedSpot == spot) SelectSpot(null);
    }

    void SelectSpot(BuildSpot spot)
    {
        if (SelectedSpot == spot && spot == null) return;

        SelectedSpot = spot;
        if (spot != null) ShowRange(spot.Tower);
        else if (rangeRing != null) rangeRing.Hide();
        SelectionChanged?.Invoke();
    }

    void ShowRange(Tower tower)
    {
        if (rangeRing != null && tower != null)
            rangeRing.Show(tower.transform.position, tower.Range);
    }

    // The project can use either the old Input Manager or the new Input System package,
    // so mouse input goes through these two helpers.
    static bool LeftClickThisFrame()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#elif ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return false;
#endif
    }

    static bool RightClickThisFrame()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(1);
#elif ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
        return false;
#endif
    }

    static Vector3 MousePosition()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#elif ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : Vector3.zero;
#else
        return Vector3.zero;
#endif
    }
}
