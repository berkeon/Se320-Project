using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Smooth hover and press animation for a button: it grows a little under the mouse and shrinks when pressed.
// Uses unscaled time, so it also works while the game is paused.
[RequireComponent(typeof(Selectable))]
public class UIButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] float hoverScale = 1.06f;
    [SerializeField] float pressedScale = 0.95f;
    [SerializeField] float speed = 14f;

    Selectable selectable;
    Vector3 baseScale;
    float targetScale = 1f;
    bool hovered;
    bool pressed;

    void Awake()
    {
        selectable = GetComponent<Selectable>();
        baseScale = transform.localScale;
    }

    void OnEnable()
    {
        hovered = false;
        pressed = false;
        targetScale = 1f;
        transform.localScale = baseScale;
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; UpdateTarget(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; UpdateTarget(); }
    public void OnPointerDown(PointerEventData eventData) { pressed = true; UpdateTarget(); }
    public void OnPointerUp(PointerEventData eventData) { pressed = false; UpdateTarget(); }

    void UpdateTarget()
    {
        if (selectable != null && !selectable.IsInteractable()) { targetScale = 1f; return; }
        targetScale = pressed ? pressedScale : hovered ? hoverScale : 1f;
    }

    void Update()
    {
        if (selectable != null && !selectable.IsInteractable()) targetScale = 1f;
        float current = transform.localScale.x / baseScale.x;
        float next = Mathf.Lerp(current, targetScale, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        transform.localScale = baseScale * next;
    }
}
