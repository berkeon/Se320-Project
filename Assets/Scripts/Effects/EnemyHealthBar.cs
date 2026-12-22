using UnityEngine;

// A small bar above an enemy. It only shows after the enemy took damage, follows the enemy,
// always faces the camera and shrinks smoothly. It reads the health from the Enemy script,
// so there is no second health system.
// The bar is made of two quads (background and fill) that are children of this object.
public class EnemyHealthBar : MonoBehaviour
{
    [SerializeField] Transform root;           // parent of the background and the fill
    [SerializeField] Transform fill;
    [SerializeField] Renderer fillRenderer;
    [SerializeField] float width = 1f;
    [SerializeField] float height = 0.14f;
    [SerializeField] float heightAboveEnemy = 1.6f;
    [SerializeField] Color fullColor = new Color(0.2f, 1f, 0.55f);
    [SerializeField] Color lowColor = new Color(1f, 0.25f, 0.25f);

    Enemy enemy;
    Camera cam;
    MaterialPropertyBlock block;
    float shown = 1f;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    void Awake()
    {
        enemy = GetComponentInParent<Enemy>();
        block = new MaterialPropertyBlock();
        if (root != null) root.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (enemy == null || root == null) return;
        if (cam == null) cam = Camera.main;

        float target = enemy.MaxHealth > 0 ? Mathf.Clamp01((float)enemy.Health / enemy.MaxHealth) : 0f;
        bool hurt = target < 0.999f && !enemy.IsDead;
        if (root.gameObject.activeSelf != hurt) root.gameObject.SetActive(hurt);
        if (!hurt) return;

        shown = Mathf.MoveTowards(shown, target, 2.5f * Time.unscaledDeltaTime);

        // The enemy turns while it walks, the bar must not: place it in world space.
        root.position = enemy.transform.position + Vector3.up * heightAboveEnemy;
        if (cam != null) root.rotation = cam.transform.rotation;

        fill.localScale = new Vector3(Mathf.Max(0.0001f, width * shown), height, 1f);
        fill.localPosition = new Vector3(-width * (1f - shown) * 0.5f, 0f, -0.001f);

        fillRenderer.GetPropertyBlock(block);
        block.SetColor(ColorId, Color.Lerp(lowColor, fullColor, shown));
        fillRenderer.SetPropertyBlock(block);
    }
}
