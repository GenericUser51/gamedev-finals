using UnityEngine;
using UnityEngine.InputSystem;

namespace Showrunner.Race
{
    /// <summary>
    /// The race on screen: the timer at the top, the countdown, how far the next beacon is, the results, and the
    /// host's track list ([T], then a number). Tracks that have been raced since every track was last played are
    /// greyed out and can't be picked.
    /// </summary>
    public class RaceHud : MonoBehaviour
    {
        const float GoShownFor = 0.9f;

        bool menuOpen;
        float scale;
        GUIStyle timer, big, label, small, smallCentre, panel, row, rowDim, heading;
        Texture2D panelTexture, arrowTexture;

        int lastCount = int.MinValue;

        /// <summary>A tick on 3, 2, 1 and a different sound on GO.</summary>
        void CountdownSounds(RaceManager race)
        {
            var sounds = Showrunner.Player.GameAudio.Instance;
            if (sounds == null || !race.HasTrack) return;
            int count = race.Phase == RacePhase.Countdown ? Mathf.CeilToInt(race.CountdownLeft)
                      : race.Phase == RacePhase.Racing && -race.CountdownLeft < 0.5f ? 0 : int.MinValue;
            if (count == lastCount) return;
            if (count > 0 && count <= 3) Showrunner.Player.GameAudio.Play2D(sounds.countdownTick, 0.6f);
            else if (count == 0 && lastCount > 0) Showrunner.Player.GameAudio.Play2D(sounds.countdownGo, 0.75f);
            lastCount = count;
        }

        void Update()
        {
            RaceManager race = RaceManager.Instance;
            Keyboard keys = Keyboard.current;
            if (race != null) CountdownSounds(race);
            if (race == null || keys == null) return;

            if (!race.CanChooseTrack)
            {
                menuOpen = false;
                return;
            }
            if (keys.tKey.wasPressedThisFrame) menuOpen = !menuOpen;
            if (keys.escapeKey.wasPressedThisFrame) menuOpen = false;
            if (!menuOpen) return;

            int count = Mathf.Min(9, race.Library.tracks.Count);
            for (int i = 0; i < count; i++)
            {
                if (!keys[Key.Digit1 + i].wasPressedThisFrame && !keys[Key.Numpad1 + i].wasPressedThisFrame) continue;
                if (race.Choose(i)) menuOpen = false;
            }
        }

        void OnDestroy()
        {
            if (panelTexture != null) Destroy(panelTexture);
            if (arrowTexture != null) Destroy(arrowTexture);
        }

        void OnGUI()
        {
            RaceManager race = RaceManager.Instance;
            if (race == null || !race.HasTrack) return;
            Styles();

            float w = Screen.width, h = Screen.height;
            RaceTrack track = race.Track;

            // Timer, and where you're up to.
            GUI.Label(new Rect(0f, 14f * scale, w, 64f * scale), Clock(race.Elapsed), timer);
            string progress = race.Phase == RacePhase.Racing
                ? $"{track.trackName}   ·   Checkpoint {race.NextCheckpoint + 1}/{race.CheckpointCount}" +
                  (race.DistanceToNext >= 0f ? $"   ·   {race.DistanceToNext:0} m" : "")
                : track.trackName;
            GUI.Label(new Rect(0f, 74f * scale, w, 28f * scale), progress, label);
            if (race.Phase == RacePhase.Countdown || race.Phase == RacePhase.Racing) DrawArrow(race, w);

            switch (race.Phase)
            {
                case RacePhase.Countdown:
                {
                    float left = race.CountdownLeft;
                    GUI.Label(new Rect(0f, h * 0.30f, w, 120f * scale), Mathf.CeilToInt(left).ToString(), big);
                    GUI.Label(new Rect(w * 0.2f, h * 0.30f + 120f * scale, w * 0.6f, 60f * scale), track.description, label);
                    break;
                }
                case RacePhase.Racing:
                    if (-race.CountdownLeft < GoShownFor)
                        GUI.Label(new Rect(0f, h * 0.30f, w, 120f * scale), "GO!", big);
                    GUI.Label(new Rect(16f * scale, h - 34f * scale, w, 24f * scale), "[R] Back to last checkpoint", small);
                    break;
                case RacePhase.Finished:
                {
                    GUI.Label(new Rect(0f, h * 0.30f, w, 120f * scale), "FINISHED", big);
                    float wait = race.FinishWaitLeft;
                    GUI.Label(new Rect(0f, h * 0.30f + 120f * scale, w, 30f * scale),
                              wait > 0f ? $"Waiting for the others · {wait:0}s" : "Waiting for the others", label);
                    break;
                }
                case RacePhase.Results:
                    DrawResults(race, w, h);
                    break;
            }

            if (race.CanChooseTrack)
            {
                if (menuOpen) DrawTrackList(race, w, h);
                else GUI.Label(new Rect(16f * scale, h - 58f * scale, w, 24f * scale), "[T] Choose track", small);
            }
        }

