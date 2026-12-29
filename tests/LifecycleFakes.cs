// Host boundaries for exercising the real Manual, LobbyController and ModeRegistry offline.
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
    public static bool TryGetHostHub(out ReferenceHub hub) { hub = new(); return true; }
}
namespace UnityEngine
{
    static class Time { public static double realtimeSinceStartupAsDouble; public static float realtimeSinceStartup; }
    enum KeyCode { None, O, L }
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
        public static bool TryLoadConfig<T>(WWQ.Manual plugin,string file,out T config) where T:new()
        { config = new(); return true; }
    }
}
namespace PlayerRoles
{
    enum RoleTypeId { Tutorial, Spectator, ClassD, Scp049, Scp096, Scp106, Scp173, Scp939, FacilityGuard, Scientist, ChaosRifleman }
    enum RoleChangeReason { RoundStart, RemoteAdmin }
    enum RoleSpawnFlags { All=3, AssignInventory=1 }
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
        public static bool IsLobbyLocked, IsRoundStarted;
        public static void End(bool force) => throw new Exception("Unexpected forced end");
    }
    static class Server { public static int MaxPlayers => 25; public static string ServerListName => "Server"; }
    class Player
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
        public void SetRole(RoleTypeId role, RoleChangeReason reason, RoleSpawnFlags flags) => Role=role;
        public void SendHint(string text, params object[] args) => Hint=text;
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    class PlayerChangingRoleEventArgs { public RoleChangeReason ChangeReason {get;set;} public RoleSpawnFlags SpawnFlags {get;set;} }
    class PlayerLeftEventArgs { public Player Player {get;set;} }
    class PlayerReceivingVoiceMessageEventArgs { public Player Player, Sender; public bool IsAllowed=true; }
}
namespace LabApi.Events.Arguments.ServerEvents
{
    class RoundStartingEventArgs { public bool IsAllowed=true; }
    class RoundEndedEventArgs {}
}
namespace LabApi.Events.Handlers
{
    static class ServerEvents
    {
        public static Action WaitingForPlayers, RoundStarted, RoundRestarted;
        public static Action<RoundStartingEventArgs> RoundStarting;
        public static Action<RoundEndedEventArgs> RoundEnded;
    }
    static class PlayerEvents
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
namespace WWQ.Modes.Blackout
{
    class BlackoutMode : GameMode
    {
        public int Starts, Stops;
        public BlackoutMode(Manual plugin) {}
        internal override string Name => "Blackout";
        internal override string Info => Name;
        internal override bool StrictRoster => true;
        internal override Dictionary<string,string> Prepare(string[] users,Random rng,ISet<string> optedOut) =>
            BlackoutRoster.Make(Plan,users,rng,optedOut,1);
        internal override void Start(Player[] players) => Starts++;
        internal override void Stop() => Stops++;
    }
}
