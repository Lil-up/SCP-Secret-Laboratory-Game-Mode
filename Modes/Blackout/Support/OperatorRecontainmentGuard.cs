using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Interactables.Interobjects.DoorUtils;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using PlayerRoles.PlayableScps.Scp079;

namespace WWQ.Modes.Blackout.Support
{
    // Recontaining runs within TryKill079, immediately before BeginOvercharge
    // changes NoPower locks. Record only this scene's doors at that point.
    internal sealed class OperatorRecontainmentGuard
    {
        static readonly FieldInfo nativeDoors=typeof(Scp079Recontainer).GetField("_lockedDoors",
            BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        Scp079Recontainer source;
        readonly Dictionary<DoorVariant,(bool noPower,bool open)> before=new();
        internal void Capture()
        {
            before.Clear();
            try
            {
                source=UnityEngine.Object.FindAnyObjectByType<Scp079Recontainer>();
                if (source==null || nativeDoors==null) return;
                foreach (var door in Door.List)
                    if (!door.IsDestroyed)
                        before[door.Base]=((door.LockReason & DoorLockReason.NoPower)!=0,door.IsOpened);
            }
            catch(Exception e)
            {
                before.Clear(); source=null;
                Logger.Warn("[Support] Native overcharge capture: "+e.Message);
            }
        }

        // Called after the native synchronous overcharge has returned. Preserve a
        // pre-existing NoPower bit. Remove each processed entry from the native
        // cleanup set so EndOvercharge cannot subsequently clear that bit or open
        // one of these doors unexpectedly.
        internal void Reconcile()
        {
            if (before.Count==0) return;
            try
            {
                if (source==null || nativeDoors?.GetValue(source) is not HashSet<DoorVariant> changed) return;
                foreach (var door in changed.ToArray())
                {
                    if (door==null || !before.TryGetValue(door,out var saved)) continue;
                    if (!saved.noPower && (door.ActiveLocks & (ushort)DoorLockReason.NoPower)!=0)
                        door.ServerChangeLock(DoorLockReason.NoPower,false);
                    if (saved.open && door.ActiveLocks==0 && !door.TargetState)
                        door.NetworkTargetState=true;
                    changed.Remove(door);
                }
            }
            catch(Exception e) { Logger.Warn("[Support] Native overcharge recovery: "+e.Message); }
            finally { before.Clear(); source=null; }
        }
    }
}
