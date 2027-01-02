using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp914Events;
using LabApi.Features.Wrappers;
using Logger=LabApi.Features.Console.Logger;
using Scp914;
using UnityEngine;

namespace WWQ.Modes.Upgrader
{
    internal sealed partial class UpgraderMode
    {
        sealed class Pending
        {
            internal Player Owner;
            internal Item Item;
            internal ushort Serial;
            internal Setting Setting;
            internal Vector3 Destination;
        }
        readonly HashSet<Player> processed=new();
        readonly Dictionary<Player,Pending> pending=new();

        void CycleStarted(Scp914ActivatedEventArgs e) { processed.Clear(); }
        static void CancelInventory(Scp914ProcessingInventoryItemEventArgs e)=>e.IsAllowed=false;
        static void CancelPickup(Scp914ProcessingPickupEventArgs e)=>e.IsAllowed=false;
        void Process(Scp914ProcessingPlayerEventArgs e)
        {
            // The game deduplicates collider roots and calls this before teleportation,
            // even if its configured recipe mode is "Dropped".
            if(!active || !e.IsAllowed || e.Player==null || !e.Player.IsAlive ||
                !processed.Add(e.Player) || pending.ContainsKey(e.Player)) return;
            var item=e.Player.CurrentItem;
            if(item==null || item.IsDestroyed || !e.Player.Items.Contains(item)) return;
            var d=abilities.Definition(item);
            if(d==null || !d.Input || d.Value<=0) return;
            pending.Add(e.Player,new Pending{Owner=e.Player,Item=item,Serial=item.Serial,
                Setting=(Setting)e.KnobSetting,Destination=e.NewPosition});
        }
        void Dropping(PlayerDroppingItemEventArgs e)
        { if(pending.TryGetValue(e.Player,out var p) && e.Item?.Serial==p.Serial) e.IsAllowed=false; }
        void Changing(PlayerChangingItemEventArgs e)
        { if(pending.TryGetValue(e.Player,out var p) && e.NewItem?.Serial!=p.Serial) e.IsAllowed=false; }
        void ChangedRole(PlayerChangedRoleEventArgs e)=>ClearPlayer(e.Player);
        void Left(PlayerLeftEventArgs e)=>ClearPlayer(e.Player);
        void Death(PlayerDeathEventArgs e)=>ClearPlayer(e.Player);
        void ClearPlayer(Player p) { pending.Remove(p); animations.Remove(p); lastHints.Remove(p); }

