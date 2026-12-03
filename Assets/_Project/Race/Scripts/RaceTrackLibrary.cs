using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Race
{
    [CreateAssetMenu(menuName = "Showrunner/Race Track Library", fileName = "RaceTracks")]
    public class RaceTrackLibrary : ScriptableObject
    {
        public const string ResourceName = "RaceTracks";

        public List<string> scenes = new List<string> { "Rooftops" };
        public List<RaceTrack> tracks = new List<RaceTrack>();

        [Min(1f)] public float countdownSeconds = 3f;
        [Min(1f)] public float resultsSeconds = 8f;
        [Min(5f)] public float finishWaitSeconds = 45f;

        public Material barrierMaterial;
        public Material beaconMaterial;
        public Color beaconColor = new Color(0.25f, 0.85f, 1f, 0.9f);
        public Color finishColor = new Color(1f, 0.78f, 0.2f, 0.95f);
        [Min(10f)] public float beaconHeight = 70f;

        public bool UsedIn(string sceneName) => scenes.Contains(sceneName);
    }
}
