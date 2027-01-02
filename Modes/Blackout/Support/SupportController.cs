using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using MapGeneration;
using PlayerRoles;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;

namespace WWQ.Modes.Blackout.Support
{
    internal sealed partial class SupportController
    {
        readonly SupportConfig c;
        readonly BlackoutItems items;
        readonly BlackoutLights lights;
        readonly Progress state;
        readonly float deadline;
        readonly Action<Player> returned;
        readonly int limit;
        readonly Dictionary<Player, Job> jobs = new();
        readonly HashSet<string> served = new();
        readonly List<Player> waiting = new();
        readonly HashSet<Player> declined = new();
        readonly Dictionary<Player,(float at,Ragdoll body)> deaths = new();
        readonly HashSet<Job> reserved = new();
        readonly System.Random random = new();
        Player changing, last;
        RoleTypeId expected;
        float chanceEnd;
        int revives;
        bool stopped, assigning;
        static float Now => Time.realtimeSinceStartup;
        static bool Online(Player p) => p != null && !p.IsDestroyed && p.IsReady;
        static bool Live(Player p) => Online(p) && p.IsAlive;
        internal bool Served(string id) => served.Contains(id);
        internal bool Authorized(Player p, RoleTypeId role) => p == changing && role == expected;
        internal bool Physical(Player p) => p.Role == RoleTypeId.Scientist && jobs.ContainsKey(p);
        bool Operator(Player p) => p != null && jobs.TryGetValue(p,out var j) && j==Job.Operator;
        Player Member(Job job) => jobs.FirstOrDefault(x=>x.Value==job).Key;
        bool Candidate(Player p) => Online(p) && p.Role==RoleTypeId.Spectator &&
            waiting.Contains(p) && !served.Contains(p.UserId) && !declined.Contains(p) && state.Alive>0;
        int Slots => jobs.Values.Count(j=>j!=Job.Operator);
        string Status(Job j) => !c.Enabled(j) ? "LOCKED" :
            jobs.ContainsValue(j) || reserved.Contains(j) ? "OCCUPIED" :
            j!=Job.Operator && Slots>=limit ? "LOCKED" : "AVAILABLE";

        internal SupportController(SupportConfig config, BlackoutItems inventory, BlackoutLights lighting,
            Progress progress, float end, Action<Player> revive)
        {
            c=config; items=inventory; lights=lighting; state=progress; deadline=end; returned=revive;
            limit=c.Limit(state.Total);
        }

        internal void Start()
        {
            items.Helper = Physical;
            BindOperator(true);
            Register();
        }

        internal void Death(Player p, RoleTypeId oldRole)
        {
            RemoveJob(p);
            if (oldRole!=RoleTypeId.ClassD || served.Contains(p.UserId) || !state.AlivePlayer(p.UserId)) return;
            var body=Ragdoll.List.Where(r=>!r.IsDestroyed && !r.IsConsumed &&
                r.Role==RoleTypeId.ClassD && r.Base.Info.OwnerHub==p.ReferenceHub && r.Base.Info.ExistenceTime<2)
                .OrderBy(r=>r.Base.Info.ExistenceTime).FirstOrDefault();
            deaths[p]=(Now,body);
            if (!waiting.Contains(p)) waiting.Add(p);
            if (state.Alive==1 && c.LastChanceEnabled && Live(Member(Job.Medic)) && revives<c.MedicRevivesPerRound)
            {
                last=p;
                chanceEnd=Math.Min(deadline, Now+c.LastChanceDuration);
            }
        }

        internal bool LastChance => last!=null && state.Alive==0 && Now<chanceEnd &&
            Live(Member(Job.Medic)) && CanRevive(last);
        bool CanRevive(Player p) => revives<c.MedicRevivesPerRound && Online(p) &&
            p.Role==RoleTypeId.Spectator && deaths.TryGetValue(p,out var d) &&
            Now<d.at+c.MedicReviveWindow && d.body!=null && !d.body.IsDestroyed &&
            !d.body.IsConsumed && d.body.Base.Info.OwnerHub==p.ReferenceHub &&
            !served.Contains(p.UserId) && !state.Won(p.UserId);

        internal void Left(Player p)
        {
            RemoveJob(p);
            waiting.Remove(p); declined.Remove(p); deaths.Remove(p); held.Remove(p);
            if (p==last) last=null;
        }

        internal void Changed(Player p)
        {
            if (changing==p) return;
            if (jobs.ContainsKey(p) && p.Role!=(Operator(p)?RoleTypeId.Scp079:RoleTypeId.Scientist)) RemoveJob(p);
            if (p.Role!=RoleTypeId.Spectator) { deaths.Remove(p); waiting.Remove(p); }
        }

