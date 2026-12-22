using UnityEngine;

// Fades a panel in and out and slides it a little. Needs a CanvasGroup on the same object.
// Hidden panels do not block clicks. Uses unscaled time, so it works while the game is paused.
[RequireComponent(typeof(CanvasGroup))]
public class UIFade : MonoBehaviour
{
    [SerializeField] bool startVisible = false;
    [SerializeField] float duration = 0.25f;
    [SerializeField] Vector2 slideFrom = new Vector2(0f, -40f);   // offset the panel starts from when it appears

    CanvasGroup group;
    RectTransform rect;
    Vector2 restPosition;
    float visible;          // 0 = hidden, 1 = fully shown
    float target;
    bool initialised;

    public bool IsVisible => target > 0.5f;

    void Init()
    {
        if (initialised) return;
        initialised = true;
        group = GetComponent<CanvasGroup>();
        rect = transform as RectTransform;
        restPosition = rect != null ? rect.anchoredPosition : Vector2.zero;
        visible = startVisible ? 1f : 0f;
        target = visible;
        Apply();
    }

    void Awake()
    {
        Init();
    }

    public void Show()
    {
        Init();
        gameObject.SetActive(true);
        target = 1f;
    }

    public void Hide()
    {
        Init();
        target = 0f;
    }

    // No animation, for a panel that has to be in its final state right away.
    public void SetVisibleImmediate(bool shown)
    {
        Init();
        visible = target = shown ? 1f : 0f;
        Apply();
    }

    void Update()
    {
        if (Mathf.Approximately(visible, target)) return;
        visible = Mathf.MoveTowards(visible, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, duration));
        Apply();
    }

    void Apply()
    {
        float eased = Mathf.SmoothStep(0f, 1f, visible);
        group.alpha = eased;
        group.interactable = visible > 0.95f;
        group.blocksRaycasts = visible > 0.5f;
        if (rect != null) rect.anchoredPosition = restPosition + slideFrom * (1f - eased);
    }
}
