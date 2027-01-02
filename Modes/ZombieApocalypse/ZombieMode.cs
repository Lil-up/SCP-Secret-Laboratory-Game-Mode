using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using PlayerRoles;
using WWQ.Modes.Blackout;
using Status = LightContainmentZoneDecontamination.DecontaminationController.DecontaminationStatus;
using Time = UnityEngine.Time;

namespace WWQ.Modes.ZombieApocalypse
{
    internal sealed partial class ZombieMode : GameMode
    {
        readonly ZombieConfig config;
        readonly ZombieSpawns spawns = new();
        readonly HashSet<Player> participants = new();
        readonly HashSet<Player> waiting = new();
        ZombieRound state;
        ZombieLights lights;
        bool active, finishing, released, oldLock, oldFire, oldWarheadLock, launching, launched;
        Status oldDecon;
        double nextHud, nextAttempt;
        static double Now => Time.realtimeSinceStartupAsDouble;
        internal override string Key => "zombie";
        internal override string Name => "Zombie Apocalypse";
        internal override string Info => $"{config.PreparationSeconds} с підготовки, {config.DurationSeconds} с гри, {config.ZombiePercentage}% зомбі, зараження {config.InfectionSeconds} с. Ролі: zombie, d.";
        internal override bool StrictRoster => true;
        internal override bool UseNativeLoadout => false;
        internal override float Interval => 0.2f;
        internal override bool Allows(string role) => role is "d" or "zombie";

        internal ZombieMode(Manual plugin)
        {
            config = Load<ZombieConfig>(plugin, "zombie.yml");
            if (!config.Valid())
            {
                Logger.Warn("[Zombie] Invalid zombie.yml. Using defaults in memory.");
                config = new ZombieConfig();
            }
        }

        internal override Dictionary<string,string> Prepare(string[] users, Random rng, ISet<string> optedOut) =>
            config.Draw(Plan, users, rng, optedOut);

        internal override void ValidateStart() => spawns.Prepare();

        internal override void BeforeRoles()
        {
            if (active) return;
            oldLock = Round.IsLocked;
            oldFire = Server.FriendlyFire;
            oldDecon = Decontamination.Status;
            oldWarheadLock = Warhead.IsLocked;
            active = true;
            finishing = released = launched = launching = false;
            ServerEvents.RoundEndingConditionsCheck += Check;
            ServerEvents.RoundEnding += Ending;
            Round.IsLocked = true;
        }

        internal override void Start(Player[] players)
        {
            BeforeRoles();
            state = new ZombieRound(config, Now);
            lights = new ZombieLights(config, state.Release);
            lastSample = nextAttempt = nextHud = 0;
            Server.FriendlyFire = config.FriendlyFire;
            if (config.DisableDecontamination) Decontamination.Status = Status.Disabled;
            Warhead.IsLocked = true;
            foreach (var p in players)
            {
                participants.Add(p);
                p.ClearInventory();
                if (p.Role == RoleTypeId.ClassD)
                {
                    state.Humans.Add(p);
                    p.AddItem(ItemType.Flashlight);
                }
                else if (p.Role == RoleTypeId.Scp0492)
                {
                    state.Zombies.Add(p);
                    waiting.Add(p);
                    ZombieHealth(p);
                    p.Position = spawns.Holding;
                }
                else throw new InvalidOperationException("Zombie roster not applied.");
            }
            Subscribe();
            BatterySpawns.Place(config.Pills(), ItemType.SCP500);
        }

        void Check(RoundEndingConditionsCheckEventArgs ev) => ev.CanEnd = finishing;
        void Ending(RoundEndingEventArgs ev)
        {
            if (!finishing) ev.IsAllowed = false;
            else ev.LeadingTeam = state.Wins > 0 ? RoundSummary.LeadingTeam.ChaosInsurgency : RoundSummary.LeadingTeam.Anomalies;
        }

