using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Showrunner.Race.Editor
{
    /// <summary>
    /// Making race tracks without adding anything to the map.
    ///
    /// 1. Tools > Race > Scan Roofs writes the open scene's roof heights to ArtSource/Race/grid.txt.
    /// 2. ArtSource/Race/graph.py, routes.py and tracks.py turn that into routes, checkpoints and barriers
    ///    (ArtSource/Race/tracks.json).
    /// 3. Tools > Race > Import Tracks makes or updates a RaceTrack asset for each, and the library in Resources.
    ///
    /// Select a RaceTrack asset to see its barriers, checkpoints and start grid in the Scene view.
    /// </summary>
    [InitializeOnLoad]
    public static class RaceTrackTools
    {
        const string Folder = "Assets/_Project/Race";
        const string TrackFolder = Folder + "/Tracks";
        const string MaterialFolder = Folder + "/Materials";
        const string LibraryPath = Folder + "/Resources/" + RaceTrackLibrary.ResourceName + ".asset";
        const string TracksJson = "ArtSource/Race/tracks.json";
        const string GridPath = "ArtSource/Race/grid.txt";

        [Serializable] class TrackFile { public List<TrackData> tracks = new List<TrackData>(); }

        [Serializable]
        class TrackData
        {
            public string name, description;
            public float length;
            public List<RaceTrack.StartSpot> startSpots;
            public List<RaceTrack.Checkpoint> checkpoints;
            public List<RaceTrack.Barrier> barriers;
        }

        static RaceTrackTools() => SceneView.duringSceneGui += DrawSelectedTrack;

        [MenuItem("Tools/Race/Import Tracks")]
        public static void ImportTracks()
        {
            if (!File.Exists(TracksJson))
            {
                EditorUtility.DisplayDialog("Race tracks", $"There's no {TracksJson} to import.", "OK");
                return;
            }
            TrackFile file = JsonUtility.FromJson<TrackFile>(File.ReadAllText(TracksJson));
            Directory.CreateDirectory(TrackFolder);
            Directory.CreateDirectory(MaterialFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));

            var library = AssetDatabase.LoadAssetAtPath<RaceTrackLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<RaceTrackLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.barrierMaterial = MaterialAsset("M_RaceBarrier", "Showrunner/RaceBarrier");
            library.beaconMaterial = MaterialAsset("M_RaceBeacon", "Showrunner/RaceBeacon");

            var tracks = new List<RaceTrack>();
            for (int i = 0; i < file.tracks.Count; i++)
            {
                TrackData data = file.tracks[i];
                string path = $"{TrackFolder}/TRK_{i + 1:00}_{data.name.Replace(" ", "")}.asset";
                var track = AssetDatabase.LoadAssetAtPath<RaceTrack>(path);
                if (track == null)
                {
                    track = ScriptableObject.CreateInstance<RaceTrack>();
                    AssetDatabase.CreateAsset(track, path);
                }
                track.trackName = data.name;
                track.description = data.description;
                track.length = data.length;
                track.startSpots = data.startSpots;
                track.checkpoints = data.checkpoints;
                track.barriers = data.barriers;
                EditorUtility.SetDirty(track);
                tracks.Add(track);
            }
            library.tracks = tracks;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"Race: imported {tracks.Count} tracks into {LibraryPath}");
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Rooftops")
                Debug.Log(MoveCheckpointsIndoors(true));
        }

        /// <summary>
        /// Tools > Race > Move Checkpoints Indoors: a checkpoint on the roof of a building with a storey you can get
        /// into (the atrium tower, the parkade, the open floors under some roofs) goes down onto the highest such floor
        /// under it, and remembers the ceiling height so it can't be taken from the roof. The beacon still comes out
        /// through the roof (RaceCourse). Needs the Rooftops scene open; Import Tracks runs it too.
        /// </summary>
        [MenuItem("Tools/Race/Move Checkpoints Indoors")]
        static void MoveCheckpointsIndoorsMenu() => Debug.Log(MoveCheckpointsIndoors(true));

        const float MinHeadroom = 2.4f;
        static readonly QueryTriggerInteraction IgnoreTriggers = QueryTriggerInteraction.Ignore;

        public static string MoveCheckpointsIndoors(bool apply)
        {
            Physics.SyncTransforms();
            var report = new StringBuilder("Race: checkpoints indoors\n");
            foreach (string guid in AssetDatabase.FindAssets("t:RaceTrack", new[] { TrackFolder }))
            {
                var track = AssetDatabase.LoadAssetAtPath<RaceTrack>(AssetDatabase.GUIDToAssetPath(guid));
                bool changed = false;
                for (int i = 0; i < track.checkpoints.Count; i++)
                {
                    RaceTrack.Checkpoint c = track.checkpoints[i];
                    if (c.ceiling > 0f) continue;                       // already indoors
                    if (!FindIndoorFloor(c.position, track, out Vector3 floor, out float ceiling, out string why))
                        continue;
                    float radius = FitRadius(floor, c.radius);
                    report.Append($"  {track.trackName} CP{i + 1} ({c.building}): roof {c.position.y:0.0} -> floor " +
                                  $"{floor.y:0.0} at ({floor.x:0.0}, {floor.z:0.0}), ceiling {ceiling:0.0} m, ring {radius:0.00} m, {why}\n");
                    c.position = floor;
                    c.ceiling = ceiling;
                    c.radius = radius;
                    track.checkpoints[i] = c;
                    changed = true;
                }
                if (changed && apply) EditorUtility.SetDirty(track);
            }
            if (apply) AssetDatabase.SaveAssets();
            return report.ToString();
        }

        /// <summary>The highest floor under a roof point that has headroom, room to stand, and a way in from outside.</summary>
        static bool FindIndoorFloor(Vector3 roof, RaceTrack track, out Vector3 floor, out float ceiling, out string why)
        {
            floor = default; ceiling = 0f; why = null;
            // Near the roof point first, then a little further out in case it's over a pillar.
            var offsets = new List<Vector2> { Vector2.zero };
            foreach (float r in new[] { 1.5f, 3f })
                for (int a = 0; a < 360; a += 45)
                    offsets.Add(Quaternion.Euler(0f, 0f, a) * new Vector2(r, 0f));

            RaycastHit[] hits = Physics.RaycastAll(roof + Vector3.up * 0.5f, Vector3.down, 45f, ~0, IgnoreTriggers);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit level in hits)
            {
                if (level.normal.y < 0.7f || level.point.y > roof.y - MinHeadroom || level.point.y < 3f) continue;
                foreach (Vector2 o in offsets)
                {
                    // the same storey: the floor at about this level under the offset point
                    var above = new Vector3(roof.x + o.x, level.point.y + 1.0f, roof.z + o.y);
                    if (!Physics.Raycast(above, Vector3.down, out RaycastHit f, 1.6f, ~0, IgnoreTriggers)
                        || f.normal.y < 0.7f || Mathf.Abs(f.point.y - level.point.y) > 0.6f) continue;
                    if (!Standable(f.point)) continue;
                    if (!Physics.Raycast(f.point + Vector3.up * 0.05f, Vector3.up, out RaycastHit ceil, roof.y - f.point.y + 1f, ~0, IgnoreTriggers)
                        || ceil.distance < MinHeadroom) continue;
                    if (InBarrier(f.point, track)) continue;
                    if (CoveredArea(f.point) < MinIndoorArea || !WayOut(f.point, track, out why)) continue;
                    floor = f.point;
                    ceiling = ceil.distance + 0.05f;
                    return true;
                }
            }
            return FindIndoorFloorNearby(roof, track, out floor, out ceiling, out why);
        }

        const int MinIndoorArea = 30;   // square metres of covered floor; less is a canopy or a prop, not a room

        /// <summary>
        /// Nothing indoors straight under the checkpoint: the nearest covered floor anywhere in the same building
        /// (a steel frame standing on the roof, say), no higher than the roof point.
        /// </summary>
        static bool FindIndoorFloorNearby(Vector3 roof, RaceTrack track, out Vector3 floor, out float ceiling, out string why)
        {
            floor = default; ceiling = 0f; why = null;
            if (!Physics.Raycast(roof + Vector3.up * 0.5f, Vector3.down, out RaycastHit standing, 2f, ~0, IgnoreTriggers)) return false;
            Transform building = standing.collider.transform;
            while (building.parent != null && building.parent.name != "Buildings" && !building.name.StartsWith("BLD_"))
                building = building.parent;
            var bounds = new Bounds(standing.point, Vector3.zero);
            foreach (Collider col in building.GetComponentsInChildren<Collider>())
                if (!col.isTrigger) bounds.Encapsulate(col.bounds);

            var candidates = new List<(float score, Vector3 point, float ceiling)>();
            for (float x = Mathf.Floor(bounds.min.x) + 0.5f; x < bounds.max.x; x += 1f)
                for (float z = Mathf.Floor(bounds.min.z) + 0.5f; z < bounds.max.z; z += 1f)
                    foreach (RaycastHit f in Physics.RaycastAll(new Vector3(x, roof.y + 0.5f, z), Vector3.down, 30f, ~0, IgnoreTriggers))
                    {
                        if (f.normal.y < 0.7f || f.point.y < 3f || !f.collider.transform.IsChildOf(building)) continue;
                        if (!Standable(f.point) || InBarrier(f.point, track)) continue;
                        if (!Physics.Raycast(f.point + Vector3.up * 0.05f, Vector3.up, out RaycastHit ceil, 40f, ~0, IgnoreTriggers)
                            || ceil.distance < MinHeadroom) continue;
                        float score = Vector2.Distance(new Vector2(x, z), new Vector2(roof.x, roof.z)) + 2f * (roof.y - f.point.y);
                        candidates.Add((score, f.point, ceil.distance + 0.05f));
                    }
            candidates.Sort((a, b) => a.score.CompareTo(b.score));
            foreach (var c in candidates)
            {
                // a little in from the edge of the covered floor, so the whole ring is indoors
                if (CoveredArea(c.point) < MinIndoorArea || !WayOut(c.point, track, out why)) continue;
                floor = Deepest(c.point, c.point.y);
                ceiling = Physics.Raycast(floor + Vector3.up * 0.05f, Vector3.up, out RaycastHit ceil, 40f, ~0, IgnoreTriggers)
                    ? ceil.distance + 0.05f : c.ceiling;
                why += $" (nearest room in {building.name})";
                return true;
            }
            return false;
        }

        static bool Covered(Vector3 feet, out Vector3 ground)
        {
            ground = feet;
            if (!Physics.Raycast(feet + Vector3.up * 1.0f, Vector3.down, out RaycastHit g, 1.6f, ~0, IgnoreTriggers) || g.normal.y < 0.7f)
                return false;
            ground = g.point;
            return Standable(g.point) && Physics.Raycast(g.point + Vector3.up * 0.05f, Vector3.up, out RaycastHit c, 40f, ~0, IgnoreTriggers)
                   && c.distance >= MinHeadroom;
        }

        /// <summary>Square metres of covered, standable floor joined to this point on the same storey (stops counting at 200).</summary>
        static int CoveredArea(Vector3 start)
        {
            var first = new Vector2Int(Mathf.RoundToInt(start.x), Mathf.RoundToInt(start.z));
            var seen = new HashSet<Vector2Int> { first };
            var open = new Queue<(Vector2Int, float)>();
            open.Enqueue((first, start.y));
            int count = 0;
            while (open.Count > 0 && count < 200)
            {
                var (cell, y) = open.Dequeue();
                count++;
                foreach (Vector2Int s in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    Vector2Int next = cell + s;
                    if (seen.Contains(next)) continue;
                    if (!Covered(new Vector3(next.x, y, next.y), out Vector3 g) || Mathf.Abs(g.y - y) > 0.6f) continue;
                    seen.Add(next);
                    open.Enqueue((next, g.y));
                }
            }
            return count;
        }

        /// <summary>
        /// How big the checkpoint's ring can be (up to <paramref name="max"/>) before part of it is out under the sky,
        /// where it could be taken from outside.
        /// </summary>
        static float FitRadius(Vector3 p, float max)
        {
            for (float r = max; r > 1.5f; r -= 0.25f)
            {
                bool inside = true;
                for (int a = 0; a < 360 && inside; a += 15)
                    foreach (float k in new[] { 0.5f, 1f })
                    {
                        Vector3 q = p + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (r * k);
                        if (Sky(q)) { inside = false; break; }
                    }
                if (inside) return r;
            }
            return 1.5f;
        }

        /// <summary>The covered spot on this storey, within 8 m, that's furthest in from the open sky.</summary>
        static Vector3 Deepest(Vector3 p, float y)
        {
            Vector3 best = p;
            float bestScore = FitRadius(p, 3f) * 4f;
            for (int dx = -8; dx <= 8; dx++)
                for (int dz = -8; dz <= 8; dz++)
                {
                    if (!Covered(new Vector3(p.x + dx, y, p.z + dz), out Vector3 g) || Mathf.Abs(g.y - y) > 0.6f) continue;
                    float score = FitRadius(g, 3f) * 4f - new Vector2(dx, dz).magnitude * 0.1f;
                    if (score > bestScore) { bestScore = score; best = g; }
                }
            return best;
        }

        static bool Standable(Vector3 feet) =>
            !Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.55f, 0.35f, ~0, IgnoreTriggers);

        static bool InBarrier(Vector3 p, RaceTrack track)
        {
            foreach (RaceTrack.Barrier b in track.barriers)
                if (new Bounds(b.center, b.size).Contains(p + Vector3.up)) return true;
            return false;
        }

        static bool Sky(Vector3 p) => !Physics.Raycast(p + Vector3.up * 1.2f, Vector3.up, 60f, ~0, IgnoreTriggers);

        /// <summary>
        /// Walks the storey a metre at a time (over anything low enough to mantle) until it reaches open sky, so a
        /// player outside can get in. Floors with no way out (a sealed room, a void) don't count.
        /// </summary>
        static bool WayOut(Vector3 start, RaceTrack track, out string how)
        {
            how = null;
            var seen = new HashSet<Vector2Int>();
            var open = new Queue<(Vector2Int cell, float y, int air)>();
            Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            Vector2Int origin = Cell(start);
            open.Enqueue((origin, start.y, 0));
            seen.Add(origin);
            var steps = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (open.Count > 0 && seen.Count < 4000)
            {
                var (cell, y, air) = open.Dequeue();
                foreach (Vector2Int s in steps)
                {
                    Vector2Int next = cell + s;
                    if (!seen.Add(next) || (next - origin).sqrMagnitude > 60 * 60) continue;
                    var p = new Vector3(next.x, y, next.y);
                    // body room: from knee height up (sills, crates and rails can be mantled)
                    if (Physics.CheckCapsule(p + Vector3.up * 1.05f, p + Vector3.up * 1.75f, 0.3f, ~0, IgnoreTriggers)) continue;
                    if (InBarrier(p, track)) continue;
                    bool ground = Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out RaycastHit g, 1.8f, ~0, IgnoreTriggers)
                                  && g.normal.y > 0.6f && g.point.y > y - 0.8f;
                    if (Sky(p))
                    {
                        how = ground ? $"walk out at ({next.x}, {next.y})" : $"open edge at ({next.x}, {next.y})";
                        return true;
                    }
                    if (ground) open.Enqueue((next, g.point.y, 0));
                    else if (air < 3) open.Enqueue((next, y, air + 1));    // past an edge, still under cover
                }
            }
            return false;
        }

        static Material MaterialAsset(string name, string shaderName)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shaderName)) { name = name, enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>The roof height under every half metre of the open scene, and what it belongs to.</summary>
        [MenuItem("Tools/Race/Scan Roofs")]
        public static void ScanRoofs()
        {
            Physics.SyncTransforms();
            var inv = CultureInfo.InvariantCulture;
            var bounds = new Bounds();
            bool first = true;
            foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
            {
                if (c.isTrigger || c.bounds.size.x > 300f || c.bounds.max.y < 4f) continue;
                if (first) { bounds = c.bounds; first = false; }
                else bounds.Encapsulate(c.bounds);
            }
            const float step = 0.5f;
            int nx = Mathf.CeilToInt(bounds.size.x / step), nz = Mathf.CeilToInt(bounds.size.z / step);
            var ids = new Dictionary<string, int>();
            var names = new List<string>();
            var text = new StringBuilder();
            text.AppendLine($"{bounds.min.x.ToString(inv)} {bounds.min.z.ToString(inv)} {step.ToString(inv)} {nx} {nz}");
            float top = bounds.max.y + 5f;
            for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                var origin = new Vector3(bounds.min.x + (i + 0.5f) * step, top, bounds.min.z + (k + 0.5f) * step);
                if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, top - 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y < 4f) continue;
                string owner = Owner(hit.collider.transform);
                if (!ids.TryGetValue(owner, out int id))
                {
                    id = names.Count;
                    ids[owner] = id;
                    names.Add(owner);
                }
                text.AppendLine($"{i} {k} {hit.point.y.ToString("F2", inv)} {id} {(hit.normal.y > 0.75f ? 1 : 0)}");
            }
            text.AppendLine("#OWNERS");
            foreach (string n in names) text.AppendLine(n);
            Directory.CreateDirectory(Path.GetDirectoryName(GridPath));
            File.WriteAllText(GridPath, text.ToString());
            Debug.Log($"Race: scanned {nx}x{nz} spots over {names.Count} objects into {GridPath}");
        }

        /// <summary>The building, bridge or plank a collider is part of.</summary>
        static string Owner(Transform t)
        {
            var path = new List<Transform>();
            for (Transform q = t; q != null; q = q.parent) path.Insert(0, q);
            Transform root = path[0];
            if (path.Count > 1 && (root.name == "City_Greybox" || root.name == "Planks" || root.name == "Structures" || root.name == "City_Street"))
                return root.name == "City_Greybox" && path.Count > 2 ? path[1].name + "/" + path[2].name : root.name + "/" + path[1].name;
            return root.name;
        }

        static void DrawSelectedTrack(SceneView view)
        {
            if (!(Selection.activeObject is RaceTrack track)) return;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;

            Handles.color = new Color(0.3f, 0.85f, 1f, 0.9f);
            foreach (RaceTrack.Barrier b in track.barriers) Handles.DrawWireCube(b.center, b.size);

            Vector3? previous = null;
            for (int i = 0; i < track.startSpots.Count; i++)
            {
                RaceTrack.StartSpot s = track.startSpots[i];
                Handles.color = Color.green;
                Handles.DrawWireDisc(s.position, Vector3.up, 0.5f);
                Handles.ArrowHandleCap(0, s.position + Vector3.up * 0.1f, Quaternion.Euler(0f, s.yaw, 0f), 1.4f, EventType.Repaint);
                if (i == 0) previous = s.position;
            }
            for (int i = 0; i < track.checkpoints.Count; i++)
            {
                RaceTrack.Checkpoint c = track.checkpoints[i];
                bool finish = i == track.checkpoints.Count - 1;
                Handles.color = finish ? new Color(1f, 0.8f, 0.2f) : new Color(0.3f, 0.85f, 1f);
                Handles.DrawWireDisc(c.position, Vector3.up, c.radius);
                Handles.DrawLine(c.position, c.position + Vector3.up * 12f, 3f);
                Handles.Label(c.position + Vector3.up * 12.5f, finish ? "Finish" : $"Checkpoint {i + 1}");
                if (previous.HasValue)
                {
                    Handles.color = new Color(1f, 1f, 1f, 0.6f);
                    Handles.DrawDottedLine(previous.Value + Vector3.up, c.position + Vector3.up, 4f);
                }
                previous = c.position;
            }
        }
    }
}
