using UnityEngine;

public class FinishLine : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        RacePlayer rp = other.GetComponent<RacePlayer>();
        // only RaceManager marks a finish (a crossing in the 1 s after the round closed used to set the flag without
        // ranking the racer → it vanished from the results and was never eliminated)
        if (rp != null && !rp.hasFinished)
        {
            if (RaceManager.Instance != null) RaceManager.Instance.PlayerFinished(rp);
            else rp.hasFinished = true;   // map-editor test play
        }
    }
}
