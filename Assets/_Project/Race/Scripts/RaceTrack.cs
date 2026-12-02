using System;
using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Race
{
    /// <summary>
    /// One race: where players start, the checkpoints in order (the last one is the finish), and the see-through
    /// barriers that close off everything that isn't on the route. None of it is part of the map: the race manager
    /// builds it when the track starts and removes it when the track changes.
    /// </summary>
    [CreateAssetMenu(menuName = "Showrunner/Race Track", fileName = "TRK_NewTrack")]
    public class RaceTrack : ScriptableObject
    {
        [Serializable]
        public struct StartSpot
        {
            public Vector3 position;
            [Tooltip("Which way the player faces, in degrees round the vertical.")]
            public float yaw;
        }

        [Serializable]
        public struct Checkpoint
        {
            [Tooltip("A point on the roof (or an indoor floor), at floor height.")]
            public Vector3 position;
            [Tooltip("For a checkpoint indoors: how high the ceiling is above the floor, so it can't be taken from the " +
                     "storey or roof above. 0 means it's under open sky.")]
            [Min(0f)] public float ceiling;
            [Tooltip("Which way the player faces when they respawn here.")]
            public float yaw;
            [Min(0.5f)] public float radius;
            [Tooltip("The building it's on, for reference.")]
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

        [Tooltip("How far the route is, roof to roof (metres). If it's 0, the straight lines between checkpoints are used.")]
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
