using UnityEngine;

namespace Showrunner.Player
{
    public class GameAudio : ScriptableObject
    {
        public AudioClip[] uiHover;
        public AudioClip[] uiClick;
        public AudioClip[] uiToggle;
        public AudioClip[] uiSelect;

        public AudioClip[] checkpoint;
        public AudioClip[] finish;
        public AudioClip[] countdownTick;
        public AudioClip[] countdownGo;

        [Range(0f, 1f)] public float ambienceVolume = 0.35f;

        static GameAudio instance;
        static bool looked;
        static AudioSource oneShots;

        public static GameAudio Instance
        {
            get
            {
                if (!looked) { instance = Resources.Load<GameAudio>("GameAudio"); looked = true; }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            looked = false;
            oneShots = null;
        }

        public static AudioClip Pick(AudioClip[] set) =>
            set == null || set.Length == 0 ? null : set[Random.Range(0, set.Length)];

        public static void Play2D(AudioClip[] set, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = Pick(set);
            if (clip == null) return;
            if (oneShots == null)
            {
                var go = new GameObject("GameAudio_2D");
                DontDestroyOnLoad(go);
                oneShots = go.AddComponent<AudioSource>();
                oneShots.playOnAwake = false;
                oneShots.spatialBlend = 0f;
                oneShots.ignoreListenerPause = true;
            }
            oneShots.pitch = pitch;
            oneShots.PlayOneShot(clip, volume);
        }

        public static void UiHover() { if (Instance != null) Play2D(Instance.uiHover, 0.18f, Random.Range(1.05f, 1.15f)); }
        public static void UiClick() { if (Instance != null) Play2D(Instance.uiClick, 0.5f); }
        public static void UiToggle() { if (Instance != null) Play2D(Instance.uiToggle, 0.45f); }
        public static void UiSelect() { if (Instance != null) Play2D(Instance.uiSelect, 0.45f); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartAmbience()
        {
            if (Instance == null || Instance.ambienceVolume <= 0f) return;
            AmbientCity.Ensure(Instance.ambienceVolume);
        }
    }
}
