using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;

namespace WWQ.Modes.ZombieApocalypse
{
    // Membership belongs to a connection. Rejoining never reclaims a dead player's queue slot.
    internal sealed class ZombieRound
    {
        readonly ZombieConfig config;
        internal readonly HashSet<Player> Humans = new();
        internal readonly HashSet<Player> Zombies = new();
        internal readonly HashSet<Player> Queue = new();
        internal readonly HashSet<Player> Escaped = new();
        internal readonly Dictionary<Player,double> Infected = new();
        internal readonly double Release, End;
        internal double Wave { get; private set; }
        internal int Wins { get; private set; }

        internal ZombieRound(ZombieConfig config, double now)
        {
            this.config = config;
            Release = now + config.PreparationSeconds;
            End = Release + config.DurationSeconds;
            Wave = Release + config.ZombieRespawnSeconds;
        }

        internal bool Finished(double now) => Humans.Count == 0 || now >= End;
        internal bool WarheadDue(double now) => config.WarheadEnabled && now >= End - config.WarheadSecondsBeforeEnd;

        internal void Bite(Player player, double now)
        {
            if (now >= Release && Humans.Contains(player) && !Infected.ContainsKey(player))
                Infected.Add(player, now + config.InfectionSeconds);
        }

        internal bool Cure(Player player, double now) => config.InfectionCurable &&
            Infected.TryGetValue(player, out var until) && now < until && Infected.Remove(player);

        internal int Percent(Player player, double now)
        {
            if (!Infected.TryGetValue(player, out var until)) return 0;
            if (now >= until) return 100;
            return Math.Max(0, Math.Min(99, (int)Math.Floor(100 * (config.InfectionSeconds - (until - now)) / config.InfectionSeconds)));
        }

        internal bool CanEscape(Player player, double now) => now < End && Humans.Contains(player) &&
            (!Infected.TryGetValue(player, out var until) || (config.InfectedEscapeAllowed && now < until));

        internal void Escape(Player player)
        {
            if (!Humans.Remove(player)) return;
            Infected.Remove(player);
            Escaped.Add(player);
            Wins++;
        }

        internal void Death(Player player)
        {
            if (Zombies.Remove(player) || (Humans.Remove(player) && Infected.Remove(player))) Queue.Add(player);
        }

        internal void Turn(Player player)
        {
            Humans.Remove(player);
            Infected.Remove(player);
            Queue.Remove(player);
            Zombies.Add(player);
        }

        internal void Leave(Player player)
        {
            Humans.Remove(player);
            Infected.Remove(player);
            Zombies.Remove(player);
            Queue.Remove(player);
            Escaped.Remove(player);
        }

        internal bool NextWave(double now)
        {
            if (now < Wave) return false;
            Wave += (1 + Math.Floor((now - Wave) / config.ZombieRespawnSeconds)) * config.ZombieRespawnSeconds;
            return true;
        }
    }
}
