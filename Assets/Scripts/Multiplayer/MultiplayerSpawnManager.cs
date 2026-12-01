using System.Collections.Generic;
using UnityEngine;

namespace RisingTide.Multiplayer
{
    /// <summary>
    /// Resolves player spawn positions for networked clients. Uses explicit spawn points if assigned, or
    /// automatically discovers common scene spawn markers (PlayerStart, KowloonStage/PlayerSpawn, Tower/PlayerSpawn)
    /// and spreads multiple players cleanly side-by-side so they don't spawn overlapping.
    /// </summary>
    public class MultiplayerSpawnManager : MonoBehaviour
    {
        public static MultiplayerSpawnManager Instance { get; private set; }

        [Tooltip("Optional explicit spawn points. Leave empty to auto-discover PlayerStart / PlayerSpawn in the scene.")]
        [SerializeField] List<Transform> spawnPoints = new List<Transform>();
        [Tooltip("Horizontal spacing (m) applied when multiple players share the same spawn point.")]
        [SerializeField] float sharedSpawnSpacing = 1.6f;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static bool TryGetSpawn(ulong clientId, out Vector3 position, out Quaternion rotation)
        {
            if (Instance != null) return Instance.ResolveSpawn(clientId, out position, out rotation);
            return TryFindSceneFallback(clientId, 1.6f, out position, out rotation);
        }

        bool ResolveSpawn(ulong clientId, out Vector3 position, out Quaternion rotation)
        {
            PruneNulls();
            if (spawnPoints.Count > 0)
            {
                int index = (int)(clientId % (ulong)spawnPoints.Count);
                int lap = (int)(clientId / (ulong)spawnPoints.Count);
                Transform anchor = spawnPoints[index];
                Vector3 offset = lap > 0 ? anchor.right * (lap * sharedSpawnSpacing) : Vector3.zero;
                position = anchor.position + offset + Vector3.up * 0.05f;
                rotation = anchor.rotation;
                return true;
            }

            return TryFindSceneFallback(clientId, sharedSpawnSpacing, out position, out rotation);
        }

        void PruneNulls()
        {
            for (int i = spawnPoints.Count - 1; i >= 0; i--)
                if (spawnPoints[i] == null) spawnPoints.RemoveAt(i);
        }

        static bool TryFindSceneFallback(ulong clientId, float spacing, out Vector3 position, out Quaternion rotation)
        {
            Transform anchor = FindNamedTransform("PlayerStart")
                            ?? FindNamedTransform("KowloonStage/PlayerSpawn")
                            ?? FindNamedTransform("Tower/PlayerSpawn")
                            ?? FindNamedTransform("PlayerSpawn");

            if (anchor == null)
            {
                position = Vector3.up * 0.5f + Vector3.right * (clientId * spacing);
                rotation = Quaternion.identity;
                return false;
            }

            // Alternate left/right around the spawn point so players line up neatly.
            float sideOffset = 0f;
            if (clientId > 0)
            {
                int slot = (int)clientId;
                int step = (slot + 1) / 2;
                float sign = (slot % 2 == 1) ? 1f : -1f;
                sideOffset = sign * step * spacing;
            }

            position = anchor.position + anchor.right * sideOffset + Vector3.up * 0.05f;
            rotation = anchor.rotation;
            return true;
        }

        static Transform FindNamedTransform(string path)
        {
            GameObject go = GameObject.Find(path);
            return go != null ? go.transform : null;
        }
    }
}
