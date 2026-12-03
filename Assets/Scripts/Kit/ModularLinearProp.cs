using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RisingTide.Kit
{
    public enum LinearPropStyle
    {
        ChainLinkFence,
        BarbedFence,
        SolidHoarding,
        ParapetWall,
        SafetyGuardrail,
        GlassWindscreen,
        AcousticLouverScreen,
        Clothesline,
        Cornice,
        TrussBridge,
        PlankBridge,
        WalkwayPad,
        ConduitRun,
        StringLightSpan,
        CatchNet,
        TempTimberRail,
        RoofShedTunnel,
        RebarColumn,
        RebarTwinCols,
        RebarShearWall
    }

    /// <summary>
    /// Procedurally tiles a linear rooftop prop (fence, hoarding, parapet, guardrail) to any arbitrary
    /// <see cref="length"/> without stretching posts or end caps.
    /// </summary>
    [ExecuteAlways]
    public class ModularLinearProp : MonoBehaviour
    {
        [Header("Dimensions (Meters)")]
        [Min(0.5f)] public float length = 3.0f;
        [Min(0.5f)] public float maxSegmentLength = 3.0f;
        [Min(0.4f)] public float height = 2.2f;
        [Min(0.2f)] public float width = 1.0f;
        [Min(0.2f)] public float rebarHeight = 1.1f;

        [Header("Style & Options")]
        public LinearPropStyle style = LinearPropStyle.ChainLinkFence;
        public bool doubleBarbedY = false;
        public bool withFootBlocks = false;
        public bool withPeepSlot = false;
        public bool covered = false;
        public bool doubleBar = false;
        public bool roundColumn = false;

        [Header("Materials")]
        public Material primaryMaterial;
        public Material secondaryMaterial;
        public Material frameMaterial;

        const string GeneratedRootName = "_GeneratedSegments";

#if UNITY_EDITOR
        bool _rebuildQueued;

        void OnValidate()
        {
            if (_rebuildQueued) return;
            _rebuildQueued = true;
            EditorApplication.delayCall += () =>
            {
                _rebuildQueued = false;
                if (this != null && gameObject.scene.IsValid())
                {
                    Rebuild();
                }
            };
        }
#endif

        /// <summary>Rebuilds all posts, panels, and colliders to match <see cref="length"/>.</summary>
        public void Rebuild()
        {
            // Remove every earlier generated root, not just the first: a second copy sits exactly on top of the
            // first and z-fights with it.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform old = transform.GetChild(i);
                if (old.name != GeneratedRootName) continue;
#if UNITY_EDITOR
                if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabInstance(old.gameObject)
                    && !PrefabUtility.IsAddedGameObjectOverride(old.gameObject))
                {
                    // The segments belong to the prefab asset, so they can't be deleted from this instance, and
                    // building a second set beside them would overlap. Rebuild the prefab asset instead.
                    Debug.LogWarning($"{name}: its generated segments come from the prefab, so they were not rebuilt here. " +
                                     "Change the length on the prefab, or unpack this instance.", this);
                    return;
                }
#endif
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }

            var genRoot = new GameObject(GeneratedRootName);
            genRoot.transform.SetParent(transform, false);
            if (genRoot.transform.parent != transform)
            {
                // Parenting was refused (e.g. mid prefab merge): don't leave loose geometry at the scene root.
                Discard(genRoot);
                return;
            }

            float clampedLen = Mathf.Max(0.5f, length);
            float maxSeg = Mathf.Max(0.5f, maxSegmentLength);
            int segments = Mathf.Max(1, Mathf.CeilToInt(clampedLen / maxSeg));
            float segLen = clampedLen / segments;
            float startX = -clampedLen * 0.5f;

            switch (style)
            {
                case LinearPropStyle.ChainLinkFence:
                    BuildFence(genRoot.transform, clampedLen, segments, segLen, startX, barbed: false);
                    break;
                case LinearPropStyle.BarbedFence:
                    BuildFence(genRoot.transform, clampedLen, segments, segLen, startX, barbed: true);
                    break;
                case LinearPropStyle.SolidHoarding:
                    BuildHoarding(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.ParapetWall:
                    BuildParapet(genRoot.transform, clampedLen);
                    break;
                case LinearPropStyle.SafetyGuardrail:
                    BuildGuardrail(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.GlassWindscreen:
                    BuildGlassWindscreen(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.AcousticLouverScreen:
                    BuildAcousticScreen(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.Clothesline:
                    BuildClothesline(genRoot.transform, clampedLen);
                    break;
                case LinearPropStyle.Cornice:
                    BuildCornice(genRoot.transform, clampedLen);
                    break;
                case LinearPropStyle.TrussBridge:
                    BuildTrussBridge(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.PlankBridge:
                    BuildPlankBridge(genRoot.transform, clampedLen);
                    break;
                case LinearPropStyle.WalkwayPad:
                    BuildWalkwayPad(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.ConduitRun:
                    BuildConduitRun(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.StringLightSpan:
                    BuildStringLightSpan(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.CatchNet:
                    BuildCatchNet(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.TempTimberRail:
                    BuildTempTimberRail(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.RoofShedTunnel:
                    BuildRoofShedTunnel(genRoot.transform, clampedLen, segments, segLen, startX);
                    break;
                case LinearPropStyle.RebarColumn:
                    BuildRebarColumn(genRoot.transform);
                    break;
                case LinearPropStyle.RebarTwinCols:
                    BuildRebarTwinCols(genRoot.transform);
                    break;
                case LinearPropStyle.RebarShearWall:
                    BuildRebarShearWall(genRoot.transform, clampedLen);
                    break;
            }
        }

        void BuildFence(Transform root, float totalLen, int segments, float segLen, float startX, bool barbed)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateCylinder(root, $"Post_{i}", new Vector3(px, height * 0.5f, 0f), 0.045f, height, frameMaterial);
                if (withFootBlocks)
                    CreateBox(root, $"Foot_{i}", new Vector3(px, 0.12f, 0f), new Vector3(0.35f, 0.24f, 0.55f), secondaryMaterial);

                if (barbed)
                {
                    CreateStrut(root, $"BarbArmF_{i}", new Vector3(px, height, 0f), new Vector3(px, height + 0.38f, -0.28f), 0.04f, secondaryMaterial);
                    if (doubleBarbedY)
                        CreateStrut(root, $"BarbArmB_{i}", new Vector3(px, height, 0f), new Vector3(px, height + 0.38f, 0.28f), 0.04f, secondaryMaterial);
                }
            }

            CreateBox(root, "TopRail", new Vector3(0f, height - 0.03f, 0f), new Vector3(totalLen, 0.05f, 0.05f), frameMaterial);
            CreateBox(root, "MidRail", new Vector3(0f, height * 0.5f, 0f), new Vector3(totalLen, 0.04f, 0.04f), frameMaterial, withCollider: false);
            CreateBox(root, "MeshPanel", new Vector3(0f, height * 0.5f, 0f), new Vector3(totalLen - 0.04f, height - 0.12f, 0.02f), primaryMaterial);

            if (barbed)
            {
                for (int s = 1; s <= 3; s++)
                {
                    float frac = s / 3f;
                    CreateBox(root, $"WireF_{s}", new Vector3(0f, height + 0.38f * frac, -0.28f * frac), new Vector3(totalLen, 0.02f, 0.02f), secondaryMaterial, withCollider: false);
                    if (doubleBarbedY)
                        CreateBox(root, $"WireB_{s}", new Vector3(0f, height + 0.38f * frac, 0.28f * frac), new Vector3(totalLen, 0.02f, 0.02f), secondaryMaterial, withCollider: false);
                }
            }
        }

        void BuildHoarding(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"Foot_{i}", new Vector3(px, 0.04f, 0f), new Vector3(0.14f, 0.08f, 1.10f), secondaryMaterial);
                CreateBox(root, $"Post_{i}", new Vector3(px, height * 0.5f, 0.06f), new Vector3(0.08f, height, 0.08f), secondaryMaterial);
            }

            if (withPeepSlot)
            {
                float botH = height * 0.58f;
                float topH = height * 0.29f;
                CreateBox(root, "PanelBot", new Vector3(0f, botH * 0.5f, 0f), new Vector3(totalLen, botH, 0.06f), primaryMaterial);
                CreateBox(root, "PanelTop", new Vector3(0f, height - topH * 0.5f, 0f), new Vector3(totalLen, topH, 0.06f), primaryMaterial);
            }
            else
            {
                CreateBox(root, "SolidPanel", new Vector3(0f, height * 0.5f, 0f), new Vector3(totalLen, height, 0.06f), primaryMaterial);
            }
        }

        void BuildParapet(Transform root, float totalLen)
        {
            CreateBox(root, "Wall", new Vector3(0f, height * 0.5f, 0f), new Vector3(totalLen, height, 0.30f), primaryMaterial);
            CreateBox(root, "CopingCap", new Vector3(0f, height + 0.03f, 0f), new Vector3(totalLen + 0.04f, 0.07f, 0.36f), frameMaterial);
            CreateBox(root, "BaseFlashing", new Vector3(0f, 0.10f, -0.16f), new Vector3(totalLen, 0.20f, 0.04f), secondaryMaterial, withCollider: false);
        }

        void BuildGuardrail(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"BasePlate_{i}", new Vector3(px, 0.03f, 0f), new Vector3(0.28f, 0.06f, 0.42f), secondaryMaterial);
                CreateBox(root, $"Post_{i}", new Vector3(px, height * 0.5f, 0f), new Vector3(0.05f, height, 0.05f), primaryMaterial);
            }

            CreateBox(root, "TopRail", new Vector3(0f, height, 0f), new Vector3(totalLen, 0.05f, 0.05f), primaryMaterial);
            CreateBox(root, "MidRail", new Vector3(0f, height * 0.52f, 0f), new Vector3(totalLen, 0.045f, 0.045f), primaryMaterial, withCollider: false);
            CreateBox(root, "ToeBoard", new Vector3(0f, 0.08f, 0f), new Vector3(totalLen, 0.12f, 0.03f), secondaryMaterial, withCollider: false);
        }

        void BuildGlassWindscreen(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            CreateBox(root, "BaseCurb", new Vector3(0f, 0.12f, 0f), new Vector3(totalLen, 0.24f, 0.22f), secondaryMaterial);
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"Mullion_{i}", new Vector3(px, height * 0.5f, 0f), new Vector3(0.08f, height, 0.12f), frameMaterial);
            }
            CreateBox(root, "GlassPanel", new Vector3(0f, 0.24f + (height - 0.24f) * 0.5f, 0f), new Vector3(totalLen - 0.04f, height - 0.28f, 0.04f), primaryMaterial);
            CreateBox(root, "TopCap", new Vector3(0f, height + 0.02f, 0f), new Vector3(totalLen + 0.04f, 0.05f, 0.14f), frameMaterial);
        }

        void BuildAcousticScreen(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"Column_{i}", new Vector3(px, height * 0.5f, 0f), new Vector3(0.16f, height, 0.24f), secondaryMaterial);
            }
            int louvers = Mathf.Max(3, Mathf.RoundToInt(height / 0.45f));
            for (int l = 0; l < louvers; l++)
            {
                float ly = 0.35f + l * ((height - 0.50f) / Mathf.Max(1, louvers - 1));
                CreateBox(root, $"Louver_{l}", new Vector3(0f, ly, 0f), new Vector3(totalLen - 0.08f, 0.18f, 0.14f), primaryMaterial);
            }
            CreateBox(root, "TopHeader", new Vector3(0f, height - 0.08f, 0f), new Vector3(totalLen, 0.16f, 0.22f), frameMaterial);
        }

        void BuildClothesline(Transform root, float totalLen)
        {
            float half = totalLen * 0.5f;
            foreach (float x in new[] { -half, half })
            {
                CreateCylinder(root, $"Pole_{x:0.0}", new Vector3(x, height * 0.5f, 0f), 0.05f, height, frameMaterial);
                CreateBox(root, $"TBar_{x:0.0}", new Vector3(x, height - 0.05f, 0f), new Vector3(0.06f, 0.06f, 1.2f), frameMaterial);
                if (doubleBar)
                    CreateBox(root, $"MidBar_{x:0.0}", new Vector3(x, height * 0.72f, 0f), new Vector3(0.06f, 0.06f, 1.2f), frameMaterial);
            }
            foreach (float z in new[] { -0.45f, 0f, 0.45f })
            {
                CreateBox(root, $"LineTop_{z:0.0}", new Vector3(0f, height - 0.05f, z), new Vector3(totalLen, 0.015f, 0.015f), primaryMaterial, withCollider: false);
                if (doubleBar)
                    CreateBox(root, $"LineMid_{z:0.0}", new Vector3(0f, height * 0.72f, z), new Vector3(totalLen, 0.015f, 0.015f), primaryMaterial, withCollider: false);
            }
        }

        void BuildCornice(Transform root, float totalLen)
        {
            CreateBox(root, "BaseWall", new Vector3(0f, 0.35f, 0f), new Vector3(totalLen, 0.70f, 0.35f), primaryMaterial);
            CreateBox(root, "MidTier", new Vector3(0f, 0.78f, -0.08f), new Vector3(totalLen, 0.16f, 0.52f), secondaryMaterial);
            CreateBox(root, "TopLedge", new Vector3(0f, 0.94f, -0.18f), new Vector3(totalLen, 0.16f, 0.72f), primaryMaterial);
        }

        void BuildTrussBridge(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            float w = Mathf.Max(0.6f, width);
            CreateBox(root, "Deck", new Vector3(0f, 0.05f, 0f), new Vector3(totalLen, 0.10f, w), primaryMaterial);
            foreach (float z in new[] { -w * 0.48f, w * 0.48f })
            {
                CreateBox(root, $"TopRail_{z:0.0}", new Vector3(0f, height, z), new Vector3(totalLen, 0.07f, 0.07f), frameMaterial);
                for (int i = 0; i <= segments; i++)
                {
                    float px = startX + i * segLen;
                    CreateBox(root, $"Post_{z:0.0}_{i}", new Vector3(px, height * 0.5f, z), new Vector3(0.07f, height, 0.07f), frameMaterial);
                }
            }
            if (covered)
                CreateBox(root, "Roof", new Vector3(0f, height + 0.75f, 0f), new Vector3(totalLen, 0.08f, w + 0.1f), primaryMaterial);
        }

        void BuildPlankBridge(Transform root, float totalLen)
        {
            float w = Mathf.Max(0.3f, width);
            CreateBox(root, "Plank", new Vector3(0f, 0.06f, 0f), new Vector3(totalLen, 0.12f, w), primaryMaterial);
            CreateBox(root, "CleatL", new Vector3(-totalLen * 0.46f, 0.02f, 0f), new Vector3(0.14f, 0.04f, w), secondaryMaterial, withCollider: false);
            CreateBox(root, "CleatR", new Vector3( totalLen * 0.46f, 0.02f, 0f), new Vector3(0.14f, 0.04f, w), secondaryMaterial, withCollider: false);
        }

        void BuildWalkwayPad(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            float w = Mathf.Max(0.4f, width);
            for (int i = 0; i < segments; i++)
            {
                float cx = startX + (i + 0.5f) * segLen;
                CreateBox(root, $"Pad_{i}", new Vector3(cx, 0.025f, 0f), new Vector3(segLen - 0.04f, 0.05f, w), primaryMaterial);
                CreateBox(root, $"EdgeTrim_{i}", new Vector3(cx, 0.015f, 0f), new Vector3(segLen - 0.02f, 0.03f, w + 0.06f), secondaryMaterial, withCollider: false);
            }
        }

        void BuildConduitRun(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"Sleeper_{i}", new Vector3(px, 0.08f, 0f), new Vector3(0.18f, 0.16f, 0.40f), secondaryMaterial);
            }
            foreach (float cz in new[] { -0.10f, 0.10f })
            {
                var pipe = Spawn(PrimitiveType.Cylinder, root, $"Conduit_{cz:0.0}");
                if (pipe == null) continue;
                pipe.transform.localPosition = new Vector3(0f, 0.20f, cz);
                pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                pipe.transform.localScale = new Vector3(0.07f, totalLen * 0.5f, 0.07f);
                if (primaryMaterial != null) pipe.GetComponent<Renderer>().sharedMaterial = primaryMaterial;
            }
        }

        void BuildStringLightSpan(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"Base_{i}", new Vector3(px, 0.22f, 0f), new Vector3(0.45f, 0.44f, 0.45f), secondaryMaterial);
                CreateCylinder(root, $"Pole_{i}", new Vector3(px, height * 0.5f, 0f), 0.035f, height, frameMaterial);
            }
            CreateBox(root, "Cable", new Vector3(0f, height - 0.05f, 0f), new Vector3(totalLen, 0.02f, 0.02f), frameMaterial, withCollider: false);
            int bulbs = Mathf.Max(2, Mathf.RoundToInt(totalLen / 0.75f));
            for (int b = 0; b <= bulbs; b++)
            {
                float bx = Mathf.Lerp(startX + 0.25f, -startX - 0.25f, b / (float)bulbs);
                CreateBox(root, $"Bulb_{b}", new Vector3(bx, height - 0.12f, 0f), new Vector3(0.06f, 0.08f, 0.06f), primaryMaterial, withCollider: false);
            }
        }

        void BuildCatchNet(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"Clamp_{i}", new Vector3(px, 0.15f, 0f), new Vector3(0.14f, 0.30f, 0.28f), secondaryMaterial);
                CreateStrut(root, $"OutriggerArm_{i}", new Vector3(px, 0.25f, 0f), new Vector3(px, height, -1.85f), 0.07f, secondaryMaterial);
            }
            var net = Spawn(PrimitiveType.Cube, root, "CatchNetMesh");
            if (net == null) return;
            net.transform.localPosition = new Vector3(0f, 0.25f + (height - 0.25f) * 0.5f, -0.92f);
            net.transform.localRotation = Quaternion.Euler(-40f, 0f, 0f);
            net.transform.localScale = new Vector3(totalLen, 0.04f, 2.4f);
            if (primaryMaterial != null) net.GetComponent<Renderer>().sharedMaterial = primaryMaterial;
        }

        void BuildTempTimberRail(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateBox(root, $"Stanchion_{i}", new Vector3(px, height * 0.5f, 0f), new Vector3(0.06f, height, 0.06f), secondaryMaterial);
                CreateBox(root, $"SlabClamp_{i}", new Vector3(px, 0.05f, 0f), new Vector3(0.16f, 0.10f, 0.24f), secondaryMaterial);
            }
            CreateBox(root, "TopRail", new Vector3(0f, height - 0.05f, -0.05f), new Vector3(totalLen, 0.09f, 0.04f), primaryMaterial);
            CreateBox(root, "MidRail", new Vector3(0f, height * 0.50f, -0.05f), new Vector3(totalLen, 0.09f, 0.04f), primaryMaterial, withCollider: false);
            CreateBox(root, "ToeBoard", new Vector3(0f, 0.08f, -0.05f), new Vector3(totalLen, 0.14f, 0.04f), frameMaterial, withCollider: false);
        }

        void BuildRoofShedTunnel(Transform root, float totalLen, int segments, float segLen, float startX)
        {
            float w = Mathf.Max(1.6f, width);
            for (int i = 0; i <= segments; i++)
            {
                float px = startX + i * segLen;
                CreateCylinder(root, $"LegF_{i}", new Vector3(px, height * 0.5f, -w * 0.45f), 0.06f, height, secondaryMaterial);
                CreateCylinder(root, $"LegB_{i}", new Vector3(px, height * 0.5f,  w * 0.45f), 0.06f, height, secondaryMaterial);
                CreateBox(root, $"CrossBeam_{i}", new Vector3(px, height - 0.06f, 0f), new Vector3(0.10f, 0.12f, w), secondaryMaterial);
            }
            CreateBox(root, "CatchDeck", new Vector3(0f, height + 0.05f, 0f), new Vector3(totalLen, 0.10f, w + 0.25f), primaryMaterial);
            CreateBox(root, "FasciaF", new Vector3(0f, height + 0.30f, -w * 0.5f - 0.10f), new Vector3(totalLen, 0.45f, 0.05f), frameMaterial);
            CreateBox(root, "FasciaB", new Vector3(0f, height + 0.30f,  w * 0.5f + 0.10f), new Vector3(totalLen, 0.45f, 0.05f), frameMaterial);
        }

        void BuildRebarColumn(Transform root)
        {
            float colH = Mathf.Max(0.3f, height);
            float rebH = Mathf.Max(0.2f, rebarHeight);
            if (roundColumn)
                CreateCylinder(root, "ConcreteStub", new Vector3(0f, colH * 0.5f, 0f), 0.40f, colH, primaryMaterial);
            else
                CreateBox(root, "ConcreteStub", new Vector3(0f, colH * 0.5f, 0f), new Vector3(0.80f, colH, 0.80f), primaryMaterial);

            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                CreateCylinder(root, $"Rebar_{i}", new Vector3(Mathf.Cos(a) * 0.26f, colH + rebH * 0.5f, Mathf.Sin(a) * 0.26f), 0.02f, rebH, secondaryMaterial);
            }
            int ties = Mathf.Max(1, Mathf.FloorToInt(rebH / 0.45f));
            for (int t = 1; t <= ties; t++)
            {
                float sy = colH + (t / (float)(ties + 1)) * rebH;
                CreateBox(root, $"Stirrup_{t}", new Vector3(0f, sy, 0f), new Vector3(0.56f, 0.03f, 0.56f), secondaryMaterial, withCollider: false);
            }
        }

        void BuildRebarTwinCols(Transform root)
        {
            float colH = Mathf.Max(0.3f, height);
            float rebH = Mathf.Max(0.2f, rebarHeight);
            CreateBox(root, "Plinth", new Vector3(0f, 0.15f, 0f), new Vector3(2.4f, 0.30f, 1.0f), primaryMaterial);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                CreateBox(root, $"Col_{x:0.0}", new Vector3(x, 0.30f + colH * 0.5f, 0f), new Vector3(0.65f, colH, 0.65f), primaryMaterial);
                for (int i = 0; i < 4; i++)
                    CreateCylinder(root, $"Bar_{x:0.0}_{i}", new Vector3(x + (i % 2 == 0 ? -0.2f : 0.2f), 0.30f + colH + rebH * 0.5f, i < 2 ? -0.2f : 0.2f), 0.02f, rebH, secondaryMaterial);

                int ties = Mathf.Max(1, Mathf.FloorToInt(rebH / 0.45f));
                for (int t = 1; t <= ties; t++)
                {
                    float sy = 0.30f + colH + (t / (float)(ties + 1)) * rebH;
                    CreateBox(root, $"Stirrup_{x:0.0}_{t}", new Vector3(x, sy, 0f), new Vector3(0.45f, 0.03f, 0.45f), secondaryMaterial, withCollider: false);
                }
            }
        }

        void BuildRebarShearWall(Transform root, float totalLen)
        {
            float wallH = Mathf.Max(0.3f, height);
            float rebH = Mathf.Max(0.2f, rebarHeight);
            CreateBox(root, "WallStub", new Vector3(0f, wallH * 0.5f, 0f), new Vector3(totalLen, wallH, 0.40f), primaryMaterial);

            int bars = Mathf.Max(2, Mathf.RoundToInt((totalLen - 0.3f) / 0.30f) + 1);
            for (int i = 0; i < bars; i++)
            {
                float bx = Mathf.Lerp(-totalLen * 0.5f + 0.15f, totalLen * 0.5f - 0.15f, i / (float)(bars - 1));
                CreateCylinder(root, $"Bar_{i}", new Vector3(bx, wallH + rebH * 0.5f, 0f), 0.02f, rebH, secondaryMaterial);
            }
            int ties = Mathf.Max(1, Mathf.FloorToInt(rebH / 0.45f));
            for (int t = 1; t <= ties; t++)
            {
                float sy = wallH + (t / (float)(ties + 1)) * rebH;
                CreateBox(root, $"HorizTie_{t}", new Vector3(0f, sy, 0f), new Vector3(totalLen - 0.20f, 0.03f, 0.16f), secondaryMaterial, withCollider: false);
            }
        }

        /// <summary>Creates a primitive under <paramref name="parent"/>; returns null (and leaves nothing behind)
        /// if it can't be parented, so a failed rebuild never strands pieces at the scene root.</summary>
        static GameObject Spawn(PrimitiveType type, Transform parent, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (go.transform.parent == parent) return go;
            Discard(go);
            return null;
        }

        static void Discard(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        static void CreateBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool withCollider = true)
        {
            var go = Spawn(PrimitiveType.Cube, parent, name);
            if (go == null) return;
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null)
                {
                    if (Application.isPlaying) Destroy(c);
                    else DestroyImmediate(c);
                }
            }
        }

        static void CreateCylinder(Transform parent, string name, Vector3 localPos, float radius, float h, Material mat)
        {
            var go = Spawn(PrimitiveType.Cylinder, parent, name);
            if (go == null) return;
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(radius * 2f, h * 0.5f, radius * 2f);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void CreateStrut(Transform parent, string name, Vector3 from, Vector3 to, float thickness, Material mat)
        {
            Vector3 span = to - from;
            var go = Spawn(PrimitiveType.Cube, parent, name);
            if (go == null) return;
            go.transform.localPosition = (from + to) * 0.5f;
            go.transform.localRotation = Quaternion.LookRotation(span.normalized, Vector3.up);
            go.transform.localScale = new Vector3(thickness, thickness, span.magnitude);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