        internal override void Tick()
        {
            if (state == null || finishing) return;
            double now = Now;
            foreach (var p in participants.ToArray())
            {
                if (p.IsDestroyed || !p.IsReady) { Leave(p); continue; }
                // Only the Death event grants a wave slot. An administrative role change
                // must not turn an observer into a zombie on the next wave.
                if ((state.Humans.Contains(p) && p.Role != RoleTypeId.ClassD) ||
                    (state.Zombies.Contains(p) && p.Role != RoleTypeId.Scp0492) ||
                    (state.Queue.Contains(p) && p.Role != RoleTypeId.Spectator)) Leave(p);
            }
            if (state.Finished(now))
            {
                // Give the native controller one update to detonate before round cleanup.
                if (launched && now >= state.End && !Warhead.IsDetonated && now < state.End + 1) return;
                Finish();
                return;
            }
            foreach (var p in waiting)
                if (state.Zombies.Contains(p) && (p.Position - spawns.Holding).sqrMagnitude > 4)
                    p.Position = spawns.Holding;
            if (now >= state.Release)
            {
                released = true;
                if (state.NextWave(now)) waiting.UnionWith(state.Queue);
                if (waiting.Count != 0 && now >= nextAttempt)
                {
                    nextAttempt = now + 1;
                    foreach (var p in waiting.ToArray())
                    {
                        if (!spawns.TryFind(state, out var point)) break;
                        if (state.Zombies.Contains(p)) p.Position = point;
                        else if (!Spawn(p, point)) continue;
                        waiting.Remove(p);
                    }
                }
                UpdateInfections(now);
                if (state.Finished(now)) { Finish(); return; }
                lights.Tick(now);
                if (!launched && state.WarheadDue(now)) Launch();
            }
            if (!config.InfiniteFlashlights) UpdateLights(now);
            if (!config.ShowHud || now < nextHud) return;
            nextHud = now + 1;
            foreach (var p in participants)
            {
                try { p.SendHint(ZombieHud.Render(config, state, p, now, waiting.Contains(p)), 1.35f); }
                catch (Exception e) { Logger.Warn("[Zombie] HUD: " + e.Message); }
            }
        }

        void Launch()
        {
            launching = true;
            try
            {
                Warhead.IsLocked = false;
                Warhead.Start(true, false, null);
                launched = Warhead.IsDetonationInProgress;
                if (!launched) return;
                Logger.Info($"[Zombie] Warhead aligned to {Warhead.DetonationTime:F1}s.");
            }
            finally { Warhead.IsLocked = true; launching = false; }
        }

        void Finish()
        {
            finishing = true;
            Round.IsLocked = false;
            Round.End(true);
            foreach (var p in participants)
            {
                bool zombie = state.Zombies.Contains(p) || state.Queue.Contains(p);
                string result = state.Escaped.Contains(p) ? "You escaped. Victory!" :
                    zombie && state.Wins == 0 ? "Zombie victory!" : "Defeat.";
                p.SendBroadcast(result, 5);
            }
        }

        static void Restore(Action action)
        {
            try { action(); }
            catch (Exception e) { Logger.Warn("[Zombie] Cleanup: " + e.Message); }
        }

        internal override void Stop()
        {
            if (!active) return;
            active = false;
            ServerEvents.RoundEndingConditionsCheck -= Check;
            ServerEvents.RoundEnding -= Ending;
            Unsubscribe();
            // Disable can leave the live scene running with zombies still in the Tutorial room.
            if (Manual.Current == null && !finishing && state != null && Round.IsRoundStarted &&
                !Mirror.NetworkServer.isLoadingScene)
                foreach (var p in waiting.ToArray())
                    Restore(() =>
                    {
                        if (p.IsDestroyed || p.Role != RoleTypeId.Scp0492) return;
                        if (spawns.TryFind(state, out var point)) p.Position = point;
                        else p.SetRole(RoleTypeId.Spectator);
                    });
            Restore(() => lights?.Restore());
            Restore(() => Server.FriendlyFire = oldFire);
            Restore(() => Decontamination.Status = oldDecon);
            Restore(() =>
            {
                if (!launched || !Warhead.IsDetonationInProgress || Warhead.IsDetonated) return;
                Warhead.IsLocked = false;
                // Native Stop rejects cancellation in the last ten seconds.
                if (Warhead.DetonationTime <= 10) Warhead.DetonationTime = 12;
                Warhead.Stop(null);
            });
            Restore(() => Warhead.IsLocked = oldWarheadLock);
            Restore(() => Round.IsLocked = oldLock);
            foreach (var p in participants) Restore(() => ClearSymptoms(p));
            participants.Clear();
            waiting.Clear();
            symptoms.Clear();
            charges.Clear();
            state = null;
            lights = null;
            spawns.Clear();
        }
    }
}
