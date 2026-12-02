using UnityEngine;

namespace Showrunner.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] Vector3 spawnOffset = Vector3.zero;

        public static bool HasCurrent { get; private set; }
        public static Vector3 CurrentPosition { get; private set; }
        public static Quaternion CurrentRotation { get; private set; }

        /// <summary>Raised whenever the local player touches a checkpoint (UI hook).</summary>
        public static event System.Action<Checkpoint> Reached;

        public Vector3 SpawnPosition => transform.TransformPoint(spawnOffset);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            HasCurrent = false;
            Reached = null;
        }

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<CharacterController>() == null) return;
            var netObj = other.GetComponentInParent<Unity.Netcode.NetworkObject>();
            if (netObj != null && netObj.IsSpawned && !netObj.IsOwner) return;

            SetCurrent(SpawnPosition, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            Reached?.Invoke(this);
        }

        /// <summary>Where the kill zone sends the player back to. Races set this at each of their checkpoints.</summary>
        public static void SetCurrent(Vector3 position, Quaternion rotation)
        {
            HasCurrent = true;
            CurrentPosition = position;
            CurrentRotation = rotation;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
            Gizmos.DrawWireSphere(SpawnPosition + Vector3.up * 0.5f, 0.5f);
        }
    }
}
