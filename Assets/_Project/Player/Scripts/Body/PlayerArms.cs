using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace Showrunner.Player
{
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(MovementOrder.Arms)]
    public class PlayerArms : MonoBehaviour
    {
        const float MaxStretch = 1.25f;
        const float PlantSnapDistance = 0.04f;

        [SerializeField] Material material;
        [SerializeField] CinemachineVirtualCameraBase followCamera;
        [SerializeField] float nearClip = 0.05f;

        [SerializeField] float upperArmLength = 0.34f;
        [SerializeField] float forearmLength = 0.34f;
        [SerializeField] float armThickness = 0.06f;
        [SerializeField] Vector3 handSize = new Vector3(0.08f, 0.045f, 0.11f);
        [SerializeField] Vector3 shoulder = new Vector3(0.2f, -0.26f, -0.1f);

        [SerializeField] float followRate = 14f;
        [SerializeField] float gripRate = 30f;
        [SerializeField] float sprintSwing = 0.18f;
        [Range(0f, 1f)] [SerializeField] float mantleRelease = 0.75f;
        [Range(0f, 1f)] [SerializeField] float vaultRelease = 0.6f;

        static readonly Vector3 Rest = new Vector3(0.24f, -0.62f, 0.22f);

        sealed class Arm
        {
            public float Side;
            public Transform Upper, Fore, Hand;
            public Vector3 Current;
            public bool Placed;
        }

        /// <summary>Hides the arms, e.g. while the body shows its own.</summary>
        public bool Hidden { get; set; }

        PlayerMovement movement;
        PlayerCamera view;
        Transform cameraRoot, root;
        Arm left, right;
        PlayerPose pose;

        void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            view = GetComponent<PlayerCamera>();
            cameraRoot = view != null ? view.CameraRoot : null;
        }

        void OnEnable()
        {
            if (cameraRoot == null || material == null) return;
            if (root == null) Build();
            root.gameObject.SetActive(true);
            if (CameraUtility.TryResolve(ref followCamera)) CameraUtility.SetNearClip(followCamera, nearClip);
        }

        void OnDisable()
        {
            if (root != null) root.gameObject.SetActive(false);
            if (left != null) left.Placed = right.Placed = false;
        }

        void Build()
        {
            root = new GameObject("FirstPersonArms").transform;
            root.SetParent(cameraRoot, false);
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            left = BuildArm(-1f, cube);
            right = BuildArm(1f, cube);
        }

        Arm BuildArm(float side, Mesh mesh)
        {
            string prefix = side < 0f ? "Left" : "Right";
            return new Arm
            {
                Side = side,
                Upper = Part(prefix + "UpperArm", mesh),
                Fore = Part(prefix + "Forearm", mesh),
                Hand = Part(prefix + "Hand", mesh),
            };
        }

        Transform Part(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void LateUpdate()
        {
            if (root == null) return;
            if (root.gameObject.activeSelf == Hidden) root.gameObject.SetActive(!Hidden);
            if (Hidden)
            {
                left.Placed = right.Placed = false;   // start from their new place next time, not their old one
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            pose = movement.Pose;
            Pose(left, dt);
            Pose(right, dt);
        }

        void Pose(Arm arm, float dt)
        {
            bool gripping = Target(arm.Side, out Vector3 target);
            if (!arm.Placed)
            {
                arm.Current = target;
                arm.Placed = true;
            }
            else if (gripping && (arm.Current - target).sqrMagnitude < PlantSnapDistance * PlantSnapDistance)
            {
                arm.Current = target;
            }
            else
            {
                arm.Current = Vector3.Lerp(arm.Current, target, 1f - Mathf.Exp(-(gripping ? gripRate : followRate) * dt));
            }
            Solve(arm);
        }

        bool Target(float side, out Vector3 target)
        {
            float swing = Mathf.Sin((view != null ? view.StepPhase : 0f) + (side > 0f ? 0f : Mathf.PI));
            Vector3 along = Vector3.Cross(Vector3.up, -pose.AnchorNormal).normalized;

            switch (pose.State)
            {
                case MovementStateId.Mantle when pose.Progress < mantleRelease:
                    target = Local(OnLedge(side, 0.25f, along));
                    return true;

                case MovementStateId.Vault when side > 0f && pose.Progress < vaultRelease:
                    target = Local(OnLedge(0f, 0f, along));
                    return true;

                case MovementStateId.Vault:
                    target = new Vector3(side * 0.32f, -0.32f, 0.32f);
                    return false;

                case MovementStateId.WallRun when Mathf.Approximately(side, pose.WallSide):
                    target = Local(WallRunTouch());
                    return true;

                case MovementStateId.WallRun:
                    target = new Vector3(side * 0.2f, -0.38f, 0.32f + 0.08f * swing);
                    return false;

                case MovementStateId.Ground when pose.HorizontalSpeed > (movement.Profile != null ? movement.Profile.runSpeed * 0.75f : 6.75f):
                    target = new Vector3(side * 0.2f, -0.32f + 0.12f * Mathf.Max(swing, 0f), 0.3f + sprintSwing * swing);
                    return false;

                case MovementStateId.Air:
                    float lift = Mathf.Clamp(pose.Velocity.y * 0.012f, -0.08f, 0.08f);
                    target = new Vector3(side * 0.32f, -0.38f + lift, 0.34f);
                    return false;

                case MovementStateId.Slide:
                    target = side < 0f ? new Vector3(-0.28f, -0.4f, 0.42f) : new Vector3(0.34f, -0.62f, 0.05f);
                    return false;

                case MovementStateId.Roll:
                    target = new Vector3(side * 0.12f, -0.45f, 0.25f);
                    return false;

                default:
                    target = new Vector3(side * Rest.x, Rest.y, Rest.z);
                    return false;
            }
        }

        Vector3 OnLedge(float side, float spread, Vector3 along) =>
            pose.Anchor + along * (side * spread) - pose.AnchorNormal * 0.06f + Vector3.up * 0.03f;

        Vector3 WallRunTouch()
        {
            Vector3 eye = cameraRoot.position;
            Vector3 into = -pose.AnchorNormal;
            float distance = Mathf.Max(0.2f, Vector3.Dot(pose.Anchor - eye, into) - 0.02f);
            Vector3 heading = MovementUtility.Flat(pose.Velocity).normalized;
            return eye + into * distance + heading * 0.35f + Vector3.down * 0.1f;
        }

        Vector3 Local(Vector3 world) => cameraRoot.InverseTransformPoint(world);

        void Solve(Arm arm)
        {
            Vector3 s = new Vector3(shoulder.x * arm.Side, shoulder.y, shoulder.z);
            Vector3 toHand = arm.Current - s;
            float reach = upperArmLength + forearmLength;
            float distance = Mathf.Max(toHand.magnitude, 0.01f);
            float stretch = Mathf.Clamp(distance / (reach * 0.999f), 1f, MaxStretch);
            float a = upperArmLength * stretch, b = forearmLength * stretch;
            distance = Mathf.Min(distance, (a + b) * 0.999f);
            Vector3 dir = toHand.normalized;

            Vector3 hint = new Vector3(arm.Side * 0.6f, -1f, -0.3f);
            Vector3 bend = Vector3.ProjectOnPlane(hint, dir).normalized;
            float alongDir = (a * a - b * b + distance * distance) / (2f * distance);
            float height = Mathf.Sqrt(Mathf.Max(0f, a * a - alongDir * alongDir));
            Vector3 elbow = s + dir * alongDir + bend * height;
            Vector3 hand = s + dir * distance;

            Place(arm.Upper, s, elbow, armThickness);
            Place(arm.Fore, elbow, hand, armThickness * 0.9f);

            Vector3 handDir = (hand - elbow).normalized;
            arm.Hand.localPosition = hand + handDir * (handSize.z * 0.4f);
            arm.Hand.localRotation = Quaternion.LookRotation(handDir, -bend);
            arm.Hand.localScale = handSize;
        }

        static void Place(Transform part, Vector3 from, Vector3 to, float thickness)
        {
            Vector3 segment = to - from;
            part.localPosition = (from + to) * 0.5f;
            part.localRotation = Quaternion.LookRotation(segment, Vector3.up);
            part.localScale = new Vector3(thickness, thickness, segment.magnitude);
        }
    }
}
