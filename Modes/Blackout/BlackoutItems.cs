using System.Collections.Generic;
using System.Linq;
using InventorySystem;
using InventorySystem.Items;
using InventorySystem.Items.Pickups;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Arguments.Scp914Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using Time = UnityEngine.Time;

namespace WWQ.Modes.Blackout
{
    internal sealed class BlackoutItems
    {
        readonly HashSet<Player> dirty = new();
        readonly HashSet<Pickup> spawned = new();
        readonly LampBank lamps;
        readonly BlackoutFlashlightVisibility visibility;
        readonly BlackoutConfig config;

        readonly int startingBatteries;
        internal readonly BlackoutStunner Stunner;
        internal BlackoutBalance Balance;
        internal void SetRate(Player p, double rate)
        {
            if (p.CurrentItem is FlashlightItem lamp && !lamp.IsDestroyed)
                Get(lamp).SetRate(Time.realtimeSinceStartupAsDouble, rate);
        }

        internal BlackoutItems(BlackoutConfig config)
        {
            this.config = config;
            Stunner = new BlackoutStunner(config);
            lamps = new LampBank(config);
            visibility = new BlackoutFlashlightVisibility(lamps, config.HideFlashlightsFromScp939);
            startingBatteries = config.StartingBatteries;
        }

        internal static bool Safe(ItemType type) => type.ToString().StartsWith("Keycard", System.StringComparison.Ordinal) ||
            type is ItemType.Medkit or ItemType.Adrenaline or ItemType.Painkillers or ItemType.SCP500
                or ItemType.Flashlight or ItemType.Coin or ItemType.Radio or ItemType.SurfaceAccessPass
                or ItemType.ArmorLight or ItemType.ArmorCombat or ItemType.ArmorHeavy or ItemType.SCP268;

        internal void Start(Player[] players)
        {
            PlayerEvents.PickingUpItem += PickingUp;
            PlayerEvents.PickingUpAmmo += Ammo;
            PlayerEvents.ChangingItem += Changing;
            PlayerEvents.UsingItem += Using;
            PlayerEvents.ShootingWeapon += Shooting;
            PlayerEvents.ThrowingProjectile += Throwing;
            PlayerEvents.InteractingScp330 += Candy;
            PlayerEvents.FlippingCoin += Recharge;
            visibility.Start();
            PlayerEvents.DroppingItem += Dropping;
            PlayerEvents.ChangedItem += Changed;
            ServerEvents.ItemSpawning += Spawning;
            ServerEvents.PickupCreated += Created;
            Scp914Events.ProcessingInventoryItem += ProcessingItem;
            Scp914Events.ProcessingPickup += ProcessingPickup;
            InventoryExtensions.OnItemAdded += Added;
            InventoryExtensions.OnItemRemoved += Removed;
            Inventory.OnAmmoModified += Modified;

            // Include deferred locker contents before destroying network pickups.
            foreach (var chamber in Locker.List.SelectMany(l => l.Chambers))
            {
                var items = chamber.Base.Content.Concat(chamber.Base.ToBeSpawned).Distinct().ToArray();
                foreach (var item in items)
                    if (item != null && Pickup.Get(item) is Pickup p && !Safe(p.Type)) chamber.RemoveItem(p);
            }
            foreach (var pickup in Pickup.List.ToArray())
                if (!pickup.IsDestroyed && !Safe(pickup.Type)) pickup.Destroy();

            foreach (var p in players)
            {
                if (p.Role == RoleTypeId.ClassD) EquipClassD(p);
                else Sanitize(p);
            }
            Stunner.Start(players);
        }

        void EquipClassD(Player player)
        {
            // Replace any lobby or role leftovers once. Found items stay in the inventory.
            player.ClearInventory();
            player.AddItem(ItemType.Flashlight);
            for (int i = 0; i < startingBatteries; i++) player.AddItem(ItemType.Coin);
        }

        internal void Stop()
        {
            PlayerEvents.PickingUpItem -= PickingUp;
            PlayerEvents.PickingUpAmmo -= Ammo;
            PlayerEvents.ChangingItem -= Changing;
            PlayerEvents.UsingItem -= Using;
            PlayerEvents.ShootingWeapon -= Shooting;
            PlayerEvents.ThrowingProjectile -= Throwing;
            PlayerEvents.InteractingScp330 -= Candy;
            PlayerEvents.FlippingCoin -= Recharge;
            PlayerEvents.DroppingItem -= Dropping;
            PlayerEvents.ChangedItem -= Changed;
            ServerEvents.ItemSpawning -= Spawning;
            ServerEvents.PickupCreated -= Created;
            Scp914Events.ProcessingInventoryItem -= ProcessingItem;
            Scp914Events.ProcessingPickup -= ProcessingPickup;
            InventoryExtensions.OnItemAdded -= Added;
            InventoryExtensions.OnItemRemoved -= Removed;
            Inventory.OnAmmoModified -= Modified;
            Stunner.Stop();
            dirty.Clear();
            spawned.Clear();
            visibility.Stop();
            lamps.Clear();
        }

        void Sanitize(Player p)
        {
            if (p == null || p.IsDestroyed) return;
            foreach (var item in p.Items.Where(i => !Allowed(p, i.Type, i.Serial)).ToArray()) p.RemoveItem(item);
            if (p.Ammo.Values.Any(n => n > 0)) p.ClearAmmo();
        }

