using UnityEngine;

// Destroys the object after "lifetime" seconds. Used by the particle effects that are spawned at runtime.
public class AutoDestroy : MonoBehaviour
{
    [SerializeField] float lifetime = 2f;

    void Start()
    {
        Destroy(gameObject, lifetime);
    }
}
