using System.Collections;
using TMPro;
using UnityEngine;

// Big banner in the middle of the screen: "WAVE 3" when a wave starts, a red warning when a boss wave
// starts and "WAVE CLEARED" with the bonus when it is over. Uses unscaled time, so it also plays when the game is fast or paused.
public class WaveAnnouncer : MonoBehaviour
{
    [SerializeField] WaveManager waves;
    [SerializeField] CanvasGroup group;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text subtitleText;
    [SerializeField] AudioClip announceSound;
    [SerializeField] AudioClip bossSound;
    [SerializeField] Color waveColor = new Color(0.45f, 0.9f, 1f);
    [SerializeField] Color bossColor = new Color(1f, 0.3f, 0.25f);
    [SerializeField] Color clearColor = new Color(1f, 0.85f, 0.3f);

    Coroutine routine;

    void OnEnable()
    {
        if (waves != null) waves.WaveStarted += OnWaveStarted;
        WaveManager.WaveCleared += OnWaveCleared;
        if (group != null) group.alpha = 0f;
    }

    void OnDisable()
    {
        if (waves != null) waves.WaveStarted -= OnWaveStarted;
        WaveManager.WaveCleared -= OnWaveCleared;
    }

    void OnWaveStarted(int wave)
    {
        if (waves.IsBossWave(wave))
        {
            Play("WARNING", "BOSS INCOMING  -  WAVE " + wave, bossColor, 3.2f, true);
            SoundEffects.Play(bossSound, 0.5f, 0f);
        }
        else
        {
            Play("WAVE " + wave, "Defend the base", waveColor, 2f, false);
            SoundEffects.Play(announceSound, 0.35f, 0f);
        }
    }

    void OnWaveCleared(int wave, int bonus)
    {
        Play("WAVE " + wave + " CLEARED", "Bonus  +$" + bonus, clearColor, 2.2f, false);
    }

    void Play(string title, string subtitle, Color color, float duration, bool shake)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Animate(title, subtitle, color, duration, shake));
    }

    IEnumerator Animate(string title, string subtitle, Color color, float duration, bool shake)
    {
        titleText.text = title;
        subtitleText.text = subtitle;
        titleText.color = color;
        subtitleText.color = Color.Lerp(color, Color.white, 0.55f);
        RectTransform rect = (RectTransform)group.transform;
        Vector2 rest = Vector2.zero;

        float time = 0f;
        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            float t = time / duration;
            float fadeIn = Mathf.Clamp01(t / 0.15f);
            float fadeOut = 1f - Mathf.Clamp01((t - 0.75f) / 0.25f);
            group.alpha = Mathf.Min(fadeIn, fadeOut);

            // zooms in from a bigger size and settles
            float scale = Mathf.Lerp(1.5f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.18f)));
            if (shake) scale *= 1f + Mathf.Sin(time * 14f) * 0.03f;
            rect.localScale = Vector3.one * scale;
            rect.anchoredPosition = rest + (shake && t < 0.3f ? Random.insideUnitCircle * 8f : Vector2.zero);
            yield return null;
        }
        group.alpha = 0f;
        rect.anchoredPosition = rest;
        routine = null;
    }
}
