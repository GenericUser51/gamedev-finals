using System;
using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Gameplay
{
    /// <summary>
    /// The race route and the LOCAL player's progress along it. Used for multiplayer placement (1st / 2nd / 3rd).
    ///
    /// Route order = hierarchy order of the Checkpoint objects (Rooftops: children of "Checkpoints",
    /// CP_BLD_06 first ... CP_BLD_24_Finish last). Reorder them in the Hierarchy to change the route.
    /// The finish is the checkpoint whose name contains "Finish" (or the last one).
    ///
    /// Progress = highest checkpoint index reached (skipping ahead counts) + distance to the next checkpoint.
    /// </summary>
    [DisallowMultipleComponent]
    public class RaceCourse : MonoBehaviour
    {
        [Tooltip("Stop the RunStopwatch when the local player reaches the finish checkpoint.")]
        [SerializeField] bool stopStopwatchAtFinish = true;

        static RaceCourse current;

        public static RaceCourse Current
        {
            get
            {
                if (current == null) current = FindAnyObjectByType<RaceCourse>();
                if (current == null) current = new GameObject("RaceCourse").AddComponent<RaceCourse>();
                return current;
            }
        }

        /// <summary>Raised when the local player reaches the finish. Argument = finish time (seconds).</summary>
        public event Action<float> LocalFinished;

        readonly List<Checkpoint> route = new List<Checkpoint>();
        int finishIndex = -1;

        public IReadOnlyList<Checkpoint> Route { get { EnsureRoute(); return route; } }
        public int CheckpointCount { get { EnsureRoute(); return route.Count; } }

        /// <summary>Index of the furthest checkpoint the local player has reached (-1 = none yet).</summary>
        public int ReachedIndex { get; private set; } = -1;
        public bool Finished { get; private set; }
        public float FinishTime { get; private set; } = -1f;

        void Awake()
        {
            if (current != null && current != this)
            {
                Destroy(this);
                return;
            }
            current = this;
        }

        void OnEnable() => Checkpoint.Reached += OnCheckpointReached;
        void OnDisable() => Checkpoint.Reached -= OnCheckpointReached;

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        public void ResetProgress()
        {
            ReachedIndex = -1;
            Finished = false;
            FinishTime = -1f;
            route.Clear(); // re-read in case the scene changed
        }

        /// <summary>Distance from <paramref name="position"/> to the next checkpoint on the route (0 when finished).</summary>
        public float DistanceToNext(Vector3 position)
        {
            EnsureRoute();
            if (Finished || route.Count == 0) return 0f;
            int next = Mathf.Clamp(ReachedIndex + 1, 0, route.Count - 1);
            return route[next] != null ? Vector3.Distance(position, route[next].transform.position) : 0f;
        }

        void OnCheckpointReached(Checkpoint cp)
        {
            EnsureRoute();
            int index = route.IndexOf(cp);
            if (index < 0 || Finished) return;
            if (index > ReachedIndex) ReachedIndex = index;

            if (index == finishIndex)
            {
                Finished = true;
                var sw = RunStopwatch.Current;
                FinishTime = sw.Elapsed;
                if (stopStopwatchAtFinish) sw.Stop();
                LocalFinished?.Invoke(FinishTime);
            }
        }

        void EnsureRoute()
        {
            if (route.Count > 0) return;
            route.AddRange(FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            route.Sort((a, b) => CompareHierarchy(a.transform, b.transform));

            finishIndex = route.Count - 1;
            for (int i = 0; i < route.Count; i++)
                if (route[i].name.IndexOf("Finish", StringComparison.OrdinalIgnoreCase) >= 0) finishIndex = i;
        }

        // Orders transforms the way they appear in the Hierarchy window.
        static int CompareHierarchy(Transform a, Transform b)
        {
            List<int> pa = SiblingPath(a), pb = SiblingPath(b);
            for (int i = 0; i < Mathf.Min(pa.Count, pb.Count); i++)
                if (pa[i] != pb[i]) return pa[i].CompareTo(pb[i]);
            return pa.Count.CompareTo(pb.Count);
        }

        static List<int> SiblingPath(Transform t)
        {
            var path = new List<int>();
            for (; t != null; t = t.parent) path.Insert(0, t.GetSiblingIndex());
            return path;
        }
    }
}
