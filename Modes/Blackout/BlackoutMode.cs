using System;
using WWQ.Modes.Blackout.Support;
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
        readonly SupportConfig options;
        SupportController support;
        readonly BlackoutItems items;
        readonly BlackoutBalance balance;
        float nextFastHud;
        readonly BlackoutLights lights;
        readonly BlackoutElevators elevators = new();
        readonly HashSet<Generator> stations = new();
        readonly HashSet<Generator> completed = new();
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
        internal override float Interval => config.ProximityDetectorEnabled ? 0.1f : 0.2f;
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
            options=Load<SupportConfig>(plugin,"support.yml");
            if (!options.Valid())
            {
                Logger.Warn("[Blackout] Invalid support.yml. Facility Support disabled.");
                options=new SupportConfig();
            }
            items = new BlackoutItems(config);
            balance = new BlackoutBalance(config, items);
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
            nextFastHud = nextRefresh = 0;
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
            PlayerEvents.ChangedRole += ChangedRole;
            PlayerEvents.Left += Left;
            Round.IsLocked = true;
            Decontamination.Status = Status.Disabled;
            if (Warhead.IsDetonationInProgress) Warhead.Stop(null);
            Warhead.IsLocked = true;
            stations.UnionWith(Generator.List);
            elevators.Start(state, config);
            items.Start(players);
            balance.Start();
            if (options.FacilitySupportEnabled)
            {
                if (SupportController.Available())
                {
                    support=new SupportController(options,items,lights,state,deadline,p=>{
                        balance.Remove(p);
                        balance.Refresh(state,participants);
                    });
                    try { support.Start(); }
                    catch(Exception e)
                    {
                        Logger.Warn("[Blackout] Facility Support startup failed: "+e.Message);
                        Restore(support.Stop);
                        support=null;
                    }
                }
                else Logger.Warn("[Blackout] Facility Support disabled due to SSS ID conflict.");
            }
            BatterySpawns.Place(config.BatteryCounts(state.Total));
            Power();
        }

        internal override void Stop()
        {
            if (!active) return;
            active = false;
            if (support!=null) Restore(support.Stop);
            support=null;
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
            PlayerEvents.ChangedRole -= ChangedRole;
            PlayerEvents.Left -= Left;
            elevators.Stop();
            Restore(balance.Stop);
            Restore(items.Stop);
            stations.Clear();
            completed.Clear();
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
        void Role(PlayerChangingRoleEventArgs ev)
        {
            if (support?.Authorized(ev.Player,ev.NewRole)==true && ev.ChangeReason==RoleChangeReason.RemoteAdmin) return;
            if (ev.ChangeReason == RoleChangeReason.Escaped && !CanLeave(ev.Player))
            {
                ev.IsAllowed = false;
                return;
            }
            if (ev.NewRole is RoleTypeId.Spectator or RoleTypeId.None or RoleTypeId.Overwatch) return;
            ev.NewRole = RoleTypeId.Spectator;
        }

        void Powered(GeneratorActivatedEventArgs ev)
        {
            var g = ev.Generator;
            if (finishing || !stations.Contains(g) || !g.Engaged || !completed.Add(g)) return;
            state.Power(completed.Count);
            if (state.CanEscape)
            {
                elevators.Stop();
                if (config.LockSurfaceElevators && config.ShowElevatorMessages)
                    foreach (var pair in participants)
                        if (!pair.Key.IsDestroyed && CanLeave(pair.Key))
                            pair.Key.SendBroadcast("POWER RESTORED\nSurface elevators are now operational.\nEscape the facility!", 5);
            }
            Power();
        }
        void Power()
        {
            lights.Apply(state);
            balance.Refresh(state, participants);
        }
        void ChangedRole(PlayerChangedRoleEventArgs ev)
        {
            support?.Changed(ev.Player);
            if (!participants.ContainsKey(ev.Player)) return;
            balance.Refresh(state, participants);
        }
        bool InTime => !finishing && Time.realtimeSinceStartup < deadline;
        bool CanLeave(Player p) => InTime && state.CanEscape && p.Role == RoleTypeId.ClassD &&
            p.IsAlive && participants.TryGetValue(p, out var id) && state.AlivePlayer(id);

        void Escaping(PlayerEscapingEventArgs ev)
        {
            if (!ev.IsAllowed || !CanLeave(ev.Player))
                ev.IsAllowed = false;
            else ev.NewRole = RoleTypeId.Spectator;
        }
        void Escaped(PlayerEscapedEventArgs ev)
        {
            if (!InTime || !participants.TryGetValue(ev.Player, out var id) || !state.Escape(id)) return;
            balance.Refresh(state, participants);
            if (ev.Player.Role != RoleTypeId.Spectator) ev.Player.SetRole(RoleTypeId.Spectator);
            ev.Player.SendBroadcast("You escaped. Victory!", 4);
        }
        void Death(PlayerDeathEventArgs ev)
        {
            if (!participants.TryGetValue(ev.Player, out var id)) return;
            support?.Death(ev.Player,ev.OldRole);
            state.Lose(id);
            balance.Remove(ev.Player, true);
            balance.Refresh(state, participants);
        }
        void Left(PlayerLeftEventArgs ev)
        {
            elevators.Left(ev.Player);
            support?.Left(ev.Player);
            if (!participants.TryGetValue(ev.Player, out var id)) return;
            participants.Remove(ev.Player);
            state.Lose(id);
            balance.Remove(ev.Player);
            balance.Refresh(state, participants);
            if (hunters.Contains(id)) Logger.Info("[Blackout] SCP-939 left. Evacuation remains available after power restoration.");
        }

        internal override void Tick()
        {
            if (!active || finishing) return;
            float now = Time.realtimeSinceStartup;
            if (state.Finished(deadline - now) && support?.LastChance!=true) { Finish(); return; }
            support?.Tick();
            items.Tick(Time.realtimeSinceStartupAsDouble,
                participants.Keys.Where(p => !p.IsDestroyed && p.IsReady && p.IsAlive && (p.Role == RoleTypeId.ClassD && state.AlivePlayer(participants[p]) || support?.Physical(p)==true)));
            bool refresh = now >= nextRefresh;
            if (refresh)
            {
                nextRefresh = now + 1;
                elevators.Refresh();
                // Recontainment can force Engaged without completing ServerUpdate.
                // Clear only unconfirmed flags so the native lever remains usable.
                foreach (var station in stations)
                    if (!completed.Contains(station) && station.Engaged) station.Engaged = false;
                Power();
                foreach (var pair in participants)
                    if (pair.Key.IsDestroyed || pair.Key.Role != RoleTypeId.ClassD) state.Lose(pair.Value);
                if (state.Finished(deadline - now) && support?.LastChance!=true) { Finish(); return; }
            }
            if (!refresh && (!items.Stunner.HasUpdates || now < nextFastHud)) return;
            nextFastHud = now + .2f;
            if (!config.ShowHud && support==null) return;
            int seconds = (int)Math.Ceiling(deadline - now);
            foreach (var p in Player.ReadyList)
            {
                if (!p.IsPlayer || p.IsDestroyed || (!refresh && !items.Stunner.NeedsUpdate(p))) continue;
                int? charge = p.Role == RoleTypeId.ClassD || support?.Physical(p)==true ? items.Charge(p) : null;
                string extra = items.Stunner.Hud(p, Time.realtimeSinceStartupAsDouble);
                var hud=BlackoutHud.Render(config,state,seconds,charge,extra,balance.Badge(p));
                if (support?.Render(p,hud)!=true && hud.Length!=0) p.SendHint(hud,1.35f);
            }
        }

        void Finish()
        {
            finishing = true;
            var winners=participants.Values.Where(id=>support?.Served(id)==true).ToHashSet();
            if (support!=null) Restore(support.Stop);
            support=null;
            elevators.Stop();
            Restore(balance.Stop);
            Restore(items.Stunner.Stop);
            Round.IsLocked = false;
            Round.End(true);
            Logger.Info($"[Blackout] End. Escaped: {state.Escaped}/{state.Total}. SCP victory: {state.ScpWins}");
            foreach (var pair in participants)
            {
                if (pair.Key.IsDestroyed) continue;
                var result = winners.Contains(pair.Value) ? (state.ScpWins ? "Facility Support defeat" : "Facility Support victory")
                    : hunters.Contains(pair.Value) ? (state.ScpWins ? "SCP victory" : "SCP defeat")
                    : state.Won(pair.Value) ? "You escaped. Victory!" : "You did not escape. Defeat.";
                pair.Key.SendBroadcast(result, 6);
            }
        }
    }
}
