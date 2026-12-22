using UnityEngine;

// Makes an object breathe: the scale goes up and down a little, and an optional light gets brighter
// and darker with it. Used for the glow around build spots, the reactor and the menu title.
public class Pulse : MonoBehaviour
{
    [SerializeField] float speed = 2f;
    [SerializeField, Range(0f, 1f)] float scaleAmount = 0.06f;
    [SerializeField] Light pulsingLight;
    [SerializeField] float lightAmount = 0.35f;
    [SerializeField] bool useUnscaledTime = true;

    Vector3 baseScale;
    float baseIntensity;
    float offset;

    void Awake()
    {
        baseScale = transform.localScale;
        if (pulsingLight != null) baseIntensity = pulsingLight.intensity;
        offset = Random.value * 6.28f;   // so a row of pulsing objects does not breathe in sync
    }

    void Update()
    {
        float t = useUnscaledTime ? Time.unscaledTime : Time.time;
        float wave = Mathf.Sin(t * speed + offset);
        transform.localScale = baseScale * (1f + wave * scaleAmount);
        if (pulsingLight != null) pulsingLight.intensity = baseIntensity * (1f + wave * lightAmount);
    }
}
