using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

namespace Showrunner.Race
{
    public partial class RaceManager
    {
        const string StateMessage = "Showrunner.Race.State";
        const string FinishMessage = "Showrunner.Race.Finish";
        const string ResultsMessage = "Showrunner.Race.Results";

        void Register()
        {
            NetworkManager nm = NetworkManager.Singleton;
            CustomMessagingManager messages = nm.CustomMessagingManager;
            messages.RegisterNamedMessageHandler(StateMessage, OnState);
            messages.RegisterNamedMessageHandler(FinishMessage, OnFinish);
            messages.RegisterNamedMessageHandler(ResultsMessage, OnResults);
            nm.OnClientConnectedCallback += OnClientConnected;
            registeredWith = nm;
        }

        void Unregister()
        {
            if (registeredWith == null) return;
            CustomMessagingManager messages = registeredWith.CustomMessagingManager;
            if (messages != null)
            {
                messages.UnregisterNamedMessageHandler(StateMessage);
                messages.UnregisterNamedMessageHandler(FinishMessage);
                messages.UnregisterNamedMessageHandler(ResultsMessage);
            }
            registeredWith.OnClientConnectedCallback -= OnClientConnected;
            registeredWith = null;
        }

        void OnClientConnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm.IsServer && clientId != NetworkManager.ServerClientId && trackIndex >= 0) SendState(clientId);
        }

        void SendState(ulong? to)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (!nm.IsServer) return;
            using var writer = new FastBufferWriter(32, Allocator.Temp);
            writer.WriteValueSafe(trackIndex);
            writer.WriteValueSafe(raceId);
            writer.WriteValueSafe(startTime);
            if (to.HasValue) nm.CustomMessagingManager.SendNamedMessage(StateMessage, to.Value, writer);
            else nm.CustomMessagingManager.SendNamedMessageToAll(StateMessage, writer);
        }

        void OnState(ulong sender, FastBufferReader reader)
        {
            if (NetworkManager.Singleton.IsServer) return;
            reader.ReadValueSafe(out int index);
            reader.ReadValueSafe(out int id);
            reader.ReadValueSafe(out double start);
            if (index >= 0 && index < library.tracks.Count) Apply(index, id, start);
        }

        void SendFinish(float time)
        {
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            writer.WriteValueSafe(raceId);
            writer.WriteValueSafe(time);
            NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(FinishMessage, NetworkManager.ServerClientId, writer);
        }

        void OnFinish(ulong sender, FastBufferReader reader)
        {
            if (!NetworkManager.Singleton.IsServer) return;
            reader.ReadValueSafe(out int id);
            reader.ReadValueSafe(out float time);
            if (id == raceId && phase != RacePhase.Results) RecordFinish(sender, time);
        }

        void SendResults()
        {
            NetworkManager nm = NetworkManager.Singleton;
            using var writer = new FastBufferWriter(32 + results.Count * 12, Allocator.Temp);
            writer.WriteValueSafe(raceId);
            writer.WriteValueSafe(resultsEnd);
            writer.WriteValueSafe(results.Count);
            foreach (Result r in results)
            {
                writer.WriteValueSafe(r.clientId);
                writer.WriteValueSafe(r.time);
            }
            nm.CustomMessagingManager.SendNamedMessageToAll(ResultsMessage, writer);
        }

        void OnResults(ulong sender, FastBufferReader reader)
        {
            if (NetworkManager.Singleton.IsServer) return;
            reader.ReadValueSafe(out int id);
            reader.ReadValueSafe(out double end);
            reader.ReadValueSafe(out int count);
            var list = new List<Result>(count);
            for (int i = 0; i < count; i++)
            {
                reader.ReadValueSafe(out ulong clientId);
                reader.ReadValueSafe(out float time);
                list.Add(new Result { clientId = clientId, time = time });
            }
            ShowResults(id, end, list);
        }
    }
}
