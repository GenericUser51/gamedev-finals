using UnityEngine;

namespace ProjectAscent.Player
{
    public class PlayerCrosshair : MonoBehaviour
    {
        [SerializeField] PlayerMovement movement;
        [SerializeField] bool showCenterDot = true;
        [SerializeField, Min(1f)] float centerDotSize = 4f;
        [SerializeField, Min(0f)] float dotLandingPulse = 3f;
        [SerializeField, Min(0f)] float dotPulseRecovery = 10f;
        [SerializeField, Min(0f)] float landingPulseMinSpeed = 3f;

        float dotPulse;

        void OnEnable()
        {
            if (movement != null)
            {
                movement.Landed += OnLanded;
                movement.HardLanded += OnHardLanded;
            }
        }

        void OnDisable()
        {
            if (movement != null)
            {
                movement.Landed -= OnLanded;
                movement.HardLanded -= OnHardLanded;
            }
        }

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed >= landingPulseMinSpeed)
            {
                dotPulse = Mathf.Max(dotPulse, dotLandingPulse * 0.5f);
            }
        }

        void OnHardLanded(float fallSpeed)
        {
            dotPulse = dotLandingPulse;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f && dotPulse > 0.001f)
            {
                dotPulse = Mathf.Lerp(dotPulse, 0f, 1f - Mathf.Exp(-dotPulseRecovery * dt));
            }
        }

        void OnGUI()
        {
            if (!showCenterDot)
            {
                return;
            }

            float size = centerDotSize + dotPulse;
            float x = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;
            float half = size * 0.5f;

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(x - half - 1f, y - half - 1f, size + 2f, size + 2f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(x - half, y - half, size, size), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
