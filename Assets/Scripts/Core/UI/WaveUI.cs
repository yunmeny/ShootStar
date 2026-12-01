using Core.SystemModules;
using UnityEngine;
using UnityEngine.UI;

public class WaveUI : MonoBehaviour
{
    Text waveText;

    private void Awake()
    {
        waveText = GetComponentInChildren<Text>();
    }

    void OnEnable()
    {
        var director = EenemyManager.Instance;
        string mode = director.IsEndless ? "ENDLESS" : "STORY";
        waveText.text = "- " + mode + " / " + director.ProgressLabel + (director.IsBossSection ? " / BOSS" : "") + " -\nSEED " + director.EncounterSeed;
    }
}
