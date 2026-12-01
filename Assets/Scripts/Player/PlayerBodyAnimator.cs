using System.Collections.Generic;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gives the first-person player an animated body (a Humanoid model with the PlayerBody Animator Controller) in place
/// of the placeholder capsule. Reads the movement scripts' state each frame and tells the Animator which move is
/// happening: ground, crouch, slide, air, wall run, mantle or landing.
///
/// True first person: the body is drawn with its head collapsed, so looking down shows your legs and arms, and it is
/// shifted each frame so the neck stays just behind the camera, whatever the animation is doing. A second, shadow-only
/// copy keeps the head, so your shadow is whole.
/// </summary>
[RequireComponent(typeof(FirstPersonController))]
[DefaultExecutionOrder(60)]
public class PlayerBodyAnimator : MonoBehaviour
{
    [Header("Model")]
    [Tooltip("A Humanoid model, e.g. Quaternius' UAL1_Standard mannequin.")]
    [SerializeField] GameObject modelPrefab;
    [Tooltip("Used instead of Model Prefab when set, e.g. the robot skinned onto the mannequin's skeleton " +
             "(Tools → Player → Build Robot Body). Left empty, or missing on a checkout without it, the mannequin is used.")]
    [SerializeField] GameObject preferredModel;
    [SerializeField] RuntimeAnimatorController controller;
    [Tooltip("Used instead of Controller when set: the override with the local-only parkour clips (hang, climb-up, " +
             "wall run). Missing on a checkout without them, so the plain controller is used.")]
    [SerializeField] RuntimeAnimatorController preferredController;
    [Tooltip("Eye height below the camera, in metres; the model is scaled to fit. The eyes are taken as the middle " +
             "of a part named \"head\" (the robot's), or a little above the head bone on models without one.")]
    [SerializeField] float eyesBelowCamera = 0.02f;
    [SerializeField] bool hidePlaceholderCapsule = true;

    [Header("First person")]
    [SerializeField] bool showBodyInFirstPerson = true;
    [Tooltip("How far behind the camera the neck sits, so the camera doesn't see inside the body.")]
    [SerializeField] float neckBehindCamera = 0.15f;
    [Tooltip("The furthest the body may be shifted to keep the neck behind the camera.")]
    [SerializeField] float maxBodyShift = 0.6f;
    [Tooltip("Camera near clip plane while the body is shown (m). Anything closer than this to the eye isn't drawn, " +
             "so a big value cuts holes in your own arms and shoulders as they pass the camera. 0 = leave it alone.")]
    [SerializeField] float bodyNearClip = 0.02f;
    [Tooltip("Small rigid parts (armour plates, visor) no bigger than this (m) are hidden for the frames the camera " +
             "is inside them, so you don't see out through their back faces.")]
    [SerializeField] float hideIfCameraInsideSize = 0.7f;

    [Header("Moves")]
    [Tooltip("While wall running the body faces along the wall and tilts away from it so its feet run on the wall. " +
             "The tilt is worked out from the distance to the wall, up to this many degrees.")]
    [SerializeField] float maxWallRunTilt = 50f;
    [Tooltip("How far past the wall surface the feet aim (m), so they plant on it rather than just short of it.")]
    [SerializeField] float wallFootReach = 0.05f;
    [Tooltip("Layers the wall-run foot check looks for walls on.")]
    [SerializeField] LayerMask wallLayers = ~0;
    [Tooltip("Furthest the legs turn towards a sideways move before the body just strafes.")]
    [SerializeField] float maxStrafeTurn = 60f;
    [SerializeField] float turnSmoothTime = 0.1f;
    [Tooltip("Fall speed (m/s) above which a landing plays the landing animation, unless already running fast.")]
    [SerializeField] float hardLandingSpeed = 8f;
    [SerializeField] float landingTime = 0.3f;
    [Tooltip("Time off the ground before the air animation starts (keeps steps and small bumps from triggering it).")]
    [SerializeField] float airDelay = 0.12f;

    [Header("Ledge grab")]
    [Tooltip("Hands are pinned to the ledge edge while hanging and pulling up.")]
    [SerializeField] bool handsOnLedge = true;
    [Tooltip("Distance of each hand from the middle, along the ledge.")]
    [SerializeField] float handSpread = 0.22f;
    [Tooltip("Wrist distance out from the wall face (the fingers reach over the edge onto the top).")]
    [SerializeField] float wristOut = 0.04f;
    [Tooltip("Wrist height below the ledge top.")]
    [SerializeField] float wristDrop = 0.05f;
    [Tooltip("How far the fingers point up over the edge while gripping (degrees above level).")]
    [SerializeField] float gripTilt = 35f;
    [Tooltip("Climb progress (0-1) when the hands start letting go, and when they're fully free.")]
    [SerializeField] Vector2 handRelease = new Vector2(0.6f, 0.95f);

