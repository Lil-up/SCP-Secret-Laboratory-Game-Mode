using System;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp079Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader;
using PlayerRoles;
using PlayerRoles.PlayableScps.Scp079;
using UnityEngine;
using UserSettings.ServerSpecific;
using VoiceChat;
using WWQ;
using WWQ.Modes.Blackout;
using WWQ.Modes.Blackout.Support;
using Sync=UserSettings.ServerSpecific.ServerSpecificSettingsSync;

internal static class SupportTests
{
    static void Check(bool ok,string name)
    {
        if (!ok) throw new Exception("Facility Support: "+name);
    }
    static void Press(Player p,int number,bool release=true)
    {
        var key=Sync.DefinedSettings.OfType<SSKeybindSetting>().Single(k=>k.SettingId==731120+number);
        key.SyncIsPressed=true;
        Sync.ServerOnSettingValueReceived(p.ReferenceHub,key);
        if (!release) return;
        key.SyncIsPressed=false;
        Sync.ServerOnSettingValueReceived(p.ReferenceHub,key);
    }
    static Ragdoll Kill(Player p)
    {
        var old=p.Role;
        var body=new Ragdoll{OwnerHub=p.ReferenceHub,Position=Vector3.zero,Role=old};
        Ragdoll.List.Add(body);
        p.ClearInventory(); p.CurrentItem=null; p.Role=RoleTypeId.Spectator;
        PlayerEvents.ChangedRole(new(){Player=p});
        PlayerEvents.Death(new(){Player=p,OldRole=old});
        return body;
    }
    static PlayerReceivingVoiceMessageEventArgs Voice(Player from,Player to,VoiceChatChannel channel=VoiceChatChannel.None,bool allowed=true)
    {
        var ev=new PlayerReceivingVoiceMessageEventArgs{Player=to,Sender=from,IsAllowed=allowed};
        ev.Message.Channel=channel;
        PlayerEvents.ReceivingVoiceMessage(ev);
        return ev;
    }
    static BlackoutMode Start(int n,SupportConfig config,out Player[] people)
    {
        Ragdoll.List.Clear(); GameCore.RoundStart.singleton=new(); Player.List.Clear(); Pickup.List.Clear();
        Generator.List=[new(),new(),new()];
        ConfigurationLoader.SupportOverride=config;
        ConfigurationLoader.BlackoutOverride=new(){StunnerPercentage=100};
        var mode=new BlackoutMode(new Manual());
        ConfigurationLoader.SupportOverride=null; ConfigurationLoader.BlackoutOverride=null;
        people=Enumerable.Range(1,n+1).Select(i=>new Player(i){
            Role=i<=n?RoleTypeId.ClassD:RoleTypeId.Scp939,Health=100,MaxHealth=100,SimulateRoles=true}).ToArray();
        mode.Start(people);
        return mode;
    }
    static void Step(BlackoutMode m,float seconds=1.1f)
    {
        Time.realtimeSinceStartup+=seconds; Time.realtimeSinceStartupAsDouble+=seconds; m.Tick();
    }
    internal static void Run()
    {
        var c=new SupportConfig{FacilitySupportEnabled=true};
        for(int n=1;n<=255;n++) Check(c.Limit(n)==Math.Min(4,n/3),"initial slots "+n);
        Check(c.Valid() && !new SupportConfig{AbilityRange=float.NaN}.Valid() &&
            !new SupportConfig{HelperThresholds=[3,6,6,12]}.Valid() &&
            !new SupportConfig{MedicInventory=["GunCOM15"]}.Valid() &&
            !new SupportConfig{AbilityKeys=["J","K","K"]}.Valid(),"config validation");
        var charges=new StunnerCharges(new BlackoutConfig(),0);
        charges.Spend(10,true); charges.Spend(20,true);
        Check(charges.Supply(30) && charges.Count==1 && charges.Next==100,
            "Electrician preserves prior recharge deadline");
        Check(charges.Supply(31) && !charges.Supply(32) && charges.Count==2 && charges.Next==0,
            "Electrician charge cap and deadline");
        var foreign=new SSGroupHeader(909,"foreign");
        Sync.DefinedSettings=[foreign];
        var mode=Start(3,new(),out var a);
        Kill(a[0]); Step(mode);
        Check(a[0].Role==RoleTypeId.Spectator && Sync.DefinedSettings.Length==1 &&
            PlayerEvents.ReceivingVoiceMessage==null,"disabled mode");
        mode.Stop();
        var gate=new Elevator(Interactables.Interobjects.ElevatorGroup.GateA01); Elevator.List.Add(gate);
        mode=Start(12,c,out a);
        var op=a[0]; var eng=a[1]; var supplier=a[2]; var elec=a[3]; var medic=a[4]; var dog=a.Last();
        Kill(op); Check(op.Role==RoleTypeId.Spectator,"deferred Operator");
        Step(mode); Check(op.Role==RoleTypeId.Scp079 && Sync.DefinedSettings.Length==10,"first death Operator");
        var subs=((Scp079Role)op.RoleBase).SubroutineModule.AllSubroutines;
        var scanner=subs.OfType<Scp079ScannerTracker>().Single();
        Check(!scanner.enabled && subs.OfType<Scp079TierManager>().Single().TotalExp==40 &&
            subs.OfType<Scp079AuxManager>().Single().CurrentAux==200,"tier, power and scanner");
        var nativeRecontainer=new Scp079Recontainer();
        UnityEngine.Object.SceneObject=nativeRecontainer;
        var poweredDoor=new Door(0){IsOpened=true};
        var foreignPower=new Door(1);
        foreignPower.LockReason=Interactables.Interobjects.DoorUtils.DoorLockReason.NoPower;
        Door.Replacement=[poweredDoor,foreignPower];
        var guard=new Scp079RecontainingEventArgs{Player=op}; Scp079Events.Recontaining(guard);
        nativeRecontainer.Locked.UnionWith(new[]{poweredDoor,foreignPower});
        poweredDoor.IsOpened=false;
        poweredDoor.LockReason=Interactables.Interobjects.DoorUtils.DoorLockReason.NoPower;
        Step(mode);
        Check(poweredDoor.IsOpened && poweredDoor.LockReason==0 && foreignPower.LockReason!=0 &&
            nativeRecontainer.Locked.Count==0,"native overcharge reconciliation");
        Door.Replacement=null; UnityEngine.Object.SceneObject=null;
        var ping=new Scp079PingingEventArgs{Player=op}; Scp079Events.Pinging(ping);
        var tesla=new Scp079UsingTeslaEventArgs{Player=op}; Scp079Events.UsingTesla(tesla);
        var dark=new Scp079BlackingOutRoomEventsArgs{Player=op}; Scp079Events.BlackingOutRoom(dark);
        var zone=new Scp079BlackingOutZoneEventArgs{Player=op}; Scp079Events.BlackingOutZone(zone);
        var down=new Scp079LockingDownRoomEventArgs{Player=op}; Scp079Events.LockingDownRoom(down);
        var blocked=new Scp079LockingDoorEventArgs{Player=op}; Scp079Events.LockingDoor(blocked);
        Check(!guard.IsAllowed && !ping.IsAllowed && !tesla.IsAllowed && !dark.IsAllowed &&
            !zone.IsAllowed && !down.IsAllowed && !blocked.IsAllowed,"Operator restrictions");
        var door=new Door(0); door.ServerInteract(op.ReferenceHub,0); door.ServerInteract(op.ReferenceHub,0);
        Check(door.IsOpened,"open only");
        door.IsOpened=false; door.IsLocked=true; door.ServerInteract(op.ReferenceHub,0);
        Check(!door.IsOpened,"admin lock");
        var call=new PlayerInteractingElevatorEventArgs{Player=op,Elevator=gate}; PlayerEvents.InteractingElevator(call);
        Check(!call.IsAllowed && gate.Doors.All(d=>d.LockReason!=0),"Operator surface lock");
        var remote=subs.OfType<SupportElevatorGuard>().Single();
        var request=new Mirror.NetworkReader([(byte)gate.Group]);
        remote.ServerProcessCmd(request);
        Check(request.Position==0,"remote surface block");
        Kill(eng); Kill(supplier); Kill(elec); Kill(medic); Step(mode);
        Check(eng.Hint.Contains("AVAILABLE"),"menu");
        Press(eng,1); Press(supplier,1);
        Check(eng.Role==RoleTypeId.Scientist && eng.Health==75 && eng.Items.Count==2 &&
            supplier.Role==RoleTypeId.Spectator,"exclusive Engineer");
        supplier.RefuseSwitch=true; Press(supplier,2); supplier.RefuseSwitch=false;
        Press(supplier,2); Press(elec,3); Press(medic,4);
        Check(supplier.Items.Count==7 && supplier.Health==80 && elec.Items.Count==2 &&
            medic.Items.Count==7 && medic.Health==80,"full kits after failed reservation");
        var late=new Player(35); Press(late,1); Check(late.Role==RoleTypeId.Spectator,"late visitor rejected");
        Check(Voice(eng,op).Message.Channel==VoiceChatChannel.RoundSummary &&
            Voice(op,eng).Message.Channel==VoiceChatChannel.RoundSummary &&
            Voice(eng,medic).Message.Channel==VoiceChatChannel.RoundSummary &&
            !Voice(op,dog).IsAllowed && !Voice(dog,op).IsAllowed && !Voice(op,op).IsAllowed &&
            !Voice(eng,medic,VoiceChatChannel.None,false).IsAllowed &&
            Voice(op,a[6],VoiceChatChannel.Proximity).Message.Channel==VoiceChatChannel.Proximity &&
            Voice(eng,a[6],VoiceChatChannel.Proximity).Message.Channel==VoiceChatChannel.Proximity,"voice");
        var g=Generator.List[0]; g.Base.transform.position=eng.Position; g.Activating=g.ActivationReady=true;
        Step(mode); g.Base._currentTime=2; Step(mode,2);
        Check(g.Base._currentTime==3 && !g.Engaged,"1.5x native progression");
        eng.Position=Vector3.up; g.Base._currentTime=4; Step(mode);
        Check(g.Base._currentTime==4,"range");
        g.Activating=false;
        var cp=new CheckpointDoor(0); Door.Replacement=[cp];
        Press(eng,6); Check(cp.IsOpened,"checkpoint");
        cp.IsOpened=false; Press(eng,6); Check(!cp.IsOpened,"checkpoint cooldown"); Door.Replacement=null;
        Press(supplier,6); Check(supplier.Items.Count==7,"supply not ready");
        elec.Position=Vector3.up; Press(elec,6); Check(Map.RoomLights[0].LightsEnabled,"emergency light");
        elec.Position=new(30,1,0); Step(mode,10); Check(Map.RoomLights[0].LightsEnabled,"light stays in room");
        Step(mode,11); Check(!Map.RoomLights[0].LightsEnabled,"light expires");
        var owner=a[6]; var gun=owner.Items.OfType<FirearmItem>().Single();
        var pickup=new PlayerPickingUpItemEventArgs{Player=elec,Pickup=new(){Type=gun.Type,Serial=gun.Serial}};
        PlayerEvents.PickingUpItem(pickup); Check(!pickup.IsAllowed,"support cannot pick up Stunner");
        owner.CurrentItem=gun; PlayerEvents.DryFiredWeapon(new(){Player=owner,FirearmItem=gun});
        Step(mode); Check(owner.Hint.Contains("1/2"),"shot used charge");
        Press(elec,7); elec.Position=owner.Position; Press(elec,7); Step(mode);
        Check(owner.Hint.Contains("2/2"),"stunner refill after invalid target");
        var light=new FlashlightItem{Type=ItemType.Flashlight,Serial=45001,IsEmitting=true};
        owner.CurrentItem=light; owner.Items.Add(light);
        Step(mode); Step(mode,70); Press(elec,8); Step(mode);
        Check(owner.Hint.Contains("99%"),"flashlight refill");
        Step(mode,30); Press(supplier,6,false); Check(supplier.Items.Count==8,"supplier battery");
        supplier.Items.RemoveAt(7); Step(mode,121); Press(supplier,6); Check(supplier.Items.Count==7,"held key ignored");
        Press(supplier,6); Check(supplier.Items.Count==8,"release enables next use");
        medic.Position=eng.Position; eng.Health=10; medic.Health=20;
        // Keep other patients out of the range of the Medic.
        Press(medic,6); Press(medic,6); Check(eng.Health==50 && medic.Health==20,"heal and cooldown");
        Kill(eng); Press(eng,1); Check(eng.Role==RoleTypeId.Spectator,"no second support life");
        Kill(a[5]); Press(a[5],1); Check(a[5].Role==RoleTypeId.Scientist,"replacement");
        Kill(a[7]); PlayerEvents.Left(new(){Player=op}); Step(mode);
        Check(scanner.enabled && a[7].Role==RoleTypeId.Scp079,"Operator handover");
        Kill(dog); foreach(var gen in Generator.List) gen.Engaged=true; Step(mode);
        Check(Generator.List.All(x=>!x.Engaged) && gate.Doors.All(d=>d.LockReason!=0),"no auto power");
        foreach(var gen in Generator.List) { gen.Engaged=true; ServerEvents.GeneratorActivated(new(){Generator=gen}); }
        var escape=new PlayerEscapingEventArgs{Player=medic}; PlayerEvents.Escaping(escape);
        Check(!escape.IsAllowed && gate.Doors.All(d=>d.LockReason==0),"no helper escape after 3/3");
        remote=((Scp079Role)a[7].RoleBase).SubroutineModule.AllSubroutines.OfType<SupportElevatorGuard>().Single();
        gate.Doors[0].LockReason=Interactables.Interobjects.DoorUtils.DoorLockReason.AdminCommand;
        request=new Mirror.NetworkReader([(byte)gate.Group]); remote.ServerProcessCmd(request);
        Check(request.Position==0,"single admin-locked landing blocks Operator");
        gate.Doors[0].LockReason=0;
        remote.ServerProcessCmd(request);
        Check(request.Position==1,"native call after power");
        mode.Stop(); mode.Stop(); Elevator.List.Clear();
        Check(Scp079Events.Recontaining==null && PlayerEvents.ReceivingVoiceMessage==null &&
            Sync.DefinedSettings.SequenceEqual(new[]{foreign}) && Sync.ServerOnSettingValueReceived==null,"cleanup");
        Rescue();
        Round.Ends=0;
        Console.WriteLine("Facility Support roles, SSS, abilities, voice, Operator, power, revival, Last Chance and cleanup OK");
    }
    static void Rescue()
    {
        var c=new SupportConfig{FacilitySupportEnabled=true,OperatorEnabled=false};
        var mode=Start(3,c,out var a);
        var medic=a[0]; Kill(medic); Step(mode);
        Press(medic,4); Check(medic.Role==RoleTypeId.Scientist && Scp079Events.Recontaining==null,"independent Medic");
        medic.Position=Vector3.up;
        var body=Kill(a[1]); Press(a[1],5); Step(mode);
        Check(a[1].Role==RoleTypeId.Spectator,"spectator choice");
        var last=Kill(a[2]); Step(mode);
        Check(medic.Hint.Contains("LAST CHANCE"),"final death grace period");
        a[2].RefuseSwitch=true; Press(medic,7);
        Check(!last.IsDestroyed && a[2].Role==RoleTypeId.Spectator,"failed revival not consumed");
        // Only the last casualty qualifies while there are no survivors.
        a[2].RefuseSwitch=false; Press(medic,7); Step(mode);
        Check(last.IsDestroyed && !body.IsDestroyed && a[2].Role==RoleTypeId.ClassD &&
            a[2].Health==50 && a[2].Items.Count==0 && a[2].Hint.Contains("LAST SURVIVOR"),"successful last chance");
        Kill(a[2]); Press(medic,7); Check(a[2].Role==RoleTypeId.Spectator,"one revive per round");
        mode.Stop();
        mode=Start(3,c,out a);
        Kill(a[0]); Step(mode); Press(a[0],4);
        a[0].Position=Vector3.up;
        Kill(a[1]); var missing=Kill(a[2]); missing.IsConsumed=true; Step(mode);
        Check(!Round.IsLocked,"unavailable body ends round");
        mode.Stop();
        mode=Start(3,c,out a);
        Kill(a[0]); Step(mode); Press(a[0],4); Kill(a[1]); Press(a[1],1);
        Check(a[1].Role==RoleTypeId.Spectator,"physical slot cap");
        Kill(a[2]); Step(mode,31); Check(!Round.IsLocked,"last chance expires");
        mode.Stop();
        mode=Start(3,c,out a);
        Kill(a[0]); Step(mode); Press(a[0],4); a[0].Position=Vector3.up;
        Kill(a[1]); var lastBody=Kill(a[2]); Step(mode);
        PlayerEvents.Left(new(){Player=a[2]}); Step(mode);
        Check(!Round.IsLocked && !lastBody.IsDestroyed,"disconnect ends last chance");
        mode.Stop();
        mode=Start(3,c,out a);
        Kill(a[0]); Step(mode); Press(a[0],4); Kill(a[1]);
        foreach(var g in Generator.List) { g.Engaged=true; ServerEvents.GeneratorActivated(new(){Generator=g}); }
        PlayerEvents.Escaping(new(){Player=a[2]});
        a[2].Role=RoleTypeId.Spectator; PlayerEvents.Escaped(new(){Player=a[2]}); Step(mode);
        Check(!Round.IsLocked && a[0].Result=="Facility Support victory","escape ends grace and support wins");
        mode.Stop();
        Ragdoll.List.Clear();
    }
}
