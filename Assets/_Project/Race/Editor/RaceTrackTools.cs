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
