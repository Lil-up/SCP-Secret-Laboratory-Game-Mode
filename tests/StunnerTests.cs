using System;
using System.Linq;
using CustomPlayerEffects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp914Events;
using LabApi.Events.Arguments.Scp939Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.PlayableScps.Scp939;
using PlayerStatsSystem;
using UnityEngine;
using WWQ.Modes.Blackout;

static class StunnerTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Stunner: " + name);
    }

    internal static void Run()
    {
        var config = new BlackoutConfig();
        for (int n = 0; n <= 255; n++)
            Check(config.Stunners(n) == Math.Min(n,Math.Max(1,(int)Math.Round(n*0.3m,MidpointRounding.AwayFromZero))),"count "+n);
        Check(config.Valid() && !new BlackoutConfig { StunnerPercentage = 101 }.Valid() &&
            !new BlackoutConfig { StunnerMinimumCount = -1 }.Valid() &&
            !new BlackoutConfig { StunnerRange = float.NaN }.Valid() &&
            !new BlackoutConfig { StunnerDuration = 0 }.Valid() &&
            !new BlackoutConfig { StunnerMaxCharges = 0 }.Valid() &&
            !new BlackoutConfig { StunnerInitialCharges = 3 }.Valid() &&
            !new BlackoutConfig { StunnerRechargeSeconds = 0 }.Valid(), "validation");
        var charges = new StunnerCharges(config,0);
        Check(charges.Count == 2 && charges.Next == 0,"full");
        charges.Spend(10,true);
        charges.Spend(20,false);
        charges.Sync(99.999);
        Check(charges.Count == 0 && charges.Next == 100,"second shot preserves timer");
        charges.Sync(100);
        Check(charges.Count == 1 && charges.Next == 190,"first recharge");
        charges.Sync(190);
        charges.Sync(500);
        Check(charges.Count == 2 && charges.Next == 0,"full pauses timer");
        var custom = new StunnerCharges(new() { StunnerInitialCharges=1, StunnerConsumeOnMiss=false },0);
        custom.Spend(1,false);
        Check(custom.Count == 1 && custom.Next == 90,"optional free miss");

        Player.List.Clear();
        Pickup.List.Clear();
        GameCore.RoundStart.singleton = new();
        Time.realtimeSinceStartupAsDouble = 0;
        var humans = Enumerable.Range(1,5).Select(i => new Player(i){Role=RoleTypeId.ClassD}).ToArray();
        var a = new Player(6){Role=RoleTypeId.Scp939};
        var b = new Player(7){Role=RoleTypeId.Scp939};
        var items = new BlackoutItems(config);
        var panel = items.Stunner;
        items.Start(Player.List.ToArray());
        var owners = humans.Where(p=>p.Items.OfType<FirearmItem>().Any()).ToArray();
        Check(owners.Length == 2 && humans.All(p=>p.Items.Count(i=>i.Type==ItemType.Coin)==1 &&
            p.Items.Count(i=>i.Type==ItemType.Flashlight)==1),"starter kits");
        var owner = owners[0];
        var gun = owner.Items.OfType<FirearmItem>().Single();
        owner.CurrentItem = gun;
        Check(gun.Cocked && !gun.BoltLocked && gun.ChamberedAmmo==0 && gun.StoredAmmo==0 &&
            panel.Hud(owner,0).Contains("READY"),"empty armed COM");
        var real = new PlayerShootingWeaponEventArgs {Player=owner};
        PlayerEvents.ShootingWeapon(real);
        var dmg = new PlayerHurtingEventArgs{Attacker=owner,DamageHandler=new FirearmDamageHandler{WeaponType=gun.Type}};
        PlayerEvents.Hurting(dmg);
        var reload = new PlayerReloadingWeaponEventArgs{Player=owner,FirearmItem=gun};
        PlayerEvents.ReloadingWeapon(reload);
        Check(!real.IsAllowed && !dmg.IsAllowed && !reload.IsAllowed,"no bullet or reload");
        void Fire(double now, Player target, float distance=5, bool obstruction=false)
        {
            Time.realtimeSinceStartupAsDouble=now;
            Physics.Hits = [
                new(distance,new(){Target=target==null ? null : new(){TargetHub=target.ReferenceHub}}),
                new(0.1f,new(){Target=new(){TargetHub=owner.ReferenceHub}}),
                new(obstruction ? 2 : 6,new())
            ];
            PlayerEvents.DryFiredWeapon(new(){Player=owner,FirearmItem=gun});
        }
        bool Frozen(Player p) => p.GetEffect<Ensnared>().IsEnabled;
        var fpc = ((Scp939Role)a.RoleBase).FpcModule;
        Fire(10,a);
        Check(Frozen(a) && fpc.JumpSpeed==0 && fpc.Motor.Lock.LockMovement &&
            panel.Hud(a,10.2).Contains("14.8s") && panel.Hud(owner,10).Contains("TARGET IMMOBILIZED"), "hit");
        var attack = new Scp939AttackingEventArgs{Player=a};
        var jump = new Scp939LungingEventArgs{Player=a,LungeState=Scp939LungeState.Triggered};
        var damage = new PlayerHurtingEventArgs{Attacker=a};
        Scp939Events.Attacking(attack);
        Scp939Events.Lunging(jump);
        PlayerEvents.Hurting(damage);
        Check(!attack.IsAllowed && !jump.IsAllowed && !damage.IsAllowed,"frozen abilities");
        Fire(20,a);
        Check(!gun.Cocked,"empty trigger disabled");
        Fire(21,b);
        Check(!Frozen(b) && panel.Hud(owner,21).Contains("0/2"),"empty");
        var serial = gun.Serial;
        owner.Items.Remove(gun);
        owner.CurrentItem = null;
        PlayerEvents.Death(new(){Player=owner});
        var drop = Pickup.Create(gun.Type,Vector3.up);
        drop.Serial=serial;
        var ordinary=Pickup.Create(gun.Type,Vector3.up);
        ServerEvents.PickupCreated(new(){Pickup=drop});
        ServerEvents.PickupCreated(new(){Pickup=ordinary});
        items.Tick(25,humans);
        Check(Pickup.List.Contains(drop) && !Pickup.List.Contains(ordinary) && Frozen(a),"whitelist and refresh");
        var floor = new Scp914ProcessingPickupEventArgs{Pickup=drop};
        var held = new Scp914ProcessingInventoryItemEventArgs{Item=gun};
        Scp914Events.ProcessingPickup(floor);
        Scp914Events.ProcessingInventoryItem(held);
        Check(!held.IsAllowed && !floor.IsAllowed,"914");
        panel.Tick(35);
        Check(!Frozen(a) && fpc.JumpSpeed==5 && fpc.Motor.Lock==null,"restored");
        owner=humans.First(p=>!owners.Contains(p));
        var pick = new PlayerPickingUpItemEventArgs{Player=owner,Pickup=drop};
        PlayerEvents.PickingUpItem(pick);
        var blocked = new PlayerPickingUpItemEventArgs{Player=owner,Pickup=ordinary};
        PlayerEvents.PickingUpItem(blocked);
        Check(pick.IsAllowed && !blocked.IsAllowed,"transfer only registered");
        drop.Destroy();
        gun=new FirearmItem{Type=drop.Type,Serial=serial};
        owner.Items.Add(gun);
        owner.CurrentItem=gun;
        PlayerEvents.ChangedItem(new(){Player=owner,NewItem=gun});
        Check(panel.Hud(owner,110).Contains("1/2") && panel.Hud(owner,110).Contains("01:20"),"floor timer");
        Time.realtimeSinceStartupAsDouble=110;
        items.Tick(110,humans);
        Check(gun.Cocked,"automatic rearm");
        Fire(110,a,5.01f);
        Check(!Frozen(a) && panel.Hud(owner,110).Contains("MISSED") && panel.Hud(owner,110).Contains("0/2"),"range");
        Fire(280,a,5,true);
        Check(!Frozen(a),"nearer door blocks valid target");
        Fire(281,owners[1]);
        Check(panel.Hud(owner,281).Contains("0/2") && !Frozen(owners[1]),"wall and human");
        Fire(500,a);
        Fire(501,b);
        panel.Tick(515);
        Check(!Frozen(a) && Frozen(b),"independent timers");
        PlayerEvents.Left(new(){Player=b});
        Check(!Frozen(b),"disconnect");
        Fire(800,a);
        PlayerEvents.ChangedRole(new(){Player=a});
        Check(!Frozen(a),"role change");
        Fire(801,b);
        PlayerEvents.Death(new(){Player=b});
        Check(!Frozen(b),"death");
        a.EnableEffect<Ensnared>(1,60,false);
        Fire(1000,a);
        Fire(1001,b);
        items.Stop();
        items.Stop();
        Check(Frozen(a) && !Frozen(b) && !panel.Registered(gun.Type,serial) &&
            !owner.Items.Contains(gun) && PlayerEvents.DryFiredWeapon==null && Scp939Events.Attacking==null,"cleanup, foreign effect");
        config.StunnerEnabled=false;
        items.Start(humans);
        Check(PlayerEvents.DryFiredWeapon==null && humans.All(p=>p.Items.Count==2),"disabled");
        items.Stop();
        Player.List.Clear();
        Physics.Hits=[];
        Console.WriteLine("Blackout Stunner kits, transfers, shots, effects, serial timers and cleanup OK");
    }
}
