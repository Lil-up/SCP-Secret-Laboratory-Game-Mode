// Extra game boundaries for running the real Blackout module in cross-mode tests.
using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.Scp914Events;
using LabApi.Events.Arguments.WarheadEvents;
using InventorySystem.Items;
using InventorySystem.Items.Pickups;

namespace InventorySystem.Items { class ItemBase { public object PickupDropModel=new(); public bool AllowEquip=>true; public bool CountsTowardsCategoryLimit=>true; public ItemCategory Category=>ItemCategory.Medical; public LabApi.Features.Wrappers.Item Wrapped; public ItemType ItemTypeId {get;set;} public ushort ItemSerial {get;set;} } }
namespace InventorySystem.Items.Pickups { class ItemPickupBase {} }
namespace InventorySystem
{
    static class InventoryExtensions
    {
        public static Action<ReferenceHub,ItemBase,ItemPickupBase> OnItemAdded, OnItemRemoved;
    }
    static class Inventory { public static Action<ReferenceHub> OnAmmoModified; }
}
namespace LabApi.Features.Wrappers
{
    partial class Player
    {
        public static Player Get(uint id) => List.Find(p => p.PlayerId == id);
        public Dictionary<int,int> Ammo = new();
        public void RemoveItem(Item item) => Items.Remove(item);
        public void ClearAmmo() => Ammo.Clear();
    }
    partial class Generator
    {
        public static List<Generator> List = [new(),new(),new()];
        public bool Engaged {get;set;}
    }
    partial class Pickup { public static Pickup Get(Pickup p) => p; }
    class Locker
    {
        public static Locker[] List => [];
        public Locker[] Chambers => [];
        public Locker Base => this;
        public Pickup[] Content => [];
        public Pickup[] ToBeSpawned => [];
        public void RemoveItem(Pickup p) {}
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    class PlayerInteractingWarheadLeverEventArgs : ActionArgs {}
    class PlayerUnlockingWarheadButtonEventArgs : ActionArgs {}
    class PlayerThrowingProjectileEventArgs : ActionArgs {}
    class PlayerInteractingScp330EventArgs : ActionArgs {}
    class PlayerFlippingCoinEventArgs : ActionArgs { public Item CoinItem {get;set;} }
    class PlayerDroppingItemEventArgs : ActionArgs { public Item Item {get;set;} }
    class PlayerChangedItemEventArgs : ActionArgs { public Item OldItem {get;set;} public Item NewItem {get;set;} }
}
namespace LabApi.Events.Arguments.ServerEvents
{
    class ItemSpawningEventArgs : ActionArgs { public ItemType ItemType {get;set;} }
    class PickupCreatedEventArgs { public Pickup Pickup {get;set;} }
    class GeneratorActivatedEventArgs { public Generator Generator {get;set;} }
}
namespace LabApi.Events.Arguments.Scp914Events
{
    class Scp914ProcessingInventoryItemEventArgs : ActionArgs { public Item Item {get;set;} }
    class Scp914ProcessingPickupEventArgs : ActionArgs { public Pickup Pickup {get;set;} }
}
namespace LabApi.Events.Arguments.WarheadEvents { class WarheadDetonatingEventArgs : ActionArgs {} }
namespace LabApi.Events.Handlers
{
    static partial class ServerEvents
    {
        public static Action<ItemSpawningEventArgs> ItemSpawning;
        public static Action<PickupCreatedEventArgs> PickupCreated;
        public static Action<GeneratorActivatedEventArgs> GeneratorActivated;
    }
    static partial class PlayerEvents
    {
        public static Action<PlayerInteractingWarheadLeverEventArgs> InteractingWarheadLever;
        public static Action<PlayerUnlockingWarheadButtonEventArgs> UnlockingWarheadButton;
        public static Action<PlayerThrowingProjectileEventArgs> ThrowingProjectile;
        public static Action<PlayerInteractingScp330EventArgs> InteractingScp330;
        public static Action<PlayerFlippingCoinEventArgs> FlippingCoin;
        public static Action<PlayerDroppingItemEventArgs> DroppingItem;
        public static Action<PlayerChangedItemEventArgs> ChangedItem;
    }
    static partial class WarheadEvents { public static Action<WarheadDetonatingEventArgs> Detonating; }
    static partial class Scp914Events
    {
        public static Action<Scp914ProcessingInventoryItemEventArgs> ProcessingInventoryItem;
        public static Action<Scp914ProcessingPickupEventArgs> ProcessingPickup;
    }
}

namespace Interactables.Interobjects
{
    enum ElevatorGroup { GateA01, GateA02, GateB, LczA01, LczA02, LczB01, LczB02, Scp049, Nuke01, Nuke02, ServerRoom }
}
namespace Interactables.Interobjects.DoorUtils
{
    [Flags] enum DoorLockReason { None=0, AdminCommand=8, SpecialDoorFeature=64, NoPower=128 }
}
namespace LabApi.Features.Wrappers
{
    using Interactables.Interobjects;
    using Interactables.Interobjects.DoorUtils;
    class ElevatorDoor() : Door(0)
    {
        public new bool IsDestroyed {get;set;}
        static uint nextId;
        public new Mirror.NetworkIdentity Base {get;} = new(){netId=++nextId};
        public new DoorLockReason LockReason {get;set;}
        public override ushort ActiveLocks=>(ushort)LockReason;
        public override void Lock(DoorLockReason bit, bool enabled) => LockReason = enabled ? LockReason | bit : LockReason & ~bit;
    }
    class Elevator(ElevatorGroup group)
    {
        public static List<Elevator> List = new();
        public ElevatorGroup Group => group;
        public ElevatorDoor[] Doors {get;} = [new(),new()];
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    class PlayerInteractingElevatorEventArgs : ActionArgs { public Elevator Elevator {get;set;} }
}
namespace LabApi.Events.Handlers
{
    static partial class PlayerEvents
    {
        public static Action<PlayerInteractingElevatorEventArgs> InteractingElevator;
    }
}
namespace Mirror
{
    class Coordinator { public byte ComponentIndex => 2; }
    static class Extensions
    {
        public static int GetStableHashCode(string name)
        {
            int hash=23;
            foreach (var c in name) hash=unchecked(hash*31+c);
            return hash;
        }
    }
    record struct CommandMessage(uint netId, byte componentIndex, ushort functionHash, ArraySegment<byte> payload);
    static class NetworkDiagnostics
    {
        public record struct MessageInfo(object message);
        public static Action<MessageInfo> InMessageEvent;
    }
}
namespace Interactables
{
    class InteractableCollider
    {
        public UnityEngine.Transform transform = new();
        public static bool TryGetCollider(Mirror.NetworkIdentity door, byte id, out InteractableCollider collider)
        {
            collider = new Interobjects.ElevatorPanel();
            return id==5;
        }
    }
}
namespace Interactables.Interobjects { class ElevatorPanel : InteractableCollider {} }
