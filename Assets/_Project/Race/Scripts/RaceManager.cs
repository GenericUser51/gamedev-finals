using System.Collections.Generic;
using Showrunner.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using SceneCheckpoint = Showrunner.Gameplay.Checkpoint;

namespace Showrunner.Race
{
    public enum RacePhase
    {
        /// <summary>On the start grid, counting down.</summary>
        Countdown,
        Racing,
        /// <summary>This player is over the line; others may still be racing.</summary>
        Finished,
        /// <summary>Everyone's done (or out of time): the results are up until the next track starts.</summary>
        Results,
    }

    /// <summary>
    /// Runs races in any scene the track library lists. Nothing has to be added to the scene: this starts itself,
    /// builds the current track's barriers and beacons, and removes them when the track changes.
    ///
    /// The host (or the only player, offline) picks the tracks: a new one after every race, and never one that's been
    /// raced since every track was last played. In multiplayer the host tells everyone which track and when it starts,
    /// collects finish times and sends out the results.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class RaceManager : MonoBehaviour
    {
        const string StateMessage = "Showrunner.Race.State";
        const string FinishMessage = "Showrunner.Race.Finish";
        const string ResultsMessage = "Showrunner.Race.Results";

        public struct Result
        {
            public ulong clientId;
            /// <summary>Seconds, or below zero if they didn't finish.</summary>
            public float time;
        }

        public static RaceManager Instance { get; private set; }

        static readonly int PlayerPositionId = Shader.PropertyToID("_RacePlayerPosition");

        RaceTrackLibrary library;
        RaceCourse course;
        PlayerMovement player;

        int trackIndex = -1, raceId, nextCheckpoint;
        double startTime, resultsEnd, firstFinish = -1;
        float finishTime;
        RacePhase phase;
        Vector3 gridSpot;
        readonly HashSet<int> played = new HashSet<int>();
        readonly Dictionary<ulong, float> finishers = new Dictionary<ulong, float>();
        readonly List<Result> results = new List<Result>();
        readonly List<Collider> sceneCheckpoints = new List<Collider>();

        bool networked;
        NetworkManager registeredWith;

        public RaceTrackLibrary Library => library;
        public RaceTrack Track => trackIndex >= 0 ? library.tracks[trackIndex] : null;
        public int TrackIndex => trackIndex;
        public RacePhase Phase => phase;
        public int NextCheckpoint => nextCheckpoint;
        public int CheckpointCount => Track != null ? Track.checkpoints.Count : 0;
        public IReadOnlyList<Result> Results => results;
        public bool HasTrack => course != null;
        /// <summary>Only the host (or the only player) chooses tracks.</summary>
        public bool CanChooseTrack => !networked || NetworkManager.Singleton.IsServer;
        public ulong LocalId => networked ? NetworkManager.Singleton.LocalClientId : 0;
        public double Now => networked ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
        public float CountdownLeft => (float)(startTime - Now);
        public float ResultsLeft => (float)(resultsEnd - Now);
        public float FinishWaitLeft => firstFinish < 0 ? -1f : (float)(firstFinish + library.finishWaitSeconds - Now);
        public bool LocalFinished => phase == RacePhase.Finished || (phase == RacePhase.Results && finishTime > 0f);

        /// <summary>The time to show: running while racing, then this player's finish time.</summary>
        public float Elapsed => phase switch
        {
            RacePhase.Countdown => 0f,
            RacePhase.Racing => Mathf.Max(0f, (float)(Now - startTime)),
            _ => finishTime,
        };

        public bool IsPlayed(int index) => played.Contains(index);
        public bool CanPick(int index) => index != trackIndex && !played.Contains(index);

        /// <summary>How far the next checkpoint is, along the ground; -1 if there isn't one.</summary>
        public float DistanceToNext
        {
            get
            {
                if (player == null || Track == null || nextCheckpoint >= CheckpointCount) return -1f;
                Vector3 d = Track.checkpoints[nextCheckpoint].position - player.transform.position;
                d.y = 0f;
                return d.magnitude;
            }
        }

        public Vector3? NextCheckpointPosition =>
            Track != null && nextCheckpoint < CheckpointCount ? Track.checkpoints[nextCheckpoint].position : (Vector3?)null;

        public Transform LocalPlayer => player != null ? player.transform : null;

        // ----------------------------------------------------------------------------------------- starting up

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Instance != null || mode != LoadSceneMode.Single) return;
            var lib = Resources.Load<RaceTrackLibrary>(RaceTrackLibrary.ResourceName);
            if (lib == null || !lib.UsedIn(scene.name) || lib.tracks.Count == 0) return;
            var go = new GameObject("Race Manager (runtime)");
            go.AddComponent<RaceManager>().library = lib;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            // The scene's own checkpoints would move the respawn point off the track.
            foreach (SceneCheckpoint c in FindObjectsByType<SceneCheckpoint>(FindObjectsInactive.Include))
                foreach (Collider col in c.GetComponents<Collider>())
                    if (col.enabled)
                    {
                        col.enabled = false;
                        sceneCheckpoints.Add(col);
                    }

