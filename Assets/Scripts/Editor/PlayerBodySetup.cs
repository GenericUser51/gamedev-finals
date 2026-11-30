using System.Collections.Generic;
using System.IO;
using StarterAssets;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Import settings for Quaternius' Universal Animation Library (CC0): Humanoid rig, Blender axes baked, clips ending
/// in "_Loop" looped, every clip kept in place (the CharacterController moves the player, not the animation).
/// </summary>
public class QuaterniusAnimationImport : AssetPostprocessor
{
    public const string Folder = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (ModelImporter)assetImporter;
        importer.bakeAxisConversion = true;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importCameras = false;
        importer.importLights = false;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips) Configure(clip);
        importer.clipAnimations = clips;
    }

    public static void Configure(ModelImporterClipAnimation clip)
    {
        bool rootMotion = clip.name.Contains("_RM");
        clip.loopTime = clip.name.EndsWith("_Loop");
        clip.lockRootRotation = true;
        clip.keepOriginalOrientation = true;
        // Root-motion clips (climb up, dashes) would carry the body up and away from the capsule, which is already
        // moved by code, so their travel is left out of the pose; the rest keep their own small bobs and dips.
        clip.lockRootHeightY = !rootMotion;
        clip.keepOriginalPositionY = true;
        clip.lockRootPositionXZ = !rootMotion;
        clip.keepOriginalPositionXZ = true;
    }
}

/// <summary>
/// Import settings for local-only parkour clips (Mixamo, in the git-ignored Assets/LocalOnly/MixamoParkour): Humanoid
/// with their own avatar, the clip named after its file, "Idle" clips looped. Climbs keep their travel out of the
/// pose (the mantle code moves the capsule); everything else stays in place.
/// </summary>
public class LocalParkourAnimationImport : AssetPostprocessor
{
    public const string Folder = "Assets/LocalOnly/MixamoParkour/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importCameras = false;
        importer.importLights = false;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (ModelImporter)assetImporter;
        string name = Path.GetFileNameWithoutExtension(assetPath);
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clips.Length == 1 ? name : name + " " + clip.name;   // Mixamo takes are all "mixamo.com"
            bool travels = name.Contains("Climb");
            clip.loopTime = name.Contains("Idle") || name.ToLowerInvariant().Contains("wall_run");
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
            clip.lockRootHeightY = !travels;
            clip.keepOriginalPositionY = true;
            clip.lockRootPositionXZ = !travels;
            clip.keepOriginalPositionXZ = true;
        }
        importer.clipAnimations = clips;
    }
}

/// <summary>
/// Builds the player body's Animator Controller from the Universal Animation Library and puts PlayerBodyAnimator on
/// the PlayerCapsule prefab. Menu: Tools → Player → Set Up Animated Body. Batch mode:
/// -executeMethod PlayerBodySetup.BuildFromCommandLine [-bodyShot path.png]
/// </summary>
public static class PlayerBodySetup
{
    const string Ual1 = QuaterniusAnimationImport.Folder + "UAL1_Standard.fbx";
    const string Ual2 = QuaterniusAnimationImport.Folder + "UAL2_Standard.fbx";
    const string ControllerPath = "Assets/Animations/Player/PlayerBody.controller";
    const string PlayerPrefab = "Assets/Starter Assets/Runtime/FirstPersonController/Prefabs/PlayerCapsule.prefab";

    [MenuItem("Tools/Player/Set Up Animated Body")]
    public static void Run()
    {
        EnsureImportSettings(Ual1);
        EnsureImportSettings(Ual2);
        AnimatorController controller = BuildController();
        AnimatorOverrideController parkour = BuildParkourOverride(controller);
        AttachToPlayer(controller, parkour);
        AssetDatabase.SaveAssets();
        Debug.Log("PlayerBody: set up " + ControllerPath);
    }

