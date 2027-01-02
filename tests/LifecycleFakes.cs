// Host boundaries for exercising the real Manual, LobbyController and ModeRegistry offline.
using LabApi.Events.Handlers;
// No Unity scene, network packets or native game process are created here.
using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using PlayerRoles;
using Mirror;

internal static class StaticUnityMethods
{
    public static Action OnUpdate;
    public static void Step() { UnityEngine.Time.realtimeSinceStartup += 2; OnUpdate?.Invoke(); }
}
internal class ReferenceHub
{
    public Player Player;
    public Mirror.Coordinator interCoordinator = new();
    public UnityEngine.Transform transform => new();
    public static bool TryGetHostHub(out ReferenceHub hub) { hub = new(); return true; }
}
namespace UnityEngine
{
    static class Time { public static double realtimeSinceStartupAsDouble; public static float realtimeSinceStartup; }
    enum KeyCode { None, O, L, J, K, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5 }
}
namespace UnityEngine.SceneManagement
{
    enum LoadSceneMode { Single }
    record struct Scene(int handle, string name);
    static class SceneManager
    {
        public static Action<Scene,LoadSceneMode> sceneLoaded;
        static int handle;
        public static Scene GetActiveScene() => new(handle, "Facility");
        public static void Reload() { handle++; sceneLoaded?.Invoke(GetActiveScene(), LoadSceneMode.Single); }
    }
}
namespace CommandSystem
{
    class CommandHandlerAttribute : Attribute { public CommandHandlerAttribute(Type t) {} }
    class RemoteAdminCommandHandler {}
    public interface ICommand {}
    public interface ICommandSender { string SenderId { get; } }
}
namespace RemoteAdmin { class PlayerCommandSender : CommandSystem.ICommandSender { public string SenderId => ""; } }
namespace LabApi.Features
{
    static class LabApiProperties { public const string CompiledVersion = "1.1.7"; }
}
namespace LabApi.Features.Console
{
    static class Logger
    {
        public static void Info(string s) {}
        public static void Warn(string s) {}
        public static void Error(string s) => throw new Exception(s);
    }
}
namespace LabApi.Loader.Features.Plugins
{
    public abstract class Plugin<T> where T:new()
    {
        public T Config { get; } = new();
        public abstract string Name { get; }
        public abstract string Description { get; }
        public abstract string Author { get; }
        public abstract Version Version { get; }
        public abstract Version RequiredApiVersion { get; }
        public abstract void Enable();
        public abstract void Disable();
    }
}
namespace LabApi.Loader
{
    static class ConfigurationLoader
    {
        public static WWQ.Modes.ZombieApocalypse.ZombieConfig ZombieOverride;
        public static WWQ.Modes.Blackout.BlackoutConfig BlackoutOverride;
        public static WWQ.Modes.Blackout.Support.SupportConfig SupportOverride = null;
        public static WWQ.Modes.Upgrader.UpgraderConfig UpgraderOverride;
        public static WWQ.Modes.Upgrader.ItemCatalogConfig ItemCatalogOverride;
        public static WWQ.Modes.Upgrader.CustomCatalogConfig CustomCatalogOverride;
        public static bool TryLoadConfig<T>(WWQ.Manual plugin,string file,out T config) where T:new()
        { config = ZombieOverride is T custom ? custom : BlackoutOverride is T dark ? dark : SupportOverride is T support ? support : UpgraderOverride is T upgrader ? upgrader : ItemCatalogOverride is T items ? items : CustomCatalogOverride is T customItems ? customItems : new T(); return true; }
    }
}
namespace PlayerRoles
{
    enum RoleTypeId { Tutorial, Spectator, ClassD, Scp049, Scp096, Scp106, Scp173, Scp939, Scp0492, None, Overwatch, FacilityGuard, Scientist, Scp079, ChaosRifleman }
    enum RoleChangeReason { RoundStart, RemoteAdmin, Escaped }
    enum RoleSpawnFlags { None=0, All=3, AssignInventory=1 }
    enum Team { Other, SCPs }
}
namespace PlayerRoles.RoleAssign
{
    static class ScpPlayerPicker { public static bool IsOptedOutOfScp(ReferenceHub hub) => false; }
}
namespace LabApi.Features.Wrappers
{
    static class Round
    {
        public static bool IsLobbyLocked, IsRoundStarted, IsLocked;
        public static int Ends;
        public static void End(bool force) => Ends++;
    }
    static class Server { public static bool FriendlyFire; public static int MaxPlayers => 25; public static string ServerListName => "Server"; }
    partial class Player
    {
        public static readonly List<Player> List = new();
        public static IEnumerable<Player> ReadyList => List.Where(p=>p.IsReady);
        public bool IsReady {get;set;} = true;
        public bool IsDestroyed {get;set;}
        public bool IsPlayer => true;
        public Item CurrentItem;
        public bool IsAlive => Role != RoleTypeId.Spectator;
        public bool IsGodModeEnabled {get;set;}
        public RoleTypeId Role {get;set;} = RoleTypeId.Spectator;
        public Team Team => Role.ToString().StartsWith("Scp") ? Team.SCPs : Team.Other;
        public int PlayerId => Connection.connectionId;
        public string UserId => PlayerId+"@steam";
        public readonly ReferenceHub ReferenceHub;
        public readonly NetworkConnectionToClient Connection;
        public NetworkConnectionToClient ConnectionToClient => Connection;
        public string Hint {get;private set;}
        public Player(int id)
        {
            List.Add(this);
            ReferenceHub = new() { Player=this };
            Connection = NetworkServer.connections[id] = new() { connectionId=id };
            GameCore.RoundStart.singleton.netIdentity.AddObserver(Connection);
        }
        public static Player Get(ReferenceHub hub) => hub.Player;
        public bool SimulateRoles, RefuseSwitch;
        public void SetRole(RoleTypeId role, RoleChangeReason reason=RoleChangeReason.RemoteAdmin, RoleSpawnFlags flags=RoleSpawnFlags.All)
        {
            if (!SimulateRoles) { Role=role; return; }
            var ev=new PlayerChangingRoleEventArgs{Player=this,NewRole=role,ChangeReason=reason,SpawnFlags=flags};
            PlayerEvents.ChangingRole?.Invoke(ev);
            if (!ev.IsAllowed || RefuseSwitch) return;
            Role=ev.NewRole;
            RoleBase=Role==RoleTypeId.Scp079 ? new PlayerRoles.PlayableScps.Scp079.Scp079Role() :
                Role==RoleTypeId.Scp939 ? new PlayerRoles.PlayableScps.Scp939.Scp939Role() : new PlayerRoles.FirstPersonControl.FpcStandardRoleBase();
            MaxHealth=100; Health=100;
            PlayerEvents.ChangedRole?.Invoke(new(){Player=this});
        }
        public void SendHint(string text, params object[] args) => Hint=text;
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    class PlayerChangingRoleEventArgs { public bool IsAllowed {get;set;} = true; public Player Player {get;set;} public RoleTypeId NewRole {get;set;} public RoleChangeReason ChangeReason {get;set;} public RoleSpawnFlags SpawnFlags {get;set;} }
    class PlayerLeftEventArgs { public Player Player {get;set;} }
    class PlayerReceivingVoiceMessageEventArgs { public VoiceChat.Packet Message = new(); public Player Player, Sender; public bool IsAllowed=true; }
}
namespace LabApi.Events.Arguments.ServerEvents
{
    class RoundStartingEventArgs { public bool IsAllowed=true; }
    class RoundEndedEventArgs {}
}
namespace LabApi.Events.Handlers
{
    static partial class ServerEvents
    {
        public static Action WaitingForPlayers, RoundStarted, RoundRestarted;
        public static Action<RoundStartingEventArgs> RoundStarting;
        public static Action<RoundEndedEventArgs> RoundEnded;
    }
    static partial class PlayerEvents
    {
        public static Action<PlayerChangingRoleEventArgs> ChangingRole;
        public static Action<PlayerChangedRoleEventArgs> ChangedRole;
        public static Action<PlayerJoinedEventArgs> Joined;
        public static Action<PlayerTogglingFlashlightEventArgs> TogglingFlashlight;
        public static Action<PlayerToggledFlashlightEventArgs> ToggledFlashlight;
        public static Action<PlayerLeftEventArgs> Left;
        public static Action<PlayerReceivingVoiceMessageEventArgs> ReceivingVoiceMessage;
    }
}
namespace Hints
{
    class HintParameter {}
    class SSKeybindHintParameter : HintParameter { public SSKeybindHintParameter(int id) {} }
    static class HintDisplay { public static readonly HashSet<NetworkConnectionToClient> SuppressedReceivers = new(); }
}
namespace UserSettings.ServerSpecific
{
    class ServerSpecificSettingBase(int id) { public int SettingId => id; }
    class SSGroupHeader(int id,string title) : ServerSpecificSettingBase(id) { public string Title => title; }
    class SSTwoButtonsSetting : ServerSpecificSettingBase
    {
        public SSTwoButtonsSetting(int id,string title,string a,string b,bool isServerOnly) : base(id) {}
        public bool SyncIsB {get;set;}
        public void SendValueUpdate(bool value,bool send,Func<ReferenceHub,bool> filter) {}
    }
    class SSKeybindSetting(int id,string title,UnityEngine.KeyCode key) : ServerSpecificSettingBase(id)
    {
        public string Title => title;
        public UnityEngine.KeyCode SuggestedKey => key;
        public bool SyncIsPressed {get;set;}
    }
    class SSSUserStatusReport { public bool TabOpen => true; }
    static class ServerSpecificSettingsSync
    {
        public static ServerSpecificSettingBase[] DefinedSettings;
        public static Func<ReferenceHub,bool> SendOnJoinFilter => null;
        public static Action<ReferenceHub,ServerSpecificSettingBase> ServerOnSettingValueReceived;
        public static Action<ReferenceHub,SSSUserStatusReport> ServerOnStatusReceived;
        public static bool IsTabOpenForUser(ReferenceHub hub) => true;
        public static void SendToPlayer(ReferenceHub hub) {}
    }
}
namespace WWQ
{
    static class Adapter
    {
        public static string Diagnostic() => "";
        public static bool Start()
        {
            var ev = new RoundStartingEventArgs();
            LabApi.Events.Handlers.ServerEvents.RoundStarting(ev);
            return ev.IsAllowed;
        }
    }
}
