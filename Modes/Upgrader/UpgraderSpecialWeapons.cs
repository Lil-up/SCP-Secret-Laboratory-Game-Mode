using System;
using System.Linq;
using System.Collections.Generic;
using CustomPlayerEffects;
using CursorManagement;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp049Events;
using LabApi.Events.Arguments.Scp096Events;
using LabApi.Events.Arguments.Scp106Events;
using LabApi.Events.Arguments.Scp173Events;
using LabApi.Events.Arguments.Scp939Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.FirstPersonControl;
using UnityEngine;
using FlashMessage=InventorySystem.Items.ToggleableLights.FlashlightNetworkHandler.FlashlightMessage;

namespace WWQ.Modes.Upgrader
{
    internal sealed partial class UpgraderAbilities
    {
        sealed class Freeze:ICursorOverride
        {
            internal FirstPersonMovementModule Module;
            internal float Jump;
            internal double Until;
            internal bool OwnsEffect;
            public bool LockMovement=>Now<Until;
            public CursorOverrideMode CursorOverride=>CursorOverrideMode.Centered;
        }
        readonly Dictionary<Player,Freeze> frozen=new();
        bool Frozen(Player p)=>p!=null&&frozen.TryGetValue(p,out var f)&&f.Until>Now;
        void Arm(FirearmItem gun)
        {
            var d=DeviceFor(gun);
            if(d?.Definition.Id!="stunner")return;
            if(gun.StoredAmmo!=0)gun.StoredAmmo=0;
            if(gun.ChamberedAmmo!=0)gun.ChamberedAmmo=0;
            if(gun.BoltLocked)gun.BoltLocked=false;
            bool ready=d.ReadyAt<=Now;
            if(gun.Cocked!=ready)gun.Cocked=ready;
        }
        void DryFire(PlayerDryFiredWeaponEventArgs e)
        {
            var gun=e.FirearmItem;
            var d=DeviceFor(gun);
            if(d?.Definition.Id!="stunner"||!Live(e.Player)||e.Player.CurrentItem!=gun||d.ReadyAt>Now||busy(e.Player))return;
            d.ReadyAt=Now+d.Definition.Cooldown;
            Arm(gun);
            var camera=e.Player.Camera;
            Player target=null;
            foreach(var hit in Physics.RaycastAll(camera.position,camera.forward,(float)d.Definition.Amount,
                LayerMask.GetMask("Default","Hitbox","Glass","CCTV","Door"),QueryTriggerInteraction.Collide).OrderBy(h=>h.distance))
            {
                var hub=hit.collider.TryGetComponent<HitboxIdentity>(out var box)?box.TargetHub:null;
                if(hub==e.Player.ReferenceHub)continue;
                target=hub==null?null:Player.Get(hub);break;
            }
            if(!Live(target)||target.Team!=Team.SCPs||target.RoleBase is not FpcStandardRoleBase role)return;
            if(!frozen.TryGetValue(target,out var f))
            {
                f=new Freeze{Module=role.FpcModule,Jump=role.FpcModule.JumpSpeed,OwnsEffect=!target.GetEffect<Ensnared>().IsEnabled};
                frozen[target]=f;f.Module.Motor.RegisterMovementLock(f);
                f.Module.JumpSpeed=0;f.Module.Motor.MoveDirection=Vector3.zero;
            }
            f.Until=Now+d.Definition.Duration;
            if(f.OwnsEffect)target.EnableEffect<Ensnared>(1,(float)d.Definition.Duration,false);
        }
        void Unfreeze(Player p)
        {
            if(!frozen.TryGetValue(p,out var f))return;
            frozen.Remove(p);
            if(f.Module!=null)
            {
                f.Module.Motor.UnregisterMovementLock(f);
                if(f.Module.JumpSpeed==0)f.Module.JumpSpeed=f.Jump;
            }
            if(!p.IsDestroyed&&f.OwnsEffect&&p.GetEffect<Ensnared>().Intensity==1)p.DisableEffect<Ensnared>();
        }
        void Attack049(Scp049AttackingEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Charge096(Scp096ChargingEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Teleport106(Scp106TeleportingPlayerEvent e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Atlas106(Scp106UsingHunterAtlasEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Stalk106(Scp106ChangingStalkModeEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Teleport173(Scp173TeleportingEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Snap173(Scp173SnappingEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Attack939(Scp939AttackingEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void Lunge939(Scp939LungingEventArgs e){if(Frozen(e.Player))e.IsAllowed=false;}
        void BindScp(bool on)
        {
            if(on)
            {
                Scp049Events.Attacking+=Attack049;Scp096Events.Charging+=Charge096;
                Scp106Events.TeleportingPlayer+=Teleport106;Scp106Events.UsingHunterAtlas+=Atlas106;
                Scp106Events.ChangingStalkMode+=Stalk106;Scp173Events.Teleporting+=Teleport173;
                Scp173Events.Snapping+=Snap173;Scp939Events.Attacking+=Attack939;Scp939Events.Lunging+=Lunge939;
            }
            else
            {
                Scp049Events.Attacking-=Attack049;Scp096Events.Charging-=Charge096;
                Scp106Events.TeleportingPlayer-=Teleport106;Scp106Events.UsingHunterAtlas-=Atlas106;
                Scp106Events.ChangingStalkMode-=Stalk106;Scp173Events.Teleporting-=Teleport173;
                Scp173Events.Snapping-=Snap173;Scp939Events.Attacking-=Attack939;Scp939Events.Lunging-=Lunge939;
            }
        }

        static bool Connected(Player p)=>Ready(p)&&p.ConnectionToClient!=null&&p.ConnectionToClient.isReady;
        static void Send(Player p,ushort serial,bool state)
        {
            if(!Connected(p))return;
            try { p.ConnectionToClient.Send(new FlashMessage(serial,state)); }
            catch(Exception e) { LabApi.Features.Console.Logger.Warn("[Upgrader] Ghost Light sync: "+e.Message); }
        }
        void Snapshot(Player p,bool hide)
        {
            foreach(var owner in Player.ReadyList)
                if(Ready(owner)&&owner.CurrentItem is FlashlightItem light&&Is(light,"ghost_light"))
                    Send(p,light.Serial,!hide&&light.IsEmitting);
        }
        void ToggleLight(PlayerTogglingFlashlightEventArgs e)
        {
            if(!e.IsAllowed||e.LightItem is not FlashlightItem light||!Is(light,"ghost_light"))return;
            e.IsAllowed=false;
            if(e.Player.CurrentItem!=light||busy(e.Player))return;
            light.Base.IsEmittingLight=e.NewState;
            foreach(var p in Player.ReadyList)Send(p,light.Serial,e.NewState&&p.Role!=RoleTypeId.Scp939);
        }
        void ChangedItem(PlayerChangedItemEventArgs e)
        {
            if(e.NewItem is FirearmItem gun)Arm(gun);
            if(e.NewItem is FlashlightItem light&&Is(light,"ghost_light"))
                foreach(var p in Player.ReadyList)if(p.Role==RoleTypeId.Scp939)Send(p,light.Serial,false);
        }
    }
}
