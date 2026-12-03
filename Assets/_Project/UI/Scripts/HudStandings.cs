using System.Collections.Generic;
using Showrunner.Gameplay;
using Showrunner.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class HudStandings : MonoBehaviour
    {
        const int MaxRows = 8;
        const float RowHeight = 30f;
        const float Width = 300f;

        static readonly Color RowColor = new Color(0f, 0f, 0f, 0.55f);
        static readonly Color RowDim = new Color(1f, 1f, 1f, 0.7f);

        class Row
        {
            public GameObject root;
            public Image bg;
            public Text place, name, progress;
        }

        Text placeNumber, placeSuffix, placeOf;
        readonly List<Row> rows = new List<Row>();

        public static HudStandings Create(Transform hud, Vector2 margin)
        {
            var rt = UIFactory.Create("Standings", hud)
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(margin.x, -margin.y), new Vector2(Width, 400f));
            var view = rt.gameObject.AddComponent<HudStandings>();
            view.Build(rt);
            rt.gameObject.SetActive(false);
            return view;
        }

        void Build(RectTransform root)
        {
            UIFactory.VerticalLayout(root.gameObject, 2f);

            var header = UIFactory.Create("Place", root);
            header.Height(84f);
            var h = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.LowerLeft;
            h.spacing = 4f;
            h.childControlWidth = true;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            placeNumber = HeaderText(header, 80, 84f, UIFactory.TextColor);
            placeSuffix = HeaderText(header, 32, 64f, UIFactory.TextColor);
            placeOf = HeaderText(header, 26, 62f, UIFactory.FaintText);

            UIFactory.Spacer(root, 8f);
            for (int i = 0; i < MaxRows; i++) rows.Add(BuildRow(root));
        }

        static Text HeaderText(Transform parent, int size, float height, Color color)
        {
            var t = UIFactory.MakeText(parent, "", size, color, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed(2f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(0f, height);
            return t;
        }

        static Row BuildRow(Transform parent)
        {
            var bg = UIFactory.MakeImage(parent, "Row", RowColor);
            bg.Height(RowHeight);
            var layout = UIFactory.HorizontalLayout(bg.gameObject, 10f);
            layout.padding = new RectOffset(10, 12, 0, 0);

            var row = new Row { root = bg.gameObject, bg = bg };
            row.place = UIFactory.MakeText(bg.transform, "", UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.MiddleRight, FontStyle.Bold);
            row.place.Width(18f);
            row.name = UIFactory.MakeText(bg.transform, "", UIFactory.SizeLabel, UIFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            row.name.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.name.verticalOverflow = VerticalWrapMode.Truncate;
            row.name.Width(0f, 1f);
            row.progress = UIFactory.MakeText(bg.transform, "", UIFactory.SizeLabel, UIFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            row.progress.Width(76f);
            return row;
        }

        public void Show(IReadOnlyList<NetworkPlayer> standings, int checkpointCount)
        {
            bool show = standings != null && standings.Count >= 2;
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
            if (!show) return;

            NetworkPlayer local = NetworkPlayer.LocalPlayer;
            int place = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                bool exists = i < standings.Count;
                if (row.root.activeSelf != exists) row.root.SetActive(exists);
                if (!exists) continue;

                NetworkPlayer p = standings[i];
                bool me = p == local;
                if (me) place = i + 1;
                Color text = me ? UIFactory.OnAccent : UIFactory.TextColor;
                row.bg.color = me ? UIFactory.Accent : RowColor;
                row.place.text = (i + 1).ToString();
                row.place.color = me ? UIFactory.OnAccent : RowDim;
                row.name.text = p.DisplayName.ToUpperInvariant();
                row.name.color = text;
                row.progress.text = p.RaceFinished ? RunStopwatch.Format(p.RaceFinishTime)
                    : $"{Mathf.Max(0, p.RaceCheckpoint + 1)}/{checkpointCount}";
                row.progress.color = me ? UIFactory.OnAccent : p.RaceFinished ? UIFactory.Gold : RowDim;
            }
            if (place == 0 && local != null) place = RaceStandings.PlaceOf(local);

            if (place > 0)
            {
                string number = place.ToString();
                placeNumber.text = number;
                placeSuffix.text = RaceStandings.Ordinal(place).Substring(number.Length);
            }
            else
            {
                placeNumber.text = "--";
                placeSuffix.text = "";
            }
            Color placeColor = place == 1 ? UIFactory.Gold : UIFactory.TextColor;
            placeNumber.color = placeSuffix.color = placeColor;
            placeOf.text = $" / {standings.Count}";
        }
    }
}
