using System;
using System.Linq;
using System.Collections.Generic;
using CustomPlayerEffects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerStatsSystem;
using UnityEngine;
using WWQ;
using VoiceChat;
using WWQ.Modes.ZombieApocalypse;

internal static class ZombieTests
{
    static void Check(bool ok,string label)
    {
        if (!ok) throw new Exception("Zombie: " + label);
    }
    static void Reject(Action command)
    {
        try { command(); }
        catch (ArgumentException) { return; }
        throw new Exception("Invalid zombie roster accepted");
    }
    static void Rules()
    {
        var c = new ZombieConfig();
        Check(c.ZombieGlobalVoice && c.ZombieHumanVoiceRange==18 &&
            !new ZombieConfig{ZombieHumanVoiceRange=0}.Valid() &&
            !new ZombieConfig{ZombieHumanVoiceRange=float.NaN}.Valid() &&
            !new ZombieConfig{ZombieHumanVoiceRange=float.PositiveInfinity}.Valid(), "voice range");
        var plan = new Plan();
        var refused = new HashSet<string>();
        var rng = new Random(31);
        for (int n=2; n<=255; n++)
        {
            var ids = Enumerable.Range(1,n).Select(x=>x.ToString()).ToArray();
            var result = c.Draw(plan,ids,rng,refused);
            int expected = Math.Max(1,(int)Math.Round(n*0.2));
            Check(result.Values.Count(x=>x=="zombie")==expected && result.Values.Count(x=>x=="d")==n-expected, "draw "+n);
        }
        Reject(()=>c.Draw(plan,["a"],rng,refused));
        string[] pair = ["a","b"];
        refused.Add("a");
        Check(c.Draw(plan,pair,rng,refused)["a"]=="d","random opt-out");
        refused.Add("b");
        Reject(()=>c.Draw(plan,pair,rng,refused));
        Reject(()=>plan.Assign("a","zombie",true,false));
        plan.Assign("a","zombie",true,true);
        plan.Assign("b","d",false,false);
        Check(c.Draw(plan,pair,rng,refused)["a"]=="zombie","explicit override");
        plan.Unassign("a");
        Reject(()=>c.Draw(plan,pair,rng,refused));
        Check(c.Valid() && c.Pills().SequenceEqual(new[]{5,3,2}),"defaults");
        for(int count=0;count<=1000;count++)
        {
            c.ExtraScp500Count=count;
            Check(c.Pills().Sum()==count,"pill rounding");
        }
        Check(!new ZombieConfig{Scp500EzPercent=19}.Valid() && !new ZombieConfig{ZombieHealth=0}.Valid() &&
            !new ZombieConfig{WarheadSecondsBeforeEnd=1201}.Valid() && !new ZombieConfig{BlackoutMinInterval=181}.Valid() &&
            !new ZombieConfig{DangerColor="orange"}.Valid() && !new ZombieConfig{InfectionSeconds=0}.Valid() &&
            !new ZombieConfig{ZombieRespawnSeconds=0}.Valid(),"invalid config");
    }

    static void Step(ZombieMode mode,double time)
    {
        Time.realtimeSinceStartupAsDouble=time;
        mode.Tick();
    }

    static void Bite(Player z,Player h,float damage=20) => PlayerEvents.Hurt(new() {
        Player=h, Attacker=z, DamageHandler=new Scp049DamageHandler { TotalDamageDealt=damage }
    });

    static void Kill(Player p)
    {
        p.Role=RoleTypeId.Spectator;
        PlayerEvents.Death(new(){Player=p});
    }

    static void Protected()
    {
        var check = new RoundEndingConditionsCheckEventArgs();
        ServerEvents.RoundEndingConditionsCheck(check);
        var end = new RoundEndingEventArgs();
        ServerEvents.RoundEnding(end);
        Check(!check.CanEnd && !end.IsAllowed && Round.IsLocked,"summary blocked");
    }

    static PlayerReceivingVoiceMessageEventArgs Voice(Player from, Player to,
        VoiceChatChannel channel=VoiceChatChannel.None, bool allowed=true)
    {
        Check(PlayerEvents.ReceivingVoiceMessage.GetInvocationList().Length==1,"single voice subscription");
        var ev=new PlayerReceivingVoiceMessageEventArgs{Sender=from,Player=to,IsAllowed=allowed};
        ev.Message.Channel=channel;
        PlayerEvents.ReceivingVoiceMessage(ev);
        return ev;
    }

