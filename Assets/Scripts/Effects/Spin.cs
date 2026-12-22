using UnityEngine;

// Turns an object around an axis all the time (radar dishes, energy rings, reactor core).
public class Spin : MonoBehaviour
{
    [SerializeField] Vector3 degreesPerSecond = new Vector3(0f, 45f, 0f);
    [SerializeField] bool useUnscaledTime = false;

    void Update()
    {
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        transform.Rotate(degreesPerSecond * dt, Space.Self);
    }
}
