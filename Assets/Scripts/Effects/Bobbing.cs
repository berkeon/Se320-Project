using UnityEngine;

// Hovering movement: the object floats up and down a little (the enemy ships).
public class Bobbing : MonoBehaviour
{
    [SerializeField] float amplitude = 0.08f;
    [SerializeField] float speed = 3f;
    [SerializeField] float tiltDegrees = 3f;

    Vector3 startPosition;
    float offset;

    void Start()
    {
        startPosition = transform.localPosition;
        offset = Random.value * 6.28f;
    }

    void Update()
    {
        float wave = Mathf.Sin(Time.time * speed + offset);
        transform.localPosition = startPosition + Vector3.up * (wave * amplitude);
        transform.localRotation = Quaternion.Euler(wave * tiltDegrees, 0f, Mathf.Cos(Time.time * speed * 0.7f + offset) * tiltDegrees);
    }
}