    public static void BuildFromCommandLine()
    {
        int code = 0;
        SceneSetup[] scenes = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            Run();
            string shot = Arg("-bodyShot");
            if (!string.IsNullOrEmpty(shot)) PoseSheet(shot);
        }
        catch (System.Exception e) { Debug.LogException(e); code = 1; }
        RestoreScenes(scenes);
        EditorApplication.Exit(code);
    }

    /// <summary>
    /// Reopens the scenes that were open before a batch run, so the editor doesn't next start on the throwaway
    /// scene the check render was made in (Unity reopens whatever was last open).
    /// </summary>
    public static void RestoreScenes(SceneSetup[] scenes)
    {
        try
        {
            if (scenes != null && scenes.Length > 0 && !System.Array.Exists(scenes, s => string.IsNullOrEmpty(s.path)))
                EditorSceneManager.RestoreSceneManagerSetup(scenes);
            else if (LastEditorScene != null)   // batch mode starts on an empty scene: use the one the editor had open
                EditorSceneManager.OpenScene(LastEditorScene, OpenSceneMode.Single);
        }
        catch (System.Exception e) { Debug.LogWarning("Couldn't reopen the previous scenes: " + e.Message); }
    }

    /// <summary>
    /// The scene the editor last had open, read from Library/LastSceneManagerSetup.txt when this class first loads
    /// (before a batch run replaces it). Null if unknown.
    /// </summary>
    static readonly string LastEditorScene = ReadLastEditorScene();

    static string ReadLastEditorScene()
    {
        try
        {
            const string file = "Library/LastSceneManagerSetup.txt";
            if (!File.Exists(file)) return null;
            foreach (string line in File.ReadAllLines(file))
            {
                string t = line.Trim().TrimStart('-').Trim();   // entries look like "- path: Assets/…"
                if (!t.StartsWith("path:")) continue;
                string path = t.Substring(5).Trim();
                if (path.EndsWith(".unity") && File.Exists(path)) return path;
            }
        }
        catch (IOException) { }
        return null;
    }

    // ------------------------------------------------------------------ import

    // The postprocessor covers new imports; this catches files imported before it existed.
    static void EnsureImportSettings(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) throw new FileNotFoundException("Missing animation library", path);
        bool ok = importer.animationType == ModelImporterAnimationType.Human && importer.bakeAxisConversion &&
                  importer.clipAnimations.Length > 0;
        if (!ok) importer.SaveAndReimport();
    }

    static Dictionary<string, AnimationClip> LoadClips()
    {
        var clips = new Dictionary<string, AnimationClip>();
        foreach (string path in new[] { Ual1, Ual2 })
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__"))
                    clips[c.name.Substring(c.name.LastIndexOf('|') + 1)] = c;   // takes can be "Armature|Name"
        return clips;
    }

    // ------------------------------------------------------------------ controller

    // Mode values PlayerBodyAnimator sends; each state group is entered from Any State on the ModeChanged trigger.
    public enum Mode { Ground = 0, Crouch = 1, Slide = 2, Air = 3, WallRun = 4, Mantle = 5, Land = 6, Hang = 7 }

    // Names of the stand-in clips an override can replace.
    const string WallRunRightSlot = "Slot_WallRunRight", WallRunLeftSlot = "Slot_WallRunLeft",
                 HangSlot = "Slot_Hang", ClimbSlot = "Slot_Climb";

    static AnimationClip OwnCopy(AnimatorController ac, AnimationClip source, string name)
    {
        AnimationClip copy = Object.Instantiate(source);
        copy.name = name;
        AssetDatabase.AddObjectToAsset(copy, ac);
        return copy;
    }

    static AnimatorController BuildController()
    {
        Dictionary<string, AnimationClip> clips = LoadClips();
        AnimationClip Clip(string name) =>
            clips.TryGetValue(name, out AnimationClip c) ? c
                : throw new KeyNotFoundException($"No clip {name}; found: {string.Join(", ", clips.Keys)}");

        Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ac.AddParameter("Mode", AnimatorControllerParameterType.Int);
        ac.AddParameter("ModeChanged", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        ac.AddParameter("MoveRate", AnimatorControllerParameterType.Float);   // -1 when moving backwards
        ac.AddParameter("MantleProgress", AnimatorControllerParameterType.Float);   // 0-1 through the climb
        ac.AddParameter("WallSide", AnimatorControllerParameterType.Float);         // +1 wall on the right, -1 left
        SetDefault(ac, "MoveRate", 1f);

        AnimatorControllerLayer[] layers = ac.layers;
        layers[0].iKPass = true;   // hands on the ledge while mantling (PlayerBodyAnimator.ApplyIK)
        ac.layers = layers;
        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        var fpc = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab)?.GetComponent<FirstPersonController>();
        float walk = fpc != null ? fpc.MoveSpeed : 6f, sprint = fpc != null ? fpc.SprintSpeed : 9f;

        // Ground: idle → walk → jog (walk speed) → sprint. The clips are slower than our movement, so the fast end
        // plays a little quicker to keep the feet from skating.
        BlendTree loco = NewTree(ac, "Locomotion", "Speed");
        AddChild(loco, Clip("Idle_Loop"), 0f, 1f);
        AddChild(loco, Clip("Walk_Loop"), 2f, 1.1f);
        AddChild(loco, Clip("Jog_Fwd_Loop"), walk, 1.25f);
        AddChild(loco, Clip("Sprint_Loop"), sprint, 1.3f);
        AnimatorState ground = AddState(sm, "Locomotion", loco, new Vector3(300, 0));
        ground.speedParameter = "MoveRate"; ground.speedParameterActive = true;

        BlendTree crouchTree = NewTree(ac, "Crouch", "Speed");
        AddChild(crouchTree, Clip("Crouch_Idle_Loop"), 0f, 1f);
        AddChild(crouchTree, Clip("Crouch_Fwd_Loop"), 3f, 1.3f);
        AnimatorState crouch = AddState(sm, "Crouch", crouchTree, new Vector3(300, 80));
        crouch.speedParameter = "MoveRate"; crouch.speedParameterActive = true;

        AnimatorState slideStart = AddState(sm, "SlideStart", Clip("Slide_Start"), new Vector3(300, 160));
        AnimatorState slideLoop = AddState(sm, "Slide", Clip("Slide_Loop"), new Vector3(550, 160));
        Chain(slideStart, slideLoop, 0.1f);

        AnimatorState jump = AddState(sm, "JumpStart", Clip("Jump_Start"), new Vector3(300, 240));
        AnimatorState fall = AddState(sm, "Fall", Clip("Jump_Loop"), new Vector3(550, 240));
        Chain(jump, fall, 0.15f);

        // Wall run, hang and climb-up each get their own copy of a stand-in clip, so an override controller can swap
        // in proper parkour clips for just those moves (see BuildParkourOverride).
        // One per side (WallSide: +1 wall on the right, -1 on the left).
        AnimatorState wallRunR = AddState(sm, "WallRunRight", OwnCopy(ac, Clip("Sprint_Loop"), WallRunRightSlot), new Vector3(300, 320));
        AnimatorState wallRunL = AddState(sm, "WallRunLeft", OwnCopy(ac, Clip("Sprint_Loop"), WallRunLeftSlot), new Vector3(550, 320));
        wallRunR.speed = wallRunL.speed = 1.3f;
        AnimatorState hang = AddState(sm, "Hang", OwnCopy(ac, Clip("NinjaJump_Idle_Loop"), HangSlot), new Vector3(550, 400));
        // The climb plays in step with the mantle: its time is the mantle's progress, however long that takes.
        AnimatorState mantle = AddState(sm, "Mantle", OwnCopy(ac, Clip("ClimbUp_1m_RM"), ClimbSlot), new Vector3(300, 400));
        mantle.timeParameter = "MantleProgress"; mantle.timeParameterActive = true;
        AnimatorState land = AddState(sm, "Land", Clip("Jump_Land"), new Vector3(300, 480));
        land.speed = 1.4f;

        sm.defaultState = ground;

        FromAny(sm, ground, Mode.Ground, 0.15f);
        FromAny(sm, crouch, Mode.Crouch, 0.15f);
        FromAny(sm, slideStart, Mode.Slide, 0.08f);
        FromAny(sm, jump, Mode.Air, 0.08f, "VerticalSpeed", AnimatorConditionMode.Greater, 1f);
        FromAny(sm, fall, Mode.Air, 0.2f, "VerticalSpeed", AnimatorConditionMode.Less, 1f);
        FromAny(sm, wallRunR, Mode.WallRun, 0.12f, "WallSide", AnimatorConditionMode.Greater, 0f);
        FromAny(sm, wallRunL, Mode.WallRun, 0.12f, "WallSide", AnimatorConditionMode.Less, 0f);
        FromAny(sm, hang, Mode.Hang, 0.08f);
        FromAny(sm, mantle, Mode.Mantle, 0.1f);
        FromAny(sm, land, Mode.Land, 0.05f);

        EditorUtility.SetDirty(ac);
        return ac;
    }

    static void SetDefault(AnimatorController ac, string name, float value)
    {
        AnimatorControllerParameter[] ps = ac.parameters;
        foreach (AnimatorControllerParameter p in ps) if (p.name == name) p.defaultFloat = value;
        ac.parameters = ps;
    }

    static BlendTree NewTree(AnimatorController ac, string name, string param)
    {
        var tree = new BlendTree { name = name, blendParameter = param, blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(tree, ac);
        tree.hideFlags = HideFlags.HideInHierarchy;
        return tree;
    }

    static void AddChild(BlendTree tree, Motion motion, float threshold, float timeScale)
    {
        tree.AddChild(motion, threshold);
        ChildMotion[] children = tree.children;
        children[children.Length - 1].timeScale = timeScale;
        tree.children = children;
    }

    static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, Vector3 position)
    {
        AnimatorState s = sm.AddState(name, position);
        s.motion = motion;
        s.writeDefaultValues = true;
        return s;
    }

    static void Chain(AnimatorState from, AnimatorState to, float duration)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = true; t.exitTime = 0.9f; t.duration = duration; t.hasFixedDuration = true;
    }

    static void FromAny(AnimatorStateMachine sm, AnimatorState to, Mode mode, float duration,
                        string extra = null, AnimatorConditionMode extraMode = AnimatorConditionMode.If, float extraValue = 0f)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(to);
        t.AddCondition(AnimatorConditionMode.If, 0f, "ModeChanged");
        t.AddCondition(AnimatorConditionMode.Equals, (int)mode, "Mode");
        if (extra != null) t.AddCondition(extraMode, extraValue, extra);
        t.duration = duration; t.hasFixedDuration = true; t.hasExitTime = false;
        t.canTransitionToSelf = false;
        t.interruptionSource = TransitionInterruptionSource.Destination;
    }

    // ------------------------------------------------------------------ player

    static void AttachToPlayer(AnimatorController controller, AnimatorOverrideController parkour)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Ual1);
        void Set(PlayerBodyAnimator body)
        {
            var so = new SerializedObject(body);
            so.FindProperty("modelPrefab").objectReferenceValue = model;
            so.FindProperty("controller").objectReferenceValue = controller;
            so.FindProperty("preferredController").objectReferenceValue = parkour;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        try
        {
            Set(root.GetComponent<PlayerBodyAnimator>() ?? root.AddComponent<PlayerBodyAnimator>());
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        // KitTest's player is a plain copy, not the prefab.
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(KitTestScene, OpenSceneMode.Single);
        foreach (GameObject g in scene.GetRootGameObjects())
            foreach (PlayerBodyAnimator body in g.GetComponentsInChildren<PlayerBodyAnimator>(true))
                Set(body);
        EditorSceneManager.SaveScene(scene);
    }

    // ------------------------------------------------------------------ local parkour clips

    const string OverridePath = "Assets/LocalOnly/PlayerBody_Parkour.overrideController";
    const string KitTestScene = "Assets/Scenes/KitTest.unity";

    // Which local clip replaces each stand-in: the first clip whose name contains any of these.
    static readonly Dictionary<string, string[]> ParkourClips = new Dictionary<string, string[]>
    {
        { HangSlot, new[] { "Braced Hanging Idle", "Hanging Idle" } },
        { ClimbSlot, new[] { "Braced Hang Climb", "Freehang Climb", "Climb" } },
        { WallRunRightSlot, new[] { "wall_run_right", "Wall Run Right" } },
        { WallRunLeftSlot, new[] { "wall_run_left", "Wall Run Left" } },
    };

    /// <summary>
    /// An override of the body controller that swaps in the local-only parkour clips (Mixamo) for the hang, climb-up
    /// and wall run. Lives in the git-ignored Assets/LocalOnly; null (and the player uses the plain controller) when
    /// none of those clips are there.
    /// </summary>
    static AnimatorOverrideController BuildParkourOverride(AnimatorController controller)
    {
        var local = new List<AnimationClip>();
        string folder = LocalParkourAnimationImport.Folder.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(folder))
            foreach (string file in Directory.GetFiles(folder, "*.fbx"))
            {
                string path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null && importer.animationType != ModelImporterAnimationType.Human) importer.SaveAndReimport();
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__")) local.Add(c);
            }

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        var oc = new AnimatorOverrideController(controller) { name = "PlayerBody_Parkour" };
        oc.GetOverrides(overrides);
        int used = 0;
        for (int i = 0; i < overrides.Count; i++)
        {
            if (!ParkourClips.TryGetValue(overrides[i].Key.name, out string[] wanted)) continue;
            AnimationClip found = null;
            foreach (string w in wanted)
            {
                found = local.Find(c => c.name.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (found != null) break;
            }
            if (found == null) continue;
            overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, found);
            Debug.Log($"PlayerBody: {overrides[i].Key.name} → {found.name}");
            used++;
        }

        AssetDatabase.DeleteAsset(OverridePath);
        if (used == 0) return null;
        oc.ApplyOverrides(overrides);
        AssetDatabase.CreateAsset(oc, OverridePath);
        return oc;
    }

    // ------------------------------------------------------------------ check render

    // Poses the model in a row (idle, sprint, crouch, slide, jump, fall, mantle, land) and renders it, to check the
    // import (axes, humanoid mapping, materials) without entering Play mode.
    public static void PoseSheet(string file, string modelPath = Ual1)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        Dictionary<string, AnimationClip> clips = LoadClips();
        var states = new List<string> { "Idle_Loop", "Sprint_Loop", "Crouch_Fwd_Loop", "Slide_Loop", "Jump_Start", "Jump_Loop", "ClimbUp_1m_RM", "Jump_Land", "Roll" };
        // Local-only parkour clips too, when they're here.
        string localFolder = LocalParkourAnimationImport.Folder.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(localFolder))
            foreach (string fbx in Directory.GetFiles(localFolder, "*.fbx"))
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbx.Replace('\\', '/')))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__")) { clips[c.name] = c; states.Add(c.name); }
        AnimationMode.StartAnimationMode();
        AnimationMode.BeginSampling();   // one pass: each new pass reverts what the last one posed
        for (int i = 0; i < states.Count; i++)
        {
            // Sampling resets the model's own root, so each stands under a positioned parent.
            var slot = new GameObject("Slot" + i).transform;
            slot.position = new Vector3(i * 1.4f, 0f, 0f);
            slot.rotation = Quaternion.Euler(0f, 150f, 0f);
            GameObject go = Object.Instantiate(model, slot, false);
            var anim = go.GetComponent<Animator>();
            if (i == 0) Debug.Log($"PlayerBody: avatar {(anim.avatar != null ? anim.avatar.name : "none")}, valid {anim.avatar != null && anim.avatar.isValid}, human {anim.avatar != null && anim.avatar.isHuman}");
            AnimationClip clip = clips[states[i]];
            AnimationMode.SampleAnimationClip(go, clip, clip.length * 0.35f);
        }
        AnimationMode.EndSampling();
        var cam = new GameObject("ShotCam").AddComponent<Camera>();
        cam.transform.position = new Vector3((states.Count - 1) * 0.7f, 1.3f, -2.5f - states.Count * 0.55f);
        cam.transform.LookAt(new Vector3((states.Count - 1) * 0.7f, 0.9f, 0f));
        cam.fieldOfView = 40f;
        GameObject.CreatePrimitive(PrimitiveType.Plane).transform.localScale = new Vector3(4f, 1f, 2f);

        ShaderUtil.allowAsyncCompilation = false;
        var rt = new RenderTexture(1600, 600, 24);
        for (int i = 0; i < 2; i++) { cam.targetTexture = rt; cam.Render(); }
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, tex.EncodeToPNG());
        AnimationMode.StopAnimationMode();
        Debug.Log("PlayerBody: rendered " + file);
    }

    static string Arg(string name)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }
}
