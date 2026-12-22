using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Main menu: Play opens the map selection, Settings opens the sound settings, Quit closes the game.
// Panels fade in and out (UIFade). Every button plays a click sound.
public class MainMenu : MonoBehaviour
{
    [SerializeField] string gameSceneName = "Game";
    [SerializeField] string secondMapSceneName = "Game2";

    [Header("Main buttons")]
    [SerializeField] UIFade mainPanel;
    [SerializeField] Button playButton;
    [SerializeField] Button settingsButton;
    [SerializeField] Button quitButton;

    [Header("Map selection")]
    [SerializeField] UIFade mapPanel;
    [SerializeField] Button map1Button;
    [SerializeField] Button map2Button;
    [SerializeField] Button mapBackButton;

    [Header("Settings")]
    [SerializeField] UIFade settingsPanel;
    [SerializeField] Button settingsBackButton;

    [SerializeField] AudioSource clickSound;
    [SerializeField] CanvasGroup screenFade;       // black cover that fades out at the start and in before loading a map

    bool busy;

    void Start()
    {
        Time.timeScale = 1f;

        playButton.onClick.AddListener(() => Click(() => Switch(mainPanel, mapPanel)));
        settingsButton.onClick.AddListener(() => Click(() => Switch(mainPanel, settingsPanel)));
        quitButton.onClick.AddListener(() => ClickThen(QuitGame));

        map1Button.onClick.AddListener(() => ClickThen(() => StartGame(gameSceneName)));
        map2Button.onClick.AddListener(() => ClickThen(() => StartGame(secondMapSceneName)));
        mapBackButton.onClick.AddListener(() => Click(() => Switch(mapPanel, mainPanel)));
        settingsBackButton.onClick.AddListener(() => Click(() => Switch(settingsPanel, mainPanel)));

        mapPanel.SetVisibleImmediate(false);
        settingsPanel.SetVisibleImmediate(false);
        mainPanel.SetVisibleImmediate(false);
        mainPanel.Show();
        if (screenFade != null) StartCoroutine(FadeScreen(1f, 0f, 0.8f));
    }

    void Update()
    {
        // Escape goes back from a sub panel
        if (EscapePressed())
        {
            if (mapPanel.IsVisible) Switch(mapPanel, mainPanel);
            else if (settingsPanel.IsVisible) Switch(settingsPanel, mainPanel);
        }
    }

    void Click(Action action)
    {
        if (busy) return;
        PlayClick();
        action();
    }

    static void Switch(UIFade from, UIFade to)
    {
        from.Hide();
        to.Show();
    }

    void PlayClick()
    {
        if (clickSound != null && clickSound.clip != null) clickSound.Play();
    }

    // Plays the click and waits for it to end. Loading the scene right away cut the sound off.
    void ClickThen(Action action)
    {
        if (busy) return;
        busy = true;
        StartCoroutine(ClickRoutine(action));
    }

    IEnumerator ClickRoutine(Action action)
    {
        float wait = 0.15f;
        if (clickSound != null && clickSound.clip != null)
        {
            clickSound.Play();
            wait = Mathf.Max(wait, clickSound.clip.length);
        }
        if (screenFade != null) yield return FadeScreen(0f, 1f, Mathf.Min(wait, 0.5f));
        else yield return new WaitForSecondsRealtime(wait);

        action();
    }

    IEnumerator FadeScreen(float from, float to, float duration)
    {
        float time = 0f;
        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            screenFade.alpha = Mathf.Lerp(from, to, time / duration);
            yield return null;
        }
        screenFade.alpha = to;
    }

    void StartGame(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    static bool EscapePressed()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#elif ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return false;
#endif
    }
}
