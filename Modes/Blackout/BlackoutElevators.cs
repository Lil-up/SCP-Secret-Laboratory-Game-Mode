using System;
using System.Collections.Generic;
using Mirror;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using ElevatorGroup = Interactables.Interobjects.ElevatorGroup;
using Reason = Interactables.Interobjects.DoorUtils.DoorLockReason;
using Time = UnityEngine.Time;

namespace WWQ.Modes.Blackout
{
    internal sealed class BlackoutElevators
    {
        const string Interaction = "System.Void Interactables.InteractionCoordinator::CmdServerInteract(Mirror.NetworkIdentity,System.Byte)";
        static readonly ushort InteractHash = unchecked((ushort)Mirror.Extensions.GetStableHashCode(Interaction));
        readonly Dictionary<uint, ElevatorDoor> panels = new();
        const Reason LockBit = Reason.SpecialDoorFeature;
        readonly HashSet<ElevatorDoor> owned = new();
        readonly Dictionary<Player, float> notified = new();
        Progress progress;
        bool messages;

        static bool Surface(Elevator elevator) =>
            elevator.Group is ElevatorGroup.GateA01 or ElevatorGroup.GateA02 or ElevatorGroup.GateB;

        internal void Start(Progress state, BlackoutConfig config)
        {
            if (!config.LockSurfaceElevators || progress != null) return;
            progress = state;
            messages = config.ShowElevatorMessages;
            PlayerEvents.InteractingElevator += Interact;
            if (messages) NetworkDiagnostics.InMessageEvent += PanelMessage;
            Refresh();
        }

        internal void Refresh()
        {
            if (progress == null) return;
            // SCP-079 checks the locks on ALL landing doors, bypassing InteractingElevator.
            foreach (var elevator in Elevator.List)
            {
                if (!Surface(elevator)) continue;
                foreach (var door in elevator.Doors)
                {
                    if (door == null || door.IsDestroyed) continue;
                    if (messages) panels[door.Base.netId] = door;
                    if ((door.LockReason & LockBit) != 0) continue;
                    owned.Add(door);
                    door.Lock(LockBit, true);
                }
            }
        }

        void Interact(PlayerInteractingElevatorEventArgs ev)
        {
            if (!Surface(ev.Elevator)) return;
            ev.IsAllowed = false;
            if (messages && ev.Player != null) Notify(ev.Player);
        }

        // Locked exterior panels return before LabAPI. Observe only their interaction
        // command for feedback. Diagnostics are not authenticated and never grant access.
        void PanelMessage(NetworkDiagnostics.MessageInfo info)
        {
            if (info.message is not CommandMessage cmd || cmd.functionHash != InteractHash ||
                cmd.payload.Count != sizeof(uint) + 1) return;
            try
            {
                var bytes = cmd.payload;
                uint id = BitConverter.ToUInt32(bytes.Array, bytes.Offset);
                if (!panels.TryGetValue(id, out var door) || door.IsDestroyed ||
                    !Interactables.InteractableCollider.TryGetCollider(door.Base, bytes.Array[bytes.Offset+4], out var collider) ||
                    collider is not Interactables.Interobjects.ElevatorPanel) return;
                var p = Player.Get(cmd.netId);
                if (p == null || !p.IsReady || !p.IsAlive ||
                    p.ReferenceHub.interCoordinator.ComponentIndex != cmd.componentIndex ||
                    (p.Position - collider.transform.position).sqrMagnitude > 16f) return;
                Notify(p);
            }
            catch (Exception e)
            {
                NetworkDiagnostics.InMessageEvent -= PanelMessage;
                Logger.Warn("[Blackout] Exterior elevator feedback disabled: " + e.Message);
            }
        }

        void Notify(Player p)
        {
            float now = Time.realtimeSinceStartup;
            if (notified.TryGetValue(p, out float until) && now < until) return;
            notified[p] = now + 2;
            p.SendBroadcast($"POWER FAILURE\nElevator unavailable\nGenerators required: {progress.Powered}/3", 2);
        }

        internal void Left(Player p) => notified.Remove(p);

        internal void Stop()
        {
            if (progress == null) return;
            PlayerEvents.InteractingElevator -= Interact;
            if (messages) NetworkDiagnostics.InMessageEvent -= PanelMessage;
            panels.Clear();
            progress = null;
            notified.Clear();
            foreach (var door in owned)
            {
                try
                {
                    if (!door.IsDestroyed && (door.LockReason & LockBit) != 0) door.Lock(LockBit, false);
                }
                catch (Exception e) { Logger.Error("[Blackout] Elevator unlock failed: " + e); }
            }
            owned.Clear();
        }
    }
}
