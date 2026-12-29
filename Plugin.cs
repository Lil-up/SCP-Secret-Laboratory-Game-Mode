using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using LabApi.Events.Handlers;
using LabApi.Features;
using LabApi.Loader.Features.Plugins;
using LabApi.Features.Wrappers;
using PlayerRoles;
using CommandSystem;
using PlayerSender=global::RemoteAdmin.PlayerCommandSender;
using Logger=LabApi.Features.Console.Logger;
using R=PlayerRoles.RoleTypeId;

namespace WWQ
{
    public sealed class Clock : UnityEngine.MonoBehaviour
    {
        float next;
        public void Update() {
            float now=UnityEngine.Time.realtimeSinceStartup;
            if(now<next)return;
            next=now+1f;
            try { Manual.Current?.Tick(); }
            catch(Exception e){ Logger.Error("[ManualSpawn] "+e); next=now+8f; }
        }
    }
    public sealed class Manual : Plugin
    {
        public override string Name=>"ManualSpawn";
        public override string Description=>"WWQ lobby and manual round roster";
        public override string Author=>"WWQ";
        public override Version Version=>new Version(0,1,0);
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
        UnityEngine.GameObject clock;
        Plan plan=new Plan();
        readonly Random rng=new Random();
        readonly Dictionary<Player,bool> protectedPlayers=new Dictionary<Player,bool>();
        readonly Dictionary<Player,DateTime> notices=new Dictionary<Player,DateTime>();
        Dictionary<string,string> prepared;
        bool waiting,armed,locked;
        int capacity=25;
        DateTime expires;
        static Player[] Online()=>Player.List.Where(p=>!string.IsNullOrWhiteSpace(p.UserId) &&
            (p.UserId.EndsWith("@steam")||p.UserId.EndsWith("@discord")||p.UserId.EndsWith("@northwood"))).ToArray();
        static readonly Dictionary<string,R> Types=new Dictionary<string,R>{
            {"049",R.Scp049},{"096",R.Scp096},{"106",R.Scp106},{"173",R.Scp173},{"939",R.Scp939},
            {"guard",R.FacilityGuard},{"scientist",R.Scientist},{"chaos",R.ChaosRifleman},{"d",R.ClassD}};
        public override void Enable() {
            LoadOwner();
            if(Owner==null) {
                Logger.Error("[ManualSpawn] Missing or invalid owner.txt. Lobby controls disabled.");
                return;
            }
            Current=this;
            ServerEvents.WaitingForPlayers+=Wait;
            ServerEvents.RoundStarted+=Started;
            clock=new UnityEngine.GameObject("WWQManualSpawn");
            UnityEngine.Object.DontDestroyOnLoad(clock);
            clock.AddComponent<Clock>();
            Logger.Info("[ManualSpawn] Enabled. "+Adapter.Diagnostic());
        }
        public override void Disable() {
            ServerEvents.WaitingForPlayers-=Wait;
            ServerEvents.RoundStarted-=Started;
            Current=null;
            if(clock!=null) UnityEngine.Object.Destroy(clock);
            ClearProtection();
            if(locked)Adapter.Lock(false);
        }
        void Wait() {
            ClearProtection(); notices.Clear();
            prepared=null; waiting=true; armed=false;
            plan.Pins.Clear(); plan.Selected=Array.Empty<string>();
            locked=Adapter.Lock(true);
            if(!locked)Logger.Warn("[ManualSpawn] No automatic lock. Use ll in RA immediately. "+Adapter.Diagnostic());
            else Logger.Info("[ManualSpawn] Lobby locked");
            if(Adapter.God==null)Logger.Warn("[ManualSpawn] God mode API unavailable.");
            var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".config","SCP Secret Laboratory","config","7777","config_gameplay.txt");
            if(File.Exists(path))foreach(var line in File.ReadLines(path)){
                if(line.TrimStart().StartsWith("max_players:") && int.TryParse(line.Split(':')[1].Trim(),out int n) && n>0) capacity=n;
            }
        }
        void ClearProtection(){
            foreach(var pair in protectedPlayers) {
                try {Adapter.God?.SetValue(pair.Key,pair.Value);}
                catch(Exception e){Logger.Warn("[ManualSpawn] "+e.Message);}
            }
            protectedPlayers.Clear();
        }
        internal void Tick(){
            if(!waiting)return;
            if(armed){
                if(DateTime.UtcNow<expires)return;
                armed=false; prepared=null; locked=Adapter.Lock(true);
                Logger.Warn("[ManualSpawn] Start timed out, returned to lobby.");
            }
            var people=Online();
            foreach(var gone in protectedPlayers.Keys.Except(people).ToArray())protectedPlayers.Remove(gone);
            foreach(var gone in notices.Keys.Except(people).ToArray())notices.Remove(gone);
            foreach(var p in people) {
                if(p.Role!=R.Tutorial) p.SetRole(R.Tutorial,RoleChangeReason.RemoteAdmin,RoleSpawnFlags.All);
                var god=Adapter.God;
                if(god!=null && !protectedPlayers.ContainsKey(p)){
                    protectedPlayers[p]=(bool)god.GetValue(p);
                    god.SetValue(p,true);
                }
                if(!notices.TryGetValue(p,out var next) || DateTime.UtcNow>=next){
                    p.SendBroadcast("<size=30><b><color=#F5AB42>WWQ SECRET LAB</color></b></size>\n"+
                      $"<size=24>Очікування початку гри   •   Гравців онлайн: {people.Length}/{capacity}</size>\n"+
                      "<size=20>Очікуємо запуску раунду адміністратором</size>",3);
                    notices[p]=DateTime.UtcNow.AddSeconds(2.8);
                }
            }
        }
        void Started(){
            if(!waiting)return;
            waiting=false;armed=false;
            ClearProtection(); notices.Clear();
            if(locked)Adapter.Lock(false);
            locked=false;
            var roles=prepared;prepared=null;
            if(roles==null){Logger.Warn("[ManualSpawn] Round started outside ms start. Native roles retained.");return;}
            var roster=Online().Where(p=>roles.ContainsKey(p.UserId)).ToArray();
            if(roster.Length!=roles.Count){Logger.Warn("[ManualSpawn] Roster changed. Native roles retained.");return;}
            var changed=roster.Where(p=>p.Role!=Types[roles[p.UserId]]).ToArray();
            foreach(var p in changed.Where(p=>p.Team==PlayerRoles.Team.SCPs))
                p.SetRole(R.Spectator,RoleChangeReason.RemoteAdmin,RoleSpawnFlags.All);
            foreach(var p in changed){
                try{p.SetRole(Types[roles[p.UserId]],RoleChangeReason.RemoteAdmin,RoleSpawnFlags.All);}
                catch(Exception e){Logger.Error("[ManualSpawn] Role change failed: "+e);}
            }
            Logger.Info($"[ManualSpawn] Applied roster for {roster.Length} players. Mismatches: {roster.Count(p=>p.Role!=Types[roles[p.UserId]])}");
        }
        const string Help="ms set SCP guards scientists chaos | ms scp 096 173 | ms assign ID role | ms unassign ID | ms info | ms clear | ms reset | ms start. Roles: 049 096 106 173 939 guard scientist chaos d";
        internal string Run(string[] a) {
            if(a.Length==0||a[0]=="help")return Help;
            if(!waiting)return "Дочекайся лобі.";
            if(armed)return "Старт уже запитано. Якщо раунд не почався, введи forcestart у RA протягом 15 секунд.";
            var players=Online();
            var ids=players.Select(p=>p.UserId).ToArray();
            switch(a[0].ToLowerInvariant()){
                case "set":
                    if(a.Length!=5)return "ms set SCP guards scientists chaos";
                    var c=a.Skip(1).Select(int.Parse).ToArray();
                    if(c.Any(n=>n<0||n>255)||c[0]>Plan.Scps.Length) return "Перевір числа. Максимум 5 SCP.";
                    plan.Counts=c;break;
                case "scp":
                    var selection=a.Skip(1).Select(Plan.Normalize).ToArray();
                    if(selection.Any(s=>!Plan.Scps.Contains(s)) || selection.Distinct().Count()!=selection.Length ||
                       selection.Length>plan.Counts[0])return "Перевір кількість і номери SCP: 049 096 106 173 939.";
                    plan.Selected=selection;break;
                case "assign":case "unassign":
                    bool add=a[0].ToLowerInvariant()=="assign";
                    if(a.Length!=(add?3:2))return Help;
                    var target=players.FirstOrDefault(p=>p.PlayerId.ToString()==a[1]);
                    if(target==null)return "ID відсутній. ms clear скине всі призначення.";
                    if(add){
                        var role=Plan.Normalize(a[2]);if(!Plan.Allowed(role))return Help;
                        plan.Pins[target.UserId]=role;
                    }else plan.Pins.Remove(target.UserId);
                    break;
                case "clear":plan.Pins.Clear();plan.Selected=Array.Empty<string>();break;
                case "reset":plan=new Plan();break;
                case "info":break;
                case "start":
                    prepared=plan.Make(ids,rng);armed=true;expires=DateTime.UtcNow.AddSeconds(15);
                    ClearProtection();
                    if(locked){Adapter.Lock(false);locked=false;}
                    if(!Adapter.Start()) return "Склад готовий. Введи forcestart у RA протягом 15 секунд.";
                    return "Старт запитано. Якщо гра не почалася, введи forcestart у RA протягом 15 секунд.";
                default:return Help;
            }
            string status="Готово";
            try{plan.Make(ids,new Random(1));}catch(ArgumentException ex){status=ex.Message;}
            var counts=plan.Counts;
            return $"Онлайн {players.Length}/{capacity} | SCP {counts[0]}, охорона {counts[1]}, вчені {counts[2]}, Хаос {counts[3]}, D {players.Length-counts.Sum()}\n"+
                "SCP: "+(plan.Selected.Length==0?"random":string.Join(", ",plan.Selected))+" | "+
                string.Join(", ",players.Where(p=>plan.Pins.ContainsKey(p.UserId)).Select(p=>p.PlayerId+"="+plan.Pins[p.UserId]))+"\n"+status;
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
