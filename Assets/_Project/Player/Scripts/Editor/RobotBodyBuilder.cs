using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Showrunner.Player.Editor
{
    /// <summary>
    /// Builds the team's orange robot body from the free "Robot Humanoid low_poly" pack by Quad.Vertex
    /// (https://assetstore.unity.com/packages/3d/characters/robots/robot-humanoid-low-poly-281743).
    ///
    /// The pack's licence doesn't let its files go in this public repo, so each person adds it to their own Asset Store
    /// account and imports it (it lands in Assets/Quad.Vertex). The first time the editor opens with the pack imported,
    /// this builds Assets/Quad.Vertex/Generated/RobotBody.prefab from it: each robot part is skinned onto the Quaternius
    /// mannequin's skeleton (fitted to the robot's proportions) so the player's animations drive it, and RobotColors
    /// paints it. The prefab always gets the same GUID and root ID, which is what Player and NetworkPlayer's
    /// Preferred Model point at, so it simply appears; without the pack they fall back to the mannequin.
    ///
    /// Menu: Tools → Player → Build Robot Body (rebuilds it). Nothing under Assets/Quad.Vertex is committed.
    /// </summary>
    public static class RobotBodyBuilder
    {
        const string RobotPrefab = "Assets/Quad.Vertex/Prefab/Robot_green.prefab";
        const string MannequinModel = QuaterniusAnimationImport.Folder + "UAL1_Standard.fbx";
        const string OutFolder = RobotColors.GeneratedFolder;
        const string OutPrefab = OutFolder + "/RobotBody.prefab";
        const string OutMeshes = OutFolder + "/RobotBody_Meshes.asset";
        const float RobotYaw = 0f;   // both face +z (its left_arm is on the mannequin's left)

        // What the player prefabs' Preferred Model refers to. Keep these fixed.
        const string PrefabGuid = "a1c9ca24a78bf5949946daf28afbfd6e";
        const long RootId = 376238265836212180;

        [MenuItem("Tools/Player/Build Robot Body")]
        public static void Run()
        {
            Build();
            RobotColors.ApplyIfPresent();   // rebuilt materials start from the original palette; repaint them
            Pin();
            Debug.Log("RobotBody: built " + OutPrefab + " from the Quad.Vertex pack");
        }

        public static bool PackImported => AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefab) != null;
        public static bool Built => AssetDatabase.LoadAssetAtPath<GameObject>(OutPrefab) != null;

        /// <summary>Gives the built prefab the GUID and root ID the player prefabs already point at.</summary>
        static void Pin()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutPrefab);
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab, out string guid, out long id))
                throw new System.Exception("RobotBody: couldn't read the new prefab's IDs");
            if (guid == PrefabGuid && id == RootId) return;

            string text = File.ReadAllText(OutPrefab);
            if (id != RootId) text = Regex.Replace(text, $@"(?<![0-9-]){id}(?![0-9])", RootId.ToString());
            if (guid != PrefabGuid)
            {
                AssetDatabase.DeleteAsset(OutPrefab);
                File.WriteAllText(OutPrefab + ".meta",
                    "fileFormatVersion: 2\nguid: " + PrefabGuid + "\nPrefabImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");
            }
            File.WriteAllText(OutPrefab, text);
            AssetDatabase.ImportAsset(OutPrefab, ImportAssetOptions.ForceUpdate);

            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutPrefab);
            if (prefab == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab, out guid, out id) || guid != PrefabGuid || id != RootId)
                throw new System.Exception($"RobotBody: the prefab's IDs didn't stick ({guid} / {id})");
        }
        struct Segment
        {
            public Transform Bone; public Vector3 A, B;
            public float Distance(Vector3 p)
            {
                Vector3 ab = B - A;
                float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - A, ab) / ab.sqrMagnitude) : 0f;
                return Vector3.Distance(p, A + ab * t);
            }
        }

        static GameObject Build()
        {
            var robotAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefab);
            var mannequinAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MannequinModel);
            if (robotAsset == null) throw new FileNotFoundException("Robot prefab missing (Quad.Vertex not imported?)", RobotPrefab);
            if (mannequinAsset == null) throw new FileNotFoundException("Mannequin missing", MannequinModel);

            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(mannequinAsset);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "RobotBody";
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            var anim = root.GetComponent<Animator>();
            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);

            // The mannequin's own mesh goes; its skeleton stays.
            Bounds mannequinBounds = WorldBounds(root.GetComponentsInChildren<Renderer>());
            foreach (SkinnedMeshRenderer s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Object.DestroyImmediate(s.gameObject);

            // The robot, facing +z, scaled to the mannequin's height, feet on the ground, centred on it.
            GameObject robot = Object.Instantiate(robotAsset);
            robot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, RobotYaw, 0f));
            Bounds rb = WorldBounds(robot.GetComponentsInChildren<Renderer>());
            robot.transform.localScale *= mannequinBounds.size.y / rb.size.y;
            rb = WorldBounds(robot.GetComponentsInChildren<Renderer>());
            robot.transform.position += new Vector3(mannequinBounds.center.x - rb.center.x, -rb.min.y,
                                                    mannequinBounds.center.z - rb.center.z);
            float midX = mannequinBounds.center.x;

            // Gather each robot part's vertices in world space.
            var parts = new List<(MeshFilter filter, MeshRenderer renderer, Vector3[] verts)>();
            foreach (MeshFilter mf in robot.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh;
                if (m == null) continue;
                MakeReadable(m);
                Vector3[] v = m.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = mf.transform.TransformPoint(v[i]);
                parts.Add((mf, mf.GetComponent<MeshRenderer>(), v));
            }

            Directory.CreateDirectory(OutFolder);
            AssetDatabase.DeleteAsset(OutMeshes);
            var meshStore = new Mesh { name = "RobotBody_Meshes" };
            AssetDatabase.CreateAsset(meshStore, OutMeshes);

            // Both are in a T-pose, but the robot's shoulders are higher, its arms far longer and its legs a different
            // length. Each joint is moved onto the robot's, and a new humanoid avatar is built from that skeleton, so
            // animations retarget to the robot's proportions and every part turns about its own joint.
            float leftSign = Mathf.Sign(B(HumanBodyBones.LeftUpperArm).position.x - midX);
            FitSkeleton(parts, B, midX, leftSign);
            HumanDescription description = anim.avatar.humanDescription;
            var skeleton = new List<SkeletonBone>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                skeleton.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
            description.skeleton = skeleton.ToArray();
            Avatar avatar = AvatarBuilder.BuildHumanAvatar(root, description);
            if (!avatar.isValid || !avatar.isHuman) throw new System.Exception("RobotBody: fitted avatar is not a valid humanoid");
            avatar.name = "RobotBodyAvatar";
            AssetDatabase.AddObjectToAsset(avatar, meshStore);
            // Assigning an avatar puts the bones back in the old avatar's rest pose, so keep the fitted one and restore it.
            var fitted = new List<(Transform t, Vector3 p, Quaternion r, Vector3 s)>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) fitted.Add((t, t.localPosition, t.localRotation, t.localScale));
            anim.avatar = avatar;
            foreach (var (t, p, r, s) in fitted) { t.localPosition = p; t.localRotation = r; t.localScale = s; }
            var materials = new Dictionary<Material, Material>();

            // Bone segments each region may bind to.
            Segment Seg(HumanBodyBones from, HumanBodyBones to, float tipLength = 0.1f)
            {
                Transform a = B(from), b = to == HumanBodyBones.LastBone ? null : B(to);
                if (a == null) return default;   // optional bone the rig doesn't have
                if (b == null) // e.g. no toe or upper chest bone: a short stub along the parent's direction
                {
                    Vector3 dir = a.parent != null ? (a.position - a.parent.position).normalized : Vector3.up;
                    return new Segment { Bone = a, A = a.position, B = a.position + dir * tipLength };
                }
                return new Segment { Bone = a, A = a.position, B = b.position };
            }
            HumanBodyBones chestTop = B(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            Segment[] torso =
            {
                Seg(HumanBodyBones.Hips, HumanBodyBones.Spine), Seg(HumanBodyBones.Spine, HumanBodyBones.Chest),
                Seg(HumanBodyBones.Chest, chestTop == HumanBodyBones.Chest ? HumanBodyBones.Neck : chestTop),
                Seg(chestTop, HumanBodyBones.Neck), Seg(HumanBodyBones.Neck, HumanBodyBones.Head),
                Seg(HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm), Seg(HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm),
            };
            Segment[] Arm(bool left)
            {
                var list = new List<Segment>
                {
                    Seg(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm),
                    Seg(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand),
                    Seg(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal),
                };
                // Fingers, so the robot's hands can relax and grip: proximal → intermediate → distal → tip.
                int first = (int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
                for (int f = 0; f < 5; f++)
                {
                    var p = (HumanBodyBones)(first + f * 3);
                    var m = (HumanBodyBones)(first + f * 3 + 1);
                    var d = (HumanBodyBones)(first + f * 3 + 2);
                    list.Add(Seg(p, m)); list.Add(Seg(m, d)); list.Add(Seg(d, HumanBodyBones.LastBone, 0.04f));
                }
                return list.ToArray();
            }
            Segment[] Leg(bool left) => new[]
            {
                Seg(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg),
                Seg(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot),
                Seg(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes),
            };
            var all = new List<Segment>(torso);
            all.AddRange(Arm(true)); all.AddRange(Arm(false)); all.AddRange(Leg(true)); all.AddRange(Leg(false));
            all.Add(Seg(HumanBodyBones.Head, HumanBodyBones.LastBone, 0.2f));

            // One skinned mesh per robot part, rigidly weighted (each vertex follows exactly one bone).
            var bones = new List<Transform>();
            foreach (Segment s in all) if (s.Bone != null && !bones.Contains(s.Bone)) bones.Add(s.Bone);

            foreach (var p in parts)
            {
                string n = p.filter.name.ToLowerInvariant();
                int[] boneOf = new int[p.verts.Length];
                if (n.Contains("head"))
                    Fill(boneOf, bones.IndexOf(B(HumanBodyBones.Head)));
                else if (n.Contains("armor") || n.Contains("armour"))
                    Fill(boneOf, bones.IndexOf(Nearest(all, Centroid(p.verts)).Bone));   // keep each plate in one piece
                else
                {
                    bool isArm = n.Contains("arm");
                    bool isLeg = n.Contains("leg");
                    for (int i = 0; i < p.verts.Length; i++)
                    {
                        Vector3 v = p.verts[i];
                        bool left = Mathf.Sign(v.x - midX) == leftSign;
                        if (isArm) left = Mathf.Sign(Centroid(p.verts).x - midX) == leftSign;
                        Segment[] pool = isArm ? Arm(left) : isLeg ? Leg(left) : torso;
                        boneOf[i] = bones.IndexOf(Nearest(pool, v).Bone);
                    }
                }

                var go = new GameObject(p.filter.name);
                go.transform.SetParent(root.transform, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                Mesh mesh = SkinnedCopy(p.filter.sharedMesh, p.filter.transform, go.transform, boneOf);
                mesh.bindposes = bones.ConvertAll(b => b.worldToLocalMatrix * go.transform.localToWorldMatrix).ToArray();
                AssetDatabase.AddObjectToAsset(mesh, meshStore);
                smr.sharedMesh = mesh;
                smr.bones = bones.ToArray();
                smr.rootBone = B(HumanBodyBones.Hips);
                smr.sharedMaterials = System.Array.ConvertAll(p.renderer.sharedMaterials, m => UrpCopy(m, materials));
                smr.updateWhenOffscreen = true;
            }

            Object.DestroyImmediate(robot);
            GameObject result = PrefabUtility.SaveAsPrefabAsset(root, OutPrefab);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return result;
        }

        // Copies a part's mesh into the new renderer's space and gives every vertex a single bone.
        static Mesh SkinnedCopy(Mesh src, Transform from, Transform to, int[] boneOf)
        {
            Matrix4x4 m = to.worldToLocalMatrix * from.localToWorldMatrix;
            Vector3[] v = src.vertices, n = src.normals;
            for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            for (int i = 0; i < n.Length; i++) n[i] = m.MultiplyVector(n[i]).normalized;
            var mesh = new Mesh { name = src.name + "_Skinned", indexFormat = src.indexFormat };
            mesh.vertices = v;
            if (n.Length == v.Length) mesh.normals = n;
            mesh.uv = src.uv;
            if (src.colors.Length == v.Length) mesh.colors = src.colors;
            mesh.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) mesh.SetTriangles(src.GetTriangles(s), s);
            var weights = new BoneWeight[v.Length];
            for (int i = 0; i < v.Length; i++) weights[i] = new BoneWeight { boneIndex0 = Mathf.Max(0, boneOf[i]), weight0 = 1f };
            mesh.boneWeights = weights;
            if (n.Length != v.Length) mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Moves the mannequin's joints onto the robot's (both in a T-pose). Joints are placed parent first; moving one
        // leaves its children where they are, except hands, feet and the head, whose fingers, toes and end bones go along.
        static void FitSkeleton(List<(MeshFilter filter, MeshRenderer renderer, Vector3[] verts)> parts,
                                System.Func<HumanBodyBones, Transform> B, float midX, float leftSign)
        {
            Vector3[] Part(string name)
            {
                foreach (var p in parts) if (p.filter.name.ToLowerInvariant() == name) return p.verts;
                return null;
            }
            // The mannequin's own joint heights, for its knee/ankle and spine proportions.
            float Y(HumanBodyBones b) => B(b) != null ? B(b).position.y : 0f;
            float mHips = Y(HumanBodyBones.Hips), mUpperLeg = Y(HumanBodyBones.LeftUpperLeg),
                  mKnee = Y(HumanBodyBones.LeftLowerLeg), mFoot = Y(HumanBodyBones.LeftFoot), mNeck = Y(HumanBodyBones.Neck);

            void Place(HumanBodyBones bone, Vector3 position, bool childrenFollow = false)
            {
                Transform t = B(bone);
                if (t == null) return;
                var kids = new List<(Transform, Vector3)>();
                if (!childrenFollow) foreach (Transform c in t) kids.Add((c, c.position));
                t.position = position;
                foreach (var (c, p) in kids) c.position = p;
            }

            // Legs: one mesh, split down the middle. Hip joint just under its top; knee and ankle at the mannequin's ratios.
            Vector3[] legs = Part("legs");
            float hipY = mUpperLeg, legZ = 0f;
            if (legs != null)
            {
                foreach (bool left in new[] { true, false })
                {
                    var side = new List<Vector3>();
                    foreach (Vector3 v in legs) if ((Mathf.Sign(v.x - midX) == leftSign) == left) side.Add(v);
                    if (side.Count == 0) continue;
                    Vector3 c = Centroid(side.ToArray());
                    float top = float.MinValue;
                    foreach (Vector3 v in side) top = Mathf.Max(top, v.y);
                    hipY = top - 0.07f; legZ = c.z;
                    Place(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, new Vector3(c.x, hipY, c.z));
                    Place(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, new Vector3(c.x, hipY * mKnee / mUpperLeg, c.z));
                    Place(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, new Vector3(c.x, hipY * mFoot / mUpperLeg, c.z), true);
                }
            }

            // Spine: hips just above the hip joints, neck just under the head, the rest spaced as on the mannequin.
            Vector3[] head = Part("head");
            float headBottom = float.MaxValue; Vector3 headCentre = Vector3.zero;
            if (head != null) { foreach (Vector3 v in head) headBottom = Mathf.Min(headBottom, v.y); headCentre = Centroid(head); }
            float hipsY = hipY + (mHips - mUpperLeg);
            float neckY = head != null ? headBottom - 0.04f : mNeck;
            // Hips is the skeleton's top bone: move it without its children (placed next).
            Place(HumanBodyBones.Hips, new Vector3(midX, hipsY, legZ));
            foreach (HumanBodyBones b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                Transform t = B(b);
                if (t == null) continue;
                float k = (t.position.y - mHips) / Mathf.Max(0.01f, mNeck - mHips);
                Place(b, new Vector3(t.position.x, Mathf.Lerp(hipsY, neckY, k), t.position.z));
            }
            Transform neck = B(HumanBodyBones.Neck);
            if (neck != null) Place(HumanBodyBones.Neck, new Vector3(midX, neckY, neck.position.z));
            if (head != null) Place(HumanBodyBones.Head, new Vector3(midX, headBottom + 0.01f, headCentre.z), true);

            // Arms: straight out in the T-pose. Shoulder at the inner end; elbow and wrist part way along.
            foreach (var p in parts)
            {
                string n = p.filter.name.ToLowerInvariant();
                if (!n.Contains("arm") || n.Contains("armor") || n.Contains("armour")) continue;
                Vector3 c = Centroid(p.verts);
                float s = Mathf.Sign(c.x - midX);
                bool left = s == leftSign;
                float inner = float.MaxValue, outer = float.MinValue;
                foreach (Vector3 v in p.verts) { float d = (v.x - midX) * s; inner = Mathf.Min(inner, d); outer = Mathf.Max(outer, d); }
                float length = outer - inner;
                Vector3 shoulder = new Vector3(midX + s * (inner + 0.03f), c.y, c.z);
                Vector3 along = new Vector3(s, 0f, 0f);
                Place(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder, new Vector3(midX + s * inner * 0.35f, c.y - 0.02f, c.z));
                Place(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, shoulder);
                Place(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, shoulder + along * (length * 0.44f));
                Place(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, shoulder + along * (length * 0.8f), true);

                // Stretch the finger bones out to the robot's (much bigger) hand, so its fingers bend at their own knuckles.
                Transform wrist = B(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Transform tipBone = B(left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
                if (wrist != null && tipBone != null)
                {
                    float mannequinHand = Vector3.Distance(wrist.position, tipBone.position) * 1.3f;   // + the last finger bone
                    float k = length * 0.2f / Mathf.Max(0.01f, mannequinHand);
                    var below = new List<(Transform bone, Vector3 to)>();
                    foreach (Transform t in wrist.GetComponentsInChildren<Transform>(true))
                        if (t != wrist) below.Add((t, wrist.position + (t.position - wrist.position) * k));
                    foreach (var (bone, to) in below) bone.position = to;   // parents come first, so children land right
                }
            }
        }

        // A URP Lit copy of a built-in Standard material (this project renders with URP), saved beside the robot body.
        static Material UrpCopy(Material source, Dictionary<Material, Material> cache)
        {
            if (source == null) return null;
            if (cache.TryGetValue(source, out Material done)) return done;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null || source.shader == lit) return cache[source] = source;
            var m = new Material(lit) { name = source.name + "_URP" };
            if (source.HasProperty("_MainTex")) m.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
            if (source.HasProperty("_Color")) m.SetColor("_BaseColor", source.GetColor("_Color"));
            if (source.HasProperty("_Metallic")) m.SetFloat("_Metallic", source.GetFloat("_Metallic"));
            if (source.HasProperty("_Glossiness")) m.SetFloat("_Smoothness", source.GetFloat("_Glossiness"));
            string path = OutFolder + "/" + m.name + ".mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return cache[source] = m;
        }

        static Segment Nearest(IEnumerable<Segment> pool, Vector3 p)
        {
            Segment best = default; float bestD = float.MaxValue;
            foreach (Segment s in pool)
            {
                if (s.Bone == null) continue;
                float d = s.Distance(p);
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        static Vector3 Centroid(Vector3[] v)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 p in v) sum += p;
            return v.Length > 0 ? sum / v.Length : Vector3.zero;
        }

        static void Fill(int[] a, int value) { for (int i = 0; i < a.Length; i++) a[i] = value; }

        static Bounds WorldBounds(Renderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        static void MakeReadable(Mesh m)
        {
            if (m.isReadable) return;
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(m)) as ModelImporter;
            if (importer == null || importer.isReadable) return;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    /// <summary>Builds the robot body the first time the editor opens with the Quad.Vertex pack imported.</summary>
    [InitializeOnLoad]
    static class RobotBodyAutoSetup
    {
        static RobotBodyAutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!RobotBodyBuilder.PackImported || RobotBodyBuilder.Built) return;
                try { RobotBodyBuilder.Run(); }
                catch (System.Exception e) { Debug.LogException(e); }
            };
        }
    }
}