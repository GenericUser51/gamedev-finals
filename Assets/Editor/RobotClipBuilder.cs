using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectAscent.EditorTools
{
    public static class RobotClipBuilder
    {
        const string ModelPath = "Assets/Art/Models/RobotChassis.fbx";
        const string OutputFolder = "Assets/Art/Animations";
        const float FrameRate = 30f;
        const float CrouchStrideScale = 0.7f;
        const float LandHoldTime = 0.08f;
        const float LandDuration = 0.4f;

        static readonly string[] PositionProps = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
        static readonly string[] RotationProps = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
        static readonly string[] ScaleProps = { "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" };

        struct BonePose
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
        }

        [MenuItem("Tools/Project Ascent/Build Derived Robot Clips")]
        public static void Build()
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                Debug.LogError("RobotClipBuilder: model not found at " + ModelPath);
                return;
            }

            Dictionary<string, AnimationClip> clips = LoadClips();
            if (!clips.ContainsKey("Walk") || !clips.ContainsKey("Crouch") || !clips.ContainsKey("Idle"))
            {
                Debug.LogError("RobotClipBuilder: Walk, Crouch and Idle clips are required.");
                return;
            }

            EnsureFolder(OutputFolder);

            GameObject rig = Object.Instantiate(model);
            rig.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                List<string> paths = CollectBonePaths(clips["Walk"]);
                Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
                for (int i = 0; i < paths.Count; i++)
                {
                    Transform bone = rig.transform.Find(paths[i]);
                    if (bone != null)
                    {
                        bones.Add(paths[i], bone);
                    }
                }

                AnimationClip crouchWalk = BuildCrouchWalk(rig, bones, clips["Walk"], clips["Crouch"]);
                SaveClip(crouchWalk, "CrouchWalk", true);

                AnimationClip land = BuildLand(rig, bones, clips["Crouch"], clips["Idle"]);
                SaveClip(land, "Land", false);
            }
            finally
            {
                Object.DestroyImmediate(rig);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("RobotClipBuilder: built CrouchWalk and Land in " + OutputFolder);
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            int slash = folder.LastIndexOf('/');
            string parent = folder.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }

        static Dictionary<string, AnimationClip> LoadClips()
        {
            Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
            for (int i = 0; i < assets.Length; i++)
            {
                AnimationClip clip = assets[i] as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview__"))
                {
                    clips[clip.name] = clip;
                }
            }
            return clips;
        }

        static List<string> CollectBonePaths(AnimationClip clip)
        {
            HashSet<string> seen = new HashSet<string>();
            List<string> paths = new List<string>();
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            for (int i = 0; i < bindings.Length; i++)
            {
                if (seen.Add(bindings[i].path))
                {
                    paths.Add(bindings[i].path);
                }
            }
            return paths;
        }

        static Dictionary<string, BonePose> Sample(GameObject rig, Dictionary<string, Transform> bones, AnimationClip clip, float time)
        {
            clip.SampleAnimation(rig, time);
            Dictionary<string, BonePose> pose = new Dictionary<string, BonePose>();
            foreach (KeyValuePair<string, Transform> entry in bones)
            {
                pose[entry.Key] = new BonePose
                {
                    Position = entry.Value.localPosition,
                    Rotation = entry.Value.localRotation,
                    Scale = entry.Value.localScale
                };
            }
            return pose;
        }

        static AnimationClip BuildCrouchWalk(GameObject rig, Dictionary<string, Transform> bones, AnimationClip walk, AnimationClip crouch)
        {
            int frameCount = Mathf.Max(2, Mathf.RoundToInt(walk.length * FrameRate));
            List<Dictionary<string, BonePose>> walkFrames = new List<Dictionary<string, BonePose>>();
            for (int i = 0; i <= frameCount; i++)
            {
                walkFrames.Add(Sample(rig, bones, walk, walk.length * i / frameCount));
            }

            Dictionary<string, BonePose> walkMean = MeanPose(walkFrames, bones.Keys);
            Dictionary<string, BonePose> crouchRest = Sample(rig, bones, crouch, 0f);

            List<Dictionary<string, BonePose>> frames = new List<Dictionary<string, BonePose>>();
            for (int i = 0; i <= frameCount; i++)
            {
                Dictionary<string, BonePose> frame = new Dictionary<string, BonePose>();
                foreach (string path in bones.Keys)
                {
                    BonePose rest = crouchRest[path];
                    BonePose mean = walkMean[path];
                    BonePose sample = walkFrames[i][path];

                    Quaternion delta = Quaternion.Inverse(mean.Rotation) * sample.Rotation;
                    Quaternion scaledDelta = Quaternion.Slerp(Quaternion.identity, delta, CrouchStrideScale);

                    frame[path] = new BonePose
                    {
                        Position = rest.Position + (sample.Position - mean.Position) * CrouchStrideScale,
                        Rotation = rest.Rotation * scaledDelta,
                        Scale = rest.Scale
                    };
                }
                frames.Add(frame);
            }

            return CreateClip(frames, walk.length / frameCount);
        }

        static AnimationClip BuildLand(GameObject rig, Dictionary<string, Transform> bones, AnimationClip crouch, AnimationClip idle)
        {
            Dictionary<string, BonePose> crouchRest = Sample(rig, bones, crouch, 0f);
            Dictionary<string, BonePose> idleRest = Sample(rig, bones, idle, 0f);

            int frameCount = Mathf.Max(2, Mathf.RoundToInt(LandDuration * FrameRate));
            List<Dictionary<string, BonePose>> frames = new List<Dictionary<string, BonePose>>();
            for (int i = 0; i <= frameCount; i++)
            {
                float time = LandDuration * i / frameCount;
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LandHoldTime, LandDuration, time));

                Dictionary<string, BonePose> frame = new Dictionary<string, BonePose>();
                foreach (string path in bones.Keys)
                {
                    BonePose from = crouchRest[path];
                    BonePose to = idleRest[path];
                    frame[path] = new BonePose
                    {
                        Position = Vector3.Lerp(from.Position, to.Position, rise),
                        Rotation = Quaternion.Slerp(from.Rotation, to.Rotation, rise),
                        Scale = Vector3.Lerp(from.Scale, to.Scale, rise)
                    };
                }
                frames.Add(frame);
            }

            return CreateClip(frames, LandDuration / frameCount);
        }

        static Dictionary<string, BonePose> MeanPose(List<Dictionary<string, BonePose>> frames, IEnumerable<string> paths)
        {
            Dictionary<string, BonePose> mean = new Dictionary<string, BonePose>();
            int count = frames.Count - 1;
            foreach (string path in paths)
            {
                Vector3 position = Vector3.zero;
                Vector4 rotation = Vector4.zero;
                Quaternion reference = frames[0][path].Rotation;
                for (int i = 0; i < count; i++)
                {
                    BonePose pose = frames[i][path];
                    position += pose.Position;
                    Quaternion q = pose.Rotation;
                    if (Quaternion.Dot(q, reference) < 0f)
                    {
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    }
                    rotation += new Vector4(q.x, q.y, q.z, q.w);
                }
                rotation.Normalize();
                mean[path] = new BonePose
                {
                    Position = position / count,
                    Rotation = new Quaternion(rotation.x, rotation.y, rotation.z, rotation.w),
                    Scale = frames[0][path].Scale
                };
            }
            return mean;
        }

        static AnimationClip CreateClip(List<Dictionary<string, BonePose>> frames, float frameTime)
        {
            AnimationClip clip = new AnimationClip();
            clip.frameRate = FrameRate;

            List<EditorCurveBinding> bindings = new List<EditorCurveBinding>();
            List<AnimationCurve> curves = new List<AnimationCurve>();

            foreach (string path in frames[0].Keys)
            {
                AnimationCurve[] position = NewCurves(3);
                AnimationCurve[] rotation = NewCurves(4);
                AnimationCurve[] scale = NewCurves(3);

                Quaternion previous = frames[0][path].Rotation;
                for (int i = 0; i < frames.Count; i++)
                {
                    float time = i * frameTime;
                    BonePose pose = frames[i][path];

                    Quaternion q = pose.Rotation;
                    if (Quaternion.Dot(q, previous) < 0f)
                    {
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    }
                    previous = q;

                    AddKey(position, time, pose.Position.x, pose.Position.y, pose.Position.z);
                    AddKey(rotation, time, q.x, q.y, q.z, q.w);
                    AddKey(scale, time, pose.Scale.x, pose.Scale.y, pose.Scale.z);
                }

                AddBindings(bindings, curves, path, PositionProps, position);
                AddBindings(bindings, curves, path, RotationProps, rotation);
                AddBindings(bindings, curves, path, ScaleProps, scale);
            }

            for (int i = 0; i < curves.Count; i++)
            {
                for (int k = 0; k < curves[i].length; k++)
                {
                    curves[i].SmoothTangents(k, 0f);
                }
            }

            AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
            return clip;
        }

        static AnimationCurve[] NewCurves(int count)
        {
            AnimationCurve[] curves = new AnimationCurve[count];
            for (int i = 0; i < count; i++)
            {
                curves[i] = new AnimationCurve();
            }
            return curves;
        }

        static void AddKey(AnimationCurve[] curves, float time, params float[] values)
        {
            for (int i = 0; i < curves.Length; i++)
            {
                curves[i].AddKey(new Keyframe(time, values[i]));
            }
        }

        static void AddBindings(List<EditorCurveBinding> bindings, List<AnimationCurve> curves, string path, string[] props, AnimationCurve[] source)
        {
            for (int i = 0; i < props.Length; i++)
            {
                bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), props[i]));
                curves.Add(source[i]);
            }
        }

        static void SaveClip(AnimationClip clip, string name, bool loop)
        {
            clip.name = name;
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = OutputFolder + "/" + name + ".anim";
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(clip, path);
            }
        }
    }
}
