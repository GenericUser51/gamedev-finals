using System;
using System.Collections.Generic;
using System.Text;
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
        const float ToastDuration = 2.2f;
        const int MaxStandingsRows = 8;

        Text speedText, stateText, timerText, progressText, networkText, hintText, toastText;
        Text placeText, placeOfText, standingsText;
        RectTransform speedFill;
        GameObject placeRoot;
        CanvasGroup toastGroup;
        float toastTimer;

        public static GameHudView Create(Transform parent, Func<bool> inputEnabled)
        {
            var rt = UIFactory.Create("HUD", parent).Stretch();
            var view = rt.gameObject.AddComponent<GameHudView>();
            PlayerNameplates.Create(rt);
            RaceHudView.Create(rt, inputEnabled, view.ShowToast);
            view.BuildSpeed(rt);
            view.BuildInfo(rt);
            view.BuildPlacement(rt);
            view.BuildToast(rt);
            BuildCrosshair(rt);
            return view;
        }

        void Update()
        {
            toastTimer = Mathf.Max(0f, toastTimer - Time.unscaledDeltaTime);
            float shown = ToastDuration - toastTimer;
            toastGroup.alpha = Mathf.Min(Mathf.Clamp01(shown / 0.15f), Mathf.Clamp01(toastTimer / 0.5f));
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
            progressText.text = race.Phase == RacePhase.Racing
                ? $"{name}   ·   {race.NextCheckpoint}/{race.CheckpointCount}"
                : name;
            progressText.gameObject.SetActive(true);
        }

        public void ShowRunTimer(RunStopwatch stopwatch, int reached, int total)
        {
            timerText.text = RunStopwatch.Format(stopwatch.Elapsed);
            timerText.color = stopwatch.IsFinished ? UIFactory.Gold : UIFactory.TextColor;
            progressText.gameObject.SetActive(total > 0);
            if (total > 0) progressText.text = $"CHECKPOINTS   {reached}/{total}";
        }

        public void ShowPlayer(PlayerMovement player, NetworkManager nm)
        {
            if (player == null)
            {
                bool online = nm != null && nm.IsListening;
                speedText.text = "--";
                stateText.text = online ? (nm.IsServer && !nm.IsHost ? "DEDICATED SERVER" : "WAITING FOR PLAYER") : "NO PLAYER";
                speedFill.anchorMax = new Vector2(0f, 1f);
                return;
            }

            PlayerPose pose = player.Pose;
            float speed = pose.HorizontalSpeed;
            float t = Mathf.Clamp01(speed / SpeedBarMax);
            speedText.text = speed.ToString("0.0");
            speedText.color = Color.Lerp(UIFactory.TextColor, UIFactory.Accent, t * t);
            speedFill.anchorMax = new Vector2(t, 1f);
            stateText.text = StateLabel(pose, speed);
        }

        public void ShowNetwork(NetworkManager nm)
        {
            bool online = nm != null && nm.IsListening;
            networkText.gameObject.SetActive(online);
            if (!online) return;

            int count = nm.ConnectedClientsIds.Count;
            ushort port = GameSettings.Port;
            networkText.text = nm.IsServer
                ? $"{(nm.IsHost ? "HOST" : "SERVER")}  ·  PORT {port}  ·  {count} PLAYER{(count == 1 ? "" : "S")}"
                : nm.IsConnectedClient ? $"CONNECTED  ·  {GameSettings.Address}:{port}" : $"CONNECTING  ·  {GameSettings.Address}:{port}";
        }

        public void ShowHints(RaceManager race, string pauseLabel)
        {
            hintText.text = race == null ? $"{pauseLabel}  PAUSE"
                : race.CanChooseTrack ? $"R  LAST CHECKPOINT      T  CHOOSE TRACK      {pauseLabel}  PAUSE"
                : $"R  LAST CHECKPOINT      {pauseLabel}  PAUSE";
        }

        public void ShowStandings(IReadOnlyList<NetworkPlayer> standings, int checkpointCount)
        {
            bool show = standings != null && standings.Count >= 2;
            placeRoot.SetActive(show);
            standingsText.gameObject.SetActive(show);
            if (!show) return;

            NetworkPlayer local = NetworkPlayer.LocalPlayer;
            int place = 0;
            var sb = new StringBuilder();
            for (int i = 0; i < standings.Count && i < MaxStandingsRows; i++)
            {
                NetworkPlayer p = standings[i];
                bool me = p == local;
                if (me) place = i + 1;
                string progress = p.RaceFinished ? RunStopwatch.Format(p.RaceFinishTime)
                    : $"{Mathf.Max(0, p.RaceCheckpoint + 1)}/{checkpointCount}";
                string line = $"{i + 1}   {p.DisplayName}{(me ? "  (YOU)" : "")}    {progress}";
                sb.AppendLine(me ? $"<color=#FF781F>{line}</color>" : line);
            }
            if (place == 0 && local != null) place = RaceStandings.PlaceOf(local);

            standingsText.text = sb.ToString();
            placeText.text = place > 0 ? RaceStandings.Ordinal(place) : "--";
            placeText.color = place == 1 ? UIFactory.Gold : UIFactory.TextColor;
            placeOfText.text = $"/ {standings.Count}";
        }

        static string StateLabel(PlayerPose pose, float speed)
        {
            switch (pose.State)
            {
                case MovementStateId.Ground:
                    if (pose.Crouched) return "CROUCH";
                    return speed > 0.5f ? "RUN" : "IDLE";
                case MovementStateId.Air: return "AIRBORNE";
                case MovementStateId.Slide: return "SLIDE";
                case MovementStateId.WallRun: return "WALL RUN";
                case MovementStateId.Mantle: return "MANTLE";
                case MovementStateId.Vault: return "VAULT";
                case MovementStateId.Roll: return "ROLL";
                default: return pose.State.ToString().ToUpperInvariant();
            }
        }

        void BuildSpeed(RectTransform hud)
        {
            var box = UIFactory.Create("Speed", hud).Place(Vector2.zero, Vector2.zero, new Vector2(56f, 52f), new Vector2(360f, 140f));
            stateText = UIFactory.MakeText(box, "IDLE", UIFactory.SizeHeading, UIFactory.Accent, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed();
            stateText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(360f, 34f));
            speedText = UIFactory.MakeText(box, "0.0", 84, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed(3f);
            speedText.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0f, 12f), new Vector2(170f, 92f));
            UIFactory.MakeText(box, "M/S", UIFactory.SizeBody, UIFactory.FaintText, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed()
                .rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(150f, 26f), new Vector2(80f, 30f));

            var bar = UIFactory.MakeImage(box, "SpeedBar", new Color(0f, 0f, 0f, 0.35f)).rectTransform;
            bar.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(300f, 6f));
            speedFill = UIFactory.MakeImage(bar, "Fill", UIFactory.Accent).rectTransform;
            speedFill.anchorMin = Vector2.zero;
            speedFill.anchorMax = new Vector2(0f, 1f);
            speedFill.offsetMin = speedFill.offsetMax = Vector2.zero;
        }

        void BuildInfo(RectTransform hud)
        {
            var info = UIFactory.Create("Info", hud).Place(Vector2.one, Vector2.one, new Vector2(-56f, -40f), new Vector2(640f, 160f));
            UIFactory.VerticalLayout(info.gameObject, 2f, null, TextAnchor.UpperRight);
            timerText = UIFactory.MakeText(info, "00:00.00", 60, UIFactory.TextColor, TextAnchor.UpperRight, FontStyle.Bold).Shadowed(3f);
            timerText.Height(64f);
            progressText = UIFactory.MakeText(info, "", UIFactory.SizeHeading, UIFactory.Accent, TextAnchor.UpperRight, FontStyle.Bold).Shadowed();
            progressText.Height(34f);
            networkText = UIFactory.MakeText(info, "", UIFactory.SizeLabel, UIFactory.TextColor, TextAnchor.UpperRight, FontStyle.Bold).Shadowed();
            networkText.Height(26f);

            hintText = UIFactory.MakeText(hud, "", UIFactory.SizeSmall, UIFactory.FaintText, TextAnchor.LowerCenter, FontStyle.Bold).Shadowed(1.5f);
            hintText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(1000f, 24f));
        }

        void BuildPlacement(RectTransform hud)
        {
            var place = UIFactory.Create("Placement", hud).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -30f), new Vector2(360f, 100f));
            placeRoot = place.gameObject;
            placeText = UIFactory.MakeText(place, "1ST", 92, UIFactory.TextColor, TextAnchor.UpperLeft, FontStyle.Bold).Shadowed(3f);
            placeText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(200f, 100f));
            placeOfText = UIFactory.MakeText(place, "/ 2", UIFactory.SizeHeading, UIFactory.FaintText, TextAnchor.UpperLeft, FontStyle.Bold).Shadowed();
            placeOfText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -18f), new Vector2(120f, 40f));
            placeRoot.SetActive(false);

            standingsText = UIFactory.MakeText(hud, "", UIFactory.SizeBody, UIFactory.TextColor, TextAnchor.UpperLeft, FontStyle.Bold).Shadowed();
            standingsText.supportRichText = true;
            standingsText.lineSpacing = 1.1f;
            standingsText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -136f), new Vector2(520f, 260f));
            standingsText.gameObject.SetActive(false);
        }

        void BuildToast(RectTransform hud)
        {
            var toast = UIFactory.Create("Toast", hud).Place(new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 64f));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastText = UIFactory.MakeText(toast, "", 46, UIFactory.Accent, TextAnchor.MiddleCenter, FontStyle.Bold).Shadowed(2.5f);
            toastText.rectTransform.Stretch();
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
