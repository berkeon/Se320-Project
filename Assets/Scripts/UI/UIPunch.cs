using UnityEngine;

// A quick "pop" of an element when something changes (the money number when you earn money).
public class UIPunch : MonoBehaviour
{
    [SerializeField] float strength = 0.25f;
    [SerializeField] float duration = 0.3f;

    Vector3 baseScale;
    float time = 1f;

    void Awake()
    {
        baseScale = transform.localScale;
    }

    public void Punch()
    {
        time = 0f;
    }

    void Update()
    {
        if (time >= 1f) return;
        time += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
        float t = Mathf.Clamp01(time);
        float bump = Mathf.Sin(t * Mathf.PI) * strength;
        transform.localScale = baseScale * (1f + bump);
        if (t >= 1f) transform.localScale = baseScale;
    }
}
