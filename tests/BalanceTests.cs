using System;
using System.Linq;
using CustomPlayerEffects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using PlayerRoles.PlayableScps.Scp939;
using UnityEngine;
using WWQ.Modes.Blackout;

static class BalanceTests
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Blackout balance: " + message);
    }

    internal static void Run()
    {
        var config = new BlackoutConfig();
        Check(config.Valid() && !new BlackoutConfig {GeneratorSpeedMultipliers=[1,.955,.9,.8]}.Valid() &&
            !new BlackoutConfig {GeneratorDamageMultipliers=[1,.9,.8]}.Valid() &&
            !new BlackoutConfig {GeneratorSpeedMultipliers=[1,.9,1,.8]}.Valid() &&
            !new BlackoutConfig {ProximityMediumDistance=5}.Valid() &&
            !new BlackoutConfig {ProximityFarDuration=4}.Valid() &&
            !new BlackoutConfig {LastSurvivorBatteryMultiplier=0}.Valid() &&
            !new BlackoutConfig {LastSurvivorSpeedBonus=-1}.Valid() &&
            !new BlackoutConfig {LastSurvivorStaminaBonus=101}.Valid(),"invalid parameters");
        Check(config.Pulse(401)==default && config.Pulse(400)==(4,.1) && config.Pulse(101)==(4,.1) &&
            config.Pulse(100)==(2,.2) && config.Pulse(26)==(2,.2) && config.Pulse(25)==(1.5,.4) &&
            config.Pulse(0)==(1.5,.4),"inclusive boundaries");
        foreach (var (distance, period, duration) in new[]{(400,4d,.1),(100,2d,.2),(25,1.5,.4)})
        {
            var light = new Lamp(config);
            Check(light.Update(0,true,true,distance)==false && light.Update(duration-.01,true,false,distance)==null &&
                light.Update(duration,true,false,distance)==true && light.Update(period-.01,true,true,distance)==null &&
                light.Update(period,true,true,distance)==false,"pulse cadence");
        }
        var low = new Lamp(new(){InitialCharge=10});
        Check(low.Update(0,true,true,25)==false && low.Update(.2,true,false,25)==null &&
            low.Update(.4,true,false,25)==true && low.Update(1.5,true,true,25)==false &&
            Math.Abs(low.Battery.RemainingSeconds-28.9)<1e-7,"one pulse and one drain");
        var full = new Lamp(config);
        full.Update(0,true,true,multiplier:.5);
        Check(full.Update(599.99,true,true)==false && !full.Battery.Empty,"still charged");
        full.Update(600.4,true,false);
        full.Update(600.41,true,true);
        Check(full.Battery.Empty,"600 seconds emitting excluding flicker");
        var traded = new Lamp(config);
        traded.Update(0,true,true);
        traded.SetRate(20,.5);
        traded.Stop(60);
        traded.Update(90,true,true);
        traded.Update(100,true,true);
        Check(traded.Battery.RemainingSeconds==250,"no retroactive or inherited bonus");

        Player.List.Clear();
        Time.realtimeSinceStartupAsDouble=0;
        GameCore.RoundStart.singleton=new();
        var h=new Player(1){Role=RoleTypeId.ClassD,RoleBase=new FpcStandardRoleBase()};
        var other=new Player(2){Role=RoleTypeId.ClassD};
        var a=new Player(3){Role=RoleTypeId.Scp939, Position=new(0,1,15)};
        var b=new Player(4){Role=RoleTypeId.Scp939, Position=new(0,4,4)};
        var spec=new Player(5){Role=RoleTypeId.Spectator};
        var tut=new Player(6){Role=RoleTypeId.Tutorial};
        var watch=new Player(7){Role=RoleTypeId.Overwatch};
        var people=Player.List.ToDictionary(p=>p,p=>p.UserId);
        var progress=new Progress([h.UserId,other.UserId,spec.UserId,tut.UserId,watch.UserId]);
        var items=new BlackoutItems(config);
        var balance=new BlackoutBalance(config,items);
        var lights=new BlackoutLights(config);
        balance.Start();
        balance.Start();
        void Refresh()
        {
            lights.Apply(progress);
            balance.Refresh(progress,people);
        }
        for (int stage=0; stage<=3; stage++)
        {
            progress.Power(stage);
            Refresh();
            Refresh();
            Check(!balance.Badge(h) && balance.Rate(h)==1,"two living humans");
            foreach (var dog in new[]{a,b})
            {
                Check(dog.GetEffect<Slowness>().Intensity==5*stage,"absolute speed "+stage);
                foreach (var type in new[]{Scp939DamageType.Claw,Scp939DamageType.LungeTarget,Scp939DamageType.LungeSecondary})
                {
                    var hit=new Scp939DamageHandler{Damage=100,Scp939DamageType=type};
                    var ev=new PlayerHurtingEventArgs{Attacker=dog,Player=h,DamageHandler=hit};
                    PlayerEvents.Hurting(ev);
                    PlayerEvents.Hurting(ev);
                    Check(Math.Abs(hit.Damage-(100-10*stage))<.001,"damage "+type);
                }
            }
        }
        Check(balance.NearestSquared(h)==25,"nearest includes vertical");
        balance.Remove(b,true);
        Refresh();
        Check(balance.NearestSquared(h)==225 && !b.GetEffect<Slowness>().IsEnabled,"dead hunter");
        var processor=((FpcStandardRoleBase)h.RoleBase).FpcModule.StateProcessor;
        var original=processor.Curve;
        progress.Escape(other.UserId);
        Refresh();
        var modified=processor.Curve;
        Refresh();
        Check(balance.Rate(h)==.5 && balance.Badge(h) && !balance.Badge(other) &&
            h.GetEffect<MovementBoost>().Intensity==15 && h.Result.Contains("Stamina Recovery +30%") &&
            a.Result.StartsWith("POWER RESTORED") && ReferenceEquals(modified,processor.Curve) &&
            Math.Abs(modified.keys[0].value-.13)<1e-6 && Math.Abs(modified.keys[0].inTangent-.26)<1e-6,
            "single survivor, private notification, no stacking");
        var bank=new LampBank(config);
        var filter=new BlackoutFlashlightVisibility(bank,true);
        var lamp=new FlashlightItem{Serial=420,Type=ItemType.Flashlight};
        h.CurrentItem=lamp;
        lamp.Base.IsEmittingLight=true;
        filter.Start();
        filter.Update(lamp,0,balance.NearestSquared(h),balance.Rate(h));
        Check(!lamp.IsEmitting,"proximity OFF");
        filter.Update(lamp,.1,225,.5);
        Check(lamp.IsEmitting && a.Connection.Lights.All(m=>!m.NewState),"filtered proximity ON");
        filter.Update(lamp,4,225,.5);
        Time.realtimeSinceStartupAsDouble=4.05;
        PlayerEvents.TogglingFlashlight(new(){Player=h,LightItem=lamp,NewState=false});
        filter.Update(lamp,10,25,.5);
        Check(!lamp.IsEmitting && !bank.Get(420).Blinking,"manual off during pulse");
        filter.Stop();
        balance.Stop();
        Check(!a.GetEffect<Slowness>().IsEnabled && !h.GetEffect<MovementBoost>().IsEnabled &&
            processor.Curve==original && balance.Rate(h)==1 && PlayerEvents.Hurting==null,"restore");
        lights.Restore();
        foreach(var g in Generator.List) g.Engaged=false;
        balance.Start();
        progress=new Progress([h.UserId]);
        Refresh();
        Check(balance.Badge(h),"single human at start");
        h.EnableEffect<MovementBoost>(33,10,false);
        PlayerEvents.UpdatedEffect(new(){Player=h,Effect=h.GetEffect<MovementBoost>()});
        balance.Remove(h);
        Check(!balance.Badge(h) && h.GetEffect<MovementBoost>().Intensity==33,"foreign effect preserved");
        balance.Stop();
        config.LastSurvivorEnabled=config.GeneratorWeakeningEnabled=config.ProximityDetectorEnabled=false;
        balance.Start();
        progress.Power(3);
        balance.Refresh(progress,people);
        Check(!balance.Badge(h) && balance.Rate(h)==1 && !a.GetEffect<Slowness>().IsEnabled &&
            config.Pulse(0)==default,"disabled mechanics");
        balance.Stop();
        lights.Restore();
        Player.List.Clear();
        Console.WriteLine("Blackout generator stages, damage, proximity, survivor and cleanup OK");
    }
}
