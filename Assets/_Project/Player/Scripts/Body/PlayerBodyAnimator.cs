using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace Showrunner.Player
{
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(MovementOrder.Body)]
    public class PlayerBodyAnimator : MonoBehaviour
    {
        [SerializeField] GameObject preferredModel;
        [SerializeField] GameObject modelPrefab;
        [SerializeField] RuntimeAnimatorController controller;
        [SerializeField] float eyesBelowCamera = 0.05f;
        [SerializeField] bool hidePlaceholderCapsule = true;

        [SerializeField] bool showBodyInFirstPerson = true;
        [SerializeField] float neckBehindCamera = 0.22f;
        [SerializeField] float maxBodyShift = 0.6f;
        [SerializeField] float maxWallRunShift = 1.5f;
        [SerializeField] float bodyNearClip = 0.03f;

        [SerializeField] float maxStrafeTurn = 60f;
        [SerializeField] float turnSmoothTime = 0.1f;
        [SerializeField] float maxWallRunTilt = 50f;
        [SerializeField] float wallFootReach = 0.05f;

        [Range(0f, 1f)] [SerializeField] float lookBodyWeight = 0.3f;
        [Range(0f, 1f)] [SerializeField] float lookHeadWeight = 0.8f;
        [Range(0f, 1f)] [SerializeField] float lookClamp = 0.5f;

        [SerializeField] float handSpread = 0.22f;
        [SerializeField] float wristOut = 0.04f;
        [SerializeField] float wristDrop = 0.05f;
        [SerializeField] float gripTilt = 35f;
        [SerializeField] Vector2 mantleRelease = new Vector2(0.6f, 0.95f);
        [Range(0f, 1f)] [SerializeField] float vaultRelease = 0.6f;
        [SerializeField] float relaxedCurl = 22f;
        [SerializeField] float gripCurl = 65f;

        [SerializeField] bool footPlacement = true;
        [SerializeField] LayerMask groundLayers = ~0;
        [SerializeField] float footPlacementMaxSpeed = 1.5f;
        [SerializeField] float footProbe = 0.45f;

        [SerializeField] float remoteSmoothing = 12f;

        static readonly int ModeId = Animator.StringToHash("Mode");
        static readonly int ModeChangedId = Animator.StringToHash("ModeChanged");
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        static readonly int MoveRateId = Animator.StringToHash("MoveRate");
        static readonly int ProgressId = Animator.StringToHash("Progress");
        static readonly int CrouchedId = Animator.StringToHash("Crouched");

        public GameObject ModelPrefab => preferredModel != null ? preferredModel : modelPrefab;
        public RuntimeAnimatorController AnimatorController => controller;

        public bool IsRemoteProxy { get; private set; }
        public PlayerPose Current => state;

        PlayerMovement movement;
        PlayerLook look;
        PlayerCamera view;
        CharacterController characterController;
        PlayerArms arms;
        CinemachineVirtualCameraBase followCamera;
        Transform body, head;
        Animator anim, shadowAnim;
        HandPose[] hands, shadowHands;
        Renderer[] ownRenderers;
        Vector3 shift;
        float feetHeight, sink;
        bool bodySpawned;

        PlayerPose state, remoteTarget;
        bool hasRemoteState;
        bool backwards;
        int mode = -1;

        void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            look = GetComponent<PlayerLook>();
            view = GetComponent<PlayerCamera>();
            characterController = GetComponent<CharacterController>();
            arms = GetComponent<PlayerArms>();
        }

        void Start() => SpawnBody();

        void OnEnable()
        {
            if (body != null) body.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (body != null) body.gameObject.SetActive(false);
            if (arms != null) arms.Hidden = false;
        }

        public void SetRemoteProxy(bool remote)
        {
            if (IsRemoteProxy == remote) return;
            IsRemoteProxy = remote;
            hasRemoteState = false;
            if (!bodySpawned) return;
            Destroy(body.gameObject);
            anim = shadowAnim = null;
            head = null;
            hands = shadowHands = null;
            ownRenderers = null;
            shift = Vector3.zero;
            sink = 0f;
            if (arms != null) arms.Hidden = false;
            mode = -1;
            bodySpawned = false;
            SpawnBody();
        }

        public void ApplyRemoteState(in PlayerPose received)
        {
            remoteTarget = received;
            if (hasRemoteState) return;
            state = received;
            hasRemoteState = true;
        }

        void SpawnBody()
        {
            GameObject prefab = ModelPrefab;
            if (bodySpawned || prefab == null || controller == null) return;
            bodySpawned = true;

            float feetY = feetHeight = MovementUtility.FeetOffset(characterController);
            body = new GameObject("Body").transform;
            body.SetParent(movement.ViewRoot != null ? movement.ViewRoot : transform, false);
            body.localPosition = new Vector3(0f, feetY, 0f);

            bool showOwn = !IsRemoteProxy && showBodyInFirstPerson;
            anim = SpawnModel(prefab, "Model", IsRemoteProxy ? ShadowCastingMode.On
                : showOwn ? ShadowCastingMode.Off : ShadowCastingMode.ShadowsOnly);
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            hands = HandPose.Build(anim);
            if (showOwn && head != null)
            {
                ownRenderers = anim.GetComponentsInChildren<Renderer>(true);
                shadowAnim = SpawnModel(prefab, "ShadowModel", ShadowCastingMode.ShadowsOnly);
                shadowHands = HandPose.Build(shadowAnim);
            }
            FitToEyeHeight(feetY);

            if (!hidePlaceholderCapsule) return;
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.transform.IsChildOf(body)) continue;
                if (r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null && filter.sharedMesh.name == "Capsule")
                    r.enabled = false;
            }
        }

        Animator SpawnModel(GameObject prefab, string modelName, ShadowCastingMode shadows)
        {
            GameObject model = Instantiate(prefab, body, false);
            model.name = modelName;
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = shadows;
            foreach (SkinnedMeshRenderer s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;

            Animator a = model.TryGetComponent(out Animator existing) ? existing : model.AddComponent<Animator>();
            a.runtimeAnimatorController = controller;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            (model.TryGetComponent(out PlayerBodyIK ik) ? ik : model.AddComponent<PlayerBodyIK>()).Owner = this;
            return a;
        }

        void FitToEyeHeight(float feetY)
        {
            if (head == null) return;
            float eyes = body.InverseTransformPoint(head.position).y + 0.1f;
            float standingEye = view != null ? view.StandingEyeHeight : characterController.height * 0.9f;
            float wanted = standingEye - feetY - eyesBelowCamera;
            if (eyes > 0.1f && wanted > 0.1f) body.localScale = Vector3.one * (wanted / eyes);
        }

        void Update()
        {
            if (anim == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (IsRemoteProxy)
            {
                if (!hasRemoteState) return;
                FollowRemote(dt);
            }
            else
            {
                state = movement.Pose;
                state.LookPitch = look != null ? look.Pitch : 0f;
            }

            Orient(dt);
            int next = (int)state.State;
            Drive(anim, next, dt);
            if (shadowAnim != null) Drive(shadowAnim, next, dt);
            mode = next;
        }

        void FollowRemote(float dt)
        {
            float k = 1f - Mathf.Exp(-remoteSmoothing * dt);
            PlayerPose target = remoteTarget;
            bool sameMove = target.State == state.State;
            target.Velocity = Vector3.Lerp(state.Velocity, target.Velocity, k);
            target.LookPitch = Mathf.Lerp(state.LookPitch, target.LookPitch, k);
            if (sameMove) target.Progress = Mathf.Lerp(state.Progress, target.Progress, k);
            state = target;
        }

        void Orient(float dt)
        {
            Vector3 flat = MovementUtility.Flat(state.Velocity);
            float speed = flat.magnitude;
            Vector3 local = transform.InverseTransformDirection(flat);
            backwards = false;
            Quaternion target = transform.rotation;

            switch (state.State)
            {
                case MovementStateId.WallRun:
                    Vector3 along = speed > 0.1f ? flat / speed : MovementUtility.Flat(transform.forward).normalized;
                    Vector3 normal = state.AnchorNormal;
                    float tilt = WallRunTilt(normal, state.Anchor);
                    Vector3 up = Quaternion.AngleAxis(tilt, along) * Vector3.up;
                    if (Vector3.Dot(up, normal) < 0f) up = Quaternion.AngleAxis(-tilt, along) * Vector3.up;
                    target = Quaternion.LookRotation(along, up);
                    break;

                case MovementStateId.Mantle:
                case MovementStateId.Vault:
                    if (state.AnchorNormal.sqrMagnitude > 0.01f) target = Quaternion.LookRotation(-state.AnchorNormal);
                    break;

                case MovementStateId.Slide:
                case MovementStateId.Roll:
                    if (speed > 1f) target = Quaternion.LookRotation(flat);
                    break;

                case MovementStateId.Ground:
                    if (speed > 0.5f)
                    {
                        backwards = local.z < -0.1f;
                        Vector3 dir = backwards ? -local : local;
                        float yaw = Mathf.Clamp(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, -maxStrafeTurn, maxStrafeTurn);
                        target = transform.rotation * Quaternion.Euler(0f, yaw, 0f);
                    }
                    break;
            }

            body.rotation = Quaternion.Slerp(body.rotation, target, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, turnSmoothTime)));
        }

        float WallRunTilt(Vector3 normal, Vector3 contact)
        {
            Vector3 from = transform.position + Vector3.up * characterController.center.y;
            float distance = Mathf.Max(characterController.radius, Vector3.Dot(contact - from, -normal));
            float neck = head != null ? Mathf.Max(0.5f, head.position.y - body.position.y) : 1.4f;
            return Mathf.Min(maxWallRunTilt, Mathf.Asin(Mathf.Clamp01((distance + wallFootReach) / neck)) * Mathf.Rad2Deg);
        }

        void Drive(Animator a, int next, float dt)
        {
            a.SetFloat(SpeedId, MovementUtility.Flat(state.Velocity).magnitude, 0.08f, dt);
            a.SetFloat(VerticalSpeedId, state.Velocity.y);
            a.SetFloat(MoveRateId, backwards ? -1f : 1f);
            a.SetFloat(ProgressId, state.Progress);
            a.SetBool(CrouchedId, state.Crouched);

            if (next == mode) return;
            a.SetInteger(ModeId, next);
            a.SetTrigger(ModeChangedId);
        }

        void LateUpdate()
        {
            if (anim == null) return;
            PoseHands(hands);
            PoseHands(shadowHands);
            if (ownRenderers != null) PlaceOwnBody();
        }

        void PoseHands(HandPose[] set)
        {
            if (set == null) return;
            for (int s = 0; s < set.Length; s++)
            {
                float grip = HandWeight(s == 0 ? -1f : 1f);
                set[s]?.Apply(Mathf.Lerp(relaxedCurl, gripCurl, grip), grip, -state.AnchorNormal, gripTilt);
            }
        }

        void PlaceOwnBody()
        {
            Transform cameraRoot = view != null ? view.CameraRoot : null;
            if (cameraRoot == null) return;

            bool show = state.State != MovementStateId.Roll;
            foreach (Renderer r in ownRenderers)
                if (r != null) r.forceRenderingOff = !show;
            if (arms != null) arms.Hidden = show;
            if (CameraUtility.TryResolve(ref followCamera)) CameraUtility.SetNearClip(followCamera, bodyNearClip);

            head.localScale = Vector3.one * 0.0001f;

            Vector3 forward = MovementUtility.Flat(transform.forward).normalized;
            Vector3 offset = MovementUtility.Flat(cameraRoot.position - forward * neckBehindCamera - head.position);
            float limit = state.State == MovementStateId.WallRun ? Mathf.Max(maxBodyShift, maxWallRunShift) : maxBodyShift;
            shift = Vector3.ClampMagnitude(shift + body.parent.InverseTransformVector(offset), limit);
            shift.y = 0f;
            body.localPosition = new Vector3(shift.x, feetHeight, shift.z);

            sink = Mathf.Max(0f, head.position.y - cameraRoot.position.y);
            body.position += Vector3.down * sink;
        }

        public void ApplyIK(Animator a)
        {
            if (a == anim && ownRenderers != null) a.SetLookAtWeight(0f);
            else ApplyLook(a);
            ApplyHand(a, AvatarIKGoal.LeftHand, -1f);
            ApplyHand(a, AvatarIKGoal.RightHand, 1f);
            ApplyFeet(a);
        }

        void ApplyLook(Animator a)
        {
            bool looks = state.State == MovementStateId.Ground || state.State == MovementStateId.Air ||
                         state.State == MovementStateId.Slide || state.State == MovementStateId.WallRun;
            if (!looks || head == null)
            {
                a.SetLookAtWeight(0f);
                return;
            }
            Vector3 dir = Quaternion.Euler(state.LookPitch, transform.eulerAngles.y, 0f) * Vector3.forward;
            a.SetLookAtWeight(1f, lookBodyWeight, lookHeadWeight, 0f, lookClamp);
            a.SetLookAtPosition(head.position + dir * 10f);
        }

        float HandWeight(float side)
        {
            float p = state.Progress;
            switch (state.State)
            {
                case MovementStateId.Mantle:
                    return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mantleRelease.x, mantleRelease.y, p));
                case MovementStateId.Vault:
                    return side > 0f ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(vaultRelease - 0.15f, vaultRelease, p)) : 0f;
                default:
                    return 0f;
            }
        }

        void ApplyHand(Animator a, AvatarIKGoal goal, float side)
        {
            float weight = HandWeight(side);
            a.SetIKPositionWeight(goal, weight);
            a.SetIKRotationWeight(goal, 0f);
            if (weight <= 0f) return;

            Vector3 into = -state.AnchorNormal;
            Vector3 along = Vector3.Cross(Vector3.up, into).normalized;
            Vector3 target = state.State == MovementStateId.Vault
                ? state.Anchor + into * 0.1f + Vector3.up * 0.02f
                : state.Anchor + along * (side * handSpread) - into * wristOut - Vector3.up * wristDrop;
            a.SetIKPosition(goal, target);
        }

        void ApplyFeet(Animator a)
        {
            bool planted = state.State == MovementStateId.Ground;
            float speed = MovementUtility.Flat(state.Velocity).magnitude;
            float weight = footPlacement && planted ? 1f - Mathf.Clamp01(speed / footPlacementMaxSpeed) : 0f;
            float floor = body.position.y + sink;
            float lowest = 0f;
            PlaceFoot(a, AvatarIKGoal.LeftFoot, weight, floor, ref lowest);
            PlaceFoot(a, AvatarIKGoal.RightFoot, weight, floor, ref lowest);
            if (weight > 0f) a.bodyPosition += Vector3.up * (lowest * weight);
        }

        void PlaceFoot(Animator a, AvatarIKGoal goal, float weight, float floor, ref float lowest)
        {
            a.SetIKPositionWeight(goal, weight);
            a.SetIKRotationWeight(goal, weight);
            if (weight <= 0f) return;

            Vector3 foot = a.GetIKPosition(goal);
            float lift = foot.y - floor;
            Vector3 from = new Vector3(foot.x, floor + footProbe, foot.z);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, footProbe * 2f, groundLayers,
                                 QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform))
                return;

            float offset = hit.point.y - floor;
            lowest = Mathf.Min(lowest, offset);
            a.SetIKPosition(goal, new Vector3(foot.x, hit.point.y + lift, foot.z));
            a.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, hit.normal) * a.GetIKRotation(goal));
        }
    }
}
