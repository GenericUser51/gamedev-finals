using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Puts a character model on the Starter Assets FirstPersonController in place of the grey placeholder capsule,
/// and animates it. Put it on PlayerCapsule and set Model Prefab.
///
/// The model is spawned when the player starts, scaled to the capsule's height with its feet on the capsule's
/// bottom, and turned to face the way the player faces. In first person your own camera only sees its shadow, so
/// it never blocks the view.
///
/// Models without a skeleton (like the Quad.Vertex robot: separate rigid parts) can't play animation clips, so the
/// animation is done here by posing the parts. Parts named like arms swing from the shoulder and the part named
/// "head" turns at the neck; armour pieces sitting on them move with them. The whole body leans, twists, crouches
/// and squashes. Poses for each move:
///   Running:   lean into your movement, arms swing with each step, body bounces and twists a little.
///   Jumping:   arms lift out to the sides; falling, they spread wider.
///   Landing:   a squash, harder for bigger drops.
///   Wall run:  tilts towards the wall, the arm on the wall side reaches out to it.
///   Slide:     low and leaning back, arms trailing behind.
///   Crouch:    lowered and leaning forward a little.
///   Mantle:    arms reach up for the ledge, then push down as you pull up.
///   Looking:   the head tilts up and down with the camera.
/// </summary>
[RequireComponent(typeof(FirstPersonController))]
[DefaultExecutionOrder(60)] // after the movement scripts have updated this frame
public class PlayerModel : MonoBehaviour
{
    [Header("Model")]
    [Tooltip("The model to show as the player.")]
    [SerializeField] GameObject modelPrefab;
    [Tooltip("Turn applied to the model so it faces the player's forward (degrees). The Quad.Vertex robot faces " +
             "backwards (towards -Z), so 180.")]
    [SerializeField] float modelYaw = 180f;
    [Tooltip("How tall the model is made (m). 0 = the capsule's height.")]
    [SerializeField] float modelHeight = 0f;
    [Tooltip("True first person: you see your own body, arms and legs when you look down. The head is hidden from " +
             "your camera (it still casts a shadow), the model is sized so its neck sits just under the camera, and " +
             "the neck stays there however the body leans, so the camera never ends up inside it.")]
    [SerializeField] bool showBodyInFirstPerson = true;
    [Tooltip("How far behind the camera the neck sits (m). More = less of the body in view and less chance of " +
             "seeing inside it; less = more of the chest and arms in view.")]
    [SerializeField] float neckBehindCamera = 0.18f;
    [Tooltip("How far below the camera the neck sits (m).")]
    [SerializeField] float neckBelowCamera = 0.12f;
    [Tooltip("Only used with Show Body In First Person off: your own camera only sees the model's shadow. Turn " +
             "both off to see the whole model, head included (e.g. with a third-person camera).")]
    [SerializeField] bool shadowOnlyInFirstPerson = true;
    [Tooltip("Hide the grey placeholder capsule while a model is shown.")]
    [SerializeField] bool hidePlaceholderCapsule = true;

    [Header("Running")]
    [Tooltip("How far the body leans into your movement at sprint speed (degrees).")]
    [SerializeField] float maxLean = 8f;
    [Tooltip("How far the arms swing forward and back at sprint speed (degrees).")]
    [SerializeField] float armSwing = 35f;
    [Tooltip("Arm swings per second (one each way) when walking slowly, and at sprint speed.")]
    [SerializeField] float slowSwingRate = 0.9f, sprintSwingRate = 1.4f;
    [Tooltip("Below this speed (m/s) the arms hang still.")]
    [SerializeField] float minSwingSpeed = 0.5f;
    [Tooltip("How much the body twists with each step at sprint speed (degrees).")]
    [SerializeField] float stepTwist = 5f;
    [Tooltip("How far the body bounces up on each step at sprint speed (m).")]
    [SerializeField] float stepBounce = 0.04f;

