using UnityEngine;

namespace Showrunner.Player
{
    [DisallowMultipleComponent]
    public class NoWallRun : MonoBehaviour
    {
        public static bool On(Collider collider) =>
            collider != null && collider.TryGetComponent(out NoWallRun _);
    }
}
