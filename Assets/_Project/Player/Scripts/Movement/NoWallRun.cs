using UnityEngine;

namespace Showrunner.Player
{
    /// <summary>
    /// Put on anything players mustn't wall-run along or wall-jump off, such as race barriers. It's still solid:
    /// players just slide along it as they would along any wall.
    /// </summary>
    [DisallowMultipleComponent]
    public class NoWallRun : MonoBehaviour
    {
        public static bool On(Collider collider) =>
            collider != null && collider.TryGetComponent(out NoWallRun _);
    }
}
