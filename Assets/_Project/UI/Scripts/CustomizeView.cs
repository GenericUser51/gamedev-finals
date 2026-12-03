using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class CustomizeView : MonoBehaviour
    {
        const int SwatchColumns = 6;
        static readonly Color UnselectedFrame = new Color(1f, 1f, 1f, 0.08f);

        CharacterPreview preview;
        Text bodyLabel, lightsLabel;
        readonly List<Image> bodyFrames = new List<Image>();
        readonly List<Image> lightsFrames = new List<Image>();

        public static CustomizeView Create(Transform parent, GameObject rigPrefab)
        {
            var rt = UIFactory.Create("CustomizeView", parent);
            UIFactory.VerticalLayout(rt.gameObject, 10f);
            var view = rt.gameObject.AddComponent<CustomizeView>();
            view.Build(rt, rigPrefab);
            view.Refresh();
            return view;
        }

        void Build(RectTransform root, GameObject rigPrefab)
        {
            var stage = UIFactory.MakeImage(root, "Preview", UIFactory.FieldColor);
            stage.Height(330f);
            var raw = UIFactory.Create("Model", stage.transform).Stretch().gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = new Color(1f, 1f, 1f, 0f);
            preview = CharacterPreview.Create(raw, rigPrefab, 512, 330);
            if (!preview.HasModel)
                UIFactory.MakeText(stage.transform, "PREVIEW UNAVAILABLE", UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.MiddleCenter, FontStyle.Bold)
                    .rectTransform.Stretch();

            UIFactory.Spacer(root, 4f);
            bodyLabel = UIFactory.Label(root, "", UIFactory.TextColor);
            SwatchGrid(root, "Swatches", bodyFrames, GameSettings.OriginalBody, OnPickBody);
            lightsLabel = UIFactory.Label(root, "", UIFactory.TextColor);
            SwatchGrid(root, "Swatches2", lightsFrames, GameSettings.OriginalAccent, OnPickLights);
        }

        static void SwatchGrid(RectTransform parent, string name, List<Image> frames, Color original, Action<int> onPick)
        {
            var grid = UIFactory.Create(name, parent);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(78f, 42f);
            layout.spacing = new Vector2(8f, 8f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = SwatchColumns;
            int count = GameSettings.PlayerColors.Length;
            grid.Height(Mathf.Ceil(count / (float)SwatchColumns) * 50f - 8f);

            frames.Clear();
            for (int i = 0; i < count; i++)
                frames.Add(Swatch(grid, i, original, onPick));
        }

        static Image Swatch(RectTransform grid, int index, Color original, Action<int> onPick)
        {
            var frame = UIFactory.MakeImage(grid, "Swatch_" + GameSettings.PlayerColors[index].name, Color.clear, raycast: true);

            var ring = UIFactory.MakeImage(frame.transform, "Focus", Color.white).rectTransform;
            ring.Stretch();
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = ring.GetComponent<Image>();
            var c = button.colors;
            c.normalColor = Color.clear;
            c.highlightedColor = c.selectedColor = Color.white;
            c.pressedColor = new Color(1f, 1f, 1f, 0.6f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.06f;
            button.colors = c;
            button.onClick.AddListener(() => { Showrunner.Player.GameAudio.UiSelect(); onPick(index); });
            frame.gameObject.AddComponent<HoverSelect>();

            bool isOriginal = index == 0;
            var inner = UIFactory.MakeImage(frame.transform, "Color", isOriginal ? original : GameSettings.PlayerColors[index].color).rectTransform;
            inner.Stretch(4f);
            if (isOriginal)
                UIFactory.MakeText(inner, "ORIG", UIFactory.SizeSmall, UIFactory.OnAccent, TextAnchor.MiddleCenter, FontStyle.Bold)
                    .rectTransform.Stretch();
            return frame;
        }

        void OnPickBody(int index)
        {
            GameSettings.PlayerColorIndex = index;
            GameSettings.Save();
            Refresh();
        }

        void OnPickLights(int index)
        {
            GameSettings.PlayerColor2Index = index;
            GameSettings.Save();
            Refresh();
        }

        void Refresh()
        {
            int body = GameSettings.PlayerColorIndex, lights = GameSettings.PlayerColor2Index;
            HighlightFrame(bodyFrames, body);
            HighlightFrame(lightsFrames, lights);
            bodyLabel.text = "BODY   ·   " + GameSettings.PlayerColors[body].name;
            lightsLabel.text = "LIGHTS   ·   " + GameSettings.PlayerColors[lights].name;
            preview.SetColors(body, lights);
        }

        static void HighlightFrame(List<Image> frames, int selected)
        {
            for (int i = 0; i < frames.Count; i++)
                frames[i].color = i == selected ? UIFactory.Accent : UnselectedFrame;
        }
    }
}
