using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.Scp914Events;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using VoiceChat;

namespace WWQ.Modes.ZombieApocalypse
{
    internal sealed partial class ZombieMode
    {
        void Subscribe()
        {
            PlayerEvents.Hurting += Hurting;
            PlayerEvents.Hurt += Hurt;
            PlayerEvents.Death += Death;
            PlayerEvents.Left += Left;
            PlayerEvents.ChangingRole += ChangingRole;
            PlayerEvents.Escaping += Escaping;
            PlayerEvents.Escaped += Escaped;
            PlayerEvents.UsedItem += Used;
            PlayerEvents.PickingUpItem += PickingUpItem;
            PlayerEvents.PickingUpAmmo += PickingUpAmmo;
            PlayerEvents.ChangingItem += ChangingItem;
            PlayerEvents.UsingItem += UsingItem;
            PlayerEvents.ShootingWeapon += ShootingWeapon;
            PlayerEvents.InteractingDoor += InteractingDoor;
            PlayerEvents.ReceivingVoiceMessage += Voice;
            ServerEvents.WaveRespawning += WaveRespawning;
            ServerEvents.LczDecontaminationStarting += LczDecontaminationStarting;
            ServerEvents.DeadmanSequenceActivating += DeadmanSequenceActivating;
            Scp914Events.Activating += Activating;
            WarheadEvents.Starting += Starting;
            WarheadEvents.Stopping += Stopping;
        }

        void Unsubscribe()
        {
            PlayerEvents.Hurting -= Hurting;
            PlayerEvents.Hurt -= Hurt;
            PlayerEvents.Death -= Death;
            PlayerEvents.Left -= Left;
            PlayerEvents.ChangingRole -= ChangingRole;
            PlayerEvents.Escaping -= Escaping;
            PlayerEvents.Escaped -= Escaped;
            PlayerEvents.UsedItem -= Used;
            PlayerEvents.PickingUpItem -= PickingUpItem;
            PlayerEvents.PickingUpAmmo -= PickingUpAmmo;
            PlayerEvents.ChangingItem -= ChangingItem;
            PlayerEvents.UsingItem -= UsingItem;
            PlayerEvents.ShootingWeapon -= ShootingWeapon;
            PlayerEvents.InteractingDoor -= InteractingDoor;
            PlayerEvents.ReceivingVoiceMessage -= Voice;
            ServerEvents.WaveRespawning -= WaveRespawning;
            ServerEvents.LczDecontaminationStarting -= LczDecontaminationStarting;
            ServerEvents.DeadmanSequenceActivating -= DeadmanSequenceActivating;
            Scp914Events.Activating -= Activating;
            WarheadEvents.Starting -= Starting;
            WarheadEvents.Stopping -= Stopping;
        }

        void ChangingRole(PlayerChangingRoleEventArgs ev)
        {
            if (ev.Player == spawning && ev.NewRole == RoleTypeId.Scp0492) return;
            if (ev.NewRole is RoleTypeId.Spectator or RoleTypeId.None or RoleTypeId.Overwatch) return;
            ev.NewRole = RoleTypeId.Spectator;
        }

        void Voice(PlayerReceivingVoiceMessageEventArgs ev)
        {
            if (!ev.IsAllowed || !active || finishing || state == null) return;
            var sender = ev.Sender;
            var receiver = ev.Player;
            if (sender == null || receiver == null || sender.IsDestroyed || receiver.IsDestroyed) return;

            bool fromZombie = sender.Role == RoleTypeId.Scp0492;
            bool toZombie = receiver.Role == RoleTypeId.Scp0492;
            if (!fromZombie && !toZombie) return; // Keep native human and spectator channels.

            if (sender == receiver || !VoiceParticipant(sender, fromZombie) || !VoiceParticipant(receiver, toZombie))
            {
                ev.IsAllowed = false;
                return;
            }

            // LabAPI runs once per recipient after ValidateReceive. Keep the original speaker
            // and payload so native mute checks still apply. Never send a second packet.
            if (fromZombie && toZombie && config.ZombieGlobalVoice)
            {
                ev.Message.Channel = VoiceChatChannel.ScpChat;
                return;
            }

            float range = config.ZombieHumanVoiceRange;
            if ((receiver.Position - sender.Position).sqrMagnitude > range * range)
            {
                ev.IsAllowed = false;
                return;
            }
            ev.Message.Channel = VoiceChatChannel.Proximity;
        }

        bool VoiceParticipant(Player p, bool zombie) => p.IsReady && p.IsAlive &&
            (zombie ? state.Zombies.Contains(p) : p.Role == RoleTypeId.ClassD && state.Humans.Contains(p));

        void PickingUpItem(PlayerPickingUpItemEventArgs ev) { if (state.Zombies.Contains(ev.Player)) ev.IsAllowed = false; }
        void PickingUpAmmo(PlayerPickingUpAmmoEventArgs ev) { if (state.Zombies.Contains(ev.Player)) ev.IsAllowed = false; }
        void ChangingItem(PlayerChangingItemEventArgs ev) { if (ev.NewItem != null && state.Zombies.Contains(ev.Player)) ev.IsAllowed = false; }
        void UsingItem(PlayerUsingItemEventArgs ev) { if (state.Zombies.Contains(ev.Player)) ev.IsAllowed = false; }
        void ShootingWeapon(PlayerShootingWeaponEventArgs ev) { if (state.Zombies.Contains(ev.Player)) ev.IsAllowed = false; }
        void InteractingDoor(PlayerInteractingDoorEventArgs ev)
        {
            if (waiting.Contains(ev.Player) || (state.Zombies.Contains(ev.Player) && ev.Door.IsLocked)) ev.IsAllowed = false;
        }
        static void WaveRespawning(WaveRespawningEventArgs ev) => ev.IsAllowed = false;
        void LczDecontaminationStarting(LczDecontaminationStartingEventArgs ev)
        {
            if (config.DisableDecontamination) ev.IsAllowed = false;
        }
        static void DeadmanSequenceActivating(DeadmanSequenceActivatingEventArgs ev) => ev.IsAllowed = false;
        void Activating(Scp914ActivatingEventArgs ev) { if (!config.EnableScp914) ev.IsAllowed = false; }
        void Starting(WarheadStartingEventArgs ev)
        {
            if (!launching) { ev.IsAllowed = false; return; }
            // DetonationTime's setter restarts the scenario. Offset its network clock once instead.
            var info = ev.WarheadState;
            info.StartTime += state.End - Now - Warhead.Scenario.TotalTime;
            ev.WarheadState = info;
        }
        static void Stopping(WarheadStoppingEventArgs ev) => ev.IsAllowed = false;

        // Optional finite lights have a fixed five minutes of use, without coins or flicker.
        readonly Dictionary<ushort,double> charges = new();
        double lastSample;
        void UpdateLights(double now)
        {
            double elapsed = lastSample == 0 ? 0 : now - lastSample;
            lastSample = now;
            foreach (var human in state.Humans)
            {
                if (human.CurrentItem is not FlashlightItem lamp || !lamp.IsEmitting) continue;
                if (!charges.TryGetValue(lamp.Serial, out var left)) left = 300;
                charges[lamp.Serial] = left -= elapsed;
                if (left <= 0) lamp.IsEmitting = false;
            }
        }
    }
}