        void RemoveJob(Player p)
        {
            if (Member(Job.Engineer)==p) boost.Clear();
            if (Operator(p)) ReleaseOperator();
            jobs.Remove(p);
            cooldown.Remove(p);
            held.Remove(p);
        }

        bool Switch(Player p, RoleTypeId role)
        {
            if (changing!=null || !Online(p) || p.Role!=RoleTypeId.Spectator) return false;
            changing=p; expected=role;
            try
            {
                p.SetRole(role, RoleChangeReason.RemoteAdmin, RoleSpawnFlags.None);
                return Online(p) && p.Role==role;
            }
            finally { changing=null; }
        }

        bool Assign(Player p, Job j)
        {
            if (assigning || !Candidate(p) || Status(j)!="AVAILABLE" || !reserved.Add(j)) return false;
            assigning=true;
            bool success=false;
            try
            {
                Vector3 spawn=default;
                if (j!=Job.Operator)
                {
                    var zone=j==Job.Supplier?FacilityZone.LightContainment:
                        j==Job.Medic?FacilityZone.Entrance:FacilityZone.HeavyContainment;
                    var points=BatterySpawns.Entrances().Where(e=>e.room.Zone==zone && e.room.Name!=RoomName.HczTesla)
                        .Select(e=>e.floor+Vector3.up).ToArray();
                    if (points.Length==0) return false;
                    spawn=points[random.Next(points.Length)];
                }
                if (!Switch(p,j==Job.Operator?RoleTypeId.Scp079:RoleTypeId.Scientist)) return false;
                jobs.Add(p,j);
                cooldown[p]=new float[3];
                if (j==Job.Operator) InitOperator(p);
                else
                {
                    p.Position=spawn;
                    p.MaxHealth=c.Health(j);
                    p.Health=c.Health(j);
                    p.ClearInventory();
                    foreach (var name in c.Kit(j))
                        if (p.AddItem((ItemType)Enum.Parse(typeof(ItemType),name))==null)
                            throw new InvalidOperationException("Support kit rejected: "+name);
                    if (j==Job.Supplier) cooldown[p][0]=Now+c.SupplierBatteryCooldown;
                }
                served.Add(p.UserId);
                waiting.Remove(p);
                deaths.Remove(p);
                success=true;
                return true;
            }
            catch(Exception ex) { Logger.Warn("[Support] Assignment failed: "+ex); return false; }
            finally
            {
                assigning=false;
                reserved.Remove(j);
                if (!success && (jobs.ContainsKey(p) || p.Role==RoleTypeId.Scientist || p.Role==RoleTypeId.Scp079))
                {
                    RemoveJob(p);
                    if (Online(p)) { p.ClearInventory(); p.SetRole(RoleTypeId.Spectator); }
                }
            }
        }

        bool operatorFailed;
        internal void Tick()
        {
            if (stopped || Now>=deadline) return;
            foreach (var p in deaths.Keys.Where(p=>Now>=deaths[p].at+c.MedicReviveWindow).ToArray())
                deaths.Remove(p);
            if (state.Alive>0 && c.OperatorEnabled && !operatorFailed && !jobs.ContainsValue(Job.Operator))
            {
                var p=waiting.FirstOrDefault(Candidate);
                if (p!=null && !Assign(p,Job.Operator))
                {
                    operatorFailed=true;
                    Logger.Warn("[Support] Operator unavailable this round. Physical roles remain available.");
                }
            }
            MaintainOperator();
            EngineerTick();
        }

        internal void Stop()
        {
            if (stopped) return;
            stopped=true;
            items.Helper=null;
            Cleanup(()=>BindOperator(false));
            Cleanup(ReleaseOperator);
            Cleanup(Unregister);
            foreach (var p in jobs.Keys.ToArray())
                if (Live(p))
                    try { p.SetRole(RoleTypeId.Spectator); }
                    catch(Exception e) { Logger.Warn("[Support] Release failed: "+e.Message); }
            jobs.Clear(); waiting.Clear(); reserved.Clear(); held.Clear(); cooldown.Clear();
            deaths.Clear(); declined.Clear(); served.Clear(); last=null; boost.Clear();
            Cleanup(()=>lights.ClearTemporary(state));
        }

        static void Cleanup(Action action)
        {
            try { action(); }
            catch(Exception e) { Logger.Warn("[Support] Cleanup failed: "+e.Message); }
        }
    }
}
