using System;
using System.Collections.Generic;
using System.Linq;
using InventorySystem;
using LabApi.Events.Handlers;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp914Events;
using Logger=LabApi.Features.Console.Logger;
using LabApi.Features.Wrappers;
using PlayerRoles;
using Scp914;
using UnityEngine;
using WWQ.Modes.Classic;
using Random=System.Random;
using Time=UnityEngine.Time;

namespace WWQ.Modes.Upgrader
{
    internal sealed partial class UpgraderMode : ClassicMode
    {
        readonly UpgraderConfig config;
        readonly ItemCatalogConfig native;
        readonly CustomCatalogConfig custom;
        readonly Random random=new();
        Catalog catalog;
        UpgradeEconomy economy;
        UpgradeStatistics stats;
        UpgraderAbilities abilities;
        bool active;
        float oldOffset, appliedOffset;
        bool ownsOffset;
        internal override string Name=>"Upgrader";
        internal override string Info=>"Classic with SCP-914 item economy and custom items.";
        internal override float Interval=>.1f;

        internal UpgraderMode(Manual plugin):base(plugin)
        {
            config=Load<UpgraderConfig>(plugin,"upgrader.yml");
            if(!config.Valid()) { Logger.Warn("[Upgrader] Invalid upgrader.yml, using defaults."); config=new(); }
            native=Load<ItemCatalogConfig>(plugin,"items.yml");
            custom=Load<CustomCatalogConfig>(plugin,"custom_items.yml");
            if(!Catalog.Valid(native,custom))
            {
                Logger.Warn("[Upgrader] Invalid item catalogs; using safe defaults.");
                native=new();custom=new();
            }
        }
        static bool Available(ItemDefinition item) =>
            Enum.TryParse(item.NativeType,out ItemType type) && type!=ItemType.None &&
            InventoryItemLoader.AvailableItems.TryGetValue(type,out var prefab) && prefab!=null && prefab.PickupDropModel!=null;
        internal override void ValidateStart()
        {
            if(!native.Items.Select(i=>i.Id).OrderBy(x=>x).SequenceEqual(Enum.GetNames(typeof(ItemType)).OrderBy(x=>x)))
                throw new ArgumentException("Upgrader ItemType catalog does not match this game version.");
        }
        internal override void Start(Player[] players)
        {
            if(active) return;
            ValidateStart();
            catalog=new Catalog(native,custom,Available);
            if(catalog.Outputs.Length==0) throw new InvalidOperationException("Upgrader: no valid output prefabs");
            economy=new UpgradeEconomy(config,catalog,random);
            stats=new UpgradeStatistics();
            active=true;
            abilities=new UpgraderAbilities(catalog,config,p=>pending.ContainsKey(p));
            abilities.Start();
            Scp914Events.Activated+=CycleStarted;
            Scp914Events.ProcessingPlayer+=Process;
            Scp914Events.ProcessingInventoryItem+=CancelInventory;
            Scp914Events.ProcessingPickup+=CancelPickup;
            PlayerEvents.ChangedRole+=ChangedRole;
            PlayerEvents.Left+=Left;
            PlayerEvents.Death+=Death;
            PlayerEvents.DroppingItem+=Dropping;
            PlayerEvents.ChangingItem+=Changing;
            oldOffset=Decontamination.Offset;
            appliedOffset=oldOffset-config.DecontaminationDelay;
            Decontamination.Offset=appliedOffset; ownsOffset=true;
            RemoveNaturalLoot();
            Logger.Info("[Upgrader] Valid output types: "+catalog.Outputs.Length+
                "; unavailable: "+string.Join(", ",native.Items.Concat<ItemDefinition>(custom.Items)
                .Where(i=>i.Output&&!Available(i)).Select(i=>i.Id)));
        }

        void RemoveNaturalLoot()
        {
            bool Remove(ItemType t)
            {
                var d=catalog.Get(t.ToString());
                return d!=null && d.Category!="keycard" && (!d.NaturalSpawn || d.Value>=config.NaturalValueLimit);
            }
            foreach(var locker in Locker.List.SelectMany(l=>l.Chambers))
                foreach(var item in locker.Base.Content.Concat(locker.Base.ToBeSpawned).Distinct().ToArray())
                    if(item!=null && Pickup.Get(item) is Pickup p && Remove(p.Type)) locker.RemoveItem(p);
            foreach(var p in Pickup.List.ToArray())
                if(!p.IsDestroyed && Remove(p.Type)) p.Destroy();
        }

        internal override void Tick()
        {
            if(!active) return;
            CompletePending();
            if(Scp914Controller.Singleton==null || !Scp914Controller.Singleton.IsUpgrading)processed.Clear();
            abilities.Tick();
            Render();
        }
        internal override void Ended()
        {
            if(!active) return;
            string summary=stats.Render();
            foreach(var p in Player.ReadyList)
                if(!p.IsDestroyed)
                    try { p.SendBroadcast(summary,12); }
                    catch(Exception e) { Logger.Warn("[Upgrader] Summary delivery: "+e.Message); }
            Logger.Info(summary);
        }
        internal override void Stop()
        {
            if(!active) return;
            active=false;
            Scp914Events.Activated-=CycleStarted;
            Scp914Events.ProcessingPlayer-=Process;
            Scp914Events.ProcessingInventoryItem-=CancelInventory;
            Scp914Events.ProcessingPickup-=CancelPickup;
            PlayerEvents.ChangedRole-=ChangedRole;
            PlayerEvents.Left-=Left;
            PlayerEvents.Death-=Death;
            PlayerEvents.DroppingItem-=Dropping;
            PlayerEvents.ChangingItem-=Changing;
            pending.Clear(); processed.Clear(); animations.Clear(); lastHints.Clear();
            try { abilities?.Stop(); }
            finally
            {
                if(ownsOffset && Decontamination.Offset==appliedOffset) Decontamination.Offset=oldOffset;
                ownsOffset=false; abilities=null; stats=null; catalog=null; economy=null;
            }
        }
    }
}
