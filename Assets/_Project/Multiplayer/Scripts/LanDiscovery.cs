using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Showrunner.Multiplayer
{
    /// <summary>A game found on the local network by <see cref="LanServerBrowser"/>.</summary>
    public class LanServer
    {
        public string Id;
        public string Name;
        public string Address;
        public ushort Port;
        public int Players;
        public string Scene;
        public float LastSeen;
    }

    /// <summary>
    /// LAN server discovery over UDP. Clients broadcast a small query on <see cref="DiscoveryPort"/>; every running
    /// host / dedicated server answers with its name, game port, player count and scene. No relay or internet needed.
    /// The responder starts by itself whenever a NetworkManager is running as server.
    /// </summary>
    public static class LanDiscovery
    {
        public const int DiscoveryPort = 47777;
        internal const string Query = "RTOPS_FIND_1";
        internal const string ReplyTag = "RTOPS_HERE_1";
        const int SioUdpConnReset = -1744830452;

        /// <summary>Name shown in other players' server browsers. Set by the UI before hosting.</summary>
        public static string ServerName { get; set; } = "";

        static LanDiscoveryResponder responder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            responder = null;
            ServerName = "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (responder != null) return;
            var go = new GameObject("LanDiscoveryResponder");
            UnityEngine.Object.DontDestroyOnLoad(go);
            responder = go.AddComponent<LanDiscoveryResponder>();
        }

        internal static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
        }

        /// <summary>Windows: stop ICMP "port unreachable" from breaking later Receive calls.</summary>
        internal static void IgnoreConnReset(UdpClient udp)
        {
            try { udp.Client.IOControl(SioUdpConnReset, new byte[] { 0 }, null); }
            catch (Exception) { /* not Windows */ }
        }
    }

    /// <summary>Answers server-browser queries while this process is a host or dedicated server.</summary>
    public class LanDiscoveryResponder : MonoBehaviour
    {
        UdpClient udp;
        float retryAt;
        string sessionId;

        void Update()
        {
            var nm = NetworkManager.Singleton;
            bool serving = nm != null && nm.IsListening && nm.IsServer;
            if (!serving)
            {
                Close();
                return;
            }

            if (udp == null)
            {
                if (Time.unscaledTime < retryAt) return;
                Open();
                if (udp == null) return;
            }

            for (int guard = 0; guard < 32; guard++)
            {
                try
                {
                    if (udp.Available <= 0) break;
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = udp.Receive(ref from);
                    if (Encoding.UTF8.GetString(data) != LanDiscovery.Query) continue;
                    byte[] reply = Encoding.UTF8.GetBytes(BuildReply(nm));
                    udp.Send(reply, reply.Length, from);
                }
                catch (SocketException) { /* one bad packet; keep listening */ }
                catch (Exception e)
                {
                    Debug.LogWarning($"LAN discovery stopped: {e.Message}");
                    Close();
                    retryAt = Time.unscaledTime + 3f;
                    break;
                }
            }
        }

        string BuildReply(NetworkManager nm)
        {
            ushort port = 7777;
            if (nm.NetworkConfig.NetworkTransport is UnityTransport utp) port = utp.ConnectionData.Port;
            string name = LanDiscovery.Clean(LanDiscovery.ServerName);
            if (string.IsNullOrWhiteSpace(name)) name = nm.IsHost ? "ROOFTOPS GAME" : "DEDICATED SERVER";
            int players = nm.ConnectedClientsIds.Count;
            string scene = LanDiscovery.Clean(SceneManager.GetActiveScene().name);
            return $"{LanDiscovery.ReplyTag}|{sessionId}|{name}|{port}|{players}|{scene}";
        }

        void Open()
        {
            UdpClient u = null;
            try
            {
                u = new UdpClient();
                u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                u.Client.Bind(new IPEndPoint(IPAddress.Any, LanDiscovery.DiscoveryPort));
                u.EnableBroadcast = true;
                LanDiscovery.IgnoreConnReset(u);
                udp = u;
                sessionId = Guid.NewGuid().ToString("N").Substring(0, 12);
            }
            catch (Exception e)
            {
                u?.Close();
                Debug.LogWarning($"LAN discovery couldn't listen on UDP {LanDiscovery.DiscoveryPort}: {e.Message}. " +
                                 "Players can still join by IP.");
                retryAt = Time.unscaledTime + 5f;
            }
        }

        void Close()
        {
            if (udp == null) return;
            udp.Close();
            udp = null;
        }

        void OnDestroy() => Close();
    }

    /// <summary>
    /// Client side of LAN discovery. Call <see cref="Scan"/> to broadcast a query and <see cref="Poll"/> every frame
    /// to collect answers. Games that stop answering drop out of <see cref="Servers"/> after a few seconds.
    /// </summary>
    public sealed class LanServerBrowser : IDisposable
    {
        public const float Timeout = 4.5f;

        public readonly List<LanServer> Servers = new List<LanServer>();
        public string Error { get; private set; }
        public float LastScanTime { get; private set; } = -100f;

        UdpClient udp;

        public void Scan()
        {
            if (udp == null) Open();
            if (udp == null) return;
            LastScanTime = Time.unscaledTime;
            byte[] query = Encoding.UTF8.GetBytes(LanDiscovery.Query);
            foreach (IPAddress target in BroadcastTargets())
            {
                try { udp.Send(query, query.Length, new IPEndPoint(target, LanDiscovery.DiscoveryPort)); }
                catch (Exception) { /* interface not usable */ }
            }
        }

        /// <summary>Reads replies and expires old entries. Returns true if the list changed.</summary>
        public bool Poll()
        {
            bool changed = false;
            if (udp != null)
            {
                for (int guard = 0; guard < 64; guard++)
                {
                    try
                    {
                        if (udp.Available <= 0) break;
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = udp.Receive(ref from);
                        changed |= Handle(Encoding.UTF8.GetString(data), from.Address);
                    }
                    catch (SocketException) { }
                    catch (ObjectDisposedException) { break; }
                }
            }

            float now = Time.unscaledTime;
            changed |= Servers.RemoveAll(s => now - s.LastSeen > Timeout) > 0;
            return changed;
        }

        bool Handle(string text, IPAddress from)
        {
            string[] p = text.Split('|');
            if (p.Length < 6 || p[0] != LanDiscovery.ReplyTag) return false;
            if (!ushort.TryParse(p[3], out ushort port)) return false;
            int.TryParse(p[4], out int players);

            LanServer server = Servers.Find(s => s.Id == p[1]);
            bool added = server == null;
            if (added)
            {
                // Same host may answer on several interfaces; the first address that answered is kept.
                server = new LanServer { Id = p[1], Address = from.ToString() };
                Servers.Add(server);
            }

            bool changed = added || server.Name != p[2] || server.Players != players || server.Port != port;
            server.Name = p[2];
            server.Port = port;
            server.Players = players;
            server.Scene = p[5];
            server.LastSeen = Time.unscaledTime;
            if (added) Servers.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return changed;
        }

        void Open()
        {
            try
            {
                udp = new UdpClient(0) { EnableBroadcast = true };
                LanDiscovery.IgnoreConnReset(udp);
                Error = null;
            }
            catch (Exception e)
            {
                udp = null;
                Error = e.Message;
            }
        }

        public void Dispose()
        {
            udp?.Close();
            udp = null;
            Servers.Clear();
        }

        static List<IPAddress> BroadcastTargets()
        {
            var list = new List<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        byte[] ip = ua.Address.GetAddressBytes();
                        byte[] mask = ua.IPv4Mask.GetAddressBytes();
                        if (mask.Length != 4 || (mask[0] | mask[1] | mask[2] | mask[3]) == 0) continue;
                        var b = new byte[4];
                        for (int i = 0; i < 4; i++) b[i] = (byte)(ip[i] | ~mask[i]);
                        var addr = new IPAddress(b);
                        if (!list.Contains(addr)) list.Add(addr);
                    }
                }
            }
            catch (Exception) { /* interface listing unsupported: plain broadcast still goes out */ }
            return list;
        }
    }
}
