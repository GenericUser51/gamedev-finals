using System;
using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Gameplay
{
    /// <summary>
    /// Run stopwatch. Starts when the player gets control (GameUI calls <see cref="StartTimer"/>) and the HUD
    /// shows <see cref="Elapsed"/>. Pauses with the single-player pause menu because it uses scaled time.
    ///
    /// FOR CHECKPOINT / TIMING LOGIC (Isaiah) — everything goes through <see cref="Current"/>:
    ///   float t   = RunStopwatch.Current.Elapsed;          // seconds since the run started
    ///   float lap = RunStopwatch.Current.Split("CP 1");    // record a split (e.g. in Checkpoint.OnTriggerEnter)
    ///   RunStopwatch.Current.Stop();                       // finish line: freezes the time
    ///   RunStopwatch.Current.AddTime(5f);                  // penalty (+5 s) or bonus (negative)
    ///   RunStopwatch.Current.ResetTimer();                 // back to 00:00.00, not running
    ///   RunStopwatch.Current.SplitRecorded += (split) => { ... };   // react to splits
    ///   RunStopwatch.Current.Finished += (total) => { ... };        // react to Stop()
    /// Checkpoint.Reached / KillZone.Respawned are static events you can hook these calls to.
    /// </summary>
    [DisallowMultipleComponent]
    public class RunStopwatch : MonoBehaviour
    {
        public readonly struct SplitInfo
        {
            public readonly int Index;        // 0-based split number
            public readonly string Label;     // optional name, e.g. checkpoint name
            public readonly float Time;       // total run time when the split was taken
            public readonly float Segment;    // time since the previous split (or since start)

            public SplitInfo(int index, string label, float time, float segment)
            {
                Index = index;
                Label = label;
                Time = time;
                Segment = segment;
            }
        }

        [Tooltip("If on, the stopwatch keeps counting while Time.timeScale is 0 (e.g. single-player pause).")]
        [SerializeField] bool useUnscaledTime;

        static RunStopwatch current;

        /// <summary>The scene's stopwatch. Created automatically on first access if none exists.</summary>
        public static RunStopwatch Current
        {
            get
            {
                if (current == null) current = FindAnyObjectByType<RunStopwatch>();
                if (current == null) current = new GameObject("RunStopwatch").AddComponent<RunStopwatch>();
                return current;
            }
        }

        /// <summary>True if a stopwatch already exists (use to avoid creating one just to read it).</summary>
        public static bool Exists => current != null || FindAnyObjectByType<RunStopwatch>() != null;

        public float Elapsed { get; private set; }
        public bool IsRunning { get; private set; }
        public bool HasStarted { get; private set; }
        public bool IsFinished { get; private set; }
        public IReadOnlyList<SplitInfo> Splits => splits;

        public event Action Started;
        public event Action Paused;
        public event Action Resumed;
        public event Action<float> Finished;          // total time
        public event Action TimerReset;
        public event Action<SplitInfo> SplitRecorded;

        readonly List<SplitInfo> splits = new List<SplitInfo>();

        void Awake()
        {
            if (current != null && current != this)
            {
                Destroy(this);
                return;
            }
            current = this;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        void Update()
        {
            if (!IsRunning) return;
            Elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        }

        /// <summary>Start from zero (clears previous time and splits).</summary>
        public void StartTimer()
        {
            ClearState();
            HasStarted = true;
            IsRunning = true;
            Started?.Invoke();
        }

        public void Pause()
        {
            if (!IsRunning) return;
            IsRunning = false;
            Paused?.Invoke();
        }

        public void Resume()
        {
            if (IsRunning || !HasStarted || IsFinished) return;
            IsRunning = true;
            Resumed?.Invoke();
        }

        /// <summary>Stop for good (finish line). Elapsed stays frozen until <see cref="ResetTimer"/> or <see cref="StartTimer"/>.</summary>
        public void Stop()
        {
            if (!HasStarted || IsFinished) return;
            IsRunning = false;
            IsFinished = true;
            Finished?.Invoke(Elapsed);
        }

        public void ResetTimer()
        {
            ClearState();
            TimerReset?.Invoke();
        }

        /// <summary>Record a split at the current time. Returns the segment time since the previous split.</summary>
        public float Split(string label = null)
        {
            if (!HasStarted) return 0f;
            float previous = splits.Count > 0 ? splits[splits.Count - 1].Time : 0f;
            var info = new SplitInfo(splits.Count, label, Elapsed, Elapsed - previous);
            splits.Add(info);
            SplitRecorded?.Invoke(info);
            return info.Segment;
        }

        /// <summary>Add (penalty) or subtract (bonus) time. Never goes below zero.</summary>
        public void AddTime(float seconds) => Elapsed = Mathf.Max(0f, Elapsed + seconds);

        /// <summary>Formats seconds as mm:ss.ff (e.g. 01:23.45).</summary>
        public static string Format(float seconds)
        {
            int cs = Mathf.FloorToInt(Mathf.Max(0f, seconds) * 100f);
            return $"{cs / 6000:00}:{cs / 100 % 60:00}.{cs % 100:00}";
        }

        void ClearState()
        {
            Elapsed = 0f;
            IsRunning = false;
            HasStarted = false;
            IsFinished = false;
            splits.Clear();
        }
    }
}
