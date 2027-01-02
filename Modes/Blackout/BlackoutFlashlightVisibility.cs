using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using PlayerRoles;
using Message = InventorySystem.Items.ToggleableLights.FlashlightNetworkHandler.FlashlightMessage;
using Time = UnityEngine.Time;

namespace WWQ.Modes.Blackout
{
    internal sealed class BlackoutFlashlightVisibility
    {
        readonly LampBank lamps;
        readonly bool filter;
        readonly HashSet<Player> pending = new();
        bool active;

        internal BlackoutFlashlightVisibility(LampBank lamps, bool filter)
        {
            this.lamps = lamps;
            this.filter = filter;
        }

        internal void Start()
        {
            if (active) return;
            active = true;
            PlayerEvents.TogglingFlashlight += Toggling;
            PlayerEvents.ToggledFlashlight += Toggled;
            if (!filter) return;
            PlayerEvents.ChangedRole += ChangedRole;
            PlayerEvents.Joined += Joined;
            PlayerEvents.Left += Left;
            foreach (var player in Player.ReadyList)
                if (!player.IsDestroyed && player.Role == RoleTypeId.Scp939) Sync(player);
        }

        internal void Stop()
        {
            if (!active) return;
            active = false;
            PlayerEvents.TogglingFlashlight -= Toggling;
            PlayerEvents.ToggledFlashlight -= Toggled;
            // A temporary OFF must not become permanent when Blackout stops mid-pulse.
            foreach (var p in Player.ReadyList)
            {
                if (!Ready(p) || p.CurrentItem is not FlashlightItem item || item.IsDestroyed) continue;
                var lamp = lamps.Get(item.Serial);
                if (!lamp.Blinking) continue;
                lamp.Blinking = false;
                if (!lamp.Battery.Empty) Set(item, true);
            }
            if (!filter) return;
            PlayerEvents.ChangedRole -= ChangedRole;
            PlayerEvents.Joined -= Joined;
            PlayerEvents.Left -= Left;
            pending.Clear();
            foreach (var player in Player.ReadyList)
                if (Ready(player) && player.Role == RoleTypeId.Scp939) Snapshot(player, false);
        }

        static bool Ready(Player p) => p != null && !p.IsDestroyed && p.IsReady &&
            p.ConnectionToClient != null && p.ConnectionToClient.isReady && p.IsPlayer;

        static void Send(Player player, ushort serial, bool state)
        {
            try { player.ConnectionToClient.Send(new Message(serial, state)); }
            catch (Exception e) { Logger.Warn("[Blackout] Flashlight sync failed: " + e.Message); }
        }

        static void Snapshot(Player recipient, bool hide)
        {
            foreach (var owner in Player.ReadyList)
                if (Ready(owner) && owner.CurrentItem is FlashlightItem light && !light.IsDestroyed)
                    Send(recipient, light.Serial, !hide && light.IsEmitting);
        }

        void Sync(Player player)
        {
            if (!Ready(player)) { pending.Add(player); return; }
            pending.Remove(player);
            Snapshot(player, player.Role == RoleTypeId.Scp939);
        }

        void Joined(PlayerJoinedEventArgs ev) => Sync(ev.Player);
        void Left(PlayerLeftEventArgs ev) => pending.Remove(ev.Player);
        void ChangedRole(PlayerChangedRoleEventArgs ev) => Sync(ev.Player);

        // Joined can precede Mirror readiness. Only retry outstanding connections on the existing mode tick.
        internal void FlushPending()
        {
            if (pending.Count == 0) return;
            pending.RemoveWhere(p =>
            {
                if (p == null || p.IsDestroyed) return true;
                if (!Ready(p)) return false;
                Snapshot(p, p.Role == RoleTypeId.Scp939);
                return true;
            });
        }

        internal void Equipped(FlashlightItem item, double rate = 1)
        {
            // OnEquipped has already broadcast ON. Correct it synchronously before Mirror flushes.
            if (item == null || item.IsDestroyed) return;
            if (filter)
                foreach (var p in Player.ReadyList)
                    if (Ready(p) && p.Role == RoleTypeId.Scp939) Send(p, item.Serial, false);
            var lamp = lamps.Get(item.Serial);
            double now = Time.realtimeSinceStartupAsDouble;
            lamp.Sample(now, true, item.IsEmitting, rate);
            if (lamp.Battery.Empty && item.IsEmitting) Set(item, false);
        }

        void Set(FlashlightItem item, bool state)
        {
            if (!filter) { item.IsEmitting = state; return; }
            // LabAPI's IsEmitting setter broadcasts to everyone. The game setter only changes the item.
            item.Base.IsEmittingLight = state;
            foreach (var p in Player.ReadyList)
                if (Ready(p)) Send(p, item.Serial, state && p.Role != RoleTypeId.Scp939);
        }

        void Toggling(PlayerTogglingFlashlightEventArgs ev)
        {
            if (!ev.IsAllowed || ev.LightItem is not FlashlightItem item || item.IsDestroyed) return;
            if (ev.Player.CurrentItem != item) { ev.IsAllowed = false; return; }
            double now = Time.realtimeSinceStartupAsDouble;
            var lamp = lamps.Get(item.Serial);
            lamp.Sample(now, true, item.IsEmitting);
            // During a pulse the client may request ON when the user clicks to turn off.
            if (lamp.Blinking || (ev.NewState && lamp.Battery.Empty))
            {
                ev.IsAllowed = false;
                lamp.Blinking = false;
                lamp.Sample(now, true, false);
                Set(item, false);
                return;
            }
            if (!filter) return;
            ev.IsAllowed = false;
            Set(item, ev.NewState);
            // The cancelled native path will not raise ToggledFlashlight.
            lamp.Blinking = false;
            lamp.Sample(now, true, ev.NewState);
        }

        void Toggled(PlayerToggledFlashlightEventArgs ev)
        {
            if (ev.LightItem is not FlashlightItem item || item.IsDestroyed) return;
            var lamp = lamps.Get(item.Serial);
            lamp.Blinking = false;
            lamp.Sample(Time.realtimeSinceStartupAsDouble, ev.Player.CurrentItem == item, ev.NewState);
        }

        internal void Update(FlashlightItem light, double now, double squared = double.PositiveInfinity, double rate = 1)
        {
            var lamp = lamps.Get(light.Serial);
            var emission = lamp.Update(now, true, light.IsEmitting, squared, rate);
            if (emission.HasValue && emission.Value != light.IsEmitting) Set(light, emission.Value);
        }

        internal void Off(Item item)
        {
            if (item is not FlashlightItem light || light.IsDestroyed) return;
            lamps.Get(light.Serial).Stop(Time.realtimeSinceStartupAsDouble);
            if (light.IsEmitting) Set(light, false);
        }
    }
}