    [Header("Moves")]
    [Tooltip("How far the arms lift out to the sides in the air (degrees); falling spreads them further.")]
    [SerializeField] float airArmSpread = 40f, fallArmSpread = 65f;
    [Tooltip("How far the body tilts towards the wall when wall running (degrees).")]
    [SerializeField] float wallRunTilt = 18f;
    [Tooltip("How far the wall-side arm reaches out to the wall (degrees).")]
    [SerializeField] float wallReach = 75f;
    [Tooltip("How far the body leans back when sliding (degrees) and how much it's lowered (0-1 of full height).")]
    [SerializeField] float slideLeanBack = 20f, slideSquash = 0.6f;
    [Tooltip("How far the body leans forward when crouching (degrees) and how much it's lowered (0-1 of full height).")]
    [SerializeField] float crouchLean = 12f, crouchSquash = 0.65f;
    [Tooltip("How hard the body squashes on landing, per m/s of falling speed, and the most it squashes (0-1).")]
    [SerializeField] float landingSquash = 0.025f, maxLandingSquash = 0.3f;
    [Tooltip("How much the head follows the camera looking up and down (0-1), and the furthest it tilts (degrees).")]
    [SerializeField] float headFollow = 0.6f, maxHeadTilt = 40f;
    [Tooltip("How quickly the body and arms move into each pose (sec). Lower = snappier.")]
    [SerializeField] float poseSmoothTime = 0.1f;

    FirstPersonController fpc;
    CharacterController controller;
    FirstPersonWallRun wallRun;          // optional
    FirstPersonCrouchSlide crouchSlide;  // optional
    FirstPersonMantle mantle;            // optional
    Transform tilt;                      // the whole body: leans, twists, squashes; the model sits under it
    Transform head;                      // optional: the head's pivot at the neck
    Quaternion headRest;
    readonly List<Arm> arms = new List<Arm>();
    Renderer placeholder;

    sealed class Arm
    {
        public Transform Pivot;
        public Quaternion Rest;
        public float Side;               // +1 right, -1 left
        public float Raise, RaiseVelocity; // forward (+) / back (-), degrees
        public float Out, OutVelocity;     // away from the body, degrees
    }

    // Body pose, each smoothed towards its target.
    float pitch, pitchVelocity, roll, rollVelocity, squash = 1f, squashVelocity, bounce;
    float headTilt, headTiltVelocity;
    float swingPhase, swingWeight, swingWeightVelocity;
    float landing = 1f, landingVelocity;   // landing squash, springs back to 1
    float fallSpeed;
    bool wasGrounded = true;

    void Awake()
    {
        fpc = GetComponent<FirstPersonController>();
        controller = GetComponent<CharacterController>();
        wallRun = GetComponent<FirstPersonWallRun>();
        crouchSlide = GetComponent<FirstPersonCrouchSlide>();
        mantle = GetComponent<FirstPersonMantle>();
    }

    void Start()
    {
        if (modelPrefab == null) return;
        SpawnModel();
    }

    // ------------------------------------------------------------------ setup

