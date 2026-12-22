using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Settings of the main menu: master volume slider and a mute toggle button. Saved with PlayerPrefs (GameSettings).
public class SettingsPanel : MonoBehaviour
{
    [SerializeField] Slider volumeSlider;
    [SerializeField] TMP_Text volumeValueText;
    [SerializeField] Button muteButton;

    void OnEnable()
    {
        volumeSlider.SetValueWithoutNotify(GameSettings.Volume);
        Refresh();
    }

    void Start()
    {
        volumeSlider.onValueChanged.AddListener(value =>
        {
            GameSettings.Volume = value;
            Refresh();
        });
        muteButton.onClick.AddListener(() =>
        {
            GameSettings.Muted = !GameSettings.Muted;
            Refresh();
        });
        Refresh();
    }

    void Refresh()
    {
        volumeValueText.text = Mathf.RoundToInt(GameSettings.Volume * 100f) + "%";
        TMP_Text label = muteButton.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = GameSettings.Muted ? "Sound: OFF" : "Sound: ON";
    }
}