        // Defer removal until the engine has finished adding the item to its collections.
        void Added(ReferenceHub hub, ItemBase item, ItemPickupBase pickup)
        {
            if (item != null && !Safe(item.ItemTypeId)) Modified(hub);
        }
        void Removed(ReferenceHub hub, ItemBase item, ItemPickupBase pickup)
        {
            if (item != null && item.ItemTypeId == ItemType.Flashlight)
                lamps.Get(item.ItemSerial).Stop(Time.realtimeSinceStartupAsDouble);
        }
        void Modified(ReferenceHub hub)
        {
            if (hub != null && Player.Get(hub) is Player p) dirty.Add(p);
        }
        void Created(PickupCreatedEventArgs ev) => spawned.Add(ev.Pickup);
        static void Spawning(ItemSpawningEventArgs ev) { if (!Safe(ev.ItemType)) ev.IsAllowed = false; }
        bool Allowed(Player player, ItemType type, ushort serial) => Safe(type) ||
            (player.Role == RoleTypeId.ClassD && Stunner.Registered(type, serial));
        void PickingUp(PlayerPickingUpItemEventArgs ev)
        {
            if (!Allowed(ev.Player, ev.Pickup.Type, ev.Pickup.Serial)) ev.IsAllowed = false;
        }
        static void Ammo(PlayerPickingUpAmmoEventArgs ev) => ev.IsAllowed = false;
        void Changing(PlayerChangingItemEventArgs ev)
        {
            if (ev.NewItem != null && !Allowed(ev.Player, ev.NewItem.Type, ev.NewItem.Serial)) ev.IsAllowed = false;
        }
        static void Using(PlayerUsingItemEventArgs ev) { if (!Safe(ev.UsableItem.Type)) ev.IsAllowed = false; }
        static void Shooting(PlayerShootingWeaponEventArgs ev) => ev.IsAllowed = false;
        static void Throwing(PlayerThrowingProjectileEventArgs ev) => ev.IsAllowed = false;
        static void Candy(PlayerInteractingScp330EventArgs ev) => ev.IsAllowed = false;
        // SCP-914 raises one cancellable event per held item and floor pickup. Allow only native
        // keycard processors so mixed batches leave every non-card item untouched.
        void ProcessingItem(Scp914ProcessingInventoryItemEventArgs ev) =>
            ev.IsAllowed = Scp914Policy.Allows(ev.Item?.Type.ToString(), config.AllowKeycardUpgrades);
        void ProcessingPickup(Scp914ProcessingPickupEventArgs ev) =>
            ev.IsAllowed = Scp914Policy.Allows(ev.Pickup?.Type.ToString(), config.AllowKeycardUpgrades);

        Lamp Get(FlashlightItem item) => lamps.Get(item.Serial);

        void Dropping(PlayerDroppingItemEventArgs ev) { if (ev.IsAllowed) visibility.Off(ev.Item); }
        void Changed(PlayerChangedItemEventArgs ev)
        {
            Stunner.Arm(ev.NewItem);
            visibility.Equipped(ev.NewItem as FlashlightItem, Balance?.Rate(ev.Player) ?? 1);
            visibility.Off(ev.OldItem);
        }

        internal System.Func<Player,bool> Helper;
        internal bool Supply(FlashlightItem light) => Get(light).Battery.Refill(50);
        void Recharge(PlayerFlippingCoinEventArgs ev)
        {
            if (!ev.IsAllowed || (ev.Player.Role != RoleTypeId.ClassD && Helper?.Invoke(ev.Player)!=true)) return;
            ev.IsAllowed = false;
            var light = ev.Player.Items.OfType<FlashlightItem>().OrderBy(i => Get(i).Battery.Charge).FirstOrDefault();
            if (light != null && Get(light).Battery.Refill()) ev.Player.RemoveItem(ev.CoinItem);
        }

        internal int? Charge(Player p)
        {
            var item = p.CurrentItem as FlashlightItem ?? p.Items.OfType<FlashlightItem>()
                .OrderBy(i => Get(i).Battery.Charge).FirstOrDefault();
            return item == null ? null : Get(item).Battery.Percent;
        }

        internal void Tick(double now, IEnumerable<Player> players)
        {
            Balance?.BeginTick();
            Stunner.Tick(now);
            visibility.FlushPending();
            if (dirty.Count > 0)
            {
                var pending = dirty.ToArray();
                dirty.Clear();
                foreach (var player in pending) Sanitize(player);
            }
            if (spawned.Count > 0)
            {
                var pending = spawned.ToArray();
                spawned.Clear();
                foreach (var p in pending)
                    if (p != null && !p.IsDestroyed && !Safe(p.Type) && !Stunner.Registered(p.Type, p.Serial)) p.Destroy();
            }
            foreach (var p in players)
            {
                if (p.CurrentItem is FlashlightItem light)
                {
                    double squared = light.IsEmitting && Balance != null ? Balance.NearestSquared(p) : double.PositiveInfinity;
                    visibility.Update(light, now, squared, Balance?.Rate(p) ?? 1);
                }
                else if (p.CurrentItem is FirearmItem gun) Stunner.Arm(gun);
            }
        }
    }
}
