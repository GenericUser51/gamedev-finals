using System;
using System.Collections.Generic;
using Showrunner.Gameplay;
using Showrunner.Multiplayer;
using Showrunner.Player;
using Showrunner.Race;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class GameHudView : MonoBehaviour
    {
        const float SpeedBarMax = 16f;
        const float ToastDuration = 2f;
        const float ToastRise = 14f;
        const float PunchTime = 0.35f;

        static readonly Vector2 Margin = new Vector2(48f, 40f);
        static readonly Color SpeedTrack = new Color(1f, 1f, 1f, 0.18f);

        Text speedText, timerText, progressText, statusText, toastText;
        RectTransform speedFill, toastRect;
        Image speedFillImage;
        CanvasGroup toastGroup;
        HudStandings standings;
        HudHints hints;
        Texture2D scrimTexture;
        readonly List<(string, string)> hintList = new List<(string, string)>();

        string lastProgress, playerStatus, networkStatus;
        float toastTimer, punch;

        public static GameHudView Create(Transform parent, Func<bool> inputEnabled)
        {
            var rt = UIFactory.Create("HUD", parent).Stretch();
            var view = rt.gameObject.AddComponent<GameHudView>();
            view.BuildScrims(rt);
            PlayerNameplates.Create(rt);
            RaceHudView.Create(rt, inputEnabled, view.ShowToast);
            view.BuildSpeed(rt);
            view.BuildTimer(rt);
            view.standings = HudStandings.Create(rt, Margin);
            view.hints = HudHints.Create(rt, Margin.y - 12f);
            view.BuildToast(rt);
            BuildCrosshair(rt);
            return view;
        }

        void OnDestroy()
        {
            if (scrimTexture != null) Destroy(scrimTexture);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            toastTimer = Mathf.Max(0f, toastTimer - dt);
            float shown = ToastDuration - toastTimer;
            float appear = Mathf.Clamp01(shown / 0.18f);
            toastGroup.alpha = Mathf.Min(appear, Mathf.Clamp01(toastTimer / 0.4f));
            toastRect.anchoredPosition = new Vector2(0f, -ToastRise * (1f - appear) * (1f - appear));

            punch = Mathf.Max(0f, punch - dt / PunchTime);
            progressText.rectTransform.localScale = Vector3.one * (1f + 0.18f * punch * punch);
        }

        void LateUpdate()
        {
            string status = networkStatus ?? playerStatus;
            statusText.gameObject.SetActive(!string.IsNullOrEmpty(status));
            statusText.text = status ?? "";
        }

        public void ShowToast(string message, Color color)
        {
            if (string.IsNullOrEmpty(message)) return;
            toastText.text = message;
            toastText.color = color;
            toastTimer = ToastDuration;
        }

        public void ShowRaceTimer(RaceManager race)
        {
            timerText.text = RunStopwatch.Format(race.Elapsed);
            timerText.color = race.LocalFinished ? UIFactory.Gold : UIFactory.TextColor;
            string name = race.Track.trackName.ToUpperInvariant();
            SetProgress(race.Phase == RacePhase.Racing
                ? $"{name}   {race.NextCheckpoint} / {race.CheckpointCount}"
                : name);
        }

        public void ShowRunTimer(RunStopwatch stopwatch, int reached, int total)
        {
            timerText.text = RunStopwatch.Format(stopwatch.Elapsed);
            timerText.color = stopwatch.IsFinished ? UIFactory.Gold : UIFactory.TextColor;
            SetProgress(total > 0 ? $"CHECKPOINT   {reached} / {total}" : null);
        }

        void SetProgress(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            progressText.gameObject.SetActive(show);
            if (!show || text == lastProgress) return;
            if (lastProgress != null && DigitsChanged(lastProgress, text)) punch = 1f;
            lastProgress = text;
            progressText.text = text;
        }

        static bool DigitsChanged(string a, string b)
        {
            int i = a.LastIndexOf(' '), j = b.LastIndexOf(' ');
            return i >= 0 && j >= 0 && a.Substring(0, i) == b.Substring(0, j);
        }

        public void ShowPlayer(PlayerMovement player, NetworkManager nm)
        {
            if (player == null)
            {
                bool online = nm != null && nm.IsListening;
                speedText.text = "0.0";
                speedFill.anchorMax = new Vector2(0f, 1f);
                playerStatus = online ? (nm.IsServer && !nm.IsHost ? "DEDICATED SERVER" : "WAITING FOR PLAYER") : null;
                return;
            }

            playerStatus = null;
            float speed = player.Pose.HorizontalSpeed;
            float t = Mathf.Clamp01(speed / SpeedBarMax);
            speedText.text = speed.ToString("0.0");
            speedFill.anchorMax = new Vector2(t, 1f);
            speedFillImage.color = Color.Lerp(UIFactory.TextColor, UIFactory.Accent, t * t);
        }

        public void ShowNetwork(NetworkManager nm)
        {
            bool connecting = nm != null && nm.IsListening && !nm.IsServer && !nm.IsConnectedClient;
            networkStatus = connecting ? $"CONNECTING TO {GameSettings.Address}" : null;
        }

        public void ShowHints(RaceManager race, string pauseLabel)
        {
            hintList.Clear();
            if (race != null)
            {
                hintList.Add(("R", "LAST CHECKPOINT"));
                if (race.CanChooseTrack) hintList.Add(("T", "CHOOSE TRACK"));
            }
            hintList.Add((pauseLabel, "PAUSE"));
            hints.Show(hintList);
        }

        public void ShowStandings(IReadOnlyList<NetworkPlayer> list, int checkpointCount) => standings.Show(list, checkpointCount);

        void BuildScrims(RectTransform hud)
        {
            scrimTexture = MakeScrimTexture();
            Scrim(hud, "TopScrim", true, 230f, 0.4f);
            Scrim(hud, "BottomScrim", false, 190f, 0.32f);
        }

        void Scrim(RectTransform hud, string name, bool top, float height, float alpha)
        {
            var img = UIFactory.Create(name, hud).gameObject.AddComponent<RawImage>();
            img.texture = scrimTexture;
            img.color = new Color(0f, 0f, 0f, alpha);
            img.raycastTarget = false;
            img.uvRect = top ? new Rect(0f, 0f, 1f, 1f) : new Rect(0f, 1f, 1f, -1f);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, height);
            rt.anchoredPosition = Vector2.zero;
        }

        static Texture2D MakeScrimTexture()
        {
            const int n = 64;
            var tex = new Texture2D(1, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                px[i] = new Color(1f, 1f, 1f, t * t * (3f - 2f * t));
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        void BuildSpeed(RectTransform hud)
        {
            var box = UIFactory.Create("Speed", hud).Place(Vector2.zero, Vector2.zero, Margin, new Vector2(240f, 90f));
            var readout = UIFactory.Create("Readout", box).Place(Vector2.zero, Vector2.zero, new Vector2(0f, 6f), new Vector2(240f, 72f));
            var h = readout.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.LowerLeft;
            h.spacing = 6f;
            h.childControlWidth = true;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            speedText = UIFactory.MakeText(readout, "0.0", 64, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed(2f, 0.5f);
            speedText.rectTransform.sizeDelta = new Vector2(0f, 72f);
            UIFactory.MakeText(readout, "M/S", UIFactory.SizeLabel, UIFactory.FaintText, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed(1.5f, 0.5f)
                .rectTransform.sizeDelta = new Vector2(0f, 58f);

            var bar = UIFactory.MakeImage(box, "SpeedBar", SpeedTrack).rectTransform;
            bar.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(200f, 4f));
            speedFillImage = UIFactory.MakeImage(bar, "Fill", UIFactory.TextColor);
            speedFill = speedFillImage.rectTransform;
            speedFill.anchorMin = Vector2.zero;
            speedFill.anchorMax = new Vector2(0f, 1f);
            speedFill.offsetMin = speedFill.offsetMax = Vector2.zero;
        }

        void BuildTimer(RectTransform hud)
        {
            var info = UIFactory.Create("Timer", hud).Place(Vector2.one, Vector2.one, new Vector2(-Margin.x, -Margin.y + 6f), new Vector2(560f, 140f));
            UIFactory.VerticalLayout(info.gameObject, 0f, null, TextAnchor.UpperRight);
            timerText = UIFactory.MakeText(info, "00:00.00", 56, UIFactory.TextColor, TextAnchor.UpperRight, FontStyle.Bold).Shadowed(2f, 0.5f);
            timerText.Height(60f);
            progressText = UIFactory.MakeText(info, "", UIFactory.SizeBody, UIFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold).Shadowed(1.5f, 0.6f);
            progressText.Height(28f);
            progressText.rectTransform.pivot = new Vector2(1f, 0.5f);
            statusText = UIFactory.MakeText(info, "", UIFactory.SizeLabel, UIFactory.FaintText, TextAnchor.MiddleRight, FontStyle.Bold).Shadowed(1.5f, 0.6f);
            statusText.Height(26f);
            statusText.gameObject.SetActive(false);
        }

        void BuildToast(RectTransform hud)
        {
            var toast = UIFactory.Create("Toast", hud).Place(new Vector2(0.5f, 0.76f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 48f));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastText = UIFactory.MakeText(toast, "", 36, UIFactory.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold).Shadowed(2f, 0.6f);
            toastRect = toastText.rectTransform.Stretch();
        }

        static void BuildCrosshair(RectTransform hud)
        {
            var center = new Vector2(0.5f, 0.5f);
            var crosshair = UIFactory.Create("Crosshair", hud).Place(center, center, Vector2.zero, new Vector2(24f, 24f));
            UIFactory.MakeImage(crosshair, "Outline", new Color(0f, 0f, 0f, 0.5f)).rectTransform.Place(center, center, Vector2.zero, new Vector2(8f, 8f));
            UIFactory.MakeImage(crosshair, "Dot", Color.white).rectTransform.Place(center, center, Vector2.zero, new Vector2(4f, 4f));
        }
    }
}
