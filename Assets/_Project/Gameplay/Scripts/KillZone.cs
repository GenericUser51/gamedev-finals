using Showrunner.Player;
using UnityEngine;

namespace Showrunner.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public class KillZone : MonoBehaviour
    {
        [SerializeField] Transform defaultSpawn;

        /// <summary>Raised after the local player is respawned by a kill zone (UI hook).</summary>
        public static event System.Action Respawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Respawned = null;

        public void SetDefaultSpawn(Transform spawn) => defaultSpawn = spawn;

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            CharacterController controller = other.GetComponentInParent<CharacterController>();
            if (controller == null) return;

            var netObj = other.GetComponentInParent<Unity.Netcode.NetworkObject>();
            if (netObj != null && netObj.IsSpawned && !netObj.IsOwner) return;

            Vector3 position;
            Quaternion rotation;
            if (Checkpoint.HasCurrent)
            {
                position = Checkpoint.CurrentPosition;
                rotation = Checkpoint.CurrentRotation;
            }
            else if (defaultSpawn != null)
            {
                position = defaultSpawn.position;
                rotation = defaultSpawn.rotation;
            }
            else return;

            var movement = controller.GetComponent<PlayerMovement>();
            if (movement != null)
            {
                movement.Teleport(position, rotation);
                Respawned?.Invoke();
                return;
            }

            controller.enabled = false;
            controller.transform.SetPositionAndRotation(position, rotation);
            controller.enabled = true;
            Respawned?.Invoke();
        }
    }
}
