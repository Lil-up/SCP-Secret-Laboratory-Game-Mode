using System;
using System.Collections.Generic;
using System.Linq;
using Hints;
using LabApi.Features.Wrappers;
using PlayerRoles;
using UnityEngine;
using UserSettings.ServerSpecific;
using Sync = UserSettings.ServerSpecific.ServerSpecificSettingsSync;
using Logger = LabApi.Features.Console.Logger;

namespace WWQ.Modes.Blackout.Support
{
    internal sealed partial class SupportController
    {
        const int First=731121;
        readonly Dictionary<Player,int> held=new();
        readonly List<ServerSpecificSettingBase> settings=new();
        readonly HintParameter[] tokens=new HintParameter[8];
        static ServerSpecificSettingBase[] Current => Sync.DefinedSettings ?? Array.Empty<ServerSpecificSettingBase>();
        static void Push()
        {
            foreach (var p in Player.ReadyList)
                if (p.IsPlayer && (Sync.SendOnJoinFilter?.Invoke(p.ReferenceHub)??true))
                    try { Sync.SendToPlayer(p.ReferenceHub); }
                    catch(Exception e) { Logger.Warn("[Support] Settings refresh: "+e.Message); }
        }
        internal static bool Available() => !Current.Any(s=>s!=null && s.SettingId>=First-1 && s.SettingId<First+8);
        void Register()
        {
            var names=new[]{"Engineer","Supplier","Electrician","Medic","Remain Spectator","Primary ability","Secondary ability","Third ability"};
            settings.Add(new SSGroupHeader(First-1,"Facility Support"));
            int i=0;
            foreach (var key in c.SelectionKeys.Concat(c.AbilityKeys))
            {
                settings.Add(new SSKeybindSetting(First+i,names[i],(KeyCode)Enum.Parse(typeof(KeyCode),key)));
                tokens[i]=new SSKeybindHintParameter(First+i);
                i++;
            }
            Sync.DefinedSettings=Current.Concat(settings).ToArray();
            Sync.ServerOnSettingValueReceived+=Input;
            Push();
        }
        void Unregister()
        {
            Sync.ServerOnSettingValueReceived-=Input;
            Sync.DefinedSettings=Current.Where(s=>!settings.Any(k=>ReferenceEquals(k,s))).ToArray();
            settings.Clear();
            Push();
        }
        void Input(ReferenceHub hub,ServerSpecificSettingBase entry)
        {
            if (stopped || Now>=deadline || entry is not SSKeybindSetting key) return;
            int i=key.SettingId-First;
            if (i<0 || i>=8) return;
            var p=Player.Get(hub);
            if (!Online(p)) return;
            int mask=1<<i;
            held.TryGetValue(p,out int old);
            held[p]=key.SyncIsPressed ? old|mask : old&~mask;
            if (!key.SyncIsPressed || (old&mask)!=0 || assigning || changing!=null) return;
            if (i<5 && Candidate(p))
            {
                if (i==4) declined.Add(p);
                else if (!OperatorPending) Assign(p,(Job)(i+1));
            }
            else if (i>=5 && jobs.TryGetValue(p,out var j))
            {
                try { Use(p,j,i-5); }
                catch(Exception e) { Logger.Warn("[Support] Ability failed: "+e.Message); }
            }
        }
        bool OperatorPending => c.OperatorEnabled && !operatorFailed && !jobs.ContainsValue(Job.Operator);
        static string Key(int i) => "[{"+i+"}]";
        static string[] Actions(Job j) => j switch {
            Job.Engineer=>new[]{"Checkpoint Override"}, Job.Supplier=>new[]{"Battery Supply"},
            Job.Electrician=>new[]{"Emergency Light","Recharge Stunner","Recharge Flashlight"},
            Job.Medic=>new[]{"Heal","Revive"}, _=>Array.Empty<string>() };
        internal bool Render(Player p,string hud)
        {
            string text;
            if (Candidate(p) && !OperatorPending)
            {
                text="<b>FACILITY SUPPORT</b>\nSelect your new role\n\n";
                for (int i=0;i<4;i++)
                {
                    var job=(Job)(i+1);
                    text+=Key(i)+" "+job+"   "+Status(job)+"\n";
                }
                text+=Key(4)+" Remain Spectator\n\nSupport slots: "+Slots+"/"+limit;
            }
            else if (jobs.TryGetValue(p,out var j) && c.ShowSupportHud)
            {
                text="<b>"+j.ToString().ToUpperInvariant()+"</b>";
                int i=0;
                foreach (string name in Actions(j))
                {
                    int left=(int)Math.Ceiling(cooldown[p][i]-Now);
                    var label=j==Job.Medic && i==1 && revives>=c.MedicRevivesPerRound ? "USED" :
                        left>0?left+"s":"READY";
                    text+="\n"+Key(5+i)+" "+name+"   "+label;
                    i++;
                }
                if (j==Job.Engineer || j==Job.Operator)
                    text+="\nGenerators "+state.Powered+"/3   "+string.Join(" / ",Generator.List.Select(g=>
                        g.Engaged?"ON":g.Activating?g.RemainingTime+"s":"OFF"));
                if (j==Job.Operator && c.OperatorTrackScp939)
                    foreach (var dog in Player.ReadyList.Where(t=>t.Role==RoleTypeId.Scp939 && Live(t)))
                        text+="\nSCP-939   "+(dog.Room?.Name.ToString()??"Unknown");
                if (j==Job.Medic && LastChance)
                    text+="\n\n<b>LAST CHANCE</b>\nRevive the last survivor!\nTime remaining: "+Math.Ceiling(chanceEnd-Now)+"s";
            }
            else return false;
            p.SendHint(hud+"\n<line-height=110%><align=center><size=23><color=#F5AB42>"+text+
                "</color></size></align>",tokens,null,1.35f);
            return true;
        }
    }
}
