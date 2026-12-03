using System;
using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Race
{
    [CreateAssetMenu(menuName = "Showrunner/Race Track", fileName = "TRK_NewTrack")]
    public class RaceTrack : ScriptableObject
    {
        [Serializable]
        public struct StartSpot
        {
            public Vector3 position;
            public float yaw;
        }

        [Serializable]
        public struct Checkpoint
        {
            public Vector3 position;
            [Min(0f)] public float ceiling;
            public float yaw;
            [Min(0.5f)] public float radius;
            public string building;
        }

        [Serializable]
        public struct Barrier
        {
            public Vector3 center;
            public Vector3 size;
        }

        public string trackName = "New Track";
        [TextArea(2, 4)] public string description;
        public List<StartSpot> startSpots = new List<StartSpot>();
        public List<Checkpoint> checkpoints = new List<Checkpoint>();
        public List<Barrier> barriers = new List<Barrier>();

        [Min(0f)] public float length;

        public float RouteLength
        {
            get
            {
                if (length > 0f) return length;
                if (checkpoints.Count == 0) return 0f;
                Vector3 previous = startSpots.Count > 0 ? startSpots[0].position : checkpoints[0].position;
                float total = 0f;
                foreach (Checkpoint c in checkpoints)
                {
                    total += Vector3.Distance(Flat(previous), Flat(c.position));
                    previous = c.position;
                }
                return total;
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void OnValidate()
        {
            for (int i = 0; i < checkpoints.Count; i++)
            {
                Checkpoint c = checkpoints[i];
                if (c.radius < 0.5f) c.radius = 3f;
                checkpoints[i] = c;
            }
        }
    }
}
