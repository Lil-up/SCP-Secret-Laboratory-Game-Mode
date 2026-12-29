using System;
using System.Collections.Generic;
using Mirror;
using WWQ;

// In-memory observer bookkeeping only. The plugin build uses the actual server assemblies.
namespace Mirror
{
    internal class NetworkConnection { public int connectionId; }
    internal class NetworkConnectionToClient : NetworkConnection
    {
        public bool isReady = true;
        public readonly List<InventorySystem.Items.ToggleableLights.FlashlightNetworkHandler.FlashlightMessage> Lights = new();
        public void Send(InventorySystem.Items.ToggleableLights.FlashlightNetworkHandler.FlashlightMessage message) => Lights.Add(message);
        public HashSet<NetworkIdentity> observing = new();
        public int hides;
        private void RemoveFromObserving(NetworkIdentity id, bool destroyed)
        {
            if (destroyed) throw new Exception("Must not destroy StartRound");
            if (observing.Remove(id)) hides++;
        }
    }
    internal class NetworkIdentity
    {
        public uint netId = 7;
        public Dictionary<int,NetworkConnectionToClient> observers = new();
        public bool failOnce;
        internal void AddObserver(NetworkConnectionToClient client)
        {
            observers.Add(client.connectionId, client);
            client.observing.Add(this);
        }
        private void RemoveObserver(NetworkConnection client)
        {
            if (failOnce) { failOnce = false; throw new InvalidOperationException(); }
            observers.Remove(client.connectionId);
        }
    }
    internal static class NetworkServer
    {
        internal static bool active = true, isLoadingScene = false;
        internal static Dictionary<uint,NetworkIdentity> spawned = new();
        internal static Dictionary<int,NetworkConnectionToClient> connections = new();
    }
}
namespace GameCore
{
    internal class RoundStart
    {
        internal static RoundStart singleton = new();
        internal short NetworkTimer = -2;
        internal int GetInstanceID() => GetHashCode();
        internal NetworkIdentity netIdentity = new();
    }
}
internal static class VisibilityTests
{
    internal static void Run()
    {
        var panel = GameCore.RoundStart.singleton.netIdentity;
        NetworkServer.spawned[panel.netId] = panel;
        var first = new NetworkConnectionToClient { connectionId = 1 };
        var second = new NetworkConnectionToClient { connectionId = 2 };
        NetworkServer.connections[1] = first;
        NetworkServer.connections[2] = second;
        var ui = new LobbyVisibility();
        if (ui.Hide(first)) throw new Exception("Unobserved panel");
        panel.AddObserver(first);
        panel.AddObserver(second);
        if (!ui.Hide(first) || !ui.Hide(first) || first.hides != 1 || !second.observing.Contains(panel))
            throw new Exception("Per-recipient hide");
        ui.Restore();
        ui.Restore();
        if (panel.observers.Count != 2 || !first.observing.Contains(panel)) throw new Exception("Restore");
        panel.failOnce = true;
        try { ui.Hide(first); throw new Exception("Missing failure"); }
        catch (System.Reflection.TargetInvocationException) { ui.Restore(); }
        if (panel.observers.Count != 2 || !first.observing.Contains(panel)) throw new Exception("Partial failure");
        ui.Hide(first);
        var reconnect = new NetworkConnectionToClient { connectionId = 1 };
        NetworkServer.connections[1] = reconnect;
        panel.AddObserver(reconnect);
        ui.Restore();
        if (panel.observers[1] != reconnect || !ui.Hide(reconnect)) throw new Exception("Reconnect");
        ui.Restore();
        ui.Hide(reconnect);
        GameCore.RoundStart.singleton = new();
        var next = GameCore.RoundStart.singleton.netIdentity;
        next.AddObserver(reconnect);
        if (ui.Hide(reconnect)) throw new Exception("Unregistered replacement panel");
        NetworkServer.spawned[next.netId] = next;
        if (!ui.Hide(reconnect) || reconnect.observing.Contains(panel))
            throw new Exception("Replaced panel was restored into the new scene");
        ui.Restore();
        if (!reconnect.observing.Contains(next)) throw new Exception("New panel restore");
        Console.WriteLine("ManualSpawn observer lifecycle tests OK");
    }
}
