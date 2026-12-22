using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

// Pause, 2x speed, sound on/off and back to the menu. The Space key also pauses.
// Speed is Time.timeScale, so enemies, waves and towers all follow it. When the game is over the
// game over screen has already set timeScale to 0, so these buttons are switched off then.
public class GameControls : MonoBehaviour
{
    [SerializeField] PlayerBase playerBase;
    [SerializeField] Button pauseButton;
    [SerializeField] Button speedButton;
    [SerializeField] Button soundButton;
    [SerializeField] Button menuButton;
    [SerializeField] string menuSceneName = "MainMenu";

    bool paused;
    bool fast;
    bool over;

    void OnEnable()
    {
        if (playerBase != null) playerBase.BaseDestroyed += OnGameOver;
    }

    void OnDisable()
    {
        if (playerBase != null) playerBase.BaseDestroyed -= OnGameOver;
    }

    void Start()
    {
        pauseButton.onClick.AddListener(TogglePause);
        speedButton.onClick.AddListener(ToggleSpeed);
        soundButton.onClick.AddListener(ToggleSound);
        menuButton.onClick.AddListener(GoToMenu);
        Apply();
    }

    void Update()
    {
        if (!over && SpacePressed()) TogglePause();
    }

    void TogglePause()
    {
        if (over) return;
        paused = !paused;
        Apply();
    }

    void ToggleSpeed()
    {
        if (over) return;
        fast = !fast;
        Apply();
    }

    void ToggleSound()
    {
        // The mute setting is saved (GameSettings) and stays the same when the scene reloads.
        GameSettings.Muted = !GameSettings.Muted;
        Apply();
    }

    void GoToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneName);
    }

    void OnGameOver()
    {
        over = true;
        pauseButton.interactable = false;
        speedButton.interactable = false;
    }

    void Apply()
    {
        if (!over) Time.timeScale = paused ? 0f : (fast ? 2f : 1f);

        SetLabel(pauseButton, paused ? "Resume" : "Pause");
        SetLabel(speedButton, fast ? "Speed: Fast" : "Speed: Normal");
        SetLabel(soundButton, GameSettings.Muted ? "Sound: Off" : "Sound: On");
    }

    static void SetLabel(Button button, string text)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = text;
    }

    static bool SpacePressed()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space);
#elif ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return false;
#endif
    }
}
