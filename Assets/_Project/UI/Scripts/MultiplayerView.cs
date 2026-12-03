using System;
using Showrunner.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class MultiplayerView : MonoBehaviour
    {
        InputField nameField, addressField, portField;
        Text status;
        Action<LaunchMode> onLaunch;

        public static MultiplayerView Create(Transform parent, Action<LaunchMode> onLaunch)
        {
            var rt = UIFactory.Create("MultiplayerView", parent);
            UIFactory.VerticalLayout(rt.gameObject, 10f);
            var view = rt.gameObject.AddComponent<MultiplayerView>();
            view.onLaunch = onLaunch;
            view.Build(rt);
            return view;
        }

        public void SetStatus(string message, bool error) => UIFactory.SetStatus(status, message, error);

        void Build(RectTransform root)
        {
            UIFactory.Label(root, "Your Name");
            nameField = UIFactory.MakeInputField(root, GameSettings.PlayerName, "PLAYER", InputField.ContentType.Standard);
            nameField.characterLimit = NetworkPlayer.MaxNameLength;
            UIFactory.MakeButton(root, "Host Game", () => Launch(LaunchMode.Host), primary: true, height: 58f);
            UIFactory.Spacer(root, 4f);

            ServerBrowserView.Create(root, OnJoinListed, maxRows: 3);
            UIFactory.Spacer(root, 4f);

            UIFactory.Label(root, "Join by IP  ·  Port");
            var row = UIFactory.Create("AddressRow", root);
            UIFactory.HorizontalLayout(row.gameObject, 10f);
            row.Height(48f);
            addressField = UIFactory.MakeInputField(row, GameSettings.Address, "127.0.0.1", InputField.ContentType.Standard);
            addressField.Width(0f, 1f);
            portField = UIFactory.MakeInputField(row, GameSettings.Port.ToString(), "7777", InputField.ContentType.IntegerNumber);
            portField.characterLimit = 5;
            portField.Width(120f);

            var buttons = UIFactory.Create("JoinRow", root);
            UIFactory.HorizontalLayout(buttons.gameObject, 10f, expandWidth: true);
            buttons.Height(52f);
            UIFactory.MakeButton(buttons, "Join by IP", () => Launch(LaunchMode.Client), height: 52f).Width(0f, 1f);
            UIFactory.MakeButton(buttons, "Dedicated Server", () => Launch(LaunchMode.Server), height: 52f).Width(0f, 1f);

            status = UIFactory.StatusText(root);
        }

        void OnJoinListed(LanServer server)
        {
            addressField.text = server.Address;
            portField.text = server.Port.ToString();
            Launch(LaunchMode.Client);
        }

        void Launch(LaunchMode mode)
        {
            string address = string.IsNullOrWhiteSpace(addressField.text) ? "127.0.0.1" : addressField.text.Trim();
            if (!ushort.TryParse(portField.text, out ushort port) || port == 0)
            {
                SetStatus("Enter a valid port (1-65535).", true);
                return;
            }
            GameSettings.Address = address;
            GameSettings.Port = port;
            GameSettings.PlayerName = NetworkPlayer.SanitizeName(nameField.text);
            GameSettings.Save();
            SetStatus("", false);
            onLaunch?.Invoke(mode);
        }
    }
}
