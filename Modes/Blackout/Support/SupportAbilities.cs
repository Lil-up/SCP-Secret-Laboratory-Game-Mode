using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LabApi.Features.Wrappers;
using PlayerRoles;
using UnityEngine;

namespace WWQ.Modes.Blackout.Support
{
    internal sealed partial class SupportController
    {
        readonly Dictionary<Player,float[]> cooldown = new();
        readonly Dictionary<Generator,float> boost = new();
        // RemainingTime is integer and rounded down. Preserve fractional native progress.
        static readonly FieldInfo elapsed = typeof(MapGeneration.Distributors.Scp079Generator)
            .GetField("_currentTime",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        float nextBoost;
        void EngineerTick()
        {
            if (Now<nextBoost) return;
            nextBoost=Now+.25f;
            var p=Member(Job.Engineer);
            if (!Live(p) || elapsed==null) { boost.Clear(); return; }
            foreach (var g in Generator.List)
            {
                if (!g.Activating || !g.ActivationReady || g.Engaged ||
                    (g.Base.transform.position-p.Position).sqrMagnitude>c.EngineerGeneratorRange*c.EngineerGeneratorRange)
                {
                    boost.Remove(g);
                    continue;
                }
                float current=(float)elapsed.GetValue(g.Base);
                // Scale the positive increment made by the game, never the cumulative time.
                if (boost.TryGetValue(g,out var previous) && current>previous)
                {
                    current=Math.Min(g.TotalActivationTime,current+(current-previous)*(c.EngineerGeneratorMultiplier-1));
                    elapsed.SetValue(g.Base,current);
                }
                boost[g]=current;
            }
        }

        Player checkpointUser;
        Door checkpoint;
        bool Near(Player p,Vector3 v) => (p.Position-v).sqrMagnitude<=c.AbilityRange*c.AbilityRange;
        bool SafeRevival(Ragdoll body,out Vector3 position)
        {
            position=default;
            var origin=body.Position;
            var room=Room.GetRoomAtPosition(origin);
            if (room==null || room.Name==MapGeneration.RoomName.Pocket ||
                room.Name==MapGeneration.RoomName.HczTesla) return false;
            // A ragdoll may be lying across the exact point. Search a small
            // radius on the same side of the nearest walls and doors.
            foreach (var offset in new[]{Vector3.zero,Vector3.left*.8f,Vector3.right*.8f,
                Vector3.forward*.8f,Vector3.back*.8f})
            {
                var candidate=origin+offset;
                if (!Physics.Raycast(candidate+Vector3.up*.4f,Vector3.down,out var hit,2f,
                    Physics.AllLayers,QueryTriggerInteraction.Ignore) || hit.rigidbody!=null ||
                    hit.normal.y<.85f || Room.GetRoomAtPosition(hit.point+Vector3.up)!=room) continue;
                var blocked=Physics.OverlapCapsule(hit.point+Vector3.up*.36f,hit.point+Vector3.up*1.5f,.31f,
                    Physics.AllLayers,QueryTriggerInteraction.Ignore);
                if (blocked.Any(col=>!col.transform.IsChildOf(body.Base.transform))) continue;
                if (offset.sqrMagnitude>0 && Physics.Linecast(origin+Vector3.up*.8f,hit.point+Vector3.up*.8f,
                    UnityEngine.LayerMask.GetMask("Default","Door","Glass"),QueryTriggerInteraction.Ignore)) continue;
                position=hit.point+Vector3.up;
                return true;
            }
            return false;
        }
        bool Override(Player p)
        {
            var door=Door.List.OfType<CheckpointDoor>().Where(d=>!d.IsDestroyed && !d.IsLocked &&
                !d.IsOpened && !d.IsSubOpened && d.SubDoors.All(sub=>!sub.IsLocked) && Near(p,d.Position))
                .OrderBy(d=>(d.Position-p.Position).sqrMagnitude).FirstOrDefault();
            if (door==null) return false;
            checkpoint=door; checkpointUser=p;
            try
            {
                door.Base.ServerInteract(p.ReferenceHub,0);
                return door.IsOpened || door.IsSubOpened;
            }
            finally { checkpoint=null; checkpointUser=null; }
        }

        Player Target(Player p, Func<Player,bool> valid) => Player.ReadyList
            .Where(t=>t!=p && Live(t) && (Physical(t) || t.Role==RoleTypeId.ClassD && state.AlivePlayer(t.UserId)) &&
                Near(p,t.Position) && valid(t)).OrderBy(t=>(p.Position-t.Position).sqrMagnitude).FirstOrDefault();

        bool Revive(Player medic)
        {
            var target=deaths.Keys.Where(p=>(state.Alive>0 || p==last && LastChance) && CanRevive(p)
                && Near(medic,deaths[p].body.Position)).OrderBy(p=>(medic.Position-deaths[p].body.Position).sqrMagnitude).FirstOrDefault();
            if (target==null) return false;
            var body=deaths[target].body;
            if (!SafeRevival(body,out var position)) return false;
            try
            {
                if (!Switch(target,RoleTypeId.ClassD)) return false;
            }
            catch
            {
                if (Online(target) && target.Role==RoleTypeId.ClassD) target.SetRole(RoleTypeId.Spectator);
                throw;
            }
            deaths.Remove(target); waiting.Remove(target); declined.Remove(target);
            revives++; last=null;
            state.Revive(target.UserId);
            target.ClearInventory();
            target.Position=position;
            target.Health=Math.Min(target.MaxHealth,c.MedicReviveHealth);
            returned(target);
            body.Destroy();
            return true;
        }

        void Use(Player p,Job job,int slot)
        {
            if (!Live(p) || !Physical(p) || cooldown[p][slot]>Now || state.Alive==0 && !LastChance) return;
            var ready=cooldown[p];
            int delay=0;
            switch (job,slot)
            {
                case (Job.Engineer,0):
                    if (Override(p)) delay=c.EngineerCheckpointCooldown;
                    break;
                case (Job.Supplier,0):
                    if (p.Items.Count()<8 && p.AddItem(ItemType.Coin)!=null) delay=c.SupplierBatteryCooldown;
                    break;
                case (Job.Electrician,0):
                    if (lights.Illuminate(p.Room,Now+c.ElectricianLightDuration,state)) delay=c.ElectricianLightCooldown;
                    break;
                case (Job.Electrician,1):
                    var owner=Target(p,t=>t.Role==RoleTypeId.ClassD && t.CurrentItem!=null &&
                        items.Stunner.Registered(t.CurrentItem.Type,t.CurrentItem.Serial));
                    if (owner!=null && items.Stunner.Supply(owner.CurrentItem.Serial)) delay=c.ElectricianStunnerCooldown;
                    break;
                case (Job.Electrician,2):
                    var carrier=Target(p,t=>t.CurrentItem is FlashlightItem && items.Charge(t)<100);
                    if (carrier!=null && items.Supply((FlashlightItem)carrier.CurrentItem)) delay=c.ElectricianFlashlightCooldown;
                    break;
                case (Job.Medic,0):
                    var patient=Target(p,t=>t.Health<t.MaxHealth);
                    if (patient==null) return;
                    patient.Health=Math.Min(patient.MaxHealth,patient.Health+c.MedicHealAmount);
                    delay=c.MedicHealCooldown;
                    break;
                case (Job.Medic,1):
                    Revive(p);
                    break;
            }
            if (delay>0) ready[slot]=Now+delay;
        }
    }
}
