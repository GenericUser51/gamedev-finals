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

    [ExecuteAlways]
    public partial class ModularLinearProp : MonoBehaviour
    {
        [Min(0.5f)] public float length = 3.0f;
        [Min(0.5f)] public float maxSegmentLength = 3.0f;
        [Min(0.4f)] public float height = 2.2f;
        [Min(0.2f)] public float width = 1.0f;
        [Min(0.2f)] public float rebarHeight = 1.1f;

        public LinearPropStyle style = LinearPropStyle.ChainLinkFence;
        public bool doubleBarbedY = false;
        public bool withFootBlocks = false;
        public bool withPeepSlot = false;
        public bool covered = false;
        public bool doubleBar = false;
        public bool roundColumn = false;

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

        public void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform old = transform.GetChild(i);
                if (old.name != GeneratedRootName) continue;
#if UNITY_EDITOR
                if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabInstance(old.gameObject)
                    && !PrefabUtility.IsAddedGameObjectOverride(old.gameObject))
                {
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
    }
}
