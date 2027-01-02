using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using LabApi.Events.Handlers;
using LabApi.Features;
using LabApi.Loader.Features.Plugins;
using LabApi.Features.Wrappers;
using PlayerRoles;
using UnityEngine.SceneManagement;
using RoundStart = GameCore.RoundStart;
using Mirror;
using CommandSystem;
using PlayerSender=global::RemoteAdmin.PlayerCommandSender;
using Logger=LabApi.Features.Console.Logger;
using R=PlayerRoles.RoleTypeId;

using WWQ.Modes;
using WWQ.Modes.Classic;
using WWQ.Modes.ZombieApocalypse;
using WWQ.Modes.Blackout;
using WWQ.Modes.Upgrader;

namespace WWQ
{
    public sealed class Manual : Plugin<LobbyUi>
    {
        public override string Name=>"ManualSpawn";
        public override string Description=>"Manual lobby, role assignments and game modes";
        public override string Author=>"WWQ";
        public override Version Version=>new Version(0,5,0,1);
        public override Version RequiredApiVersion=>new Version(LabApiProperties.CompiledVersion);
        internal static Manual Current;
        internal static string Owner { get; private set; }
        static void LoadOwner() {
            Owner=null;
            var file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".config","SCP Secret Laboratory","LabAPI","configs","7777","ManualSpawn","owner.txt");
            if(File.Exists(file)) {
                string id=File.ReadAllText(file).Trim();
                if(id.Length==17 && id.All(c=>c>='0' && c<='9')) Owner=id+"@steam";
            }
        }
        RoundCycle cycle = new RoundCycle();
        float nextTick;
        int lastPanel, lastReady = -1;
        bool ownsLock;
        readonly LobbyController lobby = new LobbyController();
        HashSet<string> OptedOut(IEnumerable<Player> players) => mode.StrictRoster || Config.RespectScpOptOut
            ? new HashSet<string>(players.Where(lobby.OptedOut).Select(p => p.UserId))
            : new HashSet<string>();
        ModeRegistry modes;
        GameMode mode => modes.Selected;
        GameMode running;
        Plan plan => mode.Plan;
        internal float Interval => running?.Interval ?? 1f;
        readonly Random rng=new Random();
        readonly Dictionary<Player,bool> protectedPlayers=new Dictionary<Player,bool>();
        Dictionary<string,string> prepared;
        bool waiting => cycle.Waiting || cycle.Starting;
        bool armed => cycle.Starting;
        DateTime expires;
        static Player[] Online()=>Player.List.Where(p=>!p.IsDestroyed && p.IsReady && !string.IsNullOrWhiteSpace(p.UserId) &&
            (p.UserId.EndsWith("@steam")||p.UserId.EndsWith("@discord")||p.UserId.EndsWith("@northwood"))).ToArray();
        static readonly Dictionary<string,R> Types=new Dictionary<string,R>{
            {"zombie",R.Scp0492},{"049",R.Scp049},{"096",R.Scp096},{"106",R.Scp106},{"173",R.Scp173},{"939",R.Scp939},
            {"guard",R.FacilityGuard},{"scientist",R.Scientist},{"chaos",R.ChaosRifleman},{"d",R.ClassD}};
        public override void Enable() {
            if (Current != null) return;
            LoadOwner();
            if(Owner==null) {
                Logger.Error("[ManualSpawn] Missing or invalid owner.txt. Lobby controls disabled.");
                return;
            }
            Bind(new ModeRegistry(new ClassicMode(this), new BlackoutMode(this), new ZombieMode(this), new UpgraderMode(this)));
        }

        internal void Bind(ModeRegistry registry)
        {
            if (Current != null) return;
            modes = registry;
            Current=this;
            cycle.Changed += Transition;
            SceneManager.sceneLoaded += Loaded;
            AttachUpdate();
            ServerEvents.RoundEnded += Ended;
            ServerEvents.RoundRestarted += Restarted;
            ServerEvents.WaitingForPlayers+=Wait;
            PlayerEvents.ChangingRole += StartingRole;
            ServerEvents.RoundStarting+=Starting;
            ServerEvents.RoundStarted+=Started;
            Logger.Info("[ManualSpawn] Enabled. " + Adapter.Diagnostic());
        }

