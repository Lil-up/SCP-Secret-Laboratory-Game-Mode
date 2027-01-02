using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CustomPlayerEffects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using PlayerRoles.PlayableScps.Scp939;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace WWQ.Modes.Blackout
{
    internal sealed class BlackoutBalance
    {
        readonly BlackoutConfig config;
        readonly HashSet<Player> dogs = new();
        readonly List<Vector3> positions = new();
        bool positionsReady;
        readonly HashSet<Player> dead = new();
        readonly Dictionary<Player,byte> slowed = new();
        readonly BlackoutItems items;
        Player last, applying;
        byte boost;
        int stage;
        bool active;
        ConditionalWeakTable<Scp939DamageHandler,object> scaled = new();

        // 14.2.9 creates a separate recovery curve on each human movement processor.
        // Replace the reference once, preserving cooldown, weights and the native sprint logic.
        static readonly FieldInfo curve = typeof(FpcStateProcessor).GetField("_regenerationOverTime",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        FpcStateProcessor processor;
        AnimationCurve original, replacement;

        internal BlackoutBalance(BlackoutConfig config, BlackoutItems items)
        {
            this.config = config;
            this.items = items;
        }

        internal void Start()
        {
            if (active) return;
            active = true;
            items.Balance = this;
            PlayerEvents.Hurting += Hurting;
            PlayerEvents.UpdatedEffect += Updated;
        }

        internal void Stop()
        {
            if (!active) return;
            active = false;
            PlayerEvents.Hurting -= Hurting;
            PlayerEvents.UpdatedEffect -= Updated;
            items.Balance = null;
            try { SetLast(null); }
            catch (Exception e) { Logger.Warn("[Blackout] Survivor cleanup: " + e.Message); }
            last = applying = null;
            boost = 0;
            foreach (var dog in slowed.Keys.ToArray())
                try { Slow(dog, 0); }
                catch (Exception e) { Logger.Warn("[Blackout] Slowness cleanup: " + e.Message); }
            slowed.Clear();
            positions.Clear();
            positionsReady = false;
            dogs.Clear();
            dead.Clear();
            scaled = new();
            stage = 0;
        }

        static bool Alive(Player p, RoleTypeId role) =>
            !p.IsDestroyed && p.IsReady && p.IsAlive && p.Role == role;

        internal void Refresh(Progress progress, Dictionary<Player,string> participants)
        {
            if (!active) return;
            bool notify = config.GeneratorWeakeningEnabled && progress.Powered > stage;
            stage = progress.Powered;
            byte amount = config.GeneratorWeakeningEnabled
                ? (byte)Math.Round(100 * (1 - config.GeneratorSpeedMultipliers[stage])) : (byte)0;
            Player survivor = null;
            int count = 0;
            positionsReady = false;
            dogs.Clear();
            foreach (var pair in participants)
            {
                var p = pair.Key;
                if (dead.Contains(p)) continue;
                if (Alive(p, RoleTypeId.Scp939))
                {
                    dogs.Add(p);
                    Slow(p, amount);
                    if (notify) p.SendBroadcast("POWER RESTORED\nYour abilities have been weakened.", 3);
                }
                else if (Alive(p, RoleTypeId.ClassD) && progress.AlivePlayer(pair.Value))
                {
                    count++;
                    survivor = p;
                }
            }
            if (slowed.Keys.Any(p => !dogs.Contains(p)))
                foreach (var p in slowed.Keys.ToArray()) if (!dogs.Contains(p)) Slow(p, 0);
            SetLast(config.LastSurvivorEnabled && count == 1 ? survivor : null);
        }

        internal void Remove(Player p, bool death = false)
        {
            if (death) dead.Add(p); else dead.Remove(p);
            positionsReady = false;
            dogs.Remove(p);
            Slow(p, 0);
            if (p == last) SetLast(null);
        }

        // Sample each hunter once per Blackout tick, and only if someone is using a light.
        internal void BeginTick() => positionsReady = false;
        internal double NearestSquared(Player p)
        {
            double best = double.PositiveInfinity;
            if (!config.ProximityDetectorEnabled) return best;
            if (!positionsReady)
            {
                positions.Clear();
                foreach (var dog in dogs)
                    if (Alive(dog, RoleTypeId.Scp939)) positions.Add(dog.Position);
                positionsReady = true;
            }
            var position = p.Position;
            foreach (var hunter in positions)
                best = Math.Min(best, (position - hunter).sqrMagnitude);
            return best;
        }

        internal double Rate(Player p) => last != null && p == last ? config.LastSurvivorBatteryMultiplier : 1;
        internal bool Badge(Player p) => config.LastSurvivorShowHud && last != null && p == last;

        void Hurting(PlayerHurtingEventArgs ev)
        {
            if (!config.GeneratorWeakeningEnabled || !ev.IsAllowed || stage == 0 ||
                !dogs.Contains(ev.Attacker) || ev.DamageHandler is not Scp939DamageHandler hit ||
                hit.Scp939DamageType is not (Scp939DamageType.Claw or Scp939DamageType.LungeTarget or Scp939DamageType.LungeSecondary) ||
                scaled.TryGetValue(hit, out _)) return;
            scaled.Add(hit, this);
            hit.Damage *= (float)config.GeneratorDamageMultipliers[stage];
        }

        void Updated(PlayerEffectUpdatedEventArgs ev)
        {
            if (ev.Player == applying) return;
            if (ev.Effect is Slowness) slowed.Remove(ev.Player);
            if (ev.Effect is MovementBoost && ev.Player == last) boost = 0;
        }

        void Slow(Player p, byte amount)
        {
            if (!slowed.TryGetValue(p, out var previous) && amount == 0) return;
            if (p.IsDestroyed) { slowed.Remove(p); return; }
            var effect = p.GetEffect<Slowness>();
            if (effect.Intensity != previous && effect.IsEnabled) { slowed.Remove(p); return; }
            if (previous == amount && effect.Intensity == amount) return;
            applying = p;
            try
            {
                if (amount == 0)
                {
                    slowed.Remove(p);
                    if (effect.IsEnabled) p.DisableEffect<Slowness>();
                }
                else
                {
                    p.EnableEffect<Slowness>(amount, 0, false);
                    if (effect.Intensity == amount) slowed[p] = amount;
                }
            }
            finally { applying = null; }
        }

        void Stamina(Player p)
        {
            if (config.LastSurvivorStaminaBonus == 0) return;
            try
            {
                var state = ((FpcStandardRoleBase)p.RoleBase).FpcModule.StateProcessor;
                original = (AnimationCurve)curve.GetValue(state);
                var keys = original.keys;
                float factor = 1 + config.LastSurvivorStaminaBonus / 100f;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value *= factor;
                    keys[i].inTangent *= factor;
                    keys[i].outTangent *= factor;
                }
                replacement = new AnimationCurve(keys) { preWrapMode = original.preWrapMode, postWrapMode = original.postWrapMode };
                curve.SetValue(state, replacement);
                processor = state;
            }
            catch (Exception e) { Logger.Warn("[Blackout] Stamina bonus unavailable: " + e.Message); }
        }

        void Speed(Player p)
        {
            if (config.LastSurvivorSpeedBonus > 0 && !p.GetEffect<MovementBoost>().IsEnabled)
            {
                applying = p;
                try
                {
                    p.EnableEffect<MovementBoost>((byte)config.LastSurvivorSpeedBonus, 0, false);
                    boost = p.GetEffect<MovementBoost>().Intensity;
                }
                finally { applying = null; }
            }
        }

        void SetLast(Player p)
        {
            if (last == p)
            {
                if (p != null) Speed(p);
                return;
            }
            if (last != null)
            {
                try
                {
                    if (processor != null && ReferenceEquals(curve.GetValue(processor), replacement))
                        curve.SetValue(processor, original);
                }
                catch (Exception e) { Logger.Warn("[Blackout] Stamina restore: " + e.Message); }
                processor = null;
                original = replacement = null;
                if (!last.IsDestroyed)
                {
                    items.SetRate(last, 1);
                    if (boost != 0 && last.GetEffect<MovementBoost>().Intensity == boost)
                        last.DisableEffect<MovementBoost>();
                }
                boost = 0;
            }
            last = p;
            if (p == null) return;
            items.SetRate(p, Rate(p));
            Speed(p);
            Stamina(p);
            p.SendBroadcast("LAST SURVIVOR\n\nYou are the last one alive." +
                $"\nMovement Speed +{boost}%\nStamina Recovery +{(processor == null ? 0 : config.LastSurvivorStaminaBonus)}%" +
                FormattableString.Invariant($"\nBattery Consumption -{(1-Rate(p))*100:0.##}%"), 5);
        }
    }
}
