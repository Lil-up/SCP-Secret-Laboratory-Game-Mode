using System;
using System.Linq;
using GameCore;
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

    internal static void Run()
    {
        var plugin = new Manual();
        var blackout = new BlackoutMode(plugin);
        var registry = new ModeRegistry(new ClassicMode(plugin), blackout);
        var other = new SSGroupHeader(99, "Other");
        Sync.DefinedSettings = [other];
        plugin.Bind(registry);
        plugin.Bind(registry);
        for (int round=0; round<8; round++)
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
            bool dark = round%2==1;
            if (dark) plugin.Run(["mode","blackout"]);
            ServerEvents.WaitingForPlayers();
            Check(registry.Selected.Name==(dark?"Blackout":"Classic") && !Voice(first,second), "duplicate waiting ignored");
            if (round!=2)
            {
                plugin.Run(["start"]);
                Check(Player.List.All(p=>!p.IsGodModeEnabled && p.Connection.observing.Contains(panel)) &&
                    !Round.IsLobbyLocked && Voice(first,second), "start restores protection, UI and voice");
                Round.IsRoundStarted=true;
                ServerEvents.RoundStarted();
                ServerEvents.RoundStarted();
                Check(Player.List.All(p=>p.Role!=RoleTypeId.Tutorial) && first.Team!=Team.SCPs, "ms start after restart");
                if (round!=5) ServerEvents.RoundEnded(new());
            }
            // rr from the lobby or during a round can skip RoundEnded.
            ServerEvents.RoundRestarted();
            ServerEvents.RoundRestarted();
            Round.IsRoundStarted=false;
            Step();
            Check(!Round.IsLobbyLocked && Sync.DefinedSettings.SequenceEqual(new[]{other}) &&
                PlayerEvents.ReceivingVoiceMessage==null && Sync.ServerOnSettingValueReceived==null,
                "no re-entry before scene replacement");
        }
        Check(blackout.Starts==4 && blackout.Stops==4, "one Blackout cleanup per start");
        plugin.Disable();
        plugin.Disable();
        Check(StaticUnityMethods.OnUpdate==null && SceneManager.sceneLoaded==null &&
            ServerEvents.RoundRestarted==null && ServerEvents.RoundStarted==null &&
            ServerEvents.RoundStarting==null && ServerEvents.RoundEnded==null &&
            ServerEvents.WaitingForPlayers==null && PlayerEvents.ChangingRole==null, "disable cleanup");
        Console.WriteLine("BUG-001 Classic/Blackout/rr/reload/late join regression tests OK");
    }
}
