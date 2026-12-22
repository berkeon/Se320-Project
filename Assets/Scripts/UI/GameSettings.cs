using UnityEngine;

// The sound settings that survive scene changes and restarts: master volume and mute.
// The main menu settings panel and the in-game Sound button both use this.
public static class GameSettings
{
    const string VolumeKey = "LastLine.Volume";
    const string MutedKey = "LastLine.Muted";

    public static float Volume
    {
        get { return PlayerPrefs.GetFloat(VolumeKey, 1f); }
        set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); Apply(); }
    }

    public static bool Muted
    {
        get { return PlayerPrefs.GetInt(MutedKey, 0) == 1; }
        set { PlayerPrefs.SetInt(MutedKey, value ? 1 : 0); Apply(); }
    }

    public static void Apply()
    {
        AudioListener.volume = Muted ? 0f : Volume;
    }

    // Runs once when the game starts, so the saved volume is already active in the menu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplyAtStart()
    {
        Apply();
    }
}