    void SpawnModel()
    {
        float feetY = controller.center.y - controller.height * 0.5f;

        // Pose around the feet, so the body tips and squashes over them instead of sliding about.
        tilt = new GameObject("ModelTilt").transform;
        tilt.SetParent(transform, false);
        tilt.localPosition = new Vector3(0f, feetY, 0f);

        GameObject model = Instantiate(modelPrefab, tilt, false);
        model.name = "Model";
        model.transform.localRotation = Quaternion.Euler(0f, modelYaw, 0f);

        // Nothing on the model may collide: the CharacterController is the player's only collision.
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;

        // Fit: scale to the wanted height, feet on the capsule's bottom, centred on it.
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;
        Bounds bounds = LocalBounds(renderers, tilt);
        float height = modelHeight > 0f ? modelHeight : controller.height;
        float scale = bounds.size.y > 0.001f ? height / bounds.size.y : 1f;
        model.transform.localScale *= scale;
        bounds = LocalBounds(renderers, tilt);
        model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        SetUpJoints(renderers);

        // True first person: resize so the neck sits just under the camera (the eyes are where the camera is).
        if (showBodyInFirstPerson && head != null && modelHeight <= 0f && fpc.CinemachineCameraTarget != null)
        {
            float neck = tilt.InverseTransformPoint(head.position).y;   // above the feet
            float eye = fpc.CinemachineCameraTarget.transform.localPosition.y - feetY;
            float wanted = eye - neckBelowCamera;
            if (neck > 0.1f && wanted > 0.1f)
            {
                model.transform.localScale *= wanted / neck;
                bounds = LocalBounds(renderers, tilt);
                model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
        }

        foreach (Renderer r in renderers)
        {
            bool onHead = head != null && r.transform.IsChildOf(head);
            if (showBodyInFirstPerson)
                r.shadowCastingMode = onHead ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            else if (shadowOnlyInFirstPerson)
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        if (hidePlaceholderCapsule)
        {
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.transform.IsChildOf(tilt)) continue;
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || filter.sharedMesh.name != "Capsule") continue;
                placeholder = r;
                r.enabled = false;
            }
        }
    }

    // Parts named like arms get a pivot at their top (the shoulder), the head one at its bottom (the neck), so they
    // turn from there. Parts with no skeleton have their origin wherever the artist left it (often the feet), so
    // that can't be used. The pivots are lined up with the player (x right, z forward) whichever way the model faces.
    void SetUpJoints(Renderer[] renderers)
    {
        var armParts = new List<Renderer>();
        Renderer headPart = null;
        foreach (Renderer r in renderers)
        {
            string n = r.name.ToLowerInvariant();
            if (n.Contains("armor") || n.Contains("armour")) continue;
            if (n.Contains("arm")) armParts.Add(r);
            else if (n == "head" || n.EndsWith("_head") || n.StartsWith("head")) headPart = r;
        }
        var claimed = new HashSet<Renderer>(armParts);
        if (headPart != null) claimed.Add(headPart);

        foreach (Renderer part in armParts)
        {
            Bounds b = part.bounds;   // world space, after fitting
            Transform pivot = MakePivot(part, new Vector3(b.center.x, b.max.y - b.size.y * 0.08f, b.center.z), renderers, claimed);
            float across = Vector3.Dot(b.center - transform.position, transform.right);
            arms.Add(new Arm { Pivot = pivot, Rest = pivot.localRotation, Side = across >= 0f ? 1f : -1f });
        }

        if (headPart != null)
        {
            Bounds b = headPart.bounds;
            head = MakePivot(headPart, new Vector3(b.center.x, b.min.y, b.center.z), renderers, claimed);
            headRest = head.localRotation;
        }
    }

    /// <summary>A pivot at <paramref name="at"/> that the part, and any unclaimed armour piece sitting on it, hang from.</summary>
    Transform MakePivot(Renderer part, Vector3 at, Renderer[] renderers, HashSet<Renderer> claimed)
    {
        var pivot = new GameObject(part.name + "_Pivot").transform;
        pivot.SetParent(part.transform.parent, true);
        pivot.SetPositionAndRotation(at, transform.rotation);

        Bounds b = part.bounds;
        Bounds reach = b;
        reach.Expand(0.02f);
        foreach (Renderer other in renderers)
        {
            if (other == part || claimed.Contains(other)) continue;
            if (reach.Contains(other.bounds.center) && other.bounds.size.y < b.size.y * 1.2f)
            {
                other.transform.SetParent(pivot, true);
                claimed.Add(other);
            }
        }
        part.transform.SetParent(pivot, true);
        return pivot;
    }

    static Bounds LocalBounds(Renderer[] renderers, Transform space)
    {
        var b = new Bounds();
        bool any = false;
        foreach (Renderer r in renderers)
        {
            Bounds wb = r.bounds;
            Vector3 c = wb.center, e = wb.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(c.x + ((i & 1) == 0 ? -e.x : e.x), c.y + ((i & 2) == 0 ? -e.y : e.y),
                                         c.z + ((i & 4) == 0 ? -e.z : e.z));
                Vector3 local = space.InverseTransformPoint(corner);
                if (!any) { b = new Bounds(local, Vector3.zero); any = true; }
                else b.Encapsulate(local);
            }
        }
        return b;
    }

    void OnDisable()
    {
        if (placeholder != null) placeholder.enabled = true;
    }

    void OnEnable()
    {
        if (placeholder != null && tilt != null) placeholder.enabled = false;
    }

    // ------------------------------------------------------------------ animation

    void LateUpdate()
    {
        if (tilt == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool mantling = mantle != null && mantle.isActiveAndEnabled && mantle.IsMantling;
        bool grabbing = mantling && mantle.IsGrabbing;
        bool wallRunning = wallRun != null && wallRun.isActiveAndEnabled && wallRun.IsWallRunning;
        int wallSide = wallRunning ? wallRun.WallSide : 0;
        bool sliding = crouchSlide != null && crouchSlide.isActiveAndEnabled && crouchSlide.IsSliding;
        bool crouching = !sliding && crouchSlide != null && crouchSlide.isActiveAndEnabled && crouchSlide.IsCrouching;
        bool grounded = fpc.Grounded;
        bool airborne = !grounded && !wallRunning && !mantling;

        Vector3 velocity = fpc.LastMoveVelocity;
        float vertical = velocity.y;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        float sprint = fpc.SprintSpeed > 0f ? Mathf.Clamp01(speed / fpc.SprintSpeed) : 0f;
        Vector3 local = transform.InverseTransformDirection(velocity);
        float perMs = fpc.SprintSpeed > 0f ? maxLean / fpc.SprintSpeed : 0f;

        // ---- Step rhythm (drives arm swing, twist and bounce)
        bool stepping = grounded && !sliding && !mantling && speed > minSwingSpeed;
        float swingTarget = stepping ? Mathf.Max(sprint, 0.4f) * (crouching ? 0.5f : 1f) : 0f;
        swingWeight = Mathf.SmoothDamp(swingWeight, swingTarget, ref swingWeightVelocity, 0.15f, Mathf.Infinity, dt);
        if (stepping) swingPhase += 2f * Mathf.PI * Mathf.Lerp(slowSwingRate, sprintSwingRate, sprint) * dt;
        if (swingPhase > 2f * Mathf.PI) swingPhase -= 2f * Mathf.PI;
        float swing = Mathf.Sin(swingPhase);

        // ---- Landing squash: a quick squash that springs back.
        if (mantling || wallRunning) fallSpeed = 0f;
        else if (!grounded) fallSpeed = Mathf.Max(0f, -vertical);
        if (grounded && !wasGrounded && fallSpeed > 3f)
            landing = Mathf.Min(landing, 1f - Mathf.Min(fallSpeed * landingSquash, maxLandingSquash));
        if (grounded) fallSpeed = 0f;
        wasGrounded = grounded;
        landing = Mathf.SmoothDamp(landing, 1f, ref landingVelocity, 0.12f, Mathf.Infinity, dt);

        // ---- Body
        float pitchTarget = Mathf.Clamp(local.z * perMs, -maxLean, maxLean);    // lean into movement
        float rollTarget = Mathf.Clamp(-local.x * perMs, -maxLean, maxLean);    // and into strafing
        float squashTarget = 1f;
        if (sliding) { pitchTarget = -slideLeanBack; rollTarget = 0f; squashTarget = slideSquash; }
        else if (crouching) { pitchTarget += crouchLean; squashTarget = crouchSquash; }
        if (wallRunning) rollTarget = -wallSide * wallRunTilt;                  // tip towards the wall
        if (mantling) { pitchTarget = grabbing ? 10f : 25f; rollTarget = 0f; }  // hunch over the ledge
        if (airborne) pitchTarget += vertical > 0f ? -4f : 6f;                  // arch going up, tuck coming down

        pitch = Mathf.SmoothDamp(pitch, pitchTarget, ref pitchVelocity, poseSmoothTime, Mathf.Infinity, dt);
        roll = Mathf.SmoothDamp(roll, rollTarget, ref rollVelocity, poseSmoothTime, Mathf.Infinity, dt);
        squash = Mathf.SmoothDamp(squash, squashTarget, ref squashVelocity, poseSmoothTime, Mathf.Infinity, dt);
        bounce = Mathf.Abs(swing) * stepBounce * swingWeight;

        float yScale = squash * landing;
        float widen = 1f + (1f - yScale) * 0.3f;   // a squashed body bulges out a little
        tilt.localRotation = Quaternion.Euler(pitch, swing * stepTwist * swingWeight, roll);
        tilt.localScale = new Vector3(widen, yScale, widen);
        float feetY = controller.center.y - controller.height * 0.5f;
        tilt.localPosition = new Vector3(0f, feetY + bounce, 0f);

        // True first person: slide the body so the neck stays just behind the camera, however it leans or twists.
        // The legs and feet move instead, which is what you'd see looking down.
        if (showBodyInFirstPerson && head != null)
        {
            Vector3 neck = transform.InverseTransformPoint(head.position);
            Vector3 cameraAt = fpc.CinemachineCameraTarget != null
                ? transform.InverseTransformPoint(fpc.CinemachineCameraTarget.transform.position)
                : Vector3.zero;
            tilt.localPosition += new Vector3(cameraAt.x - neck.x, 0f, cameraAt.z - neckBehindCamera - neck.z);
        }

        // ---- Arms: raise is forward (+) / back (-), out is away from the body.
        foreach (Arm arm in arms)
        {
            float raise = swing * armSwing * swingWeight * arm.Side;
            float spread = 6f;
            if (airborne) { raise = 15f; spread = vertical > 0f ? airArmSpread : fallArmSpread; }
            if (sliding) { raise = -45f; spread = 20f; }
            if (wallRunning && Mathf.Approximately(arm.Side, wallSide)) { raise = 10f; spread = wallReach; }
            if (mantling) { raise = grabbing ? 160f : 70f; spread = 12f; }       // reach up, then push down

            arm.Raise = Mathf.SmoothDamp(arm.Raise, raise, ref arm.RaiseVelocity, poseSmoothTime, Mathf.Infinity, dt);
            arm.Out = Mathf.SmoothDamp(arm.Out, spread, ref arm.OutVelocity, poseSmoothTime, Mathf.Infinity, dt);
            // About the player's right axis a positive angle swings a hanging arm back, so forward is negative; about
            // the forward axis a positive angle swings it towards +x (right), so outward is the arm's side.
            arm.Pivot.localRotation = arm.Rest * Quaternion.Euler(-arm.Raise, 0f, arm.Out * arm.Side);
        }

        // ---- Head: follows the camera looking up and down (the body's own lean taken back out).
        if (head != null)
        {
            float look = 0f;
            if (fpc.CinemachineCameraTarget != null)
                look = Mathf.DeltaAngle(0f, fpc.CinemachineCameraTarget.transform.localEulerAngles.x);
            float target = Mathf.Clamp(look * headFollow - pitch, -maxHeadTilt, maxHeadTilt);
            headTilt = Mathf.SmoothDamp(headTilt, target, ref headTiltVelocity, 0.08f, Mathf.Infinity, dt);
            head.localRotation = headRest * Quaternion.Euler(headTilt, 0f, 0f);
        }
    }
}
