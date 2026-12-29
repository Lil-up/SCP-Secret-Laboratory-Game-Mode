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
using Status = LightContainmentZoneDecontamination.DecontaminationController.DecontaminationStatus;
using Time = UnityEngine.Time;

namespace WWQ.Modes.Blackout
{
    internal sealed class BlackoutMode : GameMode
    {
        readonly BlackoutConfig config;
        readonly BlackoutItems items;
        readonly BlackoutLights lights;
        readonly Dictionary<Player,string> participants = new();
        readonly HashSet<string> hunters = new();
        Progress state;
        bool active, finishing, oldLock, oldWarheadLock;
        Status oldStatus;
        float deadline, nextRefresh;
        internal override string Name => "Blackout";
        internal override bool UseNativeLoadout => false;
        internal override bool StrictRoster => true;
        internal override bool Allows(string role) => role == "939" || role == "d";
        internal override float Interval => 0.2f;
        internal override string Info => $"{config.DurationSeconds} с, SCP-939: {config.Scp939Count}, решта Class-D. Активуйте 3 генератори та евакуюйтеся.";

        internal BlackoutMode(Manual plugin)
        {
            config = Load<BlackoutConfig>(plugin, "blackout.yml");
            if (!config.ValidBatteries())
            {
                Logger.Warn("[Blackout] Invalid battery counts or zone percentages (must total 100). Using battery spawn defaults.");
                var defaults = new BlackoutConfig();
                config.StartingBatteries = defaults.StartingBatteries;
                config.BatteriesPerPlayer = defaults.BatteriesPerPlayer;
                config.BatterySpawnLczPercent = defaults.BatterySpawnLczPercent;
                config.BatterySpawnHczPercent = defaults.BatterySpawnHczPercent;
                config.BatterySpawnEzPercent = defaults.BatterySpawnEzPercent;
            }
            if (!config.Valid())
            {
                Logger.Warn("[Blackout] Invalid blackout.yml values. Using defaults.");
                config = new BlackoutConfig();
            }
            items = new BlackoutItems(config);
            lights = new BlackoutLights(config);
        }

        internal override Dictionary<string,string> Prepare(string[] users, Random rng, ISet<string> optedOut) =>
            BlackoutRoster.Make(Plan, users, rng, optedOut, config.Scp939Count);

        internal override void ValidateStart()
        {
            if (Generator.List.Count != 3) throw new ArgumentException("Blackout потребує рівно трьох станцій живлення.");
        }

        internal override void Start(Player[] players)
        {
            ValidateStart();
            if (players.Count(p => p.Role == RoleTypeId.Scp939) != config.Scp939Count ||
                players.Any(p => p.Role != RoleTypeId.ClassD && p.Role != RoleTypeId.Scp939))
                throw new InvalidOperationException("Blackout roster not applied.");
            oldLock = Round.IsLocked;
            oldStatus = Decontamination.Status;
            oldWarheadLock = Warhead.IsLocked;
            active = true;
            finishing = false;
            foreach (var p in players)
            {
                participants[p] = p.UserId;
                if (p.Role == RoleTypeId.Scp939) hunters.Add(p.UserId);
            }
            state = new Progress(participants.Values.Except(hunters));
            deadline = Time.realtimeSinceStartup + config.DurationSeconds;
            nextRefresh = 0;
            ServerEvents.RoundEndingConditionsCheck += Check;
            ServerEvents.RoundEnding += Ending;
            ServerEvents.WaveRespawning += Wave;
            ServerEvents.GeneratorActivated += Powered;
            ServerEvents.LczDecontaminationStarting += Decon;
            ServerEvents.DeadmanSequenceActivating += Deadman;
            WarheadEvents.Starting += WarheadStarting;
            WarheadEvents.Detonating += Detonating;
            PlayerEvents.InteractingWarheadLever += Lever;
            PlayerEvents.UnlockingWarheadButton += Button;
            PlayerEvents.ChangingRole += Role;
            PlayerEvents.Escaping += Escaping;
            PlayerEvents.Escaped += Escaped;
            PlayerEvents.Death += Death;
            PlayerEvents.Left += Left;
            Round.IsLocked = true;
            Decontamination.Status = Status.Disabled;
            if (Warhead.IsDetonationInProgress) Warhead.Stop(null);
            Warhead.IsLocked = true;
            items.Start(players);
            BatterySpawns.Place(config.BatteryCounts(state.Total));
            lights.Apply(state);
        }

        internal override void Stop()
        {
            if (!active) return;
            active = false;
            ServerEvents.RoundEndingConditionsCheck -= Check;
            ServerEvents.RoundEnding -= Ending;
            ServerEvents.WaveRespawning -= Wave;
            ServerEvents.GeneratorActivated -= Powered;
            ServerEvents.LczDecontaminationStarting -= Decon;
            ServerEvents.DeadmanSequenceActivating -= Deadman;
            WarheadEvents.Starting -= WarheadStarting;
            WarheadEvents.Detonating -= Detonating;
            PlayerEvents.InteractingWarheadLever -= Lever;
            PlayerEvents.UnlockingWarheadButton -= Button;
            PlayerEvents.ChangingRole -= Role;
            PlayerEvents.Escaping -= Escaping;
            PlayerEvents.Escaped -= Escaped;
            PlayerEvents.Death -= Death;
            PlayerEvents.Left -= Left;
            Restore(items.Stop);
            Restore(() => Round.IsLocked = oldLock);
            Restore(() => Warhead.IsLocked = oldWarheadLock);
            Restore(() => Decontamination.Status = oldStatus);
            Restore(lights.Restore);
            participants.Clear();
            hunters.Clear();
            state = null;
        }

