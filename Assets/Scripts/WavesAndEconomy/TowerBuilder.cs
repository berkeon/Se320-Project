using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

// Buying and placing towers. The tower panel picks which tower to build, then the player
// clicks a build spot. A raycast from the camera only looks at the build spot layer.
public class TowerBuilder : MonoBehaviour
{
    [SerializeField] Camera cam;
    [SerializeField] LayerMask buildSpotLayer;
    [SerializeField] MoneyManager money;

    // Part of the tower's cost the player gets back when selling it (0.6 = 60%).
    // Below 100% so building and selling again always loses some money.
    [Header("Selling")]
    [SerializeField, Range(0f, 1f)] float sellRefundPercent = 0.6f;

    public Tower SelectedTower { get; private set; }

    // Called by the tower selection panel.
    public void SelectTower(Tower towerPrefab)
    {
        SelectedTower = towerPrefab;
    }

    public int SellValue(Tower tower)
    {
        return Mathf.RoundToInt(tower.Cost * sellRefundPercent);
    }

    void Update()
    {
        bool leftClick = LeftClickThisFrame();
        bool rightClick = RightClickThisFrame();
        if (!leftClick && !rightClick) return;

        // The game over screen pauses the game (timeScale 0), but Update still runs.
        // Without this check the player could keep buying (or selling) towers after losing.
        if (Time.timeScale == 0f) return;

        // Clicking a UI button should not also click the build spot behind it.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        if (!TryGetSpotUnderMouse(out BuildSpot spot)) return;

        if (rightClick)
            SellTower(spot);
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
        if (SelectedTower == null) return;
        if (spot.IsOccupied) return;

        if (!money.TrySpend(SelectedTower.Cost))
        {
            Debug.Log("Not enough money for " + SelectedTower.name);
            return;
        }

        Tower tower = Instantiate(SelectedTower, spot.BuildPosition, Quaternion.identity);
        spot.PlaceTower(tower);
    }

    // Right click on a spot with a tower: the tower is removed, the spot is free again and part of the cost comes back.
    void SellTower(BuildSpot spot)
    {
        if (!spot.IsOccupied) return;

        // Take the tower off the spot first, so a second click in the same frame cannot sell it twice.
        Tower tower = spot.RemoveTower();
        int refund = SellValue(tower);
        money.Add(refund);
        Destroy(tower.gameObject);
        Debug.Log("Sold " + tower.name + " for " + refund);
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
