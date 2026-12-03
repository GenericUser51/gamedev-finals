using System;
using System.Collections.Generic;
using Showrunner.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// "LAN GAMES" list used by the main menu and the in-game multiplayer lobby. Scans the local network
    /// while visible (see <see cref="LanServerBrowser"/>) and joins a game with one click.
    /// </summary>
    public class ServerBrowserView : MonoBehaviour
    {
        const float RowHeight = 50f;
        const float ScanInterval = 1.5f;

        Action<LanServer> onJoin;
        int maxRows = 4;
        LanServerBrowser browser;
        RectTransform list;
        Text statusText;
        readonly List<GameObject> rows = new List<GameObject>();
        float nextScan, openedAt;

        public static ServerBrowserView Create(Transform parent, Action<LanServer> onJoin, int maxRows = 4)
        {
            var rt = UIFactory.Create("ServerBrowser", parent);
            var view = rt.gameObject.AddComponent<ServerBrowserView>();
            view.onJoin = onJoin;
            view.maxRows = Mathf.Max(1, maxRows);
            view.Build(rt);
            if (view.isActiveAndEnabled) view.Restart(); // OnEnable ran before Build
            return view;
        }

        void OnEnable() => Restart();

        void OnDisable()
        {
            browser?.Dispose();
            browser = null;
        }

        /// <summary>Forget the current list and scan again.</summary>
        public void Restart()
        {
            if (list == null) return;
            browser?.Dispose();
            browser = new LanServerBrowser();
            openedAt = Time.unscaledTime;
            nextScan = 0f;
            Rebuild();
        }

        void Update()
        {
            if (browser == null) return;
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + ScanInterval;
                browser.Scan();
            }
            if (browser.Poll()) Rebuild();
            else UpdateStatus();
        }

        void Rebuild()
        {
            foreach (var r in rows) Destroy(r);
            rows.Clear();

            if (browser != null)
            {
                int count = Mathf.Min(browser.Servers.Count, maxRows);
                for (int i = 0; i < count; i++) rows.Add(BuildRow(browser.Servers[i]));
            }
            UpdateStatus();
        }

        void UpdateStatus()
        {
            if (statusText == null) return;
            int found = browser != null ? browser.Servers.Count : 0;
            if (found > 0)
            {
                statusText.text = "";
                return;
            }

            if (browser != null && !string.IsNullOrEmpty(browser.Error))
                statusText.text = "LAN SEARCH UNAVAILABLE\nJoin by IP below.";
            else if (Time.unscaledTime - openedAt < 2.5f)
                statusText.text = "SEARCHING YOUR NETWORK...";
            else
                statusText.text = "NO GAMES FOUND\nHost one, or join by IP below.";
        }

        GameObject BuildRow(LanServer server)
        {
            LanServer s = server;
            Button b = UIFactory.MakeButton(list, s.Name, () => onJoin?.Invoke(s), false, RowHeight);

            Text title = b.GetComponentInChildren<Text>();
            title.fontSize = UIFactory.SizeBody;
            title.alignment = TextAnchor.UpperLeft;
            title.rectTransform.offsetMin = new Vector2(20f, 0f);
            title.rectTransform.offsetMax = new Vector2(-150f, -4f);

            Text sub = UIFactory.MakeText(b.transform, $"{s.Address}:{s.Port}   ·   {s.Scene.ToUpperInvariant()}", UIFactory.SizeSmall,
                UIFactory.MutedText, TextAnchor.LowerLeft);
            sub.rectTransform.Stretch();
            sub.rectTransform.offsetMin = new Vector2(20f, 4f);
            sub.rectTransform.offsetMax = new Vector2(-150f, 0f);

            Text right = UIFactory.MakeText(b.transform, $"{s.Players} PLAYER{(s.Players == 1 ? "" : "S")}   JOIN ›", UIFactory.SizeLabel,
                UIFactory.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            right.rectTransform.Stretch();
            right.rectTransform.offsetMax = new Vector2(-16f, 0f);
            return b.gameObject;
        }

        void Build(RectTransform rt)
        {
            UIFactory.VerticalLayout(rt.gameObject, 6f);

            var header = UIFactory.Create("Header", rt);
            header.Height(26f);
            var label = UIFactory.MakeText(header, "LAN GAMES", UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.LowerLeft, FontStyle.Bold);
            label.rectTransform.Stretch();

            var refreshBg = UIFactory.MakeImage(header, "Refresh", Color.white, raycast: true);
            refreshBg.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(110f, 26f));
            var refresh = refreshBg.gameObject.AddComponent<Button>();
            refresh.targetGraphic = refreshBg;
            refresh.onClick.AddListener(Showrunner.Player.GameAudio.UiClick);
            refresh.onClick.AddListener(Restart);
            refreshBg.gameObject.AddComponent<HoverSelect>();
            var refreshText = UIFactory.MakeText(refreshBg.transform, "REFRESH", UIFactory.SizeLabel, UIFactory.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            refreshText.rectTransform.Stretch();
            refreshText.rectTransform.offsetMax = new Vector2(-6f, 0f);
            var colors = refresh.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = colors.selectedColor = new Color(1f, 1f, 1f, 0.1f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.18f);
            colors.colorMultiplier = 1f;
            refresh.colors = colors;

            var box = UIFactory.MakeImage(rt, "List", UIFactory.FieldColor);
            box.Height(maxRows * (RowHeight + 4f) + 4f);
            list = box.rectTransform;
            UIFactory.VerticalLayout(box.gameObject, 4f, new RectOffset(4, 4, 4, 4));

            statusText = UIFactory.MakeText(box.transform, "", UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.MiddleCenter, FontStyle.Bold);
            statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusText.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            statusText.rectTransform.Stretch(8f);
        }
    }
}
