using UnityEngine;

namespace Showrunner.FX
{
    public class FollowMainCamera : MonoBehaviour
    {
        Transform target;

        void LateUpdate()
        {
            if (target == null)
            {
                Camera cam = Camera.main;
                if (cam == null) return;
                target = cam.transform;
            }
            transform.position = target.position;
        }
    }
}