        void AttachUpdate()
        {
            StaticUnityMethods.OnUpdate -= Update;
            StaticUnityMethods.OnUpdate += Update;
            nextTick = 0;
        }

        void Update()
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now < nextTick || Current != this) return;
            nextTick = now + Interval;
            try { Tick(); }
            catch (Exception e)
            {
                Logger.Error($"[ManualSpawn] {cycle.Phase} update failed: {e}");
                nextTick = now + 1;
                if (running != null) Recover();
            }
        }

        void Transition(RoundPhase from, RoundPhase to, string reason) =>
            Logger.Info($"[ManualSpawn] {from} -> {to} ({reason}), scene={cycle.Scene}, mode={mode.Name}");

        void Loaded(Scene scene, LoadSceneMode loadMode)
        {
            if (loadMode != LoadSceneMode.Single) return;
            Logger.Info($"[ManualSpawn] Scene loaded: {scene.name} ({scene.handle})");
            AttachUpdate();
            if (cycle.Load(scene.handle)) Cleanup();
        }

        public override void Disable() {
            if (Current != this) return;
            StaticUnityMethods.OnUpdate -= Update;
            SceneManager.sceneLoaded -= Loaded;
            cycle.Changed -= Transition;
            ServerEvents.WaitingForPlayers-=Wait;
            PlayerEvents.ChangingRole -= StartingRole;
            ServerEvents.RoundStarting-=Starting;
            ServerEvents.RoundStarted-=Started;
            ServerEvents.RoundEnded -= Ended;
            ServerEvents.RoundRestarted -= Restarted;
            Current=null;
            Cleanup();
            cycle = new RoundCycle();
        }

        void Ended(LabApi.Events.Arguments.ServerEvents.RoundEndedEventArgs ev)
        {
            if (cycle.End()) { try { running?.Ended(); } finally { Cleanup(); } }
        }

        void Restarted()
        {
            if (cycle.Restart()) Cleanup();
        }

        void Cleanup()
        {
            prepared = null;
            expires = default;
            lastPanel = 0;
            lastReady = -1;
            try { StopMode(); }
            catch (Exception e) { Logger.Error("[ManualSpawn] Mode cleanup failed: " + e); }
            try { lobby.End(); }
            catch (Exception e) { Logger.Error("[ManualSpawn] Lobby cleanup failed: " + e); }
            ClearProtection();
            ReleaseLock();
        }

        void ReleaseLock()
        {
            if (ownsLock) Round.IsLobbyLocked = false;
            ownsLock = false;
        }

        void EnsureLock()
        {
            if (!Round.IsLobbyLocked)
            {
                Round.IsLobbyLocked = true;
                Logger.Info($"[ManualSpawn] Lobby lock {(ownsLock ? "restored" : "set")}, scene={cycle.Scene}");
            }
            ownsLock = true;
        }

        void StopMode()
        {
            var previous = running;
            running = null;
            previous?.Stop();
        }
        internal void Recover()
        {
            if (running != null)
            {
                StopMode();
                Round.End(true);
            }
            else lobby.Pause();
        }
        void Wait()
        {
            AttachUpdate();
            if (cycle.Load(SceneManager.GetActiveScene().handle)) Cleanup();
            if (cycle.Announce()) BeginLobby();
            else if (cycle.Waiting) EnsureLock();
        }

        void BeginLobby()
        {
            EnsureLock();
            modes.NewLobby();
            lobby.Begin(Config);
        }

        // Native roles can receive their kits before RoundStarted applies the manual roster.
        void StartingRole(LabApi.Events.Arguments.PlayerEvents.PlayerChangingRoleEventArgs ev)
        {
            if (armed && !mode.UseNativeLoadout && ev.ChangeReason == RoleChangeReason.RoundStart)
                ev.SpawnFlags &= ~RoleSpawnFlags.AssignInventory;
        }

        void Starting(LabApi.Events.Arguments.ServerEvents.RoundStartingEventArgs ev)
        {
            Logger.Info($"[ManualSpawn] RoundStarting phase={cycle.Phase}, requested={armed}, lock={Round.IsLobbyLocked}");
            if (cycle.Waiting && !Round.IsLobbyLocked)
            {
                ev.IsAllowed = false;
                EnsureLock();
                return;
            }
            if (prepared != null && mode.StrictRoster && !ValidRoster(PreparedPlayers(), prepared))
            {
                ev.IsAllowed = false;
                cycle.Cancel();
                prepared = null;
                EnsureLock();
                Logger.Warn("[ManualSpawn] Start cancelled. Check the roster and SCP opt-outs.");
                return;
            }
            lobby.Pause();
        }

        Player[] PreparedPlayers() => Online().Where(p => prepared.ContainsKey(p.UserId)).ToArray();

        bool ValidRoster(Player[] players, Dictionary<string,string> roles)
        {
            if (players.Length != roles.Count) return false;
            var optedOut = OptedOut(players);
            return players.All(p => !Plan.IsScp(roles[p.UserId]) ||
                plan.MayAssignScp(p.UserId, roles[p.UserId], optedOut));
        }

        void ClearProtection(){
            foreach(var pair in protectedPlayers) {
                try {if (!pair.Key.IsDestroyed) pair.Key.IsGodModeEnabled = pair.Value;}
                catch(Exception e){Logger.Warn("[ManualSpawn] "+e.Message);}
            }
            protectedPlayers.Clear();
        }
        internal void Tick()
        {
            if (!NetworkServer.active || NetworkServer.isLoadingScene) return;
            if (cycle.Load(SceneManager.GetActiveScene().handle)) Cleanup();
            if (running != null) { running.Tick(); return; }
            if (cycle.Waiting) EnsureLock();
            if (!waiting && cycle.Phase != RoundPhase.Loading) return;
            var panel = RoundStart.singleton;
            bool ready = panel != null && panel.netIdentity != null && panel.netIdentity.netId != 0 &&
                NetworkServer.spawned.TryGetValue(panel.netIdentity.netId, out var live) && live == panel.netIdentity &&
                ReferenceHub.TryGetHostHub(out var host) && host != null;
            bool started = Round.IsRoundStarted || (panel != null && panel.NetworkTimer == -1);
            if (cycle.Discover(ready, started)) BeginLobby();
            if (!waiting || started) return;
            if (armed)
            {
                if (DateTime.UtcNow < expires) return;
                cycle.Cancel();
                prepared = null;
                EnsureLock();
            }
            int instance = ready ? panel.GetInstanceID() : 0;
            if (ready && lastPanel != instance)
            {
                if (lastPanel != 0) lobby.Begin(Config);
                lastPanel = instance;
                Logger.Info($"[ManualSpawn] Mirror StartRound ready, instance={instance}, netId={panel.netIdentity.netId}");
            }
            var people = Online();
            foreach (var gone in protectedPlayers.Keys.Where(p => p.IsDestroyed).ToArray()) protectedPlayers.Remove(gone);
            foreach (var p in people)
            {
                try
                {
                    if (p.Role != R.Tutorial) p.SetRole(R.Tutorial, RoleChangeReason.RemoteAdmin, RoleSpawnFlags.All);
                    if (!protectedPlayers.ContainsKey(p)) protectedPlayers.Add(p, p.IsGodModeEnabled);
                    if (!p.IsGodModeEnabled) p.IsGodModeEnabled = true;
                }
                catch (Exception e) { Logger.Warn("[ManualSpawn] Tutorial setup will retry: " + e.Message); }
            }
            if (ready) lobby.Tick(people, mode.Name);
            if (lastReady != people.Length)
            {
                lastReady = people.Length;
                Logger.Info($"[ManualSpawn] Lobby ready={lastReady}, protected={protectedPlayers.Count}, locked={Round.IsLobbyLocked}");
            }
        }
        void Started(){
            if (!cycle.Started()) return;
            lobby.Pause();
            try {
                ClearProtection();
                ReleaseLock();
                ApplyRoles();
            }
            catch(Exception e){
                Logger.Error("[ManualSpawn] Mode startup failed: " + e);
                Recover();
            }
            finally { lobby.End(); }
        }
        void ApplyRoles(){
            if(prepared==null){Logger.Warn("[ManualSpawn] Round started outside ms start. Native roles retained.");return;}
            var roster = PreparedPlayers();
            var roles = prepared;
            prepared = null;
            if (mode.StrictRoster) running = mode;
            mode.BeforeRoles();
            if (!ValidRoster(roster, roles))
            {
                if (mode.StrictRoster) throw new InvalidOperationException("Roster changed after start validation.");
                Logger.Warn("[ManualSpawn] Roster or SCP opt-out changed. Native roles retained.");
                return;
            }
            var changed=roster.Where(p=>p.Role!=Types[roles[p.UserId]]).ToArray();
            foreach(var p in changed.Where(p=>p.Team==PlayerRoles.Team.SCPs))
                p.SetRole(R.Spectator,RoleChangeReason.RemoteAdmin,RoleSpawnFlags.All);
            foreach(var p in changed){
                try{p.SetRole(Types[roles[p.UserId]],RoleChangeReason.RemoteAdmin,RoleSpawnFlags.All);}
                catch(Exception e){Logger.Error("[ManualSpawn] Role change failed: "+e);}
            }
            if(mode.StrictRoster)
            {
                if (roster.Any(p => p.Role != Types[roles[p.UserId]])) throw new InvalidOperationException("Role assignment failed.");
                foreach(var p in Online().Where(p=>!roles.ContainsKey(p.UserId) && p.IsAlive))
                    p.SetRole(R.Spectator,RoleChangeReason.RemoteAdmin,RoleSpawnFlags.All);
            }
            running=mode;
            running.Start(roster);
            Logger.Info($"[ManualSpawn] Applied roster for {roster.Length} players. Mismatches: {roster.Count(p=>p.Role!=Types[roles[p.UserId]])}");
        }
        const string Help="ms mode list|info|classic|blackout|zombie|upgrader | ms set SCP guards scientists chaos | ms scp 096 173 | ms assign ID role [confirm] | ms unassign ID | ms info | ms clear | ms reset | ms start. Roles: 049 096 106 173 939 zombie guard scientist chaos d";
        internal string Run(string[] a) {
            if(a.Length==0||a[0]=="help")return Help;
            if(a[0].Equals("mode",StringComparison.OrdinalIgnoreCase)) return modes.Command(a, waiting && !armed);
            if(!waiting)return "Дочекайся лобі.";
            if(armed)return "Старт уже запитано. Якщо раунд не почався, введи forcestart у RA протягом 15 секунд.";
            var players=Online();
            var optedOut=OptedOut(players);
            var ids=players.Select(p=>p.UserId).ToArray();
            switch(a[0].ToLowerInvariant()){
                case "set":
                    if(!mode.CustomTeams) return mode.Info;
                    if(a.Length!=5)return "ms set SCP guards scientists chaos";
                    var c=a.Skip(1).Select(int.Parse).ToArray();
                    if(c.Any(n=>n<0||n>255)||c[0]>Plan.Scps.Length) return "Перевір числа. Максимум 5 SCP.";
                    plan.Counts=c;break;
                case "scp":
                    if(!mode.CustomTeams) return mode.Info;
                    var selection=a.Skip(1).Select(Plan.Normalize).ToArray();
                    if(selection.Any(s=>!Plan.Scps.Contains(s)) || selection.Distinct().Count()!=selection.Length ||
                       selection.Length>plan.Counts[0])return "Перевір кількість і номери SCP: 049 096 106 173 939.";
                    plan.Selected=selection;break;
                case "assign":case "unassign":
                    bool add=a[0].ToLowerInvariant()=="assign";
                    bool confirm=add && a.Length==4 && a[3].Equals("confirm",StringComparison.OrdinalIgnoreCase);
                    if(!confirm && a.Length!=(add?3:2))return Help;
                    var target=players.FirstOrDefault(p=>p.PlayerId.ToString()==a[1]);
                    if(target==null)return "ID відсутній. ms clear скине всі призначення.";
                    if(add){
                        var role=Plan.Normalize(a[2]);if(!Plan.Allowed(role) && role!="zombie")return Help;
                        if(!mode.Allows(role))return mode.Info;
                        if(!mode.StrictRoster && !Config.RequireScpOverrideConfirmation) confirm=true;
                        if(!confirm && Plan.IsScp(role) && optedOut.Contains(target.UserId))
                            return $"Гравець відмовився від SCP. Для підтвердження введи ms assign {target.PlayerId} {role} confirm";
                        plan.Assign(target.UserId,role,optedOut.Contains(target.UserId),confirm);
                    }else plan.Unassign(target.UserId);
                    break;
                case "clear":plan.Clear();break;
                case "reset":mode.Reset();break;
                case "info":break;
                case "start":
                    mode.ValidateStart();
                    prepared=mode.Prepare(ids,rng,optedOut);cycle.Request();expires=DateTime.UtcNow.AddSeconds(15);
                    lobby.Pause();
                    ClearProtection();
                    ReleaseLock();
                    if(!Adapter.Start()) return "Склад готовий. Введи forcestart у RA протягом 15 секунд.";
                    return "Старт запитано. Якщо гра не почалася, введи forcestart у RA протягом 15 секунд.";
                default:return Help;
            }
            string status="Готово";
            try{mode.ValidateStart();mode.Prepare(ids,new Random(1),optedOut);}catch(ArgumentException ex){status=ex.Message;}
            if(!mode.CustomTeams)
                return $"{mode.Name} | Онлайн {players.Length}/{Server.MaxPlayers} | {mode.Info}\n"+
                    string.Join(", ",players.Where(p=>plan.Pins.ContainsKey(p.UserId)).Select(p=>p.PlayerId+"="+plan.Pins[p.UserId]))+"\n"+status;
            var counts=plan.Counts;
            return $"Онлайн {players.Length}/{Server.MaxPlayers} | SCP {counts[0]}, охорона {counts[1]}, вчені {counts[2]}, Хаос {counts[3]}, D {players.Length-counts.Sum()}\n"+
                "SCP: "+(plan.Selected.Length==0?"random":string.Join(", ",plan.Selected))+" | "+
                string.Join(", ",players.Where(p=>plan.Pins.ContainsKey(p.UserId)).Select(p=>p.PlayerId+"="+plan.Pins[p.UserId]+(optedOut.Contains(p.UserId)?" (відмова SCP)":"")))+"\n"+status;
        }
    }
    [CommandHandler(typeof(RemoteAdminCommandHandler))]
    public sealed class ManualCommand : ICommand {
        public string Command=>"ms";
        public string[] Aliases=>new[]{"manualspawn"};
        public string Description=>"WWQ lobby controls";
        public bool Execute(ArraySegment<string> arguments,ICommandSender sender,out string response){
            if(Manual.Owner==null || !(sender is PlayerSender caller) || caller.SenderId!=Manual.Owner){response="Тільки для власника WWQ.";return false;}
            try {response=Manual.Current?.Run(arguments.ToArray())??"Disabled";return true;}
            catch(Exception e){response=e.GetBaseException().Message;return false;}
        }
    }
}
