using TMPro;
using UnityEngine;

// A short text that rises and fades in the world ("+$10" where an enemy died). Destroys itself.
public class FloatingText : MonoBehaviour
{
    [SerializeField] TMP_Text label;
    [SerializeField] float lifetime = 1.1f;
    [SerializeField] float riseSpeed = 1.6f;

    Camera cam;
    float age;
    Color startColor;

    public void Show(string text, Color color)
    {
        label.text = text;
        startColor = color;
        label.color = color;
    }

    void Awake()
    {
        if (label != null) startColor = label.color;
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        age += Time.deltaTime;

        float t = Mathf.Clamp01(age / lifetime);
        transform.position += Vector3.up * (riseSpeed * (1f - t * 0.6f) * Time.deltaTime);
        if (cam != null) transform.rotation = cam.transform.rotation;

        // quick pop at the start, then fade out
        float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, (t - 0.15f) / 0.2f);
        transform.localScale = Vector3.one * Mathf.Max(0.01f, pop);
        Color c = startColor;
        c.a = startColor.a * (1f - Mathf.SmoothStep(0.45f, 1f, t));
        label.color = c;

        if (age >= lifetime) Destroy(gameObject);
    }
}
