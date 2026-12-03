using System;
using System.Collections.Generic;
using Showrunner.Gameplay;
using Showrunner.Multiplayer;
using Showrunner.Race;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class RaceHudView : MonoBehaviour
    {
        const float GoShownFor = 0.9f;

        Func<bool> inputEnabled;
        Action<string, Color> toast;

        RectTransform arrowRoot, arrow;
        RawImage arrowImage, arrowShadow;
        Text distanceText, riseText;
        Text bannerText, bannerSub;
        RectTransform resultsPanel, resultsList;
        Text resultsFooter;
        RectTransform pickerPanel, pickerList;
        readonly List<Text> pickerRows = new List<Text>();
        readonly List<Text> resultRows = new List<Text>();
        Texture2D arrowTexture;

        bool pickerOpen;
        int lastCheckpoint = -1, lastResultsCount = -1;

        public static RaceHudView Create(Transform hud, Func<bool> inputEnabled, Action<string, Color> toast)
        {
            var rt = UIFactory.Create("Race", hud).Stretch();
            var view = rt.gameObject.AddComponent<RaceHudView>();
            view.inputEnabled = inputEnabled;
            view.toast = toast;
            view.Build(rt);
            return view;
        }

        public bool PickerOpen => pickerOpen;

        void OnDisable() => pickerOpen = false;

        void OnDestroy()
        {
            if (arrowTexture != null) Destroy(arrowTexture);
        }

        void Build(RectTransform root)
        {
            arrowRoot = UIFactory.Create("Arrow", root).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(240f, 130f));
            arrowTexture = MakeArrow();
            arrowShadow = UIFactory.Create("Shadow", arrowRoot).gameObject.AddComponent<RawImage>();
            arrowShadow.texture = arrowTexture;
            arrowShadow.color = new Color(0f, 0f, 0f, 0.45f);
            arrowShadow.raycastTarget = false;
            arrowShadow.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(3f, -33f), new Vector2(60f, 60f));
            arrowImage = UIFactory.Create("Icon", arrowRoot).gameObject.AddComponent<RawImage>();
            arrowImage.texture = arrowTexture;
            arrowImage.raycastTarget = false;
            arrow = arrowImage.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(60f, 60f));
            distanceText = UIFactory.MakeText(arrowRoot, "", UIFactory.SizeHeading, UIFactory.TextColor, TextAnchor.UpperCenter, FontStyle.Bold).Shadowed();
            distanceText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(240f, 34f));
            riseText = UIFactory.MakeText(arrowRoot, "", UIFactory.SizeLabel, UIFactory.Cyan, TextAnchor.UpperCenter, FontStyle.Bold).Shadowed();
            riseText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -98f), new Vector2(240f, 26f));

            bannerText = UIFactory.MakeText(root, "", 150, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold).Shadowed(4f, 0.5f);
            bannerText.rectTransform.Place(new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 170f));
            bannerSub = UIFactory.MakeText(root, "", UIFactory.SizeHeading, UIFactory.TextColor, TextAnchor.UpperCenter, FontStyle.Bold).Shadowed().Wrapped();
            bannerSub.rectTransform.Place(new Vector2(0.5f, 0.66f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(900f, 80f));

            resultsPanel = UIFactory.MakePanel(root, "Results", 520f, "Results");
            resultsPanel.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(520f, 0f));
            resultsList = UIFactory.Create("Rows", resultsPanel);
            UIFactory.VerticalLayout(resultsList.gameObject, 2f);
            resultsFooter = UIFactory.MakeText(resultsPanel, "", UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold);
            resultsFooter.Height(30f);
            resultsPanel.gameObject.SetActive(false);

            pickerPanel = UIFactory.MakePanel(root, "TrackPicker", 520f, "Choose Track", "Press a number to start it. Every track plays once before any repeats.");
            pickerPanel.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(520f, 0f));
            pickerList = UIFactory.Create("Rows", pickerPanel);
            UIFactory.VerticalLayout(pickerList.gameObject, 2f);
            UIFactory.Spacer(pickerPanel, 4f);
            UIFactory.MakeText(pickerPanel, "T   CLOSE", UIFactory.SizeSmall, UIFactory.MutedText, TextAnchor.MiddleRight, FontStyle.Bold).Height(22f);
            pickerPanel.gameObject.SetActive(false);
        }

        void Update()
        {
            RaceManager race = RaceManager.Instance;
            bool active = race != null && race.HasTrack;
            if (!active)
            {
                arrowRoot.gameObject.SetActive(false);
                bannerText.text = bannerSub.text = "";
                resultsPanel.gameObject.SetActive(false);
                pickerOpen = false;
                pickerPanel.gameObject.SetActive(false);
                lastCheckpoint = -1;
                return;
            }

            HandleInput(race);
            UpdateArrow(race);
            UpdateBanner(race);
            UpdateCheckpointToast(race);
            UpdateResults(race);
            UpdatePicker(race);
        }

        void HandleInput(RaceManager race)
        {
            bool allowed = inputEnabled == null || inputEnabled();
            if (!race.CanChooseTrack || !allowed)
            {
                pickerOpen = false;
                return;
            }
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.tKey.wasPressedThisFrame)
            {
                pickerOpen = !pickerOpen;
                Showrunner.Player.GameAudio.UiToggle();
            }
            if (!pickerOpen) return;

            int count = Mathf.Min(9, race.Library.tracks.Count);
            for (int i = 0; i < count; i++)
            {
                if (!keys[Key.Digit1 + i].wasPressedThisFrame && !keys[Key.Numpad1 + i].wasPressedThisFrame) continue;
                if (race.Choose(i))
                {
                    pickerOpen = false;
                    Showrunner.Player.GameAudio.UiSelect();
                }
            }
        }

        void UpdateArrow(RaceManager race)
        {
            Vector3? target = race.NextCheckpointPosition;
            Transform player = race.LocalPlayer;
            bool show = (race.Phase == RacePhase.Countdown || race.Phase == RacePhase.Racing) && target != null && player != null;
            arrowRoot.gameObject.SetActive(show);
            if (!show) return;

            Camera cam = Camera.main;
            Vector3 forward = cam != null ? cam.transform.forward : player.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = player.forward;
            Vector3 to = target.Value - player.position;
            float rise = to.y;
            to.y = 0f;
            float angle = to.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(forward, to, Vector3.up);
            arrow.localEulerAngles = new Vector3(0f, 0f, -angle);
            arrowShadow.rectTransform.localEulerAngles = arrow.localEulerAngles;

            bool finish = race.NextCheckpoint == race.CheckpointCount - 1;
            Color c = finish ? race.Library.finishColor : race.Library.beaconColor;
            c.a = 1f;
            arrowImage.color = c;

            float distance = race.DistanceToNext;
            distanceText.text = distance >= 0f ? $"{distance:0} M" : "";
            distanceText.color = finish ? UIFactory.Gold : UIFactory.TextColor;
            riseText.text = Mathf.Abs(rise) > 3f ? (rise > 0f ? $"▲ {rise:0} M UP" : $"▼ {-rise:0} M DOWN") : "";
        }

        void UpdateBanner(RaceManager race)
        {
            string big = "", sub = "";
            Color color = UIFactory.Gold;
            switch (race.Phase)
            {
                case RacePhase.Countdown:
                    big = Mathf.CeilToInt(race.CountdownLeft).ToString();
                    sub = race.Track.description;
                    color = UIFactory.TextColor;
                    break;
                case RacePhase.Racing:
                    if (-race.CountdownLeft < GoShownFor)
                    {
                        big = "GO!";
                        color = UIFactory.Accent;
                    }
                    break;
                case RacePhase.Finished:
                    big = "FINISHED";
                    float wait = race.FinishWaitLeft;
                    sub = wait > 0f ? $"{RunStopwatch.Format(race.Elapsed)}   ·   WAITING FOR THE OTHERS  {wait:0}S"
                                    : $"{RunStopwatch.Format(race.Elapsed)}   ·   WAITING FOR THE OTHERS";
                    break;
            }
            bannerText.text = big;
            bannerText.color = color;
            bannerSub.text = sub;
        }

        void UpdateCheckpointToast(RaceManager race)
        {
            int next = race.NextCheckpoint;
            if (race.Phase == RacePhase.Racing && lastCheckpoint >= 0 && next > lastCheckpoint && next < race.CheckpointCount)
                toast?.Invoke($"CHECKPOINT  {next}/{race.CheckpointCount}", UIFactory.Accent);
            lastCheckpoint = next;
        }

        void UpdateResults(RaceManager race)
        {
            bool show = race.Phase == RacePhase.Results;
            if (resultsPanel.gameObject.activeSelf != show) resultsPanel.gameObject.SetActive(show);
            if (!show)
            {
                lastResultsCount = -1;
                return;
            }

            IReadOnlyList<RaceManager.Result> results = race.Results;
            if (results.Count != lastResultsCount)
            {
                lastResultsCount = results.Count;
                foreach (Text t in resultRows) Destroy(t.transform.parent.gameObject);
                resultRows.Clear();
                for (int i = 0; i < results.Count; i++)
                {
                    RaceManager.Result r = results[i];
                    bool you = r.clientId == race.LocalId;
                    string place = r.time < 0f ? "–" : (i + 1).ToString();
                    string time = r.time < 0f ? "DNF" : RunStopwatch.Format(r.time);
                    resultRows.Add(ResultRow(resultsList, place, NameOf(r.clientId, you), time, you, i == 0 && r.time >= 0f));
                }
            }
            resultsFooter.text = $"NEXT TRACK IN  {Mathf.Max(0f, race.ResultsLeft):0}";
        }

        static Text ResultRow(Transform parent, string place, string who, string time, bool you, bool winner)
        {
            var row = UIFactory.Create("Result", parent);
            UIFactory.HorizontalLayout(row.gameObject, 12f);
            row.Height(UIFactory.RowHeight);
            Color c = you ? UIFactory.Accent : UIFactory.TextColor;
            UIFactory.MakeText(row, place, UIFactory.SizeHeading, winner ? UIFactory.Gold : UIFactory.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold).Width(40f);
            UIFactory.MakeText(row, who, UIFactory.SizeBody, c, TextAnchor.MiddleLeft, FontStyle.Bold).Width(0f, 1f);
            var t = UIFactory.MakeText(row, time, UIFactory.SizeBody, c, TextAnchor.MiddleRight, FontStyle.Bold);
            t.Width(140f);
            return t;
        }

        static string NameOf(ulong clientId, bool you)
        {
            if (you) return "YOU";
            foreach (NetworkPlayer p in NetworkPlayer.All)
                if (p != null && p.OwnerClientId == clientId) return p.DisplayName;
            return $"PLAYER {clientId + 1}";
        }

        void UpdatePicker(RaceManager race)
        {
            if (pickerPanel.gameObject.activeSelf != pickerOpen) pickerPanel.gameObject.SetActive(pickerOpen);
            if (!pickerOpen) return;

            int count = Mathf.Min(9, race.Library.tracks.Count);
            while (pickerRows.Count < count)
            {
                var row = UIFactory.Create("Track", pickerList);
                UIFactory.HorizontalLayout(row.gameObject, 12f);
                row.Height(UIFactory.RowHeight);
                UIFactory.MakeText(row, (pickerRows.Count + 1).ToString(), UIFactory.SizeHeading, UIFactory.Accent, TextAnchor.MiddleLeft, FontStyle.Bold).Width(32f);
                var name = UIFactory.MakeText(row, "", UIFactory.SizeBody, UIFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
                name.Width(0f, 1f);
                UIFactory.MakeText(row, "", UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.MiddleRight, FontStyle.Bold).Width(120f);
                pickerRows.Add(name);
            }

            for (int i = 0; i < pickerRows.Count; i++)
            {
                Text name = pickerRows[i];
                bool exists = i < count;
                name.transform.parent.gameObject.SetActive(exists);
                if (!exists) continue;
                RaceTrack t = race.Library.tracks[i];
                bool can = race.CanPick(i);
                name.text = t.trackName.ToUpperInvariant();
                name.color = can ? UIFactory.TextColor : UIFactory.MutedText;
                var note = name.transform.parent.GetChild(2).GetComponent<Text>();
                note.text = i == race.TrackIndex ? "NOW" : race.IsPlayed(i) ? "PLAYED" : $"{t.RouteLength:0} M";
                var number = name.transform.parent.GetChild(0).GetComponent<Text>();
                number.color = can ? UIFactory.Accent : UIFactory.MutedText;
            }
        }

        static Texture2D MakeArrow()
        {
            const int n = 64, samples = 4;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float u = (x + (sx + 0.5f) / samples) / n - 0.5f;
                            float v = (y + (sy + 0.5f) / samples) / n;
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
    }
}
