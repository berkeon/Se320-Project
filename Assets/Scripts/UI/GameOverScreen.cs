using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Shows the game over panel when the base health reaches zero, and pauses the game.
// Restart reloads the game scene.
public class GameOverScreen : MonoBehaviour
{
    [SerializeField] PlayerBase playerBase;
    [SerializeField] GameObject panel;
    [SerializeField] Button restartButton;
    [SerializeField] Button menuButton;       // back to the main menu (optional)
    [SerializeField] UIFade fade;             // optional: fades the panel in
    [SerializeField] string menuSceneName = "MainMenu";

    void Awake()
    {
        panel.SetActive(false);
        restartButton.onClick.AddListener(Restart);
        if (menuButton != null) menuButton.onClick.AddListener(GoToMenu);
    }

    void OnEnable()
    {
        if (playerBase != null) playerBase.BaseDestroyed += Show;
    }

    void OnDisable()
    {
        if (playerBase != null) playerBase.BaseDestroyed -= Show;
    }

    void Show()
    {
        panel.SetActive(true);
        if (fade != null) fade.Show();
        Time.timeScale = 0f;
    }

    void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void GoToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneName);
    }
}
