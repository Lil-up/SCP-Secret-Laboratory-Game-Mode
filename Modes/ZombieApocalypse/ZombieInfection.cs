using System;
using System.Collections.Generic;
using System.Linq;
using CustomPlayerEffects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerStatsSystem;
using UnityEngine;

namespace WWQ.Modes.ZombieApocalypse
{
    internal sealed partial class ZombieMode
    {
        readonly Dictionary<Player,int> symptoms = new();
        Player spawning;

        void ZombieHealth(Player p)
        {
            p.MaxHealth = config.ZombieHealth;
            p.Health = config.ZombieHealth;
        }

        bool Spawn(Player player, Vector3 point)
        {
            spawning = player;
            try
            {
                player.SetRole(RoleTypeId.Scp0492, RoleChangeReason.RemoteAdmin, RoleSpawnFlags.None);
                if (player.Role != RoleTypeId.Scp0492) return false;
                state.Turn(player);
                player.Position = point;
                ZombieHealth(player);
                return true;
            }
            finally { spawning = null; }
        }

        void Hurting(PlayerHurtingEventArgs ev)
        {
            if (waiting.Contains(ev.Player) || (ev.Attacker != null &&
                (waiting.Contains(ev.Attacker) || (state.Zombies.Contains(ev.Player) && state.Zombies.Contains(ev.Attacker)))))
                ev.IsAllowed = false;
        }

        void Hurt(PlayerHurtEventArgs ev)
        {
            if (!finishing && released && ev.Attacker != null && !waiting.Contains(ev.Attacker) &&
                state.Zombies.Contains(ev.Attacker) &&
                ev.DamageHandler is Scp049DamageHandler hit && hit.TotalDamageDealt > 0)
                state.Bite(ev.Player, Now);
        }

        void Used(PlayerUsedItemEventArgs ev)
        {
            if (ev.UsableItem?.Type == ItemType.SCP500 && state.Cure(ev.Player, Now)) ClearSymptoms(ev.Player);
        }

        void UpdateInfections(double now)
        {
            foreach (var p in state.Infected.Keys.ToArray())
            {
                int percent = state.Percent(p, now);
                if (percent < 100)
                {
                    if (config.InfectionSymptoms && percent > 50) Symptoms(p, percent);
                    continue;
                }
                ClearSymptoms(p);
                var point = p.Position;
                bool safe = ZombieSpawns.CanStay(p) || spawns.TryFind(state, out point);
                p.DropEverything();
                if (!safe) point = spawns.Holding;
                if (Spawn(p, point) && !safe) waiting.Add(p);
            }
        }

        // Short leases prevent lingering mode effects. Never overwrite a pre-existing effect.
        void Symptoms(Player p, int percent)
        {
            int stage = percent > 75 ? 2 : 1;
            symptoms.TryGetValue(p, out int owned);
            var vision = p.GetEffect<Blurred>();
            var slow = p.GetEffect<Slowness>();
            if (!vision.IsEnabled || ((owned & 1) != 0 && vision.Intensity == 1 && stage == 2))
            {
                p.EnableEffect<Blurred>((byte)stage, 1.2f, false);
                owned |= 1;
            }
            if (stage == 2 && !slow.IsEnabled)
            {
                p.EnableEffect<Slowness>(8, 1.2f, false);
                owned |= 2;
            }
            symptoms[p] = owned;
        }

        void ClearSymptoms(Player p)
        {
            if (!symptoms.TryGetValue(p, out var owned)) return;
            symptoms.Remove(p);
            if (p.IsDestroyed) return;
            if ((owned & 1) != 0 && p.GetEffect<Blurred>().Intensity is 1 or 2) p.DisableEffect<Blurred>();
            if ((owned & 2) != 0 && p.GetEffect<Slowness>().Intensity == 8) p.DisableEffect<Slowness>();
        }

        void Death(PlayerDeathEventArgs ev) => Died(ev.Player);
        void Died(Player p)
        {
            state.Death(p);
            waiting.Remove(p);
            ClearSymptoms(p);
        }
        void Left(PlayerLeftEventArgs ev) => Leave(ev.Player);
        void Leave(Player p)
        {
            participants.Remove(p);
            waiting.Remove(p);
            state.Leave(p);
            ClearSymptoms(p);
        }
        void Escaping(PlayerEscapingEventArgs ev)
        {
            if (finishing || !state.CanEscape(ev.Player, Now)) ev.IsAllowed = false;
            else ev.NewRole = RoleTypeId.Spectator;
        }
        void Escaped(PlayerEscapedEventArgs ev)
        {
            if (!state.Humans.Contains(ev.Player)) return;
            state.Escape(ev.Player);
            ClearSymptoms(ev.Player);
            if (ev.Player.Role != RoleTypeId.Spectator) ev.Player.SetRole(RoleTypeId.Spectator);
            ev.Player.SendBroadcast("You escaped. Victory!", 4);
        }
    }
}
