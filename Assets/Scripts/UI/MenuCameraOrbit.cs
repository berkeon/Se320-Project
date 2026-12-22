using UnityEngine;

// Slow camera movement for the main menu background: it drifts left and right around a point
// and breathes up and down a little, so the 3D scene never looks frozen.
public class MenuCameraOrbit : MonoBehaviour
{
    [SerializeField] Vector3 lookTarget = new Vector3(0f, 1f, 0f);
    [SerializeField] float orbitDegrees = 14f;      // how far it swings to each side
    [SerializeField] float orbitSpeed = 0.12f;
    [SerializeField] float bobAmount = 0.6f;

    Vector3 offset;
    float startAngle;

    void Start()
    {
        offset = transform.position - lookTarget;
        startAngle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
    }

    void Update()
    {
        float angle = startAngle + Mathf.Sin(Time.time * orbitSpeed) * orbitDegrees;
        float radius = new Vector2(offset.x, offset.z).magnitude;
        Vector3 position = lookTarget + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * radius,
            offset.y + Mathf.Sin(Time.time * orbitSpeed * 1.7f) * bobAmount,
            Mathf.Cos(angle * Mathf.Deg2Rad) * radius);
        transform.position = position;
        transform.LookAt(lookTarget);
    }
}
