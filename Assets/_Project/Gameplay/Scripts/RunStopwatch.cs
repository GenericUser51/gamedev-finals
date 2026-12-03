using System;
using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Gameplay
{
    [DisallowMultipleComponent]
    public class RunStopwatch : MonoBehaviour
    {
        public readonly struct SplitInfo
        {
            public readonly int Index;
            public readonly string Label;
            public readonly float Time;
            public readonly float Segment;

            public SplitInfo(int index, string label, float time, float segment)
            {
                Index = index;
                Label = label;
                Time = time;
                Segment = segment;
            }
        }

        [SerializeField] bool useUnscaledTime;

        static RunStopwatch current;

        public static RunStopwatch Current
        {
            get
            {
                if (current == null) current = FindAnyObjectByType<RunStopwatch>();
                if (current == null) current = new GameObject("RunStopwatch").AddComponent<RunStopwatch>();
                return current;
            }
        }

        public static bool Exists => current != null || FindAnyObjectByType<RunStopwatch>() != null;

        public float Elapsed { get; private set; }
        public bool IsRunning { get; private set; }
        public bool HasStarted { get; private set; }
        public bool IsFinished { get; private set; }
        public IReadOnlyList<SplitInfo> Splits => splits;

        public event Action Started;
        public event Action Paused;
        public event Action Resumed;
        public event Action<float> Finished;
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

        public float Split(string label = null)
        {
            if (!HasStarted) return 0f;
            float previous = splits.Count > 0 ? splits[splits.Count - 1].Time : 0f;
            var info = new SplitInfo(splits.Count, label, Elapsed, Elapsed - previous);
            splits.Add(info);
            SplitRecorded?.Invoke(info);
            return info.Segment;
        }

        public void AddTime(float seconds) => Elapsed = Mathf.Max(0f, Elapsed + seconds);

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
