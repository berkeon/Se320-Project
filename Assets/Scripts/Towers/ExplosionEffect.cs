using UnityEngine;

// A see-through sphere that grows to the explosion radius and fades out, so the player can see
// how big the area of an AreaProjectile hit is. Only a visual, it does no damage.
public class ExplosionEffect : MonoBehaviour
{
    [SerializeField] float duration = 0.3f;

    Material fadeMaterial; // our own copy of the material, so fading one explosion doesn't fade the others
    Color startColor;
    float radius = 1f;
    float time;

    public void Play(float newRadius)
    {
        radius = newRadius;
    }

    void Awake()
    {
        Renderer shape = GetComponentInChildren<Renderer>();
        if (shape != null)
        {
            fadeMaterial = shape.material; // .material makes a copy
            startColor = fadeMaterial.color;
        }
        transform.localScale = Vector3.zero;
    }

    // Unity does not delete the copy made by .material when the object is destroyed,
    // so without this every explosion would leave one material behind in memory.
    void OnDestroy()
    {
        if (fadeMaterial != null) Destroy(fadeMaterial);
    }

    void Update()
    {
        time += Time.deltaTime;
        float t = Mathf.Clamp01(time / duration);

        transform.localScale = Vector3.one * (radius * 2f * Mathf.Lerp(0.3f, 1f, t));
        if (fadeMaterial != null)
        {
            Color c = startColor;
            c.a = startColor.a * (1f - t);
            fadeMaterial.color = c;
        }

        if (t >= 1f) Destroy(gameObject);
    }
}
