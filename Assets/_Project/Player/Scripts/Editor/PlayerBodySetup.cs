using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Showrunner.Player.Editor
{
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

        static void Configure(ModelImporterClipAnimation clip)
        {
            bool rootMotion = clip.name.Contains("_RM");
            clip.loopTime = clip.name.EndsWith("_Loop");
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
            clip.lockRootHeightY = !rootMotion;
            clip.keepOriginalPositionY = true;
            clip.lockRootPositionXZ = !rootMotion;
            clip.keepOriginalPositionXZ = true;
        }
    }

    public static class PlayerBodySetup
    {
        const string Ual1 = QuaterniusAnimationImport.Folder + "UAL1_Standard.fbx";
        const string Ual2 = QuaterniusAnimationImport.Folder + "UAL2_Standard.fbx";
        const string ControllerPath = "Assets/_Project/Player/Animations/AC_PlayerBody.controller";

        [MenuItem("Tools/Player/Set Up Animated Body")]
        public static void Run()
        {
            EnsureImportSettings(Ual1);
            EnsureImportSettings(Ual2);
            AnimatorController controller = BuildController();
            AttachToPlayer(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("PlayerBody: built " + ControllerPath + " and assigned it to the Player prefab.");
        }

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
                        clips[c.name.Substring(c.name.LastIndexOf('|') + 1)] = c;
            return clips;
        }

        static AnimatorController BuildController()
        {
            Dictionary<string, AnimationClip> clips = LoadClips();
            AnimationClip Clip(string name) =>
                clips.TryGetValue(name, out AnimationClip c) ? c
                    : throw new KeyNotFoundException($"No clip {name}; found: {string.Join(", ", clips.Keys)}");

            MovementProfile profile = AssetDatabase.LoadAssetAtPath<MovementProfile>(PlayerPrefabBuilder.RunnerProfilePath);
            float sprint = profile != null ? profile.runSpeed : 12f;
            float walk = sprint * 0.5f;

            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Mode", AnimatorControllerParameterType.Int);
            ac.AddParameter("ModeChanged", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            ac.AddParameter("MoveRate", AnimatorControllerParameterType.Float);
            ac.AddParameter("Progress", AnimatorControllerParameterType.Float);
            ac.AddParameter("Crouched", AnimatorControllerParameterType.Bool);
            SetDefault(ac, "MoveRate", 1f);

            AnimatorControllerLayer[] layers = ac.layers;
            layers[0].iKPass = true;
            ac.layers = layers;
            AnimatorStateMachine sm = ac.layers[0].stateMachine;

            BlendTree loco = NewTree(ac, "Locomotion");
            AddChild(loco, Clip("Idle_Loop"), 0f, 1f);
            AddChild(loco, Clip("Walk_Loop"), 2f, 1.1f);
            AddChild(loco, Clip("Jog_Fwd_Loop"), walk, 1.25f * walk / 6f);   // faster as you are, so the feet don't slide
            AddChild(loco, Clip("Sprint_Loop"), sprint, 1.3f * sprint / 9f);
            AnimatorState ground = AddState(sm, "Locomotion", loco, 0);
            UseMoveRate(ground);

            BlendTree crouchTree = NewTree(ac, "Crouch");
            AddChild(crouchTree, Clip("Crouch_Idle_Loop"), 0f, 1f);
            AddChild(crouchTree, Clip("Crouch_Fwd_Loop"), 3f, 1.3f);
            AnimatorState crouch = AddState(sm, "Crouch", crouchTree, 1);
            UseMoveRate(crouch);
            Direct(ground, crouch, "Crouched", AnimatorConditionMode.If, 0.15f);
            Direct(crouch, ground, "Crouched", AnimatorConditionMode.IfNot, 0.15f);

            AnimatorState slideStart = AddState(sm, "SlideStart", Clip("Slide_Start"), 2);
            AnimatorState slide = AddState(sm, "Slide", Clip("Slide_Loop"), 3);
            Chain(slideStart, slide, 0.1f);

            AnimatorState jump = AddState(sm, "JumpStart", Clip("Jump_Start"), 4);
            AnimatorState fall = AddState(sm, "Fall", Clip("Jump_Loop"), 5);
            Chain(jump, fall, 0.15f);
            AnimatorStateTransition rejump = fall.AddTransition(jump);
            rejump.AddCondition(AnimatorConditionMode.Greater, 3f, "VerticalSpeed");
            rejump.duration = 0.08f; rejump.hasFixedDuration = true; rejump.hasExitTime = false;

            AnimatorState wallRun = AddState(sm, "WallRun", Clip("Sprint_Loop"), 6);
            wallRun.speed = 1.3f * sprint / 9f;
            AnimatorState mantle = Timed(AddState(sm, "Mantle", Clip("ClimbUp_1m_RM"), 7));
            AnimatorState vault = AddState(sm, "Vault", Clip("Jump_Loop"), 8);
            AnimatorState roll = Timed(AddState(sm, "Roll", Clip("Roll"), 9));

            sm.defaultState = ground;

            FromAny(sm, ground, MovementStateId.Ground, 0.15f, "Crouched", AnimatorConditionMode.IfNot);
            FromAny(sm, crouch, MovementStateId.Ground, 0.15f, "Crouched", AnimatorConditionMode.If);
            FromAny(sm, slideStart, MovementStateId.Slide, 0.08f);
            FromAny(sm, jump, MovementStateId.Air, 0.08f, "VerticalSpeed", AnimatorConditionMode.Greater, 1f);
            FromAny(sm, fall, MovementStateId.Air, 0.2f, "VerticalSpeed", AnimatorConditionMode.Less, 1f);
            FromAny(sm, wallRun, MovementStateId.WallRun, 0.12f);
            FromAny(sm, mantle, MovementStateId.Mantle, 0.1f);
            FromAny(sm, vault, MovementStateId.Vault, 0.06f);
            FromAny(sm, roll, MovementStateId.Roll, 0.05f);

            EditorUtility.SetDirty(ac);
            return ac;
        }

        static void SetDefault(AnimatorController ac, string name, float value)
        {
            AnimatorControllerParameter[] ps = ac.parameters;
            foreach (AnimatorControllerParameter p in ps) if (p.name == name) p.defaultFloat = value;
            ac.parameters = ps;
        }

        static BlendTree NewTree(AnimatorController ac, string name)
        {
            var tree = new BlendTree
            {
                name = name, blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false,
            };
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

        static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, int row)
        {
            AnimatorState s = sm.AddState(name, new Vector3(300f + (row % 2) * 250f, row * 50f));
            s.motion = motion;
            s.writeDefaultValues = true;
            return s;
        }

        static void UseMoveRate(AnimatorState s)
        {
            s.speedParameter = "MoveRate";
            s.speedParameterActive = true;
        }

        static AnimatorState Timed(AnimatorState s)
        {
            s.timeParameter = "Progress";
            s.timeParameterActive = true;
            return s;
        }

        static void Chain(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true; t.exitTime = 0.9f; t.duration = duration; t.hasFixedDuration = true;
        }

        static void Direct(AnimatorState from, AnimatorState to, string param, AnimatorConditionMode condition, float duration)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.AddCondition(condition, 0f, param);
            t.hasExitTime = false; t.duration = duration; t.hasFixedDuration = true;
        }

        static void FromAny(AnimatorStateMachine sm, AnimatorState to, MovementStateId mode, float duration,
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

        static void AttachToPlayer(AnimatorController controller)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Ual1);
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabBuilder.PlayerPrefabPath);
            try
            {
                var body = root.TryGetComponent(out PlayerBodyAnimator existing) ? existing : root.AddComponent<PlayerBodyAnimator>();
                var so = new SerializedObject(body);
                so.FindProperty("modelPrefab").objectReferenceValue = model;
                so.FindProperty("controller").objectReferenceValue = controller;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabBuilder.PlayerPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
