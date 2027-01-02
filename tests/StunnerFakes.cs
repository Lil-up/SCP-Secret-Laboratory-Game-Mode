using System;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp939Events;
using LabApi.Features.Wrappers;
using CursorManagement;
using PlayerRoles.FirstPersonControl;
using PlayerRoles.PlayableScps.Scp939;
using UnityEngine;

namespace CursorManagement
{
    enum CursorOverrideMode { Centered }
    interface ICursorOverride { bool LockMovement { get; } CursorOverrideMode CursorOverride { get; } }
}
namespace PlayerRoles.FirstPersonControl
{
    class FirstPersonMovementModule
    {
        public float JumpSpeed = 5;
        public FpcStateProcessor StateProcessor = new();
        public FpcMotor Motor = new();
    }
    class FpcMotor
    {
        public ICursorOverride Lock;
        public Vector3 MoveDirection {get;set;}
        public void RegisterMovementLock(ICursorOverride item) => Lock = item;
        public void UnregisterMovementLock(ICursorOverride item) { if (Lock == item) Lock = null; }
    }
}
namespace PlayerRoles.PlayableScps.Scp939
{
    class Scp939Role : FpcStandardRoleBase { }
    enum Scp939LungeState { None, Triggered }
}
namespace PlayerStatsSystem
{
    class FirearmDamageHandler : DamageHandlerBase { public ItemType WeaponType {get;set;} public NativeFirearm Firearm; public float Damage, DealtHealthDamage; public float TotalDamageDealt=>DealtHealthDamage; }
    class NativeFirearm { public ushort ItemSerial; }
}
namespace CustomPlayerEffects { class Ensnared : Effect {} }
class HitboxIdentity { public ReferenceHub TargetHub {get;set;} }
namespace UnityEngine
{
    partial class Collider
    {
        public HitboxIdentity Target {get;set;}
        public bool TryGetComponent<T>(out T result) where T:class
        {
            result = Target as T;
            return result != null;
        }
    }
    record struct RaycastHit(float distance, Collider collider);
    static partial class Physics
    {
        public static RaycastHit[] Hits = [];
        public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction, float range, int mask,
            QueryTriggerInteraction triggers) => Hits;
    }
    static class LayerMask { public static int GetMask(params string[] layers) => 1; }
}
namespace LabApi.Features.Wrappers
{
    partial class Pickup { public ushort Serial {get;set;} }
    partial class Player
    {
        public Transform Camera = new();
        public object RoleBase = new Scp939Role();
        public void DropItem(Item item) => Items.Remove(item);
    }
    class FirearmItem : Item
    {
        public int StoredAmmo = 10, ChamberedAmmo = 1;
        public bool BoltLocked = true, Cocked;
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    class WeaponArgs : ActionArgs { public FirearmItem FirearmItem {get;set;} }
    class PlayerDryFiredWeaponEventArgs : WeaponArgs {}
    class PlayerReloadingWeaponEventArgs : WeaponArgs {}
    class PlayerUnloadingWeaponEventArgs : WeaponArgs {}
    class PlayerChangingAttachmentsEventArgs : WeaponArgs {}
    class PlayerEffectUpdatedEventArgs : ActionArgs { public object Effect {get;set;} }
}
namespace LabApi.Events.Arguments.Scp939Events
{
    class Scp939AttackingEventArgs : ActionArgs {}
    class Scp939CreatingAmnesticCloudEventArgs : ActionArgs {}
    class Scp939LungingEventArgs : ActionArgs { public Scp939LungeState LungeState {get;set;} }
}
namespace LabApi.Events.Handlers
{
    static partial class PlayerEvents
    {
        public static Action<PlayerDryFiredWeaponEventArgs> DryFiredWeapon;
        public static Action<PlayerReloadingWeaponEventArgs> ReloadingWeapon;
        public static Action<PlayerUnloadingWeaponEventArgs> UnloadingWeapon;
        public static Action<PlayerChangingAttachmentsEventArgs> ChangingAttachments;
        public static Action<PlayerEffectUpdatedEventArgs> UpdatedEffect;
    }
    static class Scp939Events
    {
        public static Action<Scp939AttackingEventArgs> Attacking;
        public static Action<Scp939LungingEventArgs> Lunging;
        public static Action<Scp939CreatingAmnesticCloudEventArgs> CreatingAmnesticCloud;
    }
}
