using System;
using System.Linq;
using GameCore;
using UnityEngine;
using CustomPlayerEffects;
using PlayerRoles.FirstPersonControl;
using LabApi.Events.Handlers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Features.Wrappers;
using Mirror;
using PlayerRoles;
using UnityEngine.SceneManagement;
using UserSettings.ServerSpecific;
using WWQ;
using WWQ.Modes;
using WWQ.Modes.Blackout;
using WWQ.Modes.Classic;
using Sync = UserSettings.ServerSpecific.ServerSpecificSettingsSync;

internal static class LifecycleTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("BUG-001: " + name);
    }

    static void Step() => StaticUnityMethods.Step();
    static bool Voice(Player listener, Player sender)
    {
        var ev = new PlayerReceivingVoiceMessageEventArgs { Player=listener, Sender=sender };
        PlayerEvents.ReceivingVoiceMessage?.Invoke(ev);
        return ev.IsAllowed;
    }

    static void Press(Player player, int id)
    {
        var key = Sync.DefinedSettings.OfType<SSKeybindSetting>().Single(k => k.SettingId == id);
        key.SyncIsPressed = true;
        Sync.ServerOnSettingValueReceived(player.ReferenceHub, key);
        Sync.ServerOnSettingValueReceived(player.ReferenceHub, key);
        key.SyncIsPressed = false;
        Sync.ServerOnSettingValueReceived(player.ReferenceHub, key);
    }

    internal static void Run(bool enableSupport=false)
    {
        var plugin = new Manual();
        LabApi.Loader.ConfigurationLoader.SupportOverride = new WWQ.Modes.Blackout.Support.SupportConfig { FacilitySupportEnabled=enableSupport };
        var blackout = new BlackoutMode(plugin);
        LabApi.Loader.ConfigurationLoader.SupportOverride=null;
        var registry = new ModeRegistry(new ClassicMode(plugin), blackout, new WWQ.Modes.ZombieApocalypse.ZombieMode(plugin), new WWQ.Modes.Upgrader.UpgraderMode(plugin));
        int darkStarts=0;
        var gate = new Elevator(Interactables.Interobjects.ElevatorGroup.GateB);
        Elevator.List.Add(gate);
        var other = new SSGroupHeader(99, "Other");
        Sync.DefinedSettings = [other];
        plugin.Bind(registry);
        plugin.Bind(registry);
        for (int round=0; round<13; round++)
        {
            foreach (var p in Player.List) p.IsDestroyed=true;
            Player.List.Clear();
            NetworkServer.connections.Clear();
            NetworkServer.isLoadingScene=true;
            RoundStart.singleton=null;
            SceneManager.Reload();
            Step();
            Round.IsRoundStarted=false;
            RoundStart.singleton=new();
            var panel=RoundStart.singleton.netIdentity;
            panel.netId=0;
            NetworkServer.isLoadingScene=false;
            if (round!=4) ServerEvents.WaitingForPlayers();
            Step();
            Check(Round.IsLobbyLocked == (round!=4), "lock before Mirror ready");
            panel.netId=7;
            NetworkServer.spawned[7]=panel;
            var first=new Player(1);
            var second=new Player(2);
            Step();
            Check(Round.IsLobbyLocked && registry.Selected.Name=="Classic", "lobby restored");
            Check(Player.List.All(p=>p.Role==RoleTypeId.Tutorial && p.IsGodModeEnabled &&
                p.Hint.Contains("Classic") && !p.Connection.observing.Contains(panel)), "Tutorial, protection and HUD");
            Check(Voice(first,second), "voice reset");
            Check(StaticUnityMethods.OnUpdate.GetInvocationList().Length==1 &&
                ServerEvents.WaitingForPlayers.GetInvocationList().Length==1 &&
                Sync.ServerOnSettingValueReceived.GetInvocationList().Length==1 &&
                PlayerEvents.ReceivingVoiceMessage.GetInvocationList().Length==1, "one subscription per handler");
            if (round==3)
            {
                Sync.DefinedSettings=[other];
                Step();
                Check(Sync.DefinedSettings.Length==6 && Sync.DefinedSettings.Contains(other), "settings reattached");
            }
            Press(first,LobbySettings.OptKey);
            Press(first,LobbySettings.MuteKey);
            Step();
            Check(!Voice(first,second) && Voice(second,first) && first.Hint.Split(" ON").Length==3, "O/L and personal mute");
            Round.IsLobbyLocked=false;
            first.IsGodModeEnabled=false;
            var late=new Player(3) { IsReady=false };
            Step();
            Check(first.IsGodModeEnabled && Round.IsLobbyLocked && late.Hint==null, "lock repair and unready connection");
            late.IsReady=true;
            Step();
            Check(late.IsGodModeEnabled && late.Role==RoleTypeId.Tutorial && late.Hint!=null, "late join");
            bool zombie = round is 0 or 3 or 11 or 12;
            bool dark = round is 5 or 7 or 8 or 9;
            bool upgrader = round is 1 or 6 or 10;
            if (zombie)
            {
                Check(plugin.Run(["mode","list"]).Contains("Zombie Apocalypse"),"mode list");
                plugin.Run(["mode","zombie"]);
                Step();
                Check(first.Hint.Contains("Zombie Apocalypse") && plugin.Run(["mode","info"]).Contains("Zombie Apocalypse"),"zombie lobby");
                Check(plugin.Run(["assign","1","zombie"]).Contains("confirm"),"zombie confirmation required");
                plugin.Run(["assign","1","zombie","confirm"]);
                Check(plugin.Run(["info"]).Contains("1=zombie"),"confirmed zombie");
                plugin.Run(["unassign","1"]);
                plugin.Run(["assign","1","d"]);
                Check(plugin.Run(["info"]).Contains("1=d"),"manual human");
            }
            if (dark) plugin.Run(["mode","blackout"]);
            if (upgrader) plugin.Run(["mode","upgrader"]);
            ServerEvents.WaitingForPlayers();
            Check(registry.Selected.Name==(dark?"Blackout":zombie?"Zombie Apocalypse":upgrader?"Upgrader":"Classic") && !Voice(first,second), "duplicate waiting ignored");
            if (round!=2)
            {
                plugin.Run(["start"]);
                Check(Player.List.All(p=>!p.IsGodModeEnabled && p.Connection.observing.Contains(panel)) &&
                    !Round.IsLobbyLocked && Voice(first,second), "start restores protection, UI and voice");
                Round.IsRoundStarted=true;
                ServerEvents.RoundStarted();
                ServerEvents.RoundStarted();
                Check(Player.List.All(p=>p.Role!=RoleTypeId.Tutorial) && first.Team!=Team.SCPs, "ms start after restart");
                Check(dark || upgrader ? PlayerEvents.DryFiredWeapon?.GetInvocationList().Length == 1 : PlayerEvents.DryFiredWeapon == null, "Stunner isolated to Blackout/Upgrader");
                Check((Scp914Events.ProcessingPlayer!=null)==upgrader && Decontamination.Offset==(upgrader?-600:0),"Upgrader isolated");
                if (dark)
                {
                    darkStarts++;
                    var shooter = Player.List.First(p => p.Items.OfType<FirearmItem>().Any());
                    var gun = shooter.Items.OfType<FirearmItem>().Single();
                    shooter.CurrentItem = gun;
                    var scp = Player.List.Single(p => p.Role == RoleTypeId.Scp939);
                    Physics.Hits = [new(3, new(){ Target = new(){ TargetHub=scp.ReferenceHub } })];
                    PlayerEvents.DryFiredWeapon(new(){ Player=shooter, FirearmItem=gun });
                    Physics.Hits = [];
                    var motor = ((FpcStandardRoleBase)scp.RoleBase).FpcModule.Motor;
                    Generator.List[0].Engaged = true;
                    ServerEvents.GeneratorActivated(new(){Generator=Generator.List[0]});
                    ServerEvents.GeneratorActivated(new(){Generator=Generator.List[0]});
                    Check(motor.Lock.LockMovement && scp.GetEffect<Slowness>().Intensity==5,
                        "generator while frozen keeps movement locked");
                    var victim = Player.List.Single(p=>p.Role==RoleTypeId.ClassD && p!=shooter);
                    PlayerEvents.Death(new(){Player=victim,OldRole=RoleTypeId.ClassD});
                    victim.Role=RoleTypeId.Spectator;
                    victim.SimulateRoles=enableSupport;
                    Check(shooter.GetEffect<MovementBoost>().Intensity==15 && shooter.Result.Contains("LAST SURVIVOR"),
                        "last survivor after death");
                    blackout.Tick();
                    if (enableSupport) Check(victim.Role==RoleTypeId.Scp079, "operator active before restart");
                    Check(scp.GetEffect<Ensnared>().IsEnabled && scp.Hint.Contains("ELECTROCUTED") &&
                        shooter.Hint.Contains("LAST SURVIVOR") && shooter.Hint.Contains("BLACKOUT") && shooter.Hint.Contains("TARGET IMMOBILIZED"),
                        "active stun and combined HUD before end or rr");
                    Check(ServerEvents.GeneratorActivated.GetInvocationList().Length==1 &&
                        Scp914Events.ProcessingPickup!=null && !Server.FriendlyFire, "real Blackout active");
                    if (round==7)
                    {
                        Time.realtimeSinceStartupAsDouble+=15;
                        blackout.Tick();
                        Check(motor.Lock==null && !scp.GetEffect<Ensnared>().IsEnabled &&
                            scp.GetEffect<Slowness>().Intensity==5, "only generator slow survives stun");
                    }
                }
                Check(gate.Doors.All(d => (d.LockReason != 0) == dark) &&
                    (PlayerEvents.InteractingElevator?.GetInvocationList().Length ?? 0)==(dark ? 1 : 0), "surface locks isolated to Blackout");
                Check(zombie || dark && enableSupport ? PlayerEvents.ReceivingVoiceMessage?.GetInvocationList().Length==1 :
                    PlayerEvents.ReceivingVoiceMessage==null, "only Zombie owns round voice after lobby and rr");
                if (zombie)
                    Check(Round.IsLocked && Server.FriendlyFire && PlayerEvents.Hurt.GetInvocationList().Length==1 &&
                        Player.List.Count(p=>p.Role==RoleTypeId.Scp0492)==1, "Zombie started once");
                if (round==12)
                {
                    plugin.Disable();
                    Check(Player.List.All(p => p.Role!=RoleTypeId.Scp0492 || p.Position.y!=60),
                        "disable releases isolated zombies");
                    Check(!Round.IsLocked && !Server.FriendlyFire && PlayerEvents.Hurt==null &&
                        ServerEvents.RoundEnding==null && WarheadEvents.Starting==null,"disable in preparation");
                    break;
                }
                if (round!=5 && round!=0 && round!=6) ServerEvents.RoundEnded(new());
            }
            // rr from the lobby or during a round can skip RoundEnded.
            ServerEvents.RoundRestarted();
            ServerEvents.RoundRestarted();
            if (dark)
                Check(Player.List.All(p => !p.GetEffect<Ensnared>().IsEnabled &&
                    !p.GetEffect<Slowness>().IsEnabled && !p.GetEffect<MovementBoost>().IsEnabled &&
                    !p.Items.OfType<FirearmItem>().Any()),
                    "end and rr release active stun and remove devices");
            Check(gate.Doors.All(d=>d.LockReason==0) && PlayerEvents.InteractingElevator==null && NetworkDiagnostics.InMessageEvent==null, "rr releases both landings");
            Generator.List[0].Engaged=false;
            Round.IsRoundStarted=false;
            Step();
            Check(!Round.IsLocked && !Server.FriendlyFire && PlayerEvents.Hurt==null &&
                ServerEvents.GeneratorActivated==null && ServerEvents.RoundEnding==null &&
                PlayerEvents.DryFiredWeapon==null && Scp939Events.Lunging==null &&
                Scp914Events.ProcessingPickup==null && Scp914Events.ProcessingPlayer==null && Decontamination.Offset==0 && Scp079Events.Recontaining==null && Map.RoomLights[0].LightsEnabled, "mode cleanup including rr");
            Check(!Round.IsLobbyLocked && Sync.DefinedSettings.SequenceEqual(new[]{other}) &&
                PlayerEvents.ReceivingVoiceMessage==null && Sync.ServerOnSettingValueReceived==null,
                "no re-entry before scene replacement");
        }
        Check(darkStarts==4 && Round.Ends==0, "no forced draw during role assignment");
        plugin.Disable();
        plugin.Disable();
        Check(StaticUnityMethods.OnUpdate==null && SceneManager.sceneLoaded==null &&
            ServerEvents.RoundRestarted==null && ServerEvents.RoundStarted==null &&
            ServerEvents.RoundStarting==null && ServerEvents.RoundEnded==null &&
            ServerEvents.WaitingForPlayers==null && PlayerEvents.ChangingRole==null, "disable cleanup");
        Elevator.List.Remove(gate);
        Console.WriteLine("BUG-001 Zombie/Classic/Blackout/rr/reload/late join regression tests OK (Support="+enableSupport+")");
    }
}
