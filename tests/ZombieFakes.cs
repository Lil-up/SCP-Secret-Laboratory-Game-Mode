// Only game and engine boundaries. Run the real ZombieMode, placement pass and event subscriptions.
using System;
using System.Collections.Generic;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.WarheadEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using MapGeneration;
using UnityEngine;
using CustomPlayerEffects;

enum ItemType { Flashlight, Coin, SCP500, Medkit, Adrenaline, Painkillers, Radio, SurfaceAccessPass, ArmorLight, ArmorCombat, ArmorHeavy, SCP268, GunCOM15 }
class RoundSummary { public enum LeadingTeam { Anomalies, ChaosInsurgency } }
namespace LightContainmentZoneDecontamination
{
    class DecontaminationController { public enum DecontaminationStatus { None, Disabled } }
}
namespace VoiceChat
{
    enum VoiceChatChannel { None, Proximity, Radio, ScpChat, Spectator, RoundSummary }
    class Packet { public VoiceChatChannel Channel; }
}
namespace PlayerStatsSystem { class Scp049DamageHandler { public float TotalDamageDealt { get; set; } } }
namespace CustomPlayerEffects
{
    class Effect { public byte Intensity {get;set;} public bool IsEnabled => Intensity != 0; }
    class Blurred : Effect {}
    class Slowness : Effect {}
}
namespace UnityEngine
{
    record struct Vector3(float x,float y,float z)
    {
        public static Vector3 zero => default;
        public static Vector3 up => new(0,1,0);
        public static Vector3 down => new(0,-1,0);
        public static Vector3 left => new(-1,0,0);
        public static Vector3 right => new(1,0,0);
        public static Vector3 forward => new(0,0,1);
        public static Vector3 back => new(0,0,-1);
        public float sqrMagnitude => x*x+y*y+z*z;
        public float magnitude => MathF.Sqrt(sqrMagnitude);
        public Vector3 normalized => this * (1/magnitude);
        public static Vector3 Cross(Vector3 a,Vector3 b) => new(b.z,0,-b.x);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => a+b*(-1);
        public static Vector3 operator *(Vector3 a,float n) => new(a.x*n,a.y*n,a.z*n);
    }
    partial class Collider { public Transform transform => new(); }
    class Transform { public bool IsChildOf(Transform other) => false; public Vector3 position {get;set;} public Vector3 forward => Vector3.forward; }
    enum QueryTriggerInteraction { Ignore, Collide }
    record struct Hit(Vector3 point, Vector3 normal, object rigidbody);
    static partial class Physics
    {
        public const int AllLayers = -1;
        public static Collider[] OverlapCapsule(Vector3 a,Vector3 b,float r,int m,QueryTriggerInteraction q) => [];
        public static bool CheckCapsule(Vector3 a,Vector3 b,float r,int m,QueryTriggerInteraction q) => false;
        public static bool CapsuleCast(Vector3 a,Vector3 b,float r,Vector3 d,float len,int m,QueryTriggerInteraction q) => false;
        public static bool CheckSphere(Vector3 a,float r,int m,QueryTriggerInteraction q) => false;
        public static bool Linecast(Vector3 a,Vector3 b,int m,QueryTriggerInteraction q) => false;
        public static bool Raycast(Vector3 a,Vector3 dir,out Hit hit,float len,int m,QueryTriggerInteraction q)
        {
            hit = new(new(a.x,0,a.z),Vector3.up,null);
            return a.y >= 0 && a.y <= len;
        }
    }
}
namespace MapGeneration
{
    enum FacilityZone { LightContainment, HeavyContainment, Entrance }
    enum RoomName { Unnamed, HczTesla, Pocket }
}
namespace MapGeneration.Distributors
{
    class ItemSpawnpointBase
    {
        public static ItemSpawnpointBase[] Instances => [];
        public bool isActiveAndEnabled => true;
    }
    class PredefinedItemSpawnpoint : ItemSpawnpointBase { public Transform[] PossibleSpawnpoints => []; }
    class RandomItemSpawnpoint : ItemSpawnpointBase { public PredefinedItemSpawnpoint[] Presets => []; }
    class RandomItemGroupSpawnpoint : ItemSpawnpointBase
    {
        public RandomItemGroupSpawnpoint[] Presets => [];
        public RandomItemGroupSpawnpoint[] Items => [];
        public Transform Position => null;
    }
}
namespace LabApi.Features.Extensions
{
    static class RoleExtensions
    {
        public static bool TryGetRandomSpawnPoint(this RoleTypeId role,out Vector3 p,out float rot)
        { p = new(0,60,0); rot=0; return true; }
    }
}
namespace LabApi.Features.Wrappers
{
    class Room(FacilityZone zone)
    {
        public FacilityZone Zone => zone;
        public RoomName Name => RoomName.Unnamed;
        public static readonly Room[] Rooms = [new(FacilityZone.LightContainment),new(FacilityZone.HeavyContainment),new(FacilityZone.Entrance)];
        public static Room GetRoomAtPosition(Vector3 p) => Rooms[p.x < 20 ? 0 : p.x < 80 ? 1 : 2];
    }
    partial class Door(int index, float offset=0) : Interactables.Interobjects.DoorUtils.DoorVariant
    {
        public static Door[] Replacement=null;
        public static Door[] List => Replacement ?? [new(0),new(1),new(1,20),new(2)];
        public bool IsDestroyed => false;
        public bool IsLocked {get;set;}
        public Room[] Rooms => [Room.Rooms[index], Room.Rooms[(index+1)%3]];
        public Transform Transform => new();
        public Vector3 Position => new(index*50,0,offset);
    }
    partial class Pickup
    {
        public static List<Pickup> List = new();
        public bool IsDestroyed => false;
        public bool IsSpawned => true;
        public Vector3 Position {get;set;}
        public ItemType Type {get;set;}
        public void Destroy() => List.Remove(this);
        public static Pickup Create(ItemType type,Vector3 p)
        {
            var item = new Pickup { Position=p,Type=type };
            List.Add(item);
            return item;
        }
    }
    class LightsController
    {
        public LightsController Base => this;
        public Action<bool> OnLightsSet;
        public Room Room => Room.Rooms[0];
        public bool LightsEnabled {get;set;} = true;
    }
    static class Map { public static LightsController[] RoomLights = [new()]; }
    static class Decontamination { public static LightContainmentZoneDecontamination.DecontaminationController.DecontaminationStatus Status; }
    static class Warhead
    {
        public static bool IsLocked, IsDetonationInProgress;
        public static bool IsDetonated {get;set;}
        public static float DetonationTime {get;set;}
        public static ScenarioData Scenario => new();
        public record struct ScenarioData { public float TotalTime => 80; }
        public static void Start(bool auto,bool suppress,Player p)
        {
            var ev = new WarheadStartingEventArgs();
            WarheadEvents.Starting(ev);
            if (!ev.IsAllowed || IsLocked) return;
            IsDetonationInProgress = true;
            DetonationTime = Scenario.TotalTime + (float)ev.WarheadState.StartTime;
        }
        public static void Stop(Player p) => IsDetonationInProgress = false;
    }
    partial class Player
    {
        public float Health, MaxHealth;
        public Vector3 Position {get;set;} = Vector3.up;
        public List<Item> Items = new();
        static ushort serial;
        public Item AddItem(ItemType type)
        {
            Item item = type == ItemType.GunCOM15 ? new FirearmItem() : new Item();
            item.Type = type;
            item.Serial = ++serial;
            Items.Add(item);
            return item;
        }
        public void ClearInventory() => Items.Clear();
        public void DropEverything() => Items.Clear();
        public string Result {get;private set;}
        public void SendBroadcast(string s,int seconds) => Result=s;
        readonly Dictionary<Type,Effect> effects = new();
        public T GetEffect<T>() where T:Effect,new()
        {
            if (!effects.ContainsKey(typeof(T))) effects[typeof(T)] = new T();
            return (T)effects[typeof(T)];
        }
        public void EnableEffect<T>(byte amount,float seconds,bool add) where T:Effect,new() => GetEffect<T>().Intensity=amount;
        public void DisableEffect<T>() where T:Effect,new() => GetEffect<T>().Intensity=0;
    }
}
namespace LabApi.Events.Arguments.PlayerEvents
{
    class ActionArgs { public Player Player {get;set;} public bool IsAllowed {get;set;} = true; }
    class PlayerHurtEventArgs : ActionArgs { public Player Attacker {get;set;} public object DamageHandler {get;set;} }
    class PlayerHurtingEventArgs : PlayerHurtEventArgs {}
    class PlayerDeathEventArgs : ActionArgs { public RoleTypeId OldRole {get;set;} }
    class PlayerEscapingEventArgs : ActionArgs { public RoleTypeId NewRole {get;set;} }
    class PlayerEscapedEventArgs : ActionArgs {}
    class PlayerUsedItemEventArgs : ActionArgs { public Item UsableItem {get;set;} }
    class PlayerPickingUpItemEventArgs : ActionArgs { public Pickup Pickup {get;set;} }
    class PlayerPickingUpAmmoEventArgs : ActionArgs {}
    class PlayerChangingItemEventArgs : ActionArgs { public Item NewItem {get;set;} }
    class PlayerUsingItemEventArgs : ActionArgs { public Item UsableItem {get;set;} }
    class PlayerShootingWeaponEventArgs : ActionArgs {}
    class PlayerInteractingDoorEventArgs : ActionArgs { public bool CanOpen {get;set;} public Door Door {get;set;} }
}
namespace LabApi.Events.Arguments.ServerEvents
{
    class RoundEndingConditionsCheckEventArgs { public bool CanEnd {get;set;} = true; }
    class RoundEndingEventArgs : ActionArgs { public RoundSummary.LeadingTeam LeadingTeam {get;set;} }
    class WaveRespawningEventArgs : ActionArgs {}
    class LczDecontaminationStartingEventArgs : ActionArgs {}
    class DeadmanSequenceActivatingEventArgs : ActionArgs {}
}
namespace LabApi.Events.Arguments.Scp914Events { class Scp914ActivatingEventArgs : ActionArgs {} }
namespace LabApi.Events.Arguments.WarheadEvents
{
    record struct Info(double StartTime);
    class WarheadStartingEventArgs : ActionArgs { public Info WarheadState {get;set;} }
    class WarheadStoppingEventArgs : ActionArgs {}
}
namespace LabApi.Events.Handlers
{
    static partial class Scp914Events { public static Action<LabApi.Events.Arguments.Scp914Events.Scp914ActivatingEventArgs> Activating; }
    static partial class WarheadEvents
    {
        public static Action<WarheadStartingEventArgs> Starting;
        public static Action<WarheadStoppingEventArgs> Stopping;
    }
    static partial class ServerEvents
    {
        public static Action<RoundEndingConditionsCheckEventArgs> RoundEndingConditionsCheck;
        public static Action<RoundEndingEventArgs> RoundEnding;
        public static Action<WaveRespawningEventArgs> WaveRespawning;
        public static Action<LczDecontaminationStartingEventArgs> LczDecontaminationStarting;
        public static Action<DeadmanSequenceActivatingEventArgs> DeadmanSequenceActivating;
    }
    static partial class PlayerEvents
    {
        public static Action<PlayerHurtingEventArgs> Hurting;
        public static Action<PlayerHurtEventArgs> Hurt;
        public static Action<PlayerDeathEventArgs> Death;
        public static Action<PlayerEscapingEventArgs> Escaping;
        public static Action<PlayerEscapedEventArgs> Escaped;
        public static Action<PlayerUsedItemEventArgs> UsedItem;
        public static Action<PlayerPickingUpItemEventArgs> PickingUpItem;
        public static Action<PlayerPickingUpAmmoEventArgs> PickingUpAmmo;
        public static Action<PlayerChangingItemEventArgs> ChangingItem;
        public static Action<PlayerUsingItemEventArgs> UsingItem;
        public static Action<PlayerShootingWeaponEventArgs> ShootingWeapon;
        public static Action<PlayerInteractingDoorEventArgs> InteractingDoor;
    }
}
