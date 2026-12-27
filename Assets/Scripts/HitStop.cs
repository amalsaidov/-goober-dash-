using UnityEngine;

/// A tiny freeze-frame on impacts (bonk). Only when the game runs at normal speed (never fights the pause menu).
public class HitStop : MonoBehaviour
{
    static HitStop _i; float _until = -1f;
    public static void Do(float seconds)
    {
        if (BotSim.Active || Time.timeScale < 0.99f || Opts.ReduceMotion || NetRoom.InRace) return;
        if (_i == null) { var go = new GameObject("HitStop"); DontDestroyOnLoad(go); _i = go.AddComponent<HitStop>(); }
        _i._until = Time.unscaledTime + seconds;
        Time.timeScale = 0.05f;
    }
    void Update()
    {
        if (_until > 0f && Time.unscaledTime >= _until) { _until = -1f; if (Time.timeScale < 0.99f && Time.timeScale > 0.01f) Time.timeScale = 1f; }
    }
}