    static void Team(Player a, Player b)
    {
        var ev=Voice(a,b,VoiceChatChannel.ScpChat);
        Check(ev.IsAllowed && ev.Sender==a && ev.Message.Channel==VoiceChatChannel.ScpChat,"SCP team channel");
    }

    internal static void Run()
    {
        Rules();
        Player.List.Clear();
        GameCore.RoundStart.singleton=new();
        // Pin the lighting interval for the scripted timestamp assertions.
        // Production configuration retains its random 120–180 second interval.
        LabApi.Loader.ConfigurationLoader.ZombieOverride=new ZombieConfig{BlackoutMinInterval=180,BlackoutMaxInterval=180};
        var mode = new ZombieMode(new Manual());
        LabApi.Loader.ConfigurationLoader.ZombieOverride=null;
        var h=new Player(21);
        var other=new Player(22);
        var z=new Player(23);
        var late=new Player(24);
        void Begin()
        {
            Time.realtimeSinceStartupAsDouble=0;
            Pickup.List.Clear();
            h.Role=other.Role=RoleTypeId.ClassD;
            h.Position=other.Position=Vector3.up;
            z.Role=RoleTypeId.Scp0492;
            mode.ValidateStart();
            mode.BeforeRoles();
            Protected();
            mode.Start([h,other,z]);
            Step(mode,0);
            Check(Server.FriendlyFire && z.Health==500 && z.MaxHealth==500 &&
                h.Items.Select(x=>x.Type).SequenceEqual([ItemType.Flashlight]) && z.Items.Count==0,"initial roles");
            Check(Pickup.List.Count==10 && Pickup.List.All(p=>p.Type==ItemType.SCP500) &&
                Pickup.List.Select(p=>p.Position).Distinct().Count()==10,"actual placement pass");
            Check(h.Hint.Contains("PREPARATION") && z.Position.y==60,"isolation");
            var hit = new PlayerHurtingEventArgs{Attacker=z,Player=h};
            PlayerEvents.Hurting(hit);
            Check(!hit.IsAllowed,"safe preparation");
            Step(mode,60);
            Check(z.Position.x==50 && h.Hint.Contains("20:00"),"release and timer");
        }
        void End()
        {
            mode.Stop();
            mode.Stop();
            Check(!Round.IsLocked && !Server.FriendlyFire && Map.RoomLights[0].LightsEnabled &&
                Map.RoomLights[0].OnLightsSet==null && !Warhead.IsLocked && !Warhead.IsDetonationInProgress &&
                PlayerEvents.Hurt==null && PlayerEvents.ReceivingVoiceMessage==null && PlayerEvents.ChangedRole==null &&
                ServerEvents.RoundEnding==null && WarheadEvents.Stopping==null && Scp914Events.Activating==null,
                "restore and unsubscribe");
        }

        h.Role=RoleTypeId.ClassD;
        z.Role=other.Role=RoleTypeId.Scp0492;
        mode.ValidateStart();
        mode.Start([h,z,other]);
        Team(z,other);
        other.Position=new Vector3(200,300,-500);
        Team(other,z);
        Check(!Voice(z,z).IsAllowed && !Voice(z,other,VoiceChatChannel.ScpChat,false).IsAllowed,
            "no self playback, preserve cancelled packet");
        PlayerEvents.Left(new(){Player=other});
        GameCore.RoundStart.singleton.netIdentity.observers.Remove(other.PlayerId);
        var reconnect=new Player(other.PlayerId){Role=RoleTypeId.Scp0492};
        Check(!Voice(z,reconnect).IsAllowed && !Voice(other,z).IsAllowed,"no inherited team membership");
        Player.List.Remove(reconnect);
        GameCore.RoundStart.singleton.netIdentity.observers[other.PlayerId]=other.Connection;
        Mirror.NetworkServer.connections[other.PlayerId]=other.Connection;
        End();

        Begin();
        Check(Voice(h,other,VoiceChatChannel.Radio).Message.Channel==VoiceChatChannel.Radio,
            "human radio preserved");
        h.Position=z.Position+new Vector3(0,18,0);
        foreach(var (source,target) in new[]{(z,h),(h,z)})
        {
            var local=Voice(source,target);
            Check(local.IsAllowed && local.Message.Channel==VoiceChatChannel.Proximity,"both directions at 18 m");
            Check(!Voice(source,target,VoiceChatChannel.None,false).IsAllowed,"keep earlier denial");
        }
        h.Position=z.Position+new Vector3(1,18,0);
        Check(!Voice(z,h).IsAllowed && !Voice(h,z).IsAllowed,"3D range beyond boundary");
        var far = new PlayerReceivingVoiceMessageEventArgs{Sender=z,Player=h};
        PlayerEvents.ReceivingVoiceMessage(far);
        Check(!far.IsAllowed, "distant zombie voice suppressed");
        var close = new PlayerReceivingVoiceMessageEventArgs{Sender=h,Player=z};
        h.Position=z.Position;
        PlayerEvents.ReceivingVoiceMessage(close);
        h.Position=Vector3.up;
        Check(close.IsAllowed && close.Message.Channel==VoiceChat.VoiceChatChannel.Proximity,"close voice");
        var pickup = new PlayerPickingUpItemEventArgs{Player=z};
        PlayerEvents.PickingUpItem(pickup);
        Check(!pickup.IsAllowed, "no zombie pickups");
        var wave = new WaveRespawningEventArgs();
        ServerEvents.WaveRespawning(wave);
        Check(!wave.IsAllowed,"native reinforcements blocked");
        var manual = new LabApi.Events.Arguments.WarheadEvents.WarheadStartingEventArgs();
        WarheadEvents.Starting(manual);
        Check(!manual.IsAllowed,"manual warhead denied");
        Bite(z,h,0);
        Step(mode,61);
        Check(!h.Hint.Contains("INFECTION"),"unsuccessful hit");
        Bite(z,h);
        Step(mode,85);
        Check(h.Hint.Contains("40%") && h.Hint.Contains("36s") && !other.Hint.Contains("INFECTION"),"private progression");
        Bite(z,h);
        Step(mode,108);
        Check(h.GetEffect<Slowness>().IsEnabled && h.GetEffect<Blurred>().IsEnabled,"late symptoms");
        PlayerEvents.UsedItem(new(){Player=h,UsableItem=new Item{Type=ItemType.Medkit}});
        Step(mode,109);
        Check(h.Hint.Contains("80%"),"repeat hit and medkit do not reset");
        PlayerEvents.UsedItem(new(){Player=h,UsableItem=new Item{Type=ItemType.SCP500}});
        Check(!h.GetEffect<Slowness>().IsEnabled && !h.GetEffect<Blurred>().IsEnabled,"cure removes effects");
        Step(mode,110);
        Bite(z,h);
        Step(mode,121);
        Check(h.Role==RoleTypeId.ClassD && h.Hint.Contains("49s"),"old deadline cancelled");
        Step(mode,169.9);
        Check(h.Role==RoleTypeId.ClassD,"before conversion");
        Step(mode,170);
        Check(h.Role==RoleTypeId.Scp0492 && h.Health==500 && h.Items.Count==0 && h.Position.x==0,"conversion on spot");
        Team(h,z);
        Team(z,h);
        var ff = new PlayerHurtingEventArgs{Player=h,Attacker=z};
        PlayerEvents.Hurting(ff);
        Check(!ff.IsAllowed,"no zombie team damage");
        Kill(h);
        Check(!Voice(h,z).IsAllowed && !Voice(z,h).IsAllowed,"dead zombie leaves voice");
        Kill(z);
        Kill(z);
        Kill(late);
        Protected();
        Step(mode,175);
        Check(h.Hint.Contains("RESPAWNING IN 5s"),"shared wave countdown");
        PlayerEvents.Left(new(){Player=z});
        Step(mode,180);
        Check(h.Role==RoleTypeId.Scp0492 && z.Role==RoleTypeId.Spectator && late.Role==RoleTypeId.Spectator,"wave membership");
        PlayerEvents.Left(new(){Player=h});
        Step(mode,240);
        Protected();
        Check(!Map.RoomLights[0].LightsEnabled,"blackout");
        Step(mode,300);
        Check(Map.RoomLights[0].LightsEnabled,"lights restored");
        Step(mode,1169);
        Check(!Warhead.IsDetonationInProgress,"no early warhead");
        Step(mode,1170);
        Check(Warhead.IsDetonationInProgress && Warhead.DetonationTime==90,"warhead scenario alignment");
        var stop = new LabApi.Events.Arguments.WarheadEvents.WarheadStoppingEventArgs();
        WarheadEvents.Stopping(stop);
        Check(!stop.IsAllowed,"countdown protected");
        End();

        Begin();
        Bite(z,h);
        Kill(h);
        other.Position=new Vector3(50,1,0);
        z.Position=new Vector3(50,1,20);
        Step(mode,120);
        Check(h.Role==RoleTypeId.Spectator,"defer unsafe respawn");
        other.Position=Vector3.up;
        Step(mode,121);
        Check(h.Role==RoleTypeId.Scp0492,"infected death");
        z.Position=new Vector3(0,250,0);
        Team(h,z);
        Team(z,h);
        Bite(z,other);
        Step(mode,181);
        var ending = new RoundEndingEventArgs();
        ServerEvents.RoundEnding(ending);
        Check(Round.Ends==1 && ending.LeadingTeam==RoundSummary.LeadingTeam.Anomalies,"last conversion, zombie victory");
        End();

        Begin();
        Bite(z,h);
        var escape = new PlayerEscapingEventArgs{Player=h};
        PlayerEvents.Escaping(escape);
        Check(escape.IsAllowed && escape.NewRole==RoleTypeId.Spectator,"infected escape");
        PlayerEvents.Escaped(new(){Player=h});
        Step(mode,181);
        Protected();
        Check(h.Role==RoleTypeId.Spectator && !h.Hint.Contains("INFECTION"),"escaped player never turns");
        Kill(other);
        Step(mode,182);
        ending=new();
        ServerEvents.RoundEnding(ending);
        Check(Round.Ends==2 && ending.LeadingTeam==RoundSummary.LeadingTeam.ChaosInsurgency &&
            h.Result.Contains("Victory") && other.Result=="Defeat.","human win and healthy death");
        End();
        Begin();
        Step(mode,1170);
        Step(mode,1259);
        Protected();
        Warhead.IsDetonated=true;
        Warhead.IsDetonationInProgress=false;
        Step(mode,1260);
        Step(mode,1261);
        Check(Round.Ends==3 && z.Result=="Zombie victory!", "timeout ends only once");
        End();
        Warhead.IsDetonated=false;
        Begin();
        Step(mode,240);
        Bite(z,h);
        Step(mode,288);
        Check(h.GetEffect<Slowness>().IsEnabled && !Map.RoomLights[0].LightsEnabled, "active effects");
        End();
        Check(!h.GetEffect<Slowness>().IsEnabled && !h.GetEffect<Blurred>().IsEnabled,"cleanup during infection");
        Begin();
        Bite(z,h);
        h.Role=RoleTypeId.Overwatch;
        Step(mode,61);
        Step(mode,120);
        Check(h.Role==RoleTypeId.Overwatch, "observer role change does not count as death");
        End();
        var rules = new ZombieRound(new ZombieConfig { InfectionCurable=false, InfectedEscapeAllowed=false }, 0);
        rules.Humans.Add(other);
        rules.Bite(other,60);
        Check(!rules.Cure(other,61) && !rules.CanEscape(other,61), "disabled cures and infected escape");
        rules.Death(other);
        rules.Death(other);
        Check(rules.Queue.Count==1 && rules.Finished(62), "single queue entry, no surviving humans");
        LabApi.Loader.ConfigurationLoader.ZombieOverride=new ZombieConfig{ZombieGlobalVoice=false,ZombieHumanVoiceRange=7};
        mode=new ZombieMode(new Manual());
        LabApi.Loader.ConfigurationLoader.ZombieOverride=null;
        h.Role=RoleTypeId.ClassD;
        z.Role=other.Role=RoleTypeId.Scp0492;
        mode.ValidateStart();
        mode.Start([h,z,other]);
        other.Position=h.Position=z.Position+new Vector3(8,0,0);
        Check(!Voice(z,other).IsAllowed && !Voice(h,z).IsAllowed,"custom local limit");
        other.Position=h.Position=z.Position+new Vector3(7,0,0);
        Check(Voice(z,other,VoiceChatChannel.ScpChat).Message.Channel==VoiceChatChannel.Proximity &&
            Voice(h,z).IsAllowed,"local fallback and configured boundary");
        End();
        Console.WriteLine("Zombie voice team, 3D range, mute, reconnect, conversion and wave OK");
        Round.Ends=0;
        Console.WriteLine("Zombie Apocalypse roster, events, waves, effects, clock, outcomes and cleanup OK");
    }
}
