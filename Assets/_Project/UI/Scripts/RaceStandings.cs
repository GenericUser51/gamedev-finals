using System.Collections.Generic;
using Showrunner.Multiplayer;

namespace Showrunner.UI
{
    /// <summary>
    /// Ranks all spawned players: finished players first (fastest time wins), then most checkpoints reached,
    /// then closest to their next checkpoint.
    /// </summary>
    public static class RaceStandings
    {
        static readonly List<NetworkPlayer> sorted = new List<NetworkPlayer>();

        public static IReadOnlyList<NetworkPlayer> Compute()
        {
            sorted.Clear();
            foreach (var p in NetworkPlayer.All)
                if (p != null && p.IsSpawned) sorted.Add(p);
            sorted.Sort(Compare);
            return sorted;
        }

        /// <summary>1-based place of <paramref name="player"/>, or 0 if not racing.</summary>
        public static int PlaceOf(NetworkPlayer player)
        {
            var list = Compute();
            for (int i = 0; i < list.Count; i++)
                if (list[i] == player) return i + 1;
            return 0;
        }

        static int Compare(NetworkPlayer a, NetworkPlayer b)
        {
            if (a.RaceFinished != b.RaceFinished) return a.RaceFinished ? -1 : 1;
            if (a.RaceFinished)
            {
                int byTime = a.RaceFinishTime.CompareTo(b.RaceFinishTime);
                if (byTime != 0) return byTime;
            }
            else
            {
                if (a.RaceCheckpoint != b.RaceCheckpoint) return b.RaceCheckpoint.CompareTo(a.RaceCheckpoint);
                int byDistance = a.RaceDistance.CompareTo(b.RaceDistance);
                if (byDistance != 0) return byDistance;
            }
            return a.OwnerClientId.CompareTo(b.OwnerClientId);
        }

        /// <summary>1 -> "1ST", 2 -> "2ND", 3 -> "3RD", 11 -> "11TH" ...</summary>
        public static string Ordinal(int n)
        {
            int mod100 = n % 100;
            string suffix = mod100 >= 11 && mod100 <= 13 ? "TH"
                : (n % 10) switch { 1 => "ST", 2 => "ND", 3 => "RD", _ => "TH" };
            return n + suffix;
        }
    }
}