    [Header("Hands")]
    [Tooltip("Finger curl at rest, degrees per knuckle (0 = straight, as in the T-pose).")]
    [SerializeField] float relaxedCurl = 22f;
    [Tooltip("Finger curl while gripping a ledge, degrees per knuckle.")]
    [SerializeField] float gripCurl = 65f;

    FirstPersonController fpc;
    CharacterController characterController;
    FirstPersonWallRun wallRun;
    FirstPersonCrouchSlide crouchSlide;
    FirstPersonMantle mantle;

    Transform body;                       // feet-level pivot for both copies; turned, tilted and shifted
    Animator anim, shadowAnim;
    Transform head;
    Vector3 shift;
    bool onWall;                          // wall running this frame (the body may shift further to reach the wall)
    int mode = -1;
    float airTime, fallSpeed, landTimer;
    bool wasGrounded = true;
    Hand[] hands, shadowHands;
    Renderer[] visibleParts;
    CinemachineVirtualCameraBase followCamera;
    Camera viewCamera;

    // A hand's rest (T-pose) set-up: the wrist's rotation relative to a fingers-forward, back-of-hand-up frame, and
    // each knuckle's rest rotation and the local axis that curls it towards the palm.
    public class Hand
    {
        public Transform Wrist;
        public Quaternion WristOffset;
        public readonly List<(Transform bone, Quaternion rest, Vector3 axis, float amount)> Knuckles =
            new List<(Transform, Quaternion, Vector3, float)>();
    }

