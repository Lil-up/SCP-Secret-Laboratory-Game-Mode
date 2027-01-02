using System;
using System.Collections.Generic;
using System.Linq;
using CursorManagement;
using CustomPlayerEffects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp939Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using PlayerRoles.PlayableScps.Scp939;
using PlayerStatsSystem;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace WWQ.Modes.Blackout
{
    internal sealed partial class BlackoutStunner
    {
        sealed class Freeze : ICursorOverride
        {
            internal FirstPersonMovementModule Module;
            internal float Jump;
            internal double Until;
            internal bool OwnsEffect;
            public bool LockMovement => Now < Until;
            public CursorOverrideMode CursorOverride => CursorOverrideMode.Centered;
        }

        readonly Dictionary<ushort,StunnerCharges> devices = new();
        readonly Dictionary<Player,Freeze> frozen = new();
        readonly Dictionary<Player,(bool hit,double until)> feedback = new();
        readonly BlackoutConfig config;
        static double Now => Time.realtimeSinceStartupAsDouble;
        bool active;
        int mask;
        internal BlackoutStunner(BlackoutConfig config) => this.config = config;
        internal bool Supply(ushort serial) => devices.TryGetValue(serial,out var device) && device.Supply(Now);
        internal bool Registered(ItemType type, ushort serial) =>
            active && type == ItemType.GunCOM15 && devices.ContainsKey(serial);

        internal void Start(Player[] players)
        {
            if (!config.StunnerEnabled || active) return;
            active = true;
            mask = LayerMask.GetMask("Default","Hitbox","Glass","CCTV","Door");
            PlayerEvents.DryFiredWeapon += Fired;
            PlayerEvents.ReloadingWeapon += Reload;
            PlayerEvents.UnloadingWeapon += Unload;
            PlayerEvents.ChangingAttachments += Attachments;
            PlayerEvents.Hurting += Hurting;
            PlayerEvents.ChangedRole += Changed;
            PlayerEvents.Death += Died;
            PlayerEvents.Left += Left;
            PlayerEvents.UpdatedEffect += EffectChanged;
            Scp939Events.Attacking += Attack;
            Scp939Events.Lunging += Lunge;
            Scp939Events.CreatingAmnesticCloud += Cloud;
            var rng = new System.Random();
            var humans = players.Where(p => p.Role == RoleTypeId.ClassD).ToArray();
            foreach (var p in humans.OrderBy(_ => rng.Next()).Take(config.Stunners(humans.Length)))
            {
                // Eight inventory slots: put the last starter coin at the owner's feet if full.
                if (p.Items.Count() >= 8 && p.Items.FirstOrDefault(i => i.Type == ItemType.Coin) is Item coin)
                    p.DropItem(coin);
                if (p.AddItem(ItemType.GunCOM15) is not FirearmItem gun)
                {
                    Logger.Warn("[Blackout] No free Stunner slot.");
                    continue;
                }
                devices.Add(gun.Serial, new StunnerCharges(config, Now));
                Arm(gun);
            }
        }

        // Empty chamber and magazine. Only a completed native dry click may trigger the device.
        internal void Arm(Item item)
        {
            if (item is not FirearmItem gun || !Registered(gun.Type, gun.Serial)) return;
            if (gun.StoredAmmo != 0) gun.StoredAmmo = 0;
            if (gun.ChamberedAmmo != 0) gun.ChamberedAmmo = 0;
            if (gun.BoltLocked) gun.BoltLocked = false;
            var charges = devices[gun.Serial];
            charges.Sync(Now);
            bool ready = charges.Count > 0;
            if (gun.Cocked != ready) gun.Cocked = ready;
        }

        void Fired(PlayerDryFiredWeaponEventArgs ev)
        {
            var gun = ev.FirearmItem;
            var p = ev.Player;
            if (gun == null || gun.IsDestroyed || !Device(gun) || p == null || p.IsDestroyed ||
                p.Role != RoleTypeId.ClassD || p.CurrentItem?.Serial != gun.Serial) return;
            var charges = devices[gun.Serial];
            double now = Now;
            charges.Sync(now);
            if (charges.Count == 0) return;
            bool success = false;
            var target = Trace(p);
            if (target != null && !target.IsDestroyed && target.IsAlive &&
                target.Role == RoleTypeId.Scp939 && target.RoleBase is Scp939Role role)
            {
                Immobilize(target, role.FpcModule, now);
                success = true;
            }
            charges.Spend(now, success);
            Arm(gun);
            feedback[p] = (success, now + 1.6);
            redraw.Add(p);
        }

        // Native hitscan temporarily disables the shooter's hitboxes. Leave colliders alone
        // and skip only our own. RaycastAll is unordered, so a closer obstruction always wins.
        Player Trace(Player shooter)
        {
            var camera = shooter.Camera;
            float nearest = float.PositiveInfinity;
            ReferenceHub target = null;
            foreach (var hit in Physics.RaycastAll(camera.position, camera.forward, config.StunnerRange,
                mask, QueryTriggerInteraction.Collide))
            {
                if (hit.distance > config.StunnerRange || hit.distance > nearest) continue;
                var hub = hit.collider.TryGetComponent<HitboxIdentity>(out var box) ? box.TargetHub : null;
                if (hub != null && hub == shooter.ReferenceHub) continue;
                if (hit.distance == nearest && target == null) continue;
                target = hub;
                nearest = hit.distance;
            }
            return target == null ? null : Player.Get(target);
        }

        Player applying;
        void Immobilize(Player p, FirstPersonMovementModule module, double now)
        {
            if (frozen.TryGetValue(p, out var entry) && now >= entry.Until)
            {
                Release(p);
                entry = null;
            }
            if (entry == null)
            {
                entry = new Freeze { Module = module, Jump = module.JumpSpeed };
                frozen.Add(p, entry);
                module.Motor.RegisterMovementLock(entry);
                module.JumpSpeed = 0;
                module.Motor.MoveDirection = Vector3.zero;
            }
            else if (!config.StunnerRefreshDuration) return;
            entry.Until = now + config.StunnerDuration;
            ApplyEffect(p, entry, config.StunnerDuration);
        }

        void ApplyEffect(Player p, Freeze entry, float remaining)
        {
            if (!entry.OwnsEffect && p.GetEffect<Ensnared>().IsEnabled) return;
            applying = p;
            try
            {
                p.EnableEffect<Ensnared>(1, remaining, false);
                entry.OwnsEffect = p.GetEffect<Ensnared>().IsEnabled;
            }
            finally { applying = null; }
        }

        void EffectChanged(PlayerEffectUpdatedEventArgs ev)
        {
            if (ev.Effect is Ensnared && ev.Player != applying && frozen.TryGetValue(ev.Player, out var entry))
                entry.OwnsEffect = false;
        }

        void Release(Player p)
        {
            if (!frozen.TryGetValue(p, out var entry)) return;
            frozen.Remove(p);
            redraw.Add(p);
            entry.Until = 0;
            if (entry.Module != null)
            {
                if (entry.Module.JumpSpeed == 0) entry.Module.JumpSpeed = entry.Jump;
                entry.Module.Motor.UnregisterMovementLock(entry);
            }
            if (entry.OwnsEffect && !p.IsDestroyed && p.GetEffect<Ensnared>().IsEnabled)
                p.DisableEffect<Ensnared>();
        }

        internal void Tick(double now)
        {
            if (feedback.Count > 0)
                foreach (var pair in feedback.ToArray())
                    if (now >= pair.Value.until) { feedback.Remove(pair.Key); redraw.Add(pair.Key); }
            if (frozen.Count == 0) return;
            foreach (var pair in frozen.ToArray())
            {
                if (now >= pair.Value.Until || pair.Key.IsDestroyed || pair.Key.Role != RoleTypeId.Scp939)
                    Release(pair.Key);
                else if (!pair.Key.GetEffect<Ensnared>().IsEnabled)
                    ApplyEffect(pair.Key, pair.Value, (float)(pair.Value.Until - now));
            }
        }

        bool Locked(Player p) => p != null && frozen.TryGetValue(p, out var f) && Now < f.Until;
        void Hurting(PlayerHurtingEventArgs ev)
        {
            if ((ev.DamageHandler is FirearmDamageHandler shot && shot.WeaponType == ItemType.GunCOM15) ||
                (config.StunnerBlockAttacks && Locked(ev.Attacker))) ev.IsAllowed = false;
        }
        void Attack(Scp939AttackingEventArgs ev) { if (config.StunnerBlockAttacks && Locked(ev.Player)) ev.IsAllowed = false; }
        void Cloud(Scp939CreatingAmnesticCloudEventArgs ev) { if (config.StunnerBlockAttacks && Locked(ev.Player)) ev.IsAllowed = false; }
        void Lunge(Scp939LungingEventArgs ev)
        {
            if (ev.LungeState == Scp939LungeState.Triggered && Locked(ev.Player)) ev.IsAllowed = false;
        }
        bool Device(FirearmItem gun) => gun != null && Registered(gun.Type, gun.Serial);
        void Reload(PlayerReloadingWeaponEventArgs ev) { if (Device(ev.FirearmItem)) ev.IsAllowed = false; }
        void Unload(PlayerUnloadingWeaponEventArgs ev) { if (Device(ev.FirearmItem)) ev.IsAllowed = false; }
        void Attachments(PlayerChangingAttachmentsEventArgs ev) { if (Device(ev.FirearmItem)) ev.IsAllowed = false; }
        void Forget(Player p) { feedback.Remove(p); Release(p); redraw.Remove(p); }
        void Changed(PlayerChangedRoleEventArgs ev) => Forget(ev.Player);
        void Died(PlayerDeathEventArgs ev) => Forget(ev.Player);
        void Left(PlayerLeftEventArgs ev) => Forget(ev.Player);

        internal void Stop()
        {
            if (!active) return;
            active = false;
            PlayerEvents.DryFiredWeapon -= Fired;
            PlayerEvents.ReloadingWeapon -= Reload;
            PlayerEvents.UnloadingWeapon -= Unload;
            PlayerEvents.ChangingAttachments -= Attachments;
            PlayerEvents.Hurting -= Hurting;
            PlayerEvents.ChangedRole -= Changed;
            PlayerEvents.Death -= Died;
            PlayerEvents.Left -= Left;
            PlayerEvents.UpdatedEffect -= EffectChanged;
            Scp939Events.Attacking -= Attack;
            Scp939Events.Lunging -= Lunge;
            Scp939Events.CreatingAmnesticCloud -= Cloud;
            foreach (var p in frozen.Keys.ToArray())
                try { Release(p); } catch (Exception e) { Logger.Warn("[Blackout] Stun cleanup: " + e.Message); }
            foreach (var p in Player.ReadyList.ToArray())
            {
                if (p.IsDestroyed) continue;
                try
                {
                    foreach (var item in p.Items.Where(i => i.Type == ItemType.GunCOM15 && devices.ContainsKey(i.Serial)).ToArray())
                        p.RemoveItem(item);
                }
                catch (Exception e) { Logger.Warn("[Blackout] Stunner cleanup: " + e.Message); }
            }
            foreach (var item in Pickup.List.ToArray())
                try
                {
                    if (!item.IsDestroyed && item.Type == ItemType.GunCOM15 && devices.ContainsKey(item.Serial))
                        item.Destroy();
                }
                catch (Exception e) { Logger.Warn("[Blackout] Pickup cleanup: " + e.Message); }
            feedback.Clear();
            redraw.Clear();
            devices.Clear();
        }
    }
}