        /// <summary>
        /// An arrow under the timer that points at the next checkpoint, relative to where the player is looking
        /// (straight up = dead ahead), with how far above or below it is when that's more than a few metres.
        /// </summary>
        void DrawArrow(RaceManager race, float w)
        {
            Vector3? target = race.NextCheckpointPosition;
            Transform player = race.LocalPlayer;
            if (target == null || player == null) return;

            Camera cam = Camera.main;
            Vector3 forward = cam != null ? cam.transform.forward : player.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = player.forward;
            Vector3 to = target.Value - player.position;
            float rise = to.y;
            to.y = 0f;
            float angle = to.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(forward, to, Vector3.up);

            bool finish = race.NextCheckpoint == race.CheckpointCount - 1;
            Color colour = finish ? race.Library.finishColor : race.Library.beaconColor;
            colour.a = 1f;

            float size = 56f * scale;
            var centre = new Vector2(w * 0.5f, 108f * scale + size * 0.5f);
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColour = GUI.color;
            GUIUtility.RotateAroundPivot(angle, centre);
            GUI.color = new Color(0f, 0f, 0f, 0.45f);    // soft shadow so it reads against the sky
            GUI.DrawTexture(new Rect(centre.x - size * 0.5f + 2f, centre.y - size * 0.5f + 2f, size, size), arrowTexture);
            GUI.color = colour;
            GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), arrowTexture);
            GUI.matrix = oldMatrix;
            GUI.color = oldColour;

