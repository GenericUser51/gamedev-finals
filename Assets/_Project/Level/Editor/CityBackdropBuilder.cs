using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Showrunner.Level.Editor
{
    /// <summary>
    /// Tools > Level > Build City Backdrop: rings the playable city with copies of its own buildings so it reads as
    /// part of a bigger city. Three rows across the surrounding streets, each further, larger and taller than the
    /// last, fading into the sky's haze. Visual only: no colliders or scripts, no shadows, never culled by LOD.
    /// The result is the scene object "City_Backdrop"; running the tool again replaces it (same seed, same city).
    /// </summary>
    public static class CityBackdropBuilder
    {
        const string RootName = "City_Backdrop";
        const int Seed = 2026;
        const float GroundY = -25f;

        // distance past the playable area's edge, and the uniform scale range, per row
        static readonly (float inset, float minScale, float maxScale)[] Rows =
        {
            (30f, 1.0f, 1.15f),
            (62f, 1.25f, 1.6f),
            (100f, 1.7f, 2.4f),
        };

        [MenuItem("Tools/Level/Build City Backdrop")]
        public static void Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            var source = GameObject.Find("Buildings");
            if (source == null) { Debug.LogError("No 'Buildings' object in the open scene."); return; }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            // The playable area: every building that's part of the course or the city.
            Bounds area = default; bool first = true;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "Buildings" && !root.name.StartsWith("BLD_")) continue;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                {
                    if (first) { area = r.bounds; first = false; }
                    else area.Encapsulate(r.bounds);
                }
            }

            // Footprints of the city's buildings (visual parts only), to pick from.
            var kinds = new List<(GameObject go, Bounds local)>();
            foreach (Transform c in source.transform)
            {
                Bounds b = default; bool any = false;
                foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (!any) continue;
                b.center -= c.position;
                kinds.Add((c.gameObject, b));
            }

            var backdrop = new GameObject(RootName);
            var rng = new System.Random(Seed);
            int placed = 0;
            foreach (var row in Rows)
                placed += BuildRow(backdrop.transform, kinds, area, row.inset, row.minScale, row.maxScale, rng);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"City backdrop: {placed} buildings around {area.min:F0} - {area.max:F0}.");
        }

        /// <summary>Walks the four sides of a rectangle <paramref name="inset"/> metres outside the area, packing buildings.</summary>
        static int BuildRow(Transform parent, List<(GameObject go, Bounds local)> kinds, Bounds area, float inset,
                            float minScale, float maxScale, System.Random rng)
        {
            float x0 = area.min.x - inset, x1 = area.max.x + inset, z0 = area.min.z - inset, z1 = area.max.z + inset;
            // Each side: start, direction along it, outward normal, length. Corners are left to the next side.
            var sides = new (Vector3 start, Vector3 along, Vector3 outward, float length)[]
            {
                (new Vector3(x0, 0, z0), Vector3.right, Vector3.back, x1 - x0),
                (new Vector3(x1, 0, z0), Vector3.forward, Vector3.right, z1 - z0),
                (new Vector3(x1, 0, z1), Vector3.left, Vector3.forward, x1 - x0),
                (new Vector3(x0, 0, z1), Vector3.back, Vector3.left, z1 - z0),
            };
            int count = 0;
            foreach (var side in sides)
            {
                float t = 0f;
                while (t < side.length)
                {
                    var kind = kinds[rng.Next(kinds.Count)];
                    float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                    int quarter = rng.Next(4);
                    // Footprint along the side and depth outward, after a 0/90/180/270 turn.
                    Vector3 size = kind.local.size * scale;
                    bool turned = quarter % 2 == 1;
                    float width = turned ? size.z : size.x, depth = turned ? size.x : size.z;
                    if (t + width > side.length + 4f) break;

                    Vector3 centre = side.start + side.along * (t + width * 0.5f) + side.outward * (depth * 0.5f + (float)rng.NextDouble() * 3f);
                    Place(parent, kind.go, kind.local, centre, quarter * 90f + YawOf(side.along), scale);
                    count++;
                    t += width + 1.5f + (float)rng.NextDouble() * 4f;   // narrow streets and alleys between
                }
            }
            return count;
        }

        static float YawOf(Vector3 along) => Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg - 90f;

        static void Place(Transform parent, GameObject source, Bounds local, Vector3 centre, float yaw, float scale)
        {
            GameObject copy = Object.Instantiate(source, parent);
            copy.name = source.name + "_Backdrop";
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            copy.transform.localScale = Vector3.one * scale;
            copy.transform.rotation = rot;
            // Put the footprint's centre on the spot and the base on the ground.
            Vector3 offset = rot * new Vector3(local.center.x, 0f, local.center.z) * scale;
            copy.transform.position = new Vector3(centre.x - offset.x, GroundY - local.min.y * scale, centre.z - offset.z);

            foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (MonoBehaviour m in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(m);
            foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (LODGroup g in copy.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = g.GetLODs();
                if (lods.Length == 0) continue;
                lods[lods.Length - 1].screenRelativeTransitionHeight = 0f;   // never cull the far version
                g.SetLODs(lods);
            }
            foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        }
    }
}