    static readonly HumanBodyBones[][] LeftFingers =
    {
        new[] { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal },
        new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
        new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
        new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
        new[] { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
    };
    static readonly HumanBodyBones[][] RightFingers =
    {
        new[] { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal },
        new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
        new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
        new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
        new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
    };

    static readonly int ModeId = Animator.StringToHash("Mode");
    static readonly int ModeChangedId = Animator.StringToHash("ModeChanged");
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
    static readonly int MoveRateId = Animator.StringToHash("MoveRate");

    // Matches PlayerBodySetup.Mode.
    const int Ground = 0, Crouch = 1, Slide = 2, Air = 3, WallRun = 4, Mantle = 5, Land = 6, Hang = 7;
    static readonly int MantleProgressId = Animator.StringToHash("MantleProgress");
    static readonly int WallSideId = Animator.StringToHash("WallSide");
    float wallSide = 1f;                   // +1 wall on the right, -1 on the left (last wall run)

    public bool IsRemoteProxy { get; private set; }
    public int CurrentMode => mode;
    public float CurrentSpeed { get; private set; }
    public float CurrentVerticalSpeed { get; private set; }
    public bool IsMovingBackwards { get; private set; }
    public float CurrentWallSide => wallSide;
    public float CurrentMantleProgress { get; private set; }

    bool bodySpawned;
    int remoteMode;
    float remoteSpeed;
    float remoteVertical;
    bool remoteBackwards;
    float remoteWallSide = 1f;
    float remoteMantleProgress;

    /// <summary>
    /// Switches between local true-first-person view (collapsed head + shadow clone) and remote third-person
    /// proxy view (full body with head and shadows, driven by network state). Call before Start() or anytime.
    /// </summary>
    public void SetRemoteProxy(bool remote)
    {
        if (IsRemoteProxy == remote) return;
        IsRemoteProxy = remote;
        if (!bodySpawned) return;

        // Rebuild body visibility/shadow clone if called after Start().
        if (body != null) Destroy(body.gameObject);
        anim = shadowAnim = null;
        head = null;
        hands = shadowHands = null;
        visibleParts = null;
        mode = -1;
        bodySpawned = false;
        SpawnBody();
    }

    /// <summary>Feeds replicated animation state when acting as a remote player proxy.</summary>
    public void ApplyRemoteState(int nextMode, float speed, float verticalSpeed, bool backwards, float side, float mantleProgress)
    {
        remoteMode = nextMode;
        remoteSpeed = speed;
        remoteVertical = verticalSpeed;
        remoteBackwards = backwards;
        remoteWallSide = side >= 0f ? 1f : -1f;
        remoteMantleProgress = mantleProgress;
    }

    void Awake()
    {
        fpc = GetComponent<FirstPersonController>();
        characterController = GetComponent<CharacterController>();
        wallRun = GetComponent<FirstPersonWallRun>();
        crouchSlide = GetComponent<FirstPersonCrouchSlide>();
        mantle = GetComponent<FirstPersonMantle>();
    }

    void Start() => SpawnBody();

    void SpawnBody()
    {
        if (bodySpawned) return;
        if (preferredModel != null) modelPrefab = preferredModel;
        if (preferredController != null) controller = preferredController;
        if (modelPrefab == null || controller == null) return;
        bodySpawned = true;
        float feetY = characterController.center.y - characterController.height * 0.5f;
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);
        body.localPosition = new Vector3(0f, feetY, 0f);

        anim = Spawn("Model", out Renderer[] visible);
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        hands = SetUpHands(anim);

        // Scale so the eyes are at the camera: you see from the model's head.
        if (head != null && fpc.CinemachineCameraTarget != null)
        {
            float eyeHeight = body.InverseTransformPoint(head.position).y + EyeAboveHeadBone(anim, head);
            float wanted = fpc.CinemachineCameraTarget.transform.localPosition.y - feetY - eyesBelowCamera;
            if (eyeHeight > 0.1f && wanted > 0.1f) body.localScale = Vector3.one * (wanted / eyeHeight);
        }

        if (IsRemoteProxy)
        {
            visibleParts = visible;
            foreach (Renderer r in visible) r.shadowCastingMode = ShadowCastingMode.On;
        }
        else if (showBodyInFirstPerson)
        {
            visibleParts = visible;
            foreach (Renderer r in visible) r.shadowCastingMode = ShadowCastingMode.Off;
            shadowAnim = Spawn("ShadowModel", out Renderer[] shadow);
            shadowHands = SetUpHands(shadowAnim);
            foreach (Renderer r in shadow) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
        else
        {
            foreach (Renderer r in visible) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        if (hidePlaceholderCapsule)
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.transform.IsChildOf(body)) continue;
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && filter.sharedMesh.name == "Capsule") r.enabled = false;
            }
    }

    // Height of the eyes above the head bone, in the body's units. The robot's head is its own part (a box whose
    // middle is about where the visor is), so that is used when there is one; otherwise a little above the bone.
    float EyeAboveHeadBone(Animator a, Transform headBone)
    {
        foreach (SkinnedMeshRenderer r in a.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.sharedMesh == null || !r.name.ToLowerInvariant().Contains("head")) continue;
            Vector3 centre = r.transform.TransformPoint(r.sharedMesh.bounds.center);   // still in the rest pose here
            return body.InverseTransformVector(centre - headBone.position).y;
        }
        return 0.1f;
    }

    Animator Spawn(string name, out Renderer[] renderers)
    {
        GameObject model = Instantiate(modelPrefab, body, false);
        model.name = name;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        renderers = model.GetComponentsInChildren<Renderer>(true);
        foreach (SkinnedMeshRenderer s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            s.updateWhenOffscreen = true;   // the camera is inside the bounds, which can cull it wrongly
        Animator a = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
        a.runtimeAnimatorController = controller;
        a.applyRootMotion = false;
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        (model.GetComponent<PlayerBodyIK>() ?? model.AddComponent<PlayerBodyIK>()).Owner = this;
        return a;
    }

    void Update()
    {
        if (anim == null) return;
        float dt = Time.deltaTime;

        if (IsRemoteProxy)
        {
            UpdateRemote(dt);
            return;
        }

        bool mantling = mantle != null && mantle.isActiveAndEnabled && mantle.IsMantling;
        bool wallRunning = wallRun != null && wallRun.isActiveAndEnabled && wallRun.IsWallRunning;
        bool sliding = crouchSlide != null && crouchSlide.isActiveAndEnabled && crouchSlide.IsSliding;
        bool crouching = !sliding && crouchSlide != null && crouchSlide.isActiveAndEnabled && crouchSlide.IsCrouching;
        bool grounded = fpc.Grounded;

        Vector3 velocity = fpc.LastMoveVelocity;
        float vertical = velocity.y;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        Vector3 local = transform.InverseTransformDirection(velocity);

        // Air time and landing.
        airTime = grounded || wallRunning || mantling ? 0f : airTime + dt;
        if (!grounded && !wallRunning && !mantling) fallSpeed = Mathf.Max(fallSpeed, -vertical);
        else if (wallRunning || mantling) fallSpeed = 0f;
        if (grounded && !wasGrounded)
        {
            if (fallSpeed > hardLandingSpeed && speed < fpc.MoveSpeed * 0.8f && !sliding) landTimer = landingTime;
            fallSpeed = 0f;
        }
        wasGrounded = grounded;
        landTimer = Mathf.Max(0f, landTimer - dt);

        int next =
            mantling ? (mantle.IsGrabbing ? Hang : Mantle) :
            wallRunning ? WallRun :
            sliding ? Slide :
            airTime > airDelay ? Air :
            crouching ? Crouch :
            landTimer > 0f ? Land :
            Ground;

        // Legs face the way you're going (within reason); backwards plays the run in reverse.
        bool backwards = local.z < -0.1f && speed > 0.5f && (next == Ground || next == Crouch);
        Quaternion target;
        onWall = next == WallRun;
        if (onWall)
        {
            // Run on the wall: face along it, tilted away from it about the feet, by however much it takes for the
            // feet to reach it (the neck stays at the camera, so tilting the top away swings the feet in).
            Vector3 normal = wallRun.WallNormal, along = wallRun.WallForward;
            wallSide = Vector3.Dot(Vector3.Cross(Vector3.up, along), -normal) > 0f ? 1f : -1f;   // +1 wall on the right
            float tilt = WallRunTilt(normal);
            Vector3 up = Quaternion.AngleAxis(tilt, along) * Vector3.up;
            if (Vector3.Dot(up, normal) < 0f) up = Quaternion.AngleAxis(-tilt, along) * Vector3.up;   // away from the wall
            target = Quaternion.LookRotation(along, up);
        }
        else
        {
            float targetYaw = 0f;
            if (next == Mantle || next == Hang)
            {
                Vector3 toWall = transform.InverseTransformDirection(-mantle.LedgeNormal);   // square up to the ledge
                if (toWall.sqrMagnitude > 0.01f) targetYaw = Mathf.Atan2(toWall.x, toWall.z) * Mathf.Rad2Deg;
            }
            else if (speed > 0.5f)
            {
                Vector3 dir = backwards ? -local : local;
                targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                if (next != Slide) targetYaw = Mathf.Clamp(targetYaw, -maxStrafeTurn, maxStrafeTurn);
            }
            target = transform.rotation * Quaternion.Euler(0f, targetYaw, 0f);
        }
        body.rotation = Quaternion.Slerp(body.rotation, target, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, turnSmoothTime)));

        float mantleProgress = mantle != null ? mantle.ClimbProgress : 0f;
        CurrentSpeed = speed;
        CurrentVerticalSpeed = vertical;
        IsMovingBackwards = backwards;
        CurrentMantleProgress = mantleProgress;

        Drive(anim, next, speed, vertical, backwards, mantleProgress, dt);
        if (shadowAnim != null) Drive(shadowAnim, next, speed, vertical, backwards, mantleProgress, dt);
        mode = next;
    }

    void UpdateRemote(float dt)
    {
        wallSide = remoteWallSide;
        onWall = remoteMode == WallRun;
        Quaternion target = onWall
            ? transform.rotation * Quaternion.Euler(0f, 0f, remoteWallSide * maxWallRunTilt * 0.6f)
            : transform.rotation;
        body.rotation = Quaternion.Slerp(body.rotation, target, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, turnSmoothTime)));

        Drive(anim, remoteMode, remoteSpeed, remoteVertical, remoteBackwards, remoteMantleProgress, dt);
        mode = remoteMode;
    }

    // Tilt (degrees) that puts the feet on the wall: they're a body-height below the neck, which stays at the camera.
    float WallRunTilt(Vector3 normal)
    {
        float distance = characterController.radius + 0.05f;
        Vector3 from = transform.position + Vector3.up * (characterController.center.y);
        if (Physics.Raycast(from, -normal, out RaycastHit hit, 2f, wallLayers, QueryTriggerInteraction.Ignore) &&
            !hit.collider.transform.IsChildOf(transform))
            distance = hit.distance;
        float neckHeight = head != null ? Mathf.Max(0.5f, body.InverseTransformPoint(head.position).y * body.lossyScale.y) : 1.4f;
        float reach = Mathf.Clamp01((distance + wallFootReach) / neckHeight);
        return Mathf.Min(maxWallRunTilt, Mathf.Asin(reach) * Mathf.Rad2Deg);
    }

    void Drive(Animator a, int next, float speed, float vertical, bool backwards, float mantleProgress, float dt)
    {
        a.SetFloat(SpeedId, speed, 0.08f, dt);
        a.SetFloat(VerticalSpeedId, vertical);
        a.SetFloat(MoveRateId, backwards ? -1f : 1f);
        a.SetFloat(MantleProgressId, mantleProgress);
        a.SetFloat(WallSideId, wallSide);
        if (next != mode)
        {
            a.SetInteger(ModeId, next);
            a.SetTrigger(ModeChangedId);
        }
    }

    float GripWeight()
    {
        if (IsRemoteProxy) return 0f;
        bool mantling = handsOnLedge && mantle != null && mantle.isActiveAndEnabled && mantle.IsMantling;
        if (!mantling) return 0f;
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(handRelease.x, handRelease.y, mantle.ClimbProgress));
    }

    /// <summary>Called from each body model's OnAnimatorIK (via PlayerBodyIK): wrists to the ledge while mantling.</summary>
    public void ApplyIK(Animator a)
    {
        float grip = GripWeight();
        SetHand(a, AvatarIKGoal.LeftHand, -1f, grip);
        SetHand(a, AvatarIKGoal.RightHand, 1f, grip);
    }

    void SetHand(Animator a, AvatarIKGoal goal, float side, float weight)
    {
        a.SetIKPositionWeight(goal, weight);
        a.SetIKRotationWeight(goal, 0f);   // the wrist is turned in LateUpdate, from the hand's own rest frame
        if (weight <= 0f) return;

        Vector3 into = -mantle.LedgeNormal;                           // from the wall face onto the ledge top
        Vector3 along = Vector3.Cross(Vector3.up, into).normalized;   // ledge direction, +right as you face it
        // Wrist just over the face of the wall, under the edge; the fingers reach up over it onto the top.
        Vector3 wrist = mantle.LedgePoint + along * (side * handSpread) - into * wristOut - Vector3.up * wristDrop;
        a.SetIKPosition(goal, wrist);
    }

    // Builds the rest set-up for both hands. Called right after spawning, while the model is still in its T-pose
    // (palms down, fingers straight out).
    public static Hand[] SetUpHands(Animator a)
    {
        Transform root = a.transform;
        var result = new Hand[2];
        for (int s = 0; s < 2; s++)
        {
            Transform wrist = a.GetBoneTransform(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (wrist == null) continue;
            Transform middle = a.GetBoneTransform(s == 0 ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Vector3 fingers = middle != null ? (middle.position - wrist.position).normalized
                                             : (wrist.position - wrist.parent.position).normalized;
            Vector3 back = Vector3.ProjectOnPlane(root.up, fingers).normalized;   // back of the hand, up in the T-pose
            var hand = new Hand
            {
                Wrist = wrist,
                WristOffset = Quaternion.Inverse(Quaternion.LookRotation(fingers, back)) * wrist.rotation,
            };
            foreach (HumanBodyBones[] chain in s == 0 ? LeftFingers : RightFingers)
            {
                bool thumb = chain[0] == HumanBodyBones.LeftThumbProximal || chain[0] == HumanBodyBones.RightThumbProximal;
                for (int i = 0; i < chain.Length; i++)
                {
                    Transform bone = a.GetBoneTransform(chain[i]);
                    if (bone == null) continue;
                    Transform next = i + 1 < chain.Length ? a.GetBoneTransform(chain[i + 1]) : null;
                    Vector3 dir = next != null ? next.position - bone.position
                                : bone.parent != null ? bone.position - bone.parent.position : fingers;
                    // Turning about this axis swings the finger towards the palm (palm faces -back).
                    Vector3 axis = Vector3.Cross(dir.normalized, -back);
                    if (axis.sqrMagnitude < 1e-6f) continue;
                    hand.Knuckles.Add((bone, bone.localRotation, Quaternion.Inverse(bone.rotation) * axis.normalized, thumb ? 0.45f : 1f));
                }
            }
            result[s] = hand;
        }
        return result;
    }

    // Relaxed fingers always; while gripping, fingers curl harder and the wrists turn so the fingers reach up over the
    // ledge with the backs of the hands facing out and up.
    void PoseHands(Hand[] set, float weight)
    {
        Vector3 into = mantle != null ? -mantle.LedgeNormal : transform.forward;
        PoseHands(set, Mathf.Lerp(relaxedCurl, gripCurl, weight), mantle != null ? weight : 0f, into, gripTilt);
    }

    /// <summary>Curls every knuckle by `curl` degrees and, by `weight`, turns the wrists to grip a ledge facing `into`.</summary>
    public static void PoseHands(Hand[] set, float curl, float weight, Vector3 into, float gripTilt)
    {
        if (set == null) return;
        for (int s = 0; s < set.Length; s++)
        {
            Hand hand = set[s];
            if (hand == null) continue;
            foreach (var k in hand.Knuckles)
                k.bone.localRotation = k.rest * Quaternion.AngleAxis(curl * k.amount, k.axis);
            if (weight <= 0f) continue;
            float tilt = gripTilt * Mathf.Deg2Rad;
            Vector3 fingers = into * Mathf.Cos(tilt) + Vector3.up * Mathf.Sin(tilt);
            Vector3 back = Vector3.ProjectOnPlane(Vector3.up, fingers).normalized;
            Quaternion target = Quaternion.LookRotation(fingers, back) * hand.WristOffset;
            hand.Wrist.rotation = Quaternion.Slerp(hand.Wrist.rotation, target, weight);
        }
    }

    void LateUpdate()
    {
        if (anim == null) return;
        float weight = GripWeight();
        PoseHands(hands, weight);
        PoseHands(shadowHands, weight);

        if (IsRemoteProxy || !showBodyInFirstPerson || head == null || fpc.CinemachineCameraTarget == null) return;

        // Collapse the head on the visible copy only (the camera is where the eyes are).
        head.localScale = Vector3.one * 0.0001f;

        // Keep the neck just behind the camera horizontally; the feet stay on the ground.
        Transform cam = fpc.CinemachineCameraTarget.transform;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 wanted = cam.position - forward * neckBehindCamera;
        Vector3 offset = wanted - head.position;
        offset.y = 0f;
        // On a wall the feet swing out to it, so the body may need to move further than usual.
        shift = Vector3.ClampMagnitude(shift + transform.InverseTransformVector(offset), onWall ? Mathf.Max(maxBodyShift, 1.5f) : maxBodyShift);
        float feetY = characterController.center.y - characterController.height * 0.5f;
        body.localPosition = new Vector3(shift.x, feetY, shift.z);

        KeepBodyVisibleUpClose();
    }

    // The near clip plane cuts away anything closer to the eye than it, which shows up as holes in your own arms and
    // shoulders; bring it in close while the body is shown. And a small rigid part the camera ends up inside (an
    // armour plate, say) would be seen from inside, i.e. not at all on one side and as a hollow shell on the other,
    // so it's simply hidden for those frames.
    void KeepBodyVisibleUpClose()
    {
        if (bodyNearClip > 0f)
        {
            if (followCamera == null)
            {
                Transform target = fpc.CinemachineCameraTarget.transform;
                foreach (CinemachineVirtualCameraBase c in FindObjectsByType<CinemachineVirtualCameraBase>(FindObjectsInactive.Exclude))
                    if (c.Follow == target || c.Follow == transform) { followCamera = c; break; }
            }
            // Works with CinemachineCamera and the older CinemachineVirtualCamera (as FirstPersonSprintFov does).
            if (followCamera is CinemachineCamera cam) cam.Lens.NearClipPlane = bodyNearClip;
#pragma warning disable CS0618
            else if (followCamera is CinemachineVirtualCamera legacy) legacy.m_Lens.NearClipPlane = bodyNearClip;
#pragma warning restore CS0618
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null && viewCamera.nearClipPlane > bodyNearClip) viewCamera.nearClipPlane = bodyNearClip;
        }

        if (visibleParts == null || viewCamera == null) return;
        Vector3 eye = viewCamera.transform.position;
        foreach (Renderer r in visibleParts)
        {
            if (r == null) continue;
            Bounds b = r.bounds;
            bool small = b.size.x <= hideIfCameraInsideSize && b.size.y <= hideIfCameraInsideSize && b.size.z <= hideIfCameraInsideSize;
            b.Expand(bodyNearClip * 2f);
            r.forceRenderingOff = small && b.Contains(eye);
        }
    }

    void OnDisable()
    {
        if (body != null) body.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (body != null) body.gameObject.SetActive(true);
    }
}
