using System;
using System.Linq;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp079Events;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.Subroutines;
using UnityEngine;

namespace MapGeneration.Distributors
{
    class Scp079Generator
    {
        public float _currentTime=0;
        public Transform transform=new();
    }
}
namespace LabApi.Features.Wrappers
{
    partial class Generator
    {
        public bool Activating, ActivationReady;
        public float TotalActivationTime=90;
        public short RemainingTime => (short)(90-Base._currentTime);
        public MapGeneration.Distributors.Scp079Generator Base=new();
    }
    partial class Player { public Room Room=>Room.GetRoomAtPosition(Position); }
    class Ragdoll
    {
        public static List<Ragdoll> List=new();
        public bool IsDestroyed,IsConsumed;
        public RoleTypeId Role=RoleTypeId.ClassD;
        public Ragdoll Base=>this;
        public Transform transform=new();
        public Ragdoll Info=>this;
        public float ExistenceTime=>0;
        public ReferenceHub OwnerHub;
        public Vector3 Position;
        public void Destroy()=>IsDestroyed=true;
    }
    partial class Door
    {
        public bool IsOpened;
        public Door Base=>this;
        public Interactables.Interobjects.DoorUtils.DoorLockReason LockReason=0;
        public override ushort ActiveLocks => (ushort)LockReason;
        public override bool TargetState => IsOpened;
        public override bool NetworkTargetState {get=>IsOpened;set=>IsOpened=value;}
        public override void ServerChangeLock(Interactables.Interobjects.DoorUtils.DoorLockReason bit,bool on) => LockReason=on?LockReason|bit:LockReason&~bit;
        public void ServerInteract(ReferenceHub hub,byte id)
        {
            var ev=new PlayerInteractingDoorEventArgs{Player=hub.Player,Door=this};
            LabApi.Events.Handlers.PlayerEvents.InteractingDoor?.Invoke(ev);
            if(ev.IsAllowed && ev.CanOpen) IsOpened=!IsOpened;
        }
    }
    class CheckpointDoor(int index):Door(index) { public bool IsSubOpened=>IsOpened; public Door[] SubDoors=>[]; }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
}
namespace LabApi.Events.Arguments.Scp079Events
{
    class Scp079RecontainingEventArgs:ActionArgs {}
    class Scp079LockingDoorEventArgs:ActionArgs {}
    class Scp079LockingDownRoomEventArgs:ActionArgs {}
    class Scp079UsingTeslaEventArgs:ActionArgs {}
    class Scp079PingingEventArgs:ActionArgs {}
    class Scp079BlackingOutRoomEventsArgs:ActionArgs {}
    class Scp079BlackingOutZoneEventArgs:ActionArgs {}
}
namespace LabApi.Events.Handlers
{
    static class Scp079Events
    {
        public static Action<Scp079RecontainingEventArgs> Recontaining;
        public static Action<Scp079LockingDoorEventArgs> LockingDoor;
        public static Action<Scp079LockingDownRoomEventArgs> LockingDownRoom;
        public static Action<Scp079UsingTeslaEventArgs> UsingTesla;
        public static Action<Scp079PingingEventArgs> Pinging;
        public static Action<Scp079BlackingOutRoomEventsArgs> BlackingOutRoom;
        public static Action<Scp079BlackingOutZoneEventArgs> BlackingOutZone;
    }
}
namespace PlayerRoles.Subroutines
{
    public class SubroutineBase
    {
        public bool enabled=true;
        public GameObject gameObject=new();
        public virtual void ServerProcessCmd(Mirror.NetworkReader reader) {}
    }
    class Module
    {
        public SubroutineBase[] AllSubroutines;
        public bool TryGetSubroutine<T>(out T value) where T:SubroutineBase
        {
            value=AllSubroutines.OfType<T>().FirstOrDefault();
            return value!=null;
        }
    }
}
namespace PlayerRoles.PlayableScps.Scp079
{
    class Scp079ScannerTracker:SubroutineBase {}
    class Scp079TierManager:SubroutineBase { public int TotalExp; public int[] AbsoluteThresholds=[10,20,30,40]; }
    class Scp079AuxManager:SubroutineBase { public float CurrentAux,MaxAux=200; }
    class Scp079ElevatorStateChanger:SubroutineBase
    {
        public int Calls;
        public override void ServerProcessCmd(Mirror.NetworkReader reader) { reader.ReadByte(); Calls++; }
    }
    class Scp079Recontainer
    {
        readonly HashSet<Interactables.Interobjects.DoorUtils.DoorVariant> _lockedDoors=new();
        public HashSet<Interactables.Interobjects.DoorUtils.DoorVariant> Locked=>_lockedDoors;
    }
    class Scp079Role
    {
        public Module SubroutineModule=new(){AllSubroutines=[new Scp079ScannerTracker(),new Scp079TierManager(),
            new Scp079AuxManager(),new Scp079ElevatorStateChanger()]};
    }
}

namespace UnityEngine
{
    public class GameObject { public T AddComponent<T>() where T:new()=>new T(); }
    static class Object
    {
        public static object SceneObject;
        public static T FindAnyObjectByType<T>() where T:class => SceneObject as T;
        public static void Destroy(object obj) {}
    }
}
namespace Mirror
{
    public class NetworkReader(byte[] data)
    {
        public int Position;
        public int Remaining=>data.Length-Position;
        public byte ReadByte()=>data[Position++];
    }
}
namespace Interactables.Interobjects
{
    static class ElevatorDoor
    {
        public static List<LabApi.Features.Wrappers.ElevatorDoor> GetDoorsForGroup(ElevatorGroup group) =>
            Elevator.List.Where(e=>e.Group==group).SelectMany(e=>e.Doors).ToList();
    }
}
namespace Interactables.Interobjects.DoorUtils
{
    abstract class DoorVariant
    {
        public abstract ushort ActiveLocks {get;}
        public abstract bool TargetState {get;}
        public abstract bool NetworkTargetState {get;set;}
        public abstract void ServerChangeLock(DoorLockReason bit,bool on);
    }
}
