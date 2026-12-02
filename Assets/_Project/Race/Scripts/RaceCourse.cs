using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Showrunner.Race
{
    /// <summary>
    /// What a track puts into the world while it's being raced: the barriers, a beacon over the next checkpoint and
    /// markers on the start grid. It's all made when the track starts and destroyed with this object.
    /// </summary>
    public class RaceCourse : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int FadeId = Shader.PropertyToID("_Fade");

        RaceTrack track;
        RaceTrackLibrary library;
        readonly List<GameObject> beacons = new List<GameObject>();
        GameObject startMarkers;
        MaterialPropertyBlock block;

        public RaceTrack Track => track;

        public static RaceCourse Build(RaceTrack track, RaceTrackLibrary library)
        {
            var root = new GameObject($"Race Track: {track.trackName} (runtime)");
            var course = root.AddComponent<RaceCourse>();
            course.track = track;
            course.library = library;
            course.block = new MaterialPropertyBlock();
            course.BuildBarriers();
            course.BuildBeacons();
            course.BuildStartMarkers();
            return course;
        }

        void BuildBarriers()
        {
            var parent = new GameObject("Barriers").transform;
            parent.SetParent(transform, false);
            foreach (RaceTrack.Barrier b in track.barriers)
            {
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Barrier";
                wall.transform.SetParent(parent, false);
                wall.transform.SetPositionAndRotation(b.center, Quaternion.identity);
                wall.transform.localScale = b.size;
                wall.AddComponent<Showrunner.Player.NoWallRun>();    // solid, but nothing to wall-run along
                var renderer = wall.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = library.barrierMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        void BuildBeacons()
        {
            var parent = new GameObject("Beacons").transform;
            parent.SetParent(transform, false);
            for (int i = 0; i < track.checkpoints.Count; i++)
            {
                RaceTrack.Checkpoint c = track.checkpoints[i];
                bool finish = i == track.checkpoints.Count - 1;
                var beacon = new GameObject(finish ? "Finish" : $"Checkpoint {i + 1}");
                beacon.transform.SetParent(parent, false);
                beacon.transform.position = c.position;

                float width = finish ? 2.2f : 1.5f;
                float height = BeamHeight(c);
                Shape(beacon.transform, PrimitiveType.Cylinder, "Beam",
                      new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height * 0.5f, width), finish, 1f);
                Shape(beacon.transform, PrimitiveType.Cylinder, "Ring",
                      new Vector3(0f, 0.04f, 0f), new Vector3(c.radius * 2f, 0.02f, c.radius * 2f), finish, 0f);
                beacon.SetActive(false);
                beacons.Add(beacon);
            }
        }

        /// <summary>
        /// How tall the beam is. Indoors it starts on the floor and has to come out through the roof, so it's as tall
        /// as the building above it plus the usual height.
        /// </summary>
        float BeamHeight(RaceTrack.Checkpoint c)
        {
            if (c.ceiling <= 0f) return library.beaconHeight;
            float top = c.position.y;
            Vector3 from = new Vector3(c.position.x, c.position.y + 400f, c.position.z);
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 400f - 0.5f, ~0, QueryTriggerInteraction.Ignore))
                top = Mathf.Max(top, hit.point.y);
            return top - c.position.y + library.beaconHeight;
        }

        void BuildStartMarkers()
        {
            startMarkers = new GameObject("Start Grid");
            startMarkers.transform.SetParent(transform, false);
            foreach (RaceTrack.StartSpot s in track.startSpots)
            {
                GameObject pad = Shape(startMarkers.transform, PrimitiveType.Cube, "Start Spot",
                                       s.position + Vector3.up * 0.03f, new Vector3(1.1f, 0.02f, 1.1f), false, 0f);
                pad.transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
            }
        }

        GameObject Shape(Transform parent, PrimitiveType type, string name, Vector3 localPosition, Vector3 scale, bool finish, float fade)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = library.beaconMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            block.Clear();
            block.SetColor(ColorId, finish ? library.finishColor : library.beaconColor);
            block.SetFloat(FadeId, fade);
            renderer.SetPropertyBlock(block);
            return go;
        }

        /// <summary>Lights the beacon over the checkpoint players are heading for; -1 turns them all off.</summary>
        public void ShowNext(int index)
        {
            for (int i = 0; i < beacons.Count; i++)
                beacons[i].SetActive(i == index);
        }

        public void ShowStartGrid(bool show)
        {
            if (startMarkers != null) startMarkers.SetActive(show);
        }
    }
}
