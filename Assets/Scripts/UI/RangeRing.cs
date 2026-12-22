using UnityEngine;

// A thin circle on the ground that shows the range of the selected tower.
// It is one object in the scene that is moved and resized, not one per tower.
[RequireComponent(typeof(LineRenderer))]
public class RangeRing : MonoBehaviour
{
    [SerializeField] int segments = 64;
    [SerializeField] float lineWidth = 0.12f;
    [SerializeField] float height = 0.15f;

    LineRenderer line;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.startWidth = lineWidth;
        line.endWidth = lineWidth;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.enabled = false;
    }

    public void Show(Vector3 center, float radius)
    {
        line.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            line.SetPosition(i, new Vector3(center.x + Mathf.Cos(angle) * radius, height,
                center.z + Mathf.Sin(angle) * radius));
        }
        line.enabled = true;
    }

    public void Hide()
    {
        line.enabled = false;
    }
}
