using System;
using System.Reflection;
using GameCore;
using Mirror;

// Mirror's observer methods are internal in SCP:SL 14.2.9.
namespace WWQ
{
    internal sealed class LobbyVisibility
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly MethodInfo Stop = typeof(NetworkConnectionToClient).GetMethod("RemoveFromObserving",
            Instance, null, new[] { typeof(NetworkIdentity), typeof(bool) }, null);
        static readonly MethodInfo Remove = typeof(NetworkIdentity).GetMethod("RemoveObserver",
            Instance, null, new[] { typeof(NetworkConnection) }, null);
        static readonly MethodInfo Add = typeof(NetworkIdentity).GetMethod("AddObserver",
            Instance, null, new[] { typeof(NetworkConnectionToClient) }, null);

        NetworkIdentity panel;
        NetworkConnectionToClient connection;
        internal bool Hidden => panel != null && connection != null &&
            !connection.observing.Contains(panel) && !panel.observers.ContainsKey(connection.connectionId);

        internal bool Hide(NetworkConnectionToClient client)
        {
            if (Stop == null || Remove == null || Add == null)
                throw new MissingMethodException("Mirror observer methods unavailable");
            var round = RoundStart.singleton;
            if (round == null || client == null || !client.isReady) return false;
            var id = round.netIdentity;
            if (id == null || id.netId == 0 || !NetworkServer.spawned.TryGetValue(id.netId, out var live) ||
                live != id || !NetworkServer.connections.TryGetValue(client.connectionId, out var attached) ||
                attached != client) return false;
            if (panel == id && client == connection && Hidden) return true;
            Restore();
            if (!client.observing.Contains(id) ||
                !id.observers.ContainsKey(client.connectionId)) return false;

            panel = id;
            connection = client;
            Stop.Invoke(client, new object[] { id, false });
            Remove.Invoke(id, new object[] { client });
            if (!Hidden) throw new InvalidOperationException("StartRound is still observed");
            return true;
        }

        internal void Restore()
        {
            if (panel != null && RoundStart.singleton != null && RoundStart.singleton.netIdentity == panel &&
                connection != null && connection.isReady &&
                NetworkServer.connections.TryGetValue(connection.connectionId, out var current) &&
                current == connection && panel.netId != 0 &&
                NetworkServer.spawned.TryGetValue(panel.netId, out var live) && live == panel)
            {
                // Repair either half of a partially completed removal before re-adding.
                if (!connection.observing.Contains(panel) || !panel.observers.ContainsKey(connection.connectionId))
                {
                    if (panel.observers.ContainsKey(connection.connectionId))
                        Remove.Invoke(panel, new object[] { connection });
                    Add.Invoke(panel, new object[] { connection });
                    if (!connection.observing.Contains(panel) || !panel.observers.ContainsKey(connection.connectionId))
                        throw new InvalidOperationException("Could not restore StartRound");
                }
            }
            panel = null;
            connection = null;
        }
    }
}