        static void Restore(Action action)
        {
            try { action(); }
            catch (Exception e) { Logger.Error("[Blackout] Restore failed: " + e); }
        }

        void Check(RoundEndingConditionsCheckEventArgs ev) => ev.CanEnd = finishing;
        void Ending(RoundEndingEventArgs ev)
        {
            if (!finishing) ev.IsAllowed = false;
            else ev.LeadingTeam = state.ScpWins ? RoundSummary.LeadingTeam.Anomalies : RoundSummary.LeadingTeam.ChaosInsurgency;
        }
        static void Wave(WaveRespawningEventArgs ev) => ev.IsAllowed = false;
        static void Decon(LczDecontaminationStartingEventArgs ev) => ev.IsAllowed = false;
        static void Deadman(DeadmanSequenceActivatingEventArgs ev) => ev.IsAllowed = false;
        static void WarheadStarting(WarheadStartingEventArgs ev) => ev.IsAllowed = false;
        static void Detonating(WarheadDetonatingEventArgs ev) => ev.IsAllowed = false;
        static void Lever(PlayerInteractingWarheadLeverEventArgs ev) => ev.IsAllowed = false;
        static void Button(PlayerUnlockingWarheadButtonEventArgs ev) => ev.IsAllowed = false;
        static void Role(PlayerChangingRoleEventArgs ev)
        {
            if (ev.NewRole is RoleTypeId.Spectator or RoleTypeId.None or RoleTypeId.Overwatch) return;
            ev.NewRole = RoleTypeId.Spectator;
        }

        void Powered(GeneratorActivatedEventArgs ev) => lights.Apply(state);
        void Escaping(PlayerEscapingEventArgs ev)
        {
            if (finishing || Time.realtimeSinceStartup >= deadline || !state.CanEscape ||
                !participants.TryGetValue(ev.Player, out var id) || !state.AlivePlayer(id))
                ev.IsAllowed = false;
            else ev.NewRole = RoleTypeId.Spectator;
        }
        void Escaped(PlayerEscapedEventArgs ev)
        {
            if (!participants.TryGetValue(ev.Player, out var id) || !state.Escape(id)) return;
            if (ev.Player.Role != RoleTypeId.Spectator) ev.Player.SetRole(RoleTypeId.Spectator);
            ev.Player.SendBroadcast("You escaped. Victory!", 4);
        }
        void Death(PlayerDeathEventArgs ev)
        {
            if (participants.TryGetValue(ev.Player, out var id)) state.Lose(id);
        }
        void Left(PlayerLeftEventArgs ev)
        {
            if (!participants.TryGetValue(ev.Player, out var id)) return;
            participants.Remove(ev.Player);
            state.Lose(id);
            if (hunters.Contains(id)) Logger.Info("[Blackout] SCP-939 left. Evacuation remains available after power restoration.");
        }

        internal override void Tick()
        {
            if (!active || finishing) return;
            float now = Time.realtimeSinceStartup;
            if (state.Finished(deadline - now)) { Finish(); return; }
            items.Tick(Time.realtimeSinceStartupAsDouble,
                participants.Keys.Where(p => !p.IsDestroyed && p.Role == RoleTypeId.ClassD));
            if (now < nextRefresh) return;
            nextRefresh = now + 1;
            lights.Apply(state);
            foreach (var pair in participants)
                if (pair.Key.IsDestroyed || pair.Key.Role != RoleTypeId.ClassD) state.Lose(pair.Value);
            if (state.Finished(deadline - now)) { Finish(); return; }
            if (!config.ShowHud) return;
            int seconds = (int)Math.Ceiling(deadline - now);
            foreach (var p in Player.ReadyList)
            {
                if (!p.IsPlayer || p.IsDestroyed) continue;
                int? charge = p.Role == RoleTypeId.ClassD ? items.Charge(p) : null;
                p.SendHint(BlackoutHud.Render(config, state, seconds, charge), 1.35f);
            }
        }

        void Finish()
        {
            finishing = true;
            Round.IsLocked = false;
            Round.End(true);
            Logger.Info($"[Blackout] End. Escaped: {state.Escaped}/{state.Total}. SCP victory: {state.ScpWins}");
            foreach (var pair in participants)
            {
                if (pair.Key.IsDestroyed) continue;
                var result = hunters.Contains(pair.Value) ? (state.ScpWins ? "SCP victory" : "SCP defeat")
                    : state.Won(pair.Value) ? "You escaped. Victory!" : "You did not escape. Defeat.";
                pair.Key.SendBroadcast(result, 6);
            }
        }
    }
}
