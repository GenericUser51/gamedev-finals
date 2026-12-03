using Showrunner.Player;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Showrunner.Poster
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class PosterRunnerPose : MonoBehaviour
    {
        [SerializeField] AnimationClip clip;
        [Range(0f, 1f)] [SerializeField] float normalizedTime = 0.25f;
        [SerializeField] bool applyTint = true;
        [SerializeField] bool overrideBodyColor = true;
        [SerializeField] Color bodyColor = new Color(0.95f, 0.94f, 0.91f, 1f);
        [SerializeField] bool overrideAccentColor = true;
        [SerializeField] Color accentColor = new Color(1f, 0.47f, 0.12f, 1f);

        bool dirty = true;

        public AnimationClip Clip
        {
            get => clip;
            set { clip = value; dirty = true; }
        }

        public float NormalizedTime
        {
            get => normalizedTime;
            set { normalizedTime = Mathf.Clamp01(value); dirty = true; }
        }

        public bool OverrideBodyColor
        {
            get => overrideBodyColor;
            set { overrideBodyColor = value; dirty = true; }
        }

        public Color BodyColor
        {
            get => bodyColor;
            set { bodyColor = value; dirty = true; }
        }

        public bool OverrideAccentColor
        {
            get => overrideAccentColor;
            set { overrideAccentColor = value; dirty = true; }
        }

        public Color AccentColor
        {
            get => accentColor;
            set { accentColor = value; dirty = true; }
        }

        public void Configure(AnimationClip poseClip, float time, Color? body, Color? accent, bool tintEnabled = true)
        {
            clip = poseClip;
            normalizedTime = Mathf.Clamp01(time);
            applyTint = tintEnabled;
            overrideBodyColor = body.HasValue;
            if (body.HasValue) bodyColor = body.Value;
            overrideAccentColor = accent.HasValue;
            if (accent.HasValue) accentColor = accent.Value;
            dirty = true;
            ApplyNow();
        }

        void OnEnable()
        {
            dirty = true;
        }

        void OnValidate()
        {
            dirty = true;
        }

        void Update()
        {
            if (!dirty) return;
            ApplyNow();
        }

        public void ApplyNow()
        {
            dirty = false;
            ApplyColors();
            ApplyPose();
        }

        void ApplyColors()
        {
            if (!applyTint) return;
            if (!TryGetComponent(out PlayerTint tint)) tint = gameObject.AddComponent<PlayerTint>();
            tint.SetColors(
                overrideBodyColor ? bodyColor : (Color?)null,
                overrideAccentColor ? accentColor : (Color?)null);
        }

        void ApplyPose()
        {
            if (clip == null) return;
            Animator animator = GetComponentInChildren<Animator>(true);
            if (animator == null) return;

            foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;

            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PlayableGraph graph = PlayableGraph.Create("PosterRunnerPose");
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Pose", animator);
                AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetApplyPlayableIK(false);
                output.SetSourcePlayable(playable);
                float sampleTime = clip.length > 0f ? Mathf.Clamp01(normalizedTime) * clip.length : 0f;
                playable.SetTime(sampleTime);
                graph.Evaluate(0f);
            }
            finally
            {
                if (graph.IsValid()) graph.Destroy();
            }
        }
    }
}
