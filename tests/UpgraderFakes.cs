using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp914Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerStatsSystem;
using Scp914;
using UnityEngine;
using Interactables.Interobjects.DoorUtils;

enum ItemCategory { None, Medical, Firearm }
namespace InventorySystem.Configs { static class InventoryLimits { public static sbyte Limit=8; public static sbyte GetCategoryLimit(ItemCategory category,ReferenceHub hub)=>Limit; } }
namespace InventorySystem
{
    static class InventoryItemLoader
    {
        public static Dictionary<ItemType,Items.ItemBase> AvailableItems=Enum.GetValues<ItemType>()
            .Where(t=>t!=ItemType.None && t!=ItemType.DebugRagdollMover).ToDictionary(t=>t,t=>new Items.ItemBase{ItemTypeId=t});
    }
}
namespace UnityEngine
{
    struct Quaternion { public static Quaternion identity=>default; }
    partial class Collider { public DoorVariant DoorTarget; public T GetComponentInParent<T>() where T:class=>DoorTarget as T; }
}
namespace CustomPlayerEffects { class Invisible:Effect {} class Invigorated:Effect {} }
namespace PlayerStatsSystem
{
    class DamageHandlerBase {}
    class WarheadDamageHandler:DamageHandlerBase {}
    class UniversalDamageHandler:DamageHandlerBase { public byte TranslationId; }
    record struct DeathTranslation(byte Id);
    static class DeathTranslations { public static DeathTranslation Warhead=new(1),Decontamination=new(2); }
}
namespace Scp914
{
    enum Scp914KnobSetting { Rough,Coarse,OneToOne,Fine,VeryFine }
    class Scp914Controller { public static Scp914Controller Singleton=new(); public float RemainingCooldown=3; public bool IsUpgrading=true; }
}
namespace LabApi.Features.Wrappers
{
    partial class Item { public static Item Get(InventorySystem.Items.ItemBase item)=>item.Wrapped; public InventorySystem.Items.ItemBase Base=>new(){ItemTypeId=Type,ItemSerial=Serial}; public ItemCategory Category=>Base.Category; }
    partial class Player
    {
        public string Nickname=>"Player"+PlayerId;
        public bool IsInventoryFull=>Items.Count>=8;
        public float StaminaRemaining;
        public static Item MakeItem(ItemType type)=>type.ToString().StartsWith("Gun")?new FirearmItem():
            type==ItemType.MicroHID?new MicroHIDItem():type==ItemType.Flashlight?new FlashlightItem():new Item();
        public Item AddItem(Pickup pickup)
        {
            if(IsInventoryFull || pickup.IsDestroyed)return null;
            var item=MakeItem(pickup.Type);
            item.Type=pickup.Type;item.Serial=pickup.Serial;Items.Add(item);
            InventorySystem.InventoryExtensions.OnItemAdded?.Invoke(ReferenceHub,new(){ItemTypeId=item.Type,ItemSerial=item.Serial,Wrapped=item},null);
            return item;
        }
    }
    partial class Pickup
    {
        public static bool RejectCreation;
        public static Pickup Create(ItemType type,Vector3 p,Quaternion q,Vector3 scale,bool spawn)
        {
            if(RejectCreation || !InventorySystem.InventoryItemLoader.AvailableItems.ContainsKey(type))return null;
            var result=type.ToString().StartsWith("Ammo")?new AmmoPickup():type==ItemType.SCP330?new Scp330Pickup():new Pickup();
            result.Type=type;result.Position=p;result.Serial=++Player.serial;result.IsSpawned=spawn;List.Add(result);return result;
        }
        public void Spawn()=>IsSpawned=true;
    }
    class Scp330Pickup:Pickup { public List<InventorySystem.Items.Usables.Scp330.CandyKindID> Candies=new(); }
    class AmmoPickup:Pickup { public ushort Ammo; }
    class MicroHIDItem:Item { public float Energy=1;public bool IsBroken; }
    partial class Door
    {
        public static Door Get(DoorVariant door)=>door as Door;
        public virtual void Lock(DoorLockReason bit,bool enabled)=>ServerChangeLock(bit,enabled);
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    class PlayerShotWeaponEventArgs:WeaponArgs {}
    class PlayerDyingEventArgs:PlayerHurtEventArgs {}
}
namespace LabApi.Events.Arguments.Scp914Events
{
    class Scp914ActivatedEventArgs:ActionArgs {}
    class Scp914ProcessingPlayerEventArgs:ActionArgs {public Scp914KnobSetting KnobSetting;public Vector3 NewPosition;}
}
namespace LabApi.Events.Arguments.Scp049Events { class Scp049AttackingEventArgs:ActionArgs {} }
namespace LabApi.Events.Arguments.Scp096Events { class Scp096ChargingEventArgs:ActionArgs {} }
namespace LabApi.Events.Arguments.Scp106Events { class Scp106TeleportingPlayerEvent:ActionArgs {} }
namespace LabApi.Events.Arguments.Scp106Events { class Scp106UsingHunterAtlasEventArgs:ActionArgs {} }
namespace LabApi.Events.Arguments.Scp106Events { class Scp106ChangingStalkModeEventArgs:ActionArgs {} }
namespace LabApi.Events.Arguments.Scp173Events { class Scp173TeleportingEventArgs:ActionArgs {} }
namespace LabApi.Events.Arguments.Scp173Events { class Scp173SnappingEventArgs:ActionArgs {} }
namespace LabApi.Events.Handlers
{
    static partial class PlayerEvents
    {
        public static Action<PlayerShotWeaponEventArgs> ShotWeapon;
        public static Action<PlayerDyingEventArgs> Dying;
    }
    static partial class Scp914Events
    {
        public static Action<Scp914ActivatedEventArgs> Activated;
        public static Action<Scp914ProcessingPlayerEventArgs> ProcessingPlayer;
    }
    static class Scp049Events { public static Action<LabApi.Events.Arguments.Scp049Events.Scp049AttackingEventArgs> Attacking; }
    static class Scp096Events { public static Action<LabApi.Events.Arguments.Scp096Events.Scp096ChargingEventArgs> Charging; }
    static class Scp106Events { public static Action<LabApi.Events.Arguments.Scp106Events.Scp106TeleportingPlayerEvent> TeleportingPlayer; public static Action<LabApi.Events.Arguments.Scp106Events.Scp106UsingHunterAtlasEventArgs> UsingHunterAtlas; public static Action<LabApi.Events.Arguments.Scp106Events.Scp106ChangingStalkModeEventArgs> ChangingStalkMode; }
    static class Scp173Events { public static Action<LabApi.Events.Arguments.Scp173Events.Scp173TeleportingEventArgs> Teleporting; public static Action<LabApi.Events.Arguments.Scp173Events.Scp173SnappingEventArgs> Snapping; }
}

namespace InventorySystem.Items.Usables.Scp330 { enum CandyKindID { Blue } }
