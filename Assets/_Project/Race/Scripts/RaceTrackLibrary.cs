using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Race
{
    /// <summary>
    /// The tracks for a scene and how races run. Lives in Resources as "RaceTracks", so loading a scene it lists
    /// starts racing there without anything being added to the scene.
    /// </summary>
    [CreateAssetMenu(menuName = "Showrunner/Race Track Library", fileName = "RaceTracks")]
    public class RaceTrackLibrary : ScriptableObject
    {
        public const string ResourceName = "RaceTracks";

        [Tooltip("Scenes that race on these tracks.")]
        public List<string> scenes = new List<string> { "Rooftops" };
        public List<RaceTrack> tracks = new List<RaceTrack>();

        [Header("Timing")]
        [Min(1f)] public float countdownSeconds = 3f;
        [Tooltip("How long the results stay up before the next track starts.")]
        [Min(1f)] public float resultsSeconds = 8f;
        [Tooltip("In multiplayer: how long the others get after the first player finishes.")]
        [Min(5f)] public float finishWaitSeconds = 45f;

        [Header("Looks")]
        public Material barrierMaterial;
        public Material beaconMaterial;
        public Color beaconColor = new Color(0.25f, 0.85f, 1f, 0.9f);
        public Color finishColor = new Color(1f, 0.78f, 0.2f, 0.95f);
        [Min(10f)] public float beaconHeight = 70f;

        public bool UsedIn(string sceneName) => scenes.Contains(sceneName);
    }
}