        void CompletePending()
        {
            foreach(var p in pending.Values.ToArray())
            {
                pending.Remove(p.Owner);
                try { Complete(p); }
                catch(Exception e) { Logger.Error("[Upgrader] Transaction error: "+e); }
            }
        }
        void Complete(Pending tx)
        {
            var p=tx.Owner;
            if(p.IsDestroyed || !p.IsReady || !p.IsAlive || tx.Item.IsDestroyed ||
                tx.Item.Serial!=tx.Serial || p.CurrentItem!=tx.Item || !p.Items.Contains(tx.Item) ||
                (p.Position-tx.Destination).sqrMagnitude>9) return;
            var input=abilities.Definition(tx.Item);
            if(input==null) return;
            var insurance=p.Items.FirstOrDefault(i=>i.Serial!=tx.Serial && abilities.Is(i,"insurance"));
            var result=economy.Roll(input,tx.Setting,insurance!=null,abilities.Lucky(p),abilities.Midas(p));
            if(result.Outcome==Outcome.Unchanged) { ShowResult(p,result,tx.Setting); return; }
            var staged=new List<(Pickup pickup,ItemDefinition item)>();
            bool committed=false;
            var delivered=new HashSet<Pickup>();
            try
            {
                // First allocate every output off-network. An unavailable prefab
                // cannot consume either the input or a bonus.
                int index=0;
                foreach(var output in result.Output)
                {
                    var at=p.Position+Vector3.up*(.2f+index++*.12f);
                    var pickup=Pickup.Create((ItemType)Enum.Parse(typeof(ItemType),output.NativeType),
                        at,Quaternion.identity,Vector3.one,false);
                    if(pickup==null) { Logger.Warn("[Upgrader] Missing output prefab "+output.Id); return; }
                    staged.Add((pickup,output));
                    if(pickup.Serial==0 || staged.Take(staged.Count-1).Any(x=>x.pickup.Serial==pickup.Serial) ||
                        !abilities.CanRegister(pickup.Serial))
                    { Logger.Warn("[Upgrader] Output serial collision"); return; }
                    if(pickup is AmmoPickup ammo) ammo.Ammo=(ushort)output.AmmoPack;
                    if(pickup is Scp330Pickup candy)
                    {
                        candy.Candies.Clear();
                        candy.Candies.Add(InventorySystem.Items.Usables.Scp330.CandyKindID.Blue);
                    }
                }
                int spent=0;
                if(result.Outcome==Outcome.Insured)
                {
                    if(insurance==null || !p.Items.Contains(insurance) || !abilities.Remove(p,insurance)) return;
                    spent+=catalog.Get("insurance").Value;
                }
                else if(!abilities.Remove(p,tx.Item)) return;
                committed=true;
                spent+=abilities.ConsumeBonuses(p,result);
                foreach(var entry in staged)
                {
                    abilities.Register(entry.pickup,entry.item);
                    Deliver(p,entry.pickup,entry.item,delivered);
                }
                stats.Record(p.UserId,p.Nickname,result,spent);
                ShowResult(p,result,tx.Setting);
                if(result.Outcome==Outcome.Jackpot || (result.Outcome==Outcome.Success && result.ResultMultiplier>=config.AnnouncementMultiplier))
                {
                    string text=(result.Outcome==Outcome.Jackpot?"JACKPOT! ":"")+
                        UpgradeStatistics.Safe(p.Nickname)+" upgraded "+input.Name+" into "+
                        string.Join(" + ",result.Output.Select(x=>x.Name))+
                        FormattableString.Invariant($" (x{result.ResultMultiplier:0.00})");
                    foreach(var target in Player.ReadyList) if(!target.IsDestroyed) target.SendBroadcast(text,5);
                }
            }
            finally
            {
                // Before commitment, staged pickups are disposable. After
                // commitment leave any still-valid output on the floor.
                foreach(var entry in staged)
                    if(!delivered.Contains(entry.pickup) && !entry.pickup.IsDestroyed && !entry.pickup.IsSpawned)
                    {
                        if(committed) entry.pickup.Spawn();
                        else entry.pickup.Destroy();
                    }
            }
        }
        static bool FitsCategory(Player p,InventorySystem.Items.ItemBase prefab)
        {
            if((int)prefab.Category==0) return true;
            int limit=InventorySystem.Configs.InventoryLimits.GetCategoryLimit(prefab.Category,p.ReferenceHub);
            return p.Items.Count(i=>i.Category==prefab.Category&&i.Base.CountsTowardsCategoryLimit)<Math.Abs(limit);
        }
        static void Deliver(Player p,Pickup pickup,ItemDefinition definition,HashSet<Pickup> delivered)
        {
            // LabAPI AddItem(Pickup) preserves serial but does not destroy its source.
            if(definition.AmmoPack==0 && definition.Category!="armor" && definition.Id!="SCP330" && p.IsAlive && !p.IsInventoryFull &&
                InventorySystem.InventoryItemLoader.AvailableItems.TryGetValue(pickup.Type,out var prefab) && prefab.AllowEquip &&
                FitsCategory(p,prefab))
            {
                try { p.AddItem(pickup); }
                catch(Exception ex) { Logger.Warn("[Upgrader] Inventory delivery: "+ex.Message); }
                if(p.Items.Any(i=>i.Serial==pickup.Serial))
                {
                    delivered.Add(pickup);
                    pickup.Destroy();
                    return;
                }
            }
            pickup.Spawn();
            delivered.Add(pickup);
        }
    }
}