            networked = IsNetworked();
            if (networked) Register();
            if (CanChooseTrack) Begin(Pick());
        }

        void OnDestroy()
        {
            Unregister();
            foreach (Collider col in sceneCheckpoints)
                if (col != null) col.enabled = true;
            ClearCourse();
            Shader.SetGlobalVector(PlayerPositionId, Vector4.zero);
            if (Instance == this) Instance = null;
        }

        static bool IsNetworked()
        {
            NetworkManager nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening && nm.CustomMessagingManager != null;
        }

        // ----------------------------------------------------------------------------------------- every frame

        void Update()
        {
            bool nowNetworked = IsNetworked();
            if (nowNetworked != networked)
            {
                Unregister();
                networked = nowNetworked;
                if (networked) Register();
                // Hosting, or back to playing alone: start this track again. Joining: wait for the host's track.
                if (CanChooseTrack) Begin(trackIndex >= 0 ? trackIndex : Pick(), newTrack: trackIndex < 0);
                else ClearCourse();
            }

            FindPlayer();
            // The barriers only really show close to the player.
            Shader.SetGlobalVector(PlayerPositionId, player != null ? (Vector4)player.transform.position + new Vector4(0f, 0f, 0f, 1f) : Vector4.zero);
            if (course == null) return;
            CountdownSounds();

            switch (phase)
            {
                case RacePhase.Countdown:
                    HoldOnGrid();
                    if (Now >= startTime)
                    {
                        phase = RacePhase.Racing;
                        course.ShowStartGrid(false);
                    }
                    break;

                case RacePhase.Racing:
                    if (player != null)
                    {
                        CheckCheckpoint();
                        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && SceneCheckpoint.HasCurrent)
                            player.Teleport(SceneCheckpoint.CurrentPosition, SceneCheckpoint.CurrentRotation);
                    }
                    break;

                case RacePhase.Results:
                    if (CanChooseTrack && Now >= resultsEnd) Begin(Pick());
                    break;
            }

            if (CanChooseTrack && (phase == RacePhase.Racing || phase == RacePhase.Finished) && EveryoneDone())
                EndRace();
        }

        int lastCount = int.MinValue;
        void CountdownSounds()
        {
            GameAudio sounds = GameAudio.Instance;
            if (sounds == null) return;
            int count = phase == RacePhase.Countdown ? Mathf.CeilToInt(CountdownLeft)
                      : phase == RacePhase.Racing && -CountdownLeft < 0.5f ? 0 : int.MinValue;
            if (count == lastCount) return;
            if (count > 0 && count <= 3) GameAudio.Play2D(sounds.countdownTick, 0.6f);
            else if (count == 0 && lastCount > 0) GameAudio.Play2D(sounds.countdownGo, 0.75f);
            lastCount = count;
        }

        void FindPlayer()
        {
            if (player != null && player.enabled && player.gameObject.activeInHierarchy) return;
            player = null;
            foreach (PlayerMovement m in FindObjectsByType<PlayerMovement>(FindObjectsInactive.Exclude))
            {
                // Other people's players have their movement turned off.
                if (!m.enabled) continue;
                player = m;
                if (m.CompareTag("Player")) break;
            }
            if (player != null && phase == RacePhase.Countdown) PlaceOnGrid();
        }

        void HoldOnGrid()
        {
            if (player == null) return;
            // Settling onto the roof is fine; walking or jumping off the spot isn't.
            Vector3 offset = player.transform.position - gridSpot;
            if (new Vector2(offset.x, offset.z).sqrMagnitude > 0.08f * 0.08f || offset.y > 0.3f || offset.y < -0.5f)
                player.Teleport(gridSpot, player.transform.rotation);     // keeps where they're looking
        }

        void CheckCheckpoint()
        {
            RaceTrack.Checkpoint c = Track.checkpoints[nextCheckpoint];
            Vector3 d = player.transform.position - c.position;
            float top = c.ceiling > 0f ? Mathf.Min(4.5f, c.ceiling - 0.5f) : 4.5f;   // indoors: not from upstairs
            if (d.y < -1.5f || d.y > top || new Vector2(d.x, d.z).sqrMagnitude > c.radius * c.radius) return;

            SceneCheckpoint.SetCurrent(c.position + Vector3.up * 0.05f, Quaternion.Euler(0f, c.yaw, 0f));
            nextCheckpoint++;
            GameAudio sounds = GameAudio.Instance;
            if (nextCheckpoint < CheckpointCount)
            {
                if (sounds != null) GameAudio.Play2D(sounds.checkpoint, 0.7f);
                course.ShowNext(nextCheckpoint);
                return;
            }
            if (sounds != null) GameAudio.Play2D(sounds.finish, 0.8f);

            finishTime = Mathf.Max(0.01f, (float)(Now - startTime));
            phase = RacePhase.Finished;
            course.ShowNext(-1);
            if (CanChooseTrack) RecordFinish(LocalId, finishTime);
            else SendFinish(finishTime);
        }

        // ----------------------------------------------------------------------------------------- tracks

        /// <summary>The tracks go in order: the first one to start with, then the one after the track just raced,
        /// back to the first after the last.</summary>
        int Pick() => trackIndex < 0 ? 0 : (trackIndex + 1) % library.tracks.Count;

        /// <summary>Starts a track the host chose from the list.</summary>
        public bool Choose(int index)
        {
            if (!CanChooseTrack || index < 0 || index >= library.tracks.Count || !CanPick(index)) return false;
            Begin(index);
            return true;
        }

        void Begin(int index, bool newTrack = true)
        {
            if (newTrack)
            {
                if (played.Count >= library.tracks.Count) played.Clear();
                played.Add(index);
            }
            raceId++;
            double start = Now + library.countdownSeconds;
            Apply(index, raceId, start);
            if (networked) SendState(null);
        }

        void Apply(int index, int id, double start)
        {
            ClearCourse();
            trackIndex = index;
            raceId = id;
            startTime = start;
            nextCheckpoint = 0;
            finishTime = 0f;
            firstFinish = -1;
            finishers.Clear();
            results.Clear();

            course = RaceCourse.Build(library.tracks[index], library);
            course.ShowNext(0);
            phase = Now < startTime ? RacePhase.Countdown : RacePhase.Racing;
            course.ShowStartGrid(phase == RacePhase.Countdown);
            PlaceOnGrid();
        }

        void PlaceOnGrid()
        {
            RaceTrack track = Track;
            if (player == null || track == null || track.startSpots.Count == 0) return;
            RaceTrack.StartSpot spot = track.startSpots[(int)(LocalId % (ulong)track.startSpots.Count)];
            gridSpot = spot.position + Vector3.up * 0.05f;
            Quaternion facing = Quaternion.Euler(0f, spot.yaw, 0f);
            player.Teleport(gridSpot, facing);
            SceneCheckpoint.SetCurrent(gridSpot, facing);
        }

        void ClearCourse()
        {
            if (course != null) Destroy(course.gameObject);
            course = null;
        }

        // ----------------------------------------------------------------------------------------- finishing

        void RecordFinish(ulong clientId, float time)
        {
            if (finishers.ContainsKey(clientId)) return;
            finishers[clientId] = time;
            if (firstFinish < 0) firstFinish = Now;
        }

        bool EveryoneDone()
        {
            if (!networked) return finishers.Count > 0;
            if (firstFinish >= 0 && Now >= firstFinish + library.finishWaitSeconds) return true;
            NetworkManager nm = NetworkManager.Singleton;
            int racers = 0;
            foreach (ulong id in nm.ConnectedClientsIds)
            {
                if (id == NetworkManager.ServerClientId && !nm.IsHost) continue;     // a dedicated server doesn't race
                racers++;
                if (!finishers.ContainsKey(id)) return false;
            }
            return racers > 0;
        }

        void EndRace()
        {
            var list = new List<Result>();
            foreach (KeyValuePair<ulong, float> f in finishers) list.Add(new Result { clientId = f.Key, time = f.Value });
            if (networked)
            {
                NetworkManager nm = NetworkManager.Singleton;
                foreach (ulong id in nm.ConnectedClientsIds)
                    if (!finishers.ContainsKey(id) && (id != NetworkManager.ServerClientId || nm.IsHost))
                        list.Add(new Result { clientId = id, time = -1f });
            }
            list.Sort((a, b) => a.time < 0 == b.time < 0 ? a.time.CompareTo(b.time) : a.time < 0 ? 1 : -1);
            double end = Now + library.resultsSeconds;
            ShowResults(raceId, end, list);
            if (networked) SendResults();
        }

        void ShowResults(int id, double end, List<Result> list)
        {
            if (id != raceId) return;
            results.Clear();
            results.AddRange(list);
            resultsEnd = end;
            phase = RacePhase.Results;
            if (course != null) course.ShowNext(-1);
        }

        // ----------------------------------------------------------------------------------------- multiplayer

        void Register()
        {
            NetworkManager nm = NetworkManager.Singleton;
            CustomMessagingManager messages = nm.CustomMessagingManager;
            messages.RegisterNamedMessageHandler(StateMessage, OnState);
            messages.RegisterNamedMessageHandler(FinishMessage, OnFinish);
            messages.RegisterNamedMessageHandler(ResultsMessage, OnResults);
            nm.OnClientConnectedCallback += OnClientConnected;
            registeredWith = nm;
        }

        void Unregister()
        {
            if (registeredWith == null) return;
            CustomMessagingManager messages = registeredWith.CustomMessagingManager;
            if (messages != null)
            {
                messages.UnregisterNamedMessageHandler(StateMessage);
                messages.UnregisterNamedMessageHandler(FinishMessage);
                messages.UnregisterNamedMessageHandler(ResultsMessage);
            }
            registeredWith.OnClientConnectedCallback -= OnClientConnected;
            registeredWith = null;
        }

        void OnClientConnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm.IsServer && clientId != NetworkManager.ServerClientId && trackIndex >= 0) SendState(clientId);
        }

        void SendState(ulong? to)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (!nm.IsServer) return;
            using var writer = new FastBufferWriter(32, Allocator.Temp);
            writer.WriteValueSafe(trackIndex);
            writer.WriteValueSafe(raceId);
            writer.WriteValueSafe(startTime);
            if (to.HasValue) nm.CustomMessagingManager.SendNamedMessage(StateMessage, to.Value, writer);
            else nm.CustomMessagingManager.SendNamedMessageToAll(StateMessage, writer);
        }

        void OnState(ulong sender, FastBufferReader reader)
        {
            if (NetworkManager.Singleton.IsServer) return;
            reader.ReadValueSafe(out int index);
            reader.ReadValueSafe(out int id);
            reader.ReadValueSafe(out double start);
            if (index >= 0 && index < library.tracks.Count) Apply(index, id, start);
        }

        void SendFinish(float time)
        {
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            writer.WriteValueSafe(raceId);
            writer.WriteValueSafe(time);
            NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(FinishMessage, NetworkManager.ServerClientId, writer);
        }

        void OnFinish(ulong sender, FastBufferReader reader)
        {
            if (!NetworkManager.Singleton.IsServer) return;
            reader.ReadValueSafe(out int id);
            reader.ReadValueSafe(out float time);
            if (id == raceId && phase != RacePhase.Results) RecordFinish(sender, time);
        }

        void SendResults()
        {
            NetworkManager nm = NetworkManager.Singleton;
            using var writer = new FastBufferWriter(32 + results.Count * 12, Allocator.Temp);
            writer.WriteValueSafe(raceId);
            writer.WriteValueSafe(resultsEnd);
            writer.WriteValueSafe(results.Count);
            foreach (Result r in results)
            {
                writer.WriteValueSafe(r.clientId);
                writer.WriteValueSafe(r.time);
            }
            nm.CustomMessagingManager.SendNamedMessageToAll(ResultsMessage, writer);
        }

        void OnResults(ulong sender, FastBufferReader reader)
        {
            if (NetworkManager.Singleton.IsServer) return;
            reader.ReadValueSafe(out int id);
            reader.ReadValueSafe(out double end);
            reader.ReadValueSafe(out int count);
            var list = new List<Result>(count);
            for (int i = 0; i < count; i++)
            {
                reader.ReadValueSafe(out ulong clientId);
                reader.ReadValueSafe(out float time);
                list.Add(new Result { clientId = clientId, time = time });
            }
            ShowResults(id, end, list);
        }
    }
}