            if (Mathf.Abs(rise) > 3f)
                GUI.Label(new Rect(0f, centre.y + size * 0.5f + 2f * scale, w, 24f * scale),
                          rise > 0f ? $"▲ {rise:0} m up" : $"▼ {-rise:0} m down", smallCentre);
        }

        /// <summary>A white arrow pointing up, with soft edges; tinted when it's drawn.</summary>
        static Texture2D MakeArrow()
        {
            const int n = 64, samples = 4;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float u = (x + (sx + 0.5f) / samples) / n - 0.5f;   // -0.5 .. 0.5, left to right
                            float v = (y + (sy + 0.5f) / samples) / n;          // 0 at the bottom, 1 at the top
                            bool head = v >= 0.48f && v <= 0.96f && Mathf.Abs(u) <= (0.96f - v) * 0.92f;
                            bool shaft = v >= 0.06f && v < 0.5f && Mathf.Abs(u) <= 0.13f;
                            if (head || shaft) inside++;
                        }
                    pixels[y * n + x] = new Color(1f, 1f, 1f, inside / (float)(samples * samples));
                }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        void DrawResults(RaceManager race, float w, float h)
        {
            int lines = Mathf.Max(1, race.Results.Count);
            float pw = 420f * scale, ph = (118f + 30f * lines) * scale;
            var box = new Rect((w - pw) * 0.5f, h * 0.24f, pw, ph);
            GUI.Box(box, GUIContent.none, panel);
            GUI.Label(new Rect(box.x, box.y + 12f * scale, pw, 34f * scale), "RESULTS", heading);
            float y = box.y + 56f * scale;
            for (int i = 0; i < race.Results.Count; i++)
            {
                RaceManager.Result r = race.Results[i];
                bool you = r.clientId == race.LocalId;
                string who = you ? "You" : $"Player {r.clientId + 1}";
                string time = r.time < 0f ? "DNF" : Clock(r.time);
                GUI.Label(new Rect(box.x + 24f * scale, y, pw - 48f * scale, 28f * scale),
                          $"{(r.time < 0f ? "–" : (i + 1).ToString())}.  {who}", you ? row : rowDim);
                GUI.Label(new Rect(box.x + 24f * scale, y, pw - 48f * scale, 28f * scale), time,
                          new GUIStyle(you ? row : rowDim) { alignment = TextAnchor.MiddleRight });
                y += 30f * scale;
            }
            GUI.Label(new Rect(box.x, box.yMax - 40f * scale, pw, 28f * scale),
                      $"Next track in {Mathf.Max(0f, race.ResultsLeft):0}", label);
        }

        void DrawTrackList(RaceManager race, float w, float h)
        {
            int count = Mathf.Min(9, race.Library.tracks.Count);
            float pw = 460f * scale, ph = (100f + 30f * count) * scale;
            var box = new Rect(16f * scale, h - ph - 16f * scale, pw, ph);
            GUI.Box(box, GUIContent.none, panel);
            GUI.Label(new Rect(box.x, box.y + 10f * scale, pw, 32f * scale), "CHOOSE TRACK", heading);
            float y = box.y + 50f * scale;
            for (int i = 0; i < count; i++)
            {
                RaceTrack t = race.Library.tracks[i];
                string note = i == race.TrackIndex ? "  (now)" : race.IsPlayed(i) ? "  (played)" : $"  {t.RouteLength:0} m";
                GUI.Label(new Rect(box.x + 20f * scale, y, pw - 40f * scale, 28f * scale),
                          $"{i + 1}.  {t.trackName}{note}", race.CanPick(i) ? row : rowDim);
                y += 30f * scale;
            }
            GUI.Label(new Rect(box.x + 20f * scale, box.yMax - 40f * scale, pw, 28f * scale),
                      "Number to start it · [T] Close · Every track plays once before any repeats", small);
        }

        static string Clock(float seconds)
        {
            int minutes = (int)(seconds / 60f);
            return $"{minutes}:{seconds - minutes * 60f:00.00}";
        }

        void Styles()
        {
            float now = Mathf.Max(0.6f, Screen.height / 1080f);
            if (timer != null && Mathf.Approximately(now, scale)) return;
            scale = now;

            if (panelTexture == null)
            {
                panelTexture = new Texture2D(1, 1);
                panelTexture.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.1f, 0.82f));
                panelTexture.Apply();
            }
            Color text = new Color(0.94f, 0.97f, 1f), dim = new Color(0.6f, 0.65f, 0.72f), accent = new Color(1f, 0.82f, 0.3f);
            GUIStyle Make(int size, FontStyle style, Color colour, TextAnchor anchor) => new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(size * scale), fontStyle = style, alignment = anchor, wordWrap = true,
                normal = { textColor = colour },
            };
            timer = Make(48, FontStyle.Bold, text, TextAnchor.UpperCenter);
            big = Make(96, FontStyle.Bold, accent, TextAnchor.MiddleCenter);
            label = Make(20, FontStyle.Bold, text, TextAnchor.UpperCenter);
            small = Make(16, FontStyle.Normal, text, TextAnchor.UpperLeft);
            smallCentre = Make(16, FontStyle.Bold, text, TextAnchor.UpperCenter);
            if (arrowTexture == null) arrowTexture = MakeArrow();
            heading = Make(26, FontStyle.Bold, accent, TextAnchor.UpperCenter);
            row = Make(20, FontStyle.Bold, text, TextAnchor.MiddleLeft);
            rowDim = Make(20, FontStyle.Normal, dim, TextAnchor.MiddleLeft);
            panel = new GUIStyle(GUI.skin.box) { normal = { background = panelTexture } };
        }
    }
}
