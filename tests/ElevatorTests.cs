using System;
using System.Linq;
using Interactables.Interobjects;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader;
using PlayerRoles;
using WWQ;
using Mirror;
using WWQ.Modes.Blackout;
using Reason = Interactables.Interobjects.DoorUtils.DoorLockReason;

internal static class ElevatorTests
{
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Blackout elevators: " + label);
    }

    static bool Call(Player player, Elevator elevator)
    {
        var attempt = new PlayerInteractingElevatorEventArgs { Player=player, Elevator=elevator };
        PlayerEvents.InteractingElevator?.Invoke(attempt);
        return attempt.IsAllowed;
    }

    static void Complete(Generator g)
    {
        g.Engaged = true;
        ServerEvents.GeneratorActivated(new(){Generator=g});
    }

    internal static void Run()
    {
        Player.List.Clear();
        GameCore.RoundStart.singleton = new();
        var human = new Player(1){Role=RoleTypeId.ClassD};
        var other = new Player(2){Role=RoleTypeId.ClassD};
        var dog = new Player(3){Role=RoleTypeId.Scp939};
        Elevator.List = Enum.GetValues<ElevatorGroup>().Select(g=>new Elevator(g)).ToList();
        var gates = Elevator.List.Take(3).ToArray();
        var doors = gates.SelectMany(e=>e.Doors).ToArray();
        doors[0].LockReason = Reason.AdminCommand;
        doors[1].LockReason = Reason.SpecialDoorFeature;
        var mode = new BlackoutMode(new Manual());
        mode.Start([human,other,dog]);
        doors[2].Lock(Reason.AdminCommand,true);
        ServerEvents.GeneratorActivated(new(){Generator=Generator.List[0]}); // interrupted
        Complete(new Generator()); // foreign station
        foreach (var g in Generator.List) g.Engaged=true; // forced recontainment
        mode.Tick();
        Check(Generator.List.All(g=>!g.Engaged),"unconfirmed flags cleared");
        var bytes = new byte[6];
        BitConverter.GetBytes(doors[0].Base.netId).CopyTo(bytes,1);
        var cmd = new CommandMessage(1,2,unchecked((ushort)-1093998769),new ArraySegment<byte>(bytes,1,5));
        var before = human.Result;
        NetworkDiagnostics.InMessageEvent(new(cmd));
        Check(human.Result==before,"unrelated collider");
        bytes[5]=5;
        human.Position=new(0,8,0);
        NetworkDiagnostics.InMessageEvent(new(cmd));
        Check(human.Result==before,"remote panel ignored");
        human.Position=default;
        NetworkDiagnostics.InMessageEvent(new(cmd));
        Check(human.Result=="POWER FAILURE\nElevator unavailable\nGenerators required: 0/3","exterior panel feedback");
        for (int stage=0; stage<=3; stage++)
        {
            if (stage>0)
            {
                var station=Generator.List[stage-1];
                Complete(station);
                Complete(station);
            }
            bool open = stage==3;
            foreach (var gate in gates)
                Check(Call(human,gate)==open && Call(dog,gate)==open,gate.Group+" interaction "+stage);
            foreach (var lift in Elevator.List.Skip(3))
                Check(Call(human,lift) && lift.Doors.All(d=>d.LockReason==0),"internal "+lift.Group);
            if (!open)
            {
                Check(doors.All(d=>(d.LockReason & Reason.SpecialDoorFeature)!=0),"all floor locks "+stage);
                Check(human.Result.EndsWith(stage+"/3"),"failure count "+stage);
                PlayerEvents.Escaped(new(){Player=human});
                Check(human.Role==RoleTypeId.ClassD && !human.Result.Contains("Victory"),"no premature victory");
            }
            else
            {
                Check(NetworkDiagnostics.InMessageEvent==null,"panel observer detached at 3/3");
                Check(doors[0].LockReason==Reason.AdminCommand && doors[1].LockReason==Reason.SpecialDoorFeature &&
                    doors[2].LockReason==Reason.AdminCommand && doors.Skip(3).All(d=>d.LockReason==0),"foreign locks");
                Check(human.Result.Contains("POWER RESTORED") && other.Result.Contains("POWER RESTORED") &&
                    !dog.Result.Contains("Surface elevators"),"targeted restoration");
            }
            var escape = new PlayerEscapingEventArgs{Player=human,NewRole=RoleTypeId.ChaosRifleman};
            PlayerEvents.Escaping(escape);
            var change = new PlayerChangingRoleEventArgs{Player=human,ChangeReason=RoleChangeReason.Escaped,NewRole=escape.NewRole};
            PlayerEvents.ChangingRole(change);
            Check(escape.IsAllowed==open && change.IsAllowed==open,"escape gate "+stage);
            UnityEngine.Time.realtimeSinceStartup+=3;
        }
        var cancelled=new PlayerEscapingEventArgs{Player=other,IsAllowed=false};
        PlayerEvents.Escaping(cancelled);
        Check(!cancelled.IsAllowed,"previous cancellation");
        human.Role=RoleTypeId.Spectator;
        PlayerEvents.Escaped(new(){Player=human});
        Check(human.Result.Contains("Victory"),"escape awarded");
        mode.Stop();
        foreach (var g in Generator.List) g.Engaged=false;
        foreach (var door in doors) door.LockReason=0;
        ConfigurationLoader.BlackoutOverride=new(){LockSurfaceElevators=false};
        mode=new BlackoutMode(new Manual());
        ConfigurationLoader.BlackoutOverride=null;
        human.Role=RoleTypeId.ClassD;
        mode.Start([human,other,dog]);
        var early=new PlayerEscapingEventArgs{Player=human};
        PlayerEvents.Escaping(early);
        Check(!early.IsAllowed && Call(human,gates[0]) && doors.All(d=>d.LockReason==0),"escape independent of lift config");
        mode.Stop();
        ConfigurationLoader.BlackoutOverride=new(){ShowElevatorMessages=false};
        mode=new BlackoutMode(new Manual());
        ConfigurationLoader.BlackoutOverride=null;
        mode.Start([human,other,dog]);
        before=human.Result;
        Check(!Call(human,gates[2]) && human.Result==before && NetworkDiagnostics.InMessageEvent==null,"silent lock");
        mode.Stop();
        Check(doors.All(d=>d.LockReason==0),"stop unlocks");
        Elevator.List.Clear();
        Console.WriteLine("Blackout surface elevator and evacuation tests OK");
    }
}
