using System;
using System.Collections.Generic;
using System.Linq;
using CustomPlayerEffects;
using Hints;
using InventorySystem;
using InventorySystem.Items;
using InventorySystem.Items.Pickups;
using Interactables.Interobjects.DoorUtils;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using Logger=LabApi.Features.Console.Logger;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerStatsSystem;
using UnityEngine;
using UserSettings.ServerSpecific;
using Sync=UserSettings.ServerSpecific.ServerSpecificSettingsSync;
using Time=UnityEngine.Time;

namespace WWQ.Modes.Upgrader
{
    internal sealed partial class UpgraderAbilities
    {
        sealed class Device
        {
            internal CustomDefinition Definition;
            internal double ReadyAt,Reserve;
            internal bool Initialized;
        }
        sealed class Effects
        {
            internal double StaminaEnd,RegenEnd,RegenAt,ShieldEnd,ImmortalEnd,InvisibleEnd;
            internal double RegenAmount;
            internal bool OwnsInvisible,OwnsInvigorated;
            internal decimal Lucky,Midas;
        }
        readonly Catalog catalog;
        readonly UpgraderConfig config;
        readonly Dictionary<ushort,Device> devices=new();
        readonly HashSet<ushort> freshWeapons=new();
        readonly Dictionary<Player,Effects> effects=new();
        readonly Dictionary<Player,int> pressed=new();
        readonly List<ServerSpecificSettingBase> settings=new();
        internal HintParameter[] Keys => settings.Count==0?null:keyHints;
        readonly HintParameter[] keyHints={new SSKeybindHintParameter(Primary),new SSKeybindHintParameter(Secondary)};
        readonly Dictionary<Door,double> locked=new();
        readonly HashSet<Player> syncPending=new();
        readonly Func<Player,bool> busy;
        double nextPrune;
        const int Primary=731141,Secondary=731142;

        static double Now=>Time.realtimeSinceStartupAsDouble;
        static bool Ready(Player p)=>p!=null&&!p.IsDestroyed&&p.IsReady;
        static bool Live(Player p)=>Ready(p)&&p.IsAlive;
        internal UpgraderAbilities(Catalog catalog,UpgraderConfig config,Func<Player,bool> busy)
        {this.catalog=catalog;this.config=config;this.busy=busy;}
        Device DeviceFor(Item item)=>item!=null && devices.TryGetValue(item.Serial,out var d) &&
            d.Definition.BaseType==item.Type.ToString()?d:null;
        Device DeviceFor(FirearmDamageHandler handler)=>handler.Firearm!=null &&
            devices.TryGetValue(handler.Firearm.ItemSerial,out var d) &&
            d.Definition.BaseType==handler.WeaponType.ToString()?d:null;
        internal ItemDefinition Definition(Item item)=>item==null?null:(ItemDefinition)DeviceFor(item)?.Definition??catalog.Get(item.Type.ToString());
        internal bool Is(Item item,string id)=>DeviceFor(item)?.Definition.Id==id;
        internal bool CanRegister(ushort serial)=>!devices.ContainsKey(serial)&&!freshWeapons.Contains(serial);
        internal void Register(Pickup pickup,ItemDefinition item)
        {
            if(item.Category=="firearm" || item.Id=="stunner") freshWeapons.Add(pickup.Serial);
            if(item is CustomDefinition d)
                devices.Add(pickup.Serial,new Device{Definition=d,Reserve=d.Id=="zeus"?d.Amount:0});
        }
        internal bool Remove(Player p,Item item)
        {
            if(item==null || !p.Items.Contains(item)) return false;
            ushort serial=item.Serial;
            try { p.RemoveItem(item); }
            catch(Exception ex){Logger.Warn("[Upgrader] Item removal: "+ex.Message);}
            if(p.Items.Any(i=>i.Serial==serial)) return false;
            devices.Remove(serial);
            freshWeapons.Remove(serial);
            return true;
        }
        Effects State(Player p)
        {
            if(!effects.TryGetValue(p,out var s)) effects[p]=s=new Effects();
            return s;
        }
        internal decimal Lucky(Player p)=>effects.TryGetValue(p,out var s)?s.Lucky:0;
        internal decimal Midas(Player p)=>effects.TryGetValue(p,out var s)?s.Midas:0;
        internal int ConsumeBonuses(Player p,UpgradeResult result)
        {
            if(!effects.TryGetValue(p,out var s)) return 0;
            int spent=0;
            if(result.LuckyUsed) {s.Lucky=0;spent+=catalog.Get("lucky_coin").Value;}
            if(result.MidasUsed) {s.Midas=0;spent+=catalog.Get("midas_touch").Value;}
            return spent;
        }
        internal string Status(Player p,Item item)
        {
            var d=DeviceFor(item);
            if(d==null) return "";
            if(d.Definition.Id=="zeus") return FormattableString.Invariant($"Reserve: {d.Reserve*100:0}%");
            if(d.Definition.Id is "insurance" or "second_life") return "PASSIVE";
            if(d.Definition.Id is "ghost_light" or "vampire_rifle") return "ACTIVE WHEN USED";
            if(d.ReadyAt>Now) return FormattableString.Invariant($"Cooldown: {Math.Ceiling(d.ReadyAt-Now)}s");
            return d.Definition.Id is "dragon_lore" or "stunner"?"LMB READY":
                d.Definition.Id=="skeleton_key"?(Keys==null?"Interact / lock unavailable":"Interact / [{1}] Lock"):
                Keys==null?"Key unavailable":"[{0}] READY";
        }
        internal void Start()
        {
            InventoryExtensions.OnItemAdded+=ItemAdded;
            PlayerEvents.UsingItem+=Using;
            PlayerEvents.FlippingCoin+=Coin;
            PlayerEvents.ThrowingProjectile+=Throwing;
            PlayerEvents.ShootingWeapon+=Shooting;
            PlayerEvents.ShotWeapon+=Shot;
            PlayerEvents.DryFiredWeapon+=DryFire;
            PlayerEvents.ReloadingWeapon+=Reload;
            PlayerEvents.UnloadingWeapon+=Unload;
            PlayerEvents.ChangingAttachments+=Attachments;
            PlayerEvents.Hurting+=Hurting;
            PlayerEvents.Hurt+=Hurt;
            PlayerEvents.Dying+=Dying;
            PlayerEvents.InteractingDoor+=DoorUse;
            PlayerEvents.TogglingFlashlight+=ToggleLight;
            PlayerEvents.ChangedItem+=ChangedItem;
            PlayerEvents.ChangedRole+=Role;
            PlayerEvents.Death+=Death;
            PlayerEvents.Joined+=Joined;
            PlayerEvents.Left+=Left;
            BindScp(true);
            RegisterSettings();
        }

        internal void Stop()
        {
            InventoryExtensions.OnItemAdded-=ItemAdded;
            PlayerEvents.UsingItem-=Using;
            PlayerEvents.FlippingCoin-=Coin;
            PlayerEvents.ThrowingProjectile-=Throwing;
            PlayerEvents.ShootingWeapon-=Shooting;
            PlayerEvents.ShotWeapon-=Shot;
            PlayerEvents.DryFiredWeapon-=DryFire;
            PlayerEvents.ReloadingWeapon-=Reload;
            PlayerEvents.UnloadingWeapon-=Unload;
            PlayerEvents.ChangingAttachments-=Attachments;
            PlayerEvents.Hurting-=Hurting;
            PlayerEvents.Hurt-=Hurt;
            PlayerEvents.Dying-=Dying;
            PlayerEvents.InteractingDoor-=DoorUse;
            PlayerEvents.TogglingFlashlight-=ToggleLight;
            PlayerEvents.ChangedItem-=ChangedItem;
            PlayerEvents.ChangedRole-=Role;
            PlayerEvents.Death-=Death;
            PlayerEvents.Joined-=Joined;
            PlayerEvents.Left-=Left;
            BindScp(false);
            Sync.ServerOnSettingValueReceived-=Input;
            Cleanup(()=>Sync.DefinedSettings=(Sync.DefinedSettings??Array.Empty<ServerSpecificSettingBase>())
                .Where(s=>!settings.Any(k=>ReferenceEquals(k,s))).ToArray());
            settings.Clear(); Cleanup(PushSettings);
            foreach(var door in locked.Keys.ToArray()) Cleanup(()=>Unlock(door));
            foreach(var p in frozen.Keys.ToArray()) Cleanup(()=>Unfreeze(p));
            foreach(var p in effects.Keys.ToArray()) Cleanup(()=>Clear(p));
            foreach(var p in Player.ReadyList) if(Ready(p)) Cleanup(()=>Snapshot(p,false));
            devices.Clear(); freshWeapons.Clear(); syncPending.Clear(); pressed.Clear();
            locked.Clear(); frozen.Clear(); effects.Clear();
        }
        static void Cleanup(Action action)
        {
            try { action(); } catch(Exception e) { Logger.Warn("[Upgrader] Cleanup: "+e.Message); }
        }

        void RegisterSettings()
        {
            var current=Sync.DefinedSettings??Array.Empty<ServerSpecificSettingBase>();
            if(current.Any(s=>s!=null&&s.SettingId>=Primary-1&&s.SettingId<=Secondary))
            {Logger.Warn("[Upgrader] SSS IDs occupied; key abilities unavailable.");return;}
            settings.Add(new SSGroupHeader(Primary-1,"Upgrader"));
            settings.Add(new SSKeybindSetting(Primary,"Use held custom item",(KeyCode)Enum.Parse(typeof(KeyCode),config.AbilityKey)));
            settings.Add(new SSKeybindSetting(Secondary,"Custom secondary ability",(KeyCode)Enum.Parse(typeof(KeyCode),config.SecondaryKey)));
            Sync.DefinedSettings=current.Concat(settings).ToArray();
            Sync.ServerOnSettingValueReceived+=Input;
            PushSettings();
        }
        static void PushSettings()
        {
            foreach(var p in Player.ReadyList)
                if(Ready(p) && p.IsPlayer && (Sync.SendOnJoinFilter?.Invoke(p.ReferenceHub)??true))
                    try {Sync.SendToPlayer(p.ReferenceHub);} catch(Exception e){Logger.Warn("[Upgrader] SSS "+e.Message);}
        }
        void Input(ReferenceHub hub,ServerSpecificSettingBase entry)
        {
            if(entry is not SSKeybindSetting key || key.SettingId<Primary || key.SettingId>Secondary) return;
            var p=Player.Get(hub);
            if(!Live(p)) return;
            int bit=1<<(key.SettingId-Primary);
            pressed.TryGetValue(p,out var previous);
            pressed[p]=key.SyncIsPressed?previous|bit:previous&~bit;
            if(!key.SyncIsPressed || (previous&bit)!=0 || busy(p)) return;
            try { Activate(p,key.SettingId==Secondary); }
            catch(Exception e){Logger.Warn("[Upgrader] Ability failed: "+e.Message);}
        }

        void Activate(Player p,bool secondary)
        {
            var item=p.CurrentItem;
            var device=DeviceFor(item);
            if(device==null || device.ReadyAt>Now || !p.Items.Contains(item)) return;
            var d=device.Definition;
            if(secondary)
            {
                if(d.Id=="skeleton_key" && LockDoor(p,d)) device.ReadyAt=Now+d.Cooldown;
                return;
            }
            var s=State(p);
            switch(d.Id)
            {
                case "super_medkit":
                    if(p.Health<p.MaxHealth && Remove(p,item)) p.Health=Math.Min(p.MaxHealth,p.Health+p.MaxHealth*(float)(d.Amount/100));
                    break;
                case "energy_shot":
                    if(s.StaminaEnd<=Now && !p.GetEffect<Invigorated>().IsEnabled)
                    {
                        // Native Invigorated has StaminaUsageMultiplier=0 on both game endpoints.
                        p.EnableEffect<Invigorated>(1,(float)d.Duration,false);
                        if(p.GetEffect<Invigorated>().IsEnabled)
                        {
                            if(Remove(p,item))
                            {
                                s.OwnsInvigorated=true;
                                s.StaminaEnd=Now+d.Duration;
                                p.StaminaRemaining=1;
                            }
                            else p.DisableEffect<Invigorated>();
                        }
                    }
                    break;
                case "lucky_coin":
                    if(s.Lucky==0 && Remove(p,item)) s.Lucky=(decimal)d.Amount;
                    break;
                case "regeneration":
                    if(s.RegenEnd<=Now && Remove(p,item))
                    {s.RegenEnd=Now+d.Duration;s.RegenAt=Now+1;s.RegenAmount=d.Amount;}
                    break;
                case "flash_shield":
                    if(s.ShieldEnd<=Now && Remove(p,item)) s.ShieldEnd=Now+d.Duration;
                    break;
                case "phantom":
                    if(s.InvisibleEnd<=Now && !p.GetEffect<Invisible>().IsEnabled)
                    {
                        p.EnableEffect<Invisible>(1,(float)d.Duration,false);
                        if(p.GetEffect<Invisible>().IsEnabled)
                        {s.OwnsInvisible=true;s.InvisibleEnd=Now+d.Duration;device.ReadyAt=Now+d.Cooldown;}
                    }
                    break;
                case "immortality":
                    if(s.ImmortalEnd<=Now && Remove(p,item)) s.ImmortalEnd=Now+d.Duration;
                    break;
                case "midas_touch":
                    if(s.Midas==0 && Remove(p,item)) s.Midas=(decimal)d.Amount;
                    break;
            }
        }
        void ItemAdded(ReferenceHub hub,ItemBase item,ItemPickupBase source)
        {
            if(item==null || !freshWeapons.Remove(item.ItemSerial)) return;
            if(Item.Get(item) is FirearmItem gun)
            {
                gun.StoredAmmo=0;
                if(gun.ChamberedAmmo>0) gun.ChamberedAmmo=0;
                Arm(gun);
            }
        }
        void Using(PlayerUsingItemEventArgs e) {if(DeviceFor(e.UsableItem)!=null)e.IsAllowed=false;}
        void Coin(PlayerFlippingCoinEventArgs e) {if(DeviceFor(e.CoinItem)!=null)e.IsAllowed=false;}
        void Throwing(PlayerThrowingProjectileEventArgs e) {if(Is(e.Player.CurrentItem,"flash_shield")) e.IsAllowed=false;}
        void DoorUse(PlayerInteractingDoorEventArgs e)
        {
            if(e.IsAllowed && Is(e.Player.CurrentItem,"skeleton_key") && !busy(e.Player) && e.Door!=null &&
                !e.Door.IsLocked && e.Door is not ElevatorDoor && e.Door is not CheckpointDoor) e.CanOpen=true;
        }
        bool LockDoor(Player p,CustomDefinition d)
        {
            var nearest=Physics.RaycastAll(p.Camera.position,p.Camera.forward,(float)d.Amount,
                LayerMask.GetMask("Default","Door","Hitbox","Glass"),QueryTriggerInteraction.Collide)
                .OrderBy(h=>h.distance).FirstOrDefault(h=>!h.collider.TryGetComponent<HitboxIdentity>(out var box)||box.TargetHub!=p.ReferenceHub);
            if(nearest.collider==null) return false;
            var native=nearest.collider.GetComponentInParent<DoorVariant>();
            if(native==null) return false;
            var door=Door.Get(native);
            if(door==null||door.IsDestroyed||door.IsLocked||door.IsOpened||door is ElevatorDoor||door is CheckpointDoor) return false;
            locked[door]=Now+d.Duration;
            door.Lock(DoorLockReason.SpecialDoorFeature,true);
            return true;
        }
        void Unlock(Door door)
        {
            locked.Remove(door);
            if(!door.IsDestroyed && (door.LockReason&DoorLockReason.SpecialDoorFeature)!=0)
                door.Lock(DoorLockReason.SpecialDoorFeature,false);
        }
        void Shooting(PlayerShootingWeaponEventArgs e)
        {
            var d=DeviceFor(e.FirearmItem);
            if(d==null) return;
            if(d.Definition.Id=="stunner" || d.Definition.Id=="dragon_lore" && (d.ReadyAt>Now||busy(e.Player))) e.IsAllowed=false;
        }
        void Shot(PlayerShotWeaponEventArgs e)
        {
            var d=DeviceFor(e.FirearmItem);
            if(d?.Definition.Id=="dragon_lore") d.ReadyAt=Now+d.Definition.Cooldown;
        }
        void Reload(PlayerReloadingWeaponEventArgs e){if(Is(e.FirearmItem,"stunner"))e.IsAllowed=false;}
        void Unload(PlayerUnloadingWeaponEventArgs e){if(Is(e.FirearmItem,"stunner"))e.IsAllowed=false;}
        void Attachments(PlayerChangingAttachmentsEventArgs e){if(Is(e.FirearmItem,"stunner"))e.IsAllowed=false;}
        static bool Environmental(DamageHandlerBase handler)=>handler is WarheadDamageHandler || handler is UniversalDamageHandler u &&
            (u.TranslationId==DeathTranslations.Warhead.Id||u.TranslationId==DeathTranslations.Decontamination.Id);
        void Hurting(PlayerHurtingEventArgs e)
        {
            if(!e.IsAllowed||Environmental(e.DamageHandler)) return;
            if(e.Attacker!=null && Frozen(e.Attacker)){e.IsAllowed=false;return;}
            if(e.DamageHandler is FirearmDamageHandler gun)
            {
                var device=DeviceFor(gun);
                if(device?.Definition.Id=="stunner"){e.IsAllowed=false;return;}
                if(device?.Definition.Id=="dragon_lore") gun.Damage=(float)device.Definition.Amount;
            }
            if(effects.TryGetValue(e.Player,out var s) && (s.ImmortalEnd>Now||s.ShieldEnd>Now)) e.IsAllowed=false;
        }
        void Hurt(PlayerHurtEventArgs e)
        {
            if(!Live(e.Attacker)||e.Attacker==e.Player||e.DamageHandler is not FirearmDamageHandler gun) return;
            var d=DeviceFor(gun)?.Definition;
            if(d?.Id=="vampire_rifle")
                e.Attacker.Health=Math.Min(e.Attacker.MaxHealth,e.Attacker.Health+Math.Max(0,gun.TotalDamageDealt)*(float)(d.Amount/100));
        }
        void Dying(PlayerDyingEventArgs e)
        {
            if(!e.IsAllowed||Environmental(e.DamageHandler)) return;
            var item=e.Player.Items.FirstOrDefault(i=>Is(i,"second_life"));
            var d=DeviceFor(item)?.Definition;
            if(d!=null&&Remove(e.Player,item))
            { e.Player.Health=Math.Min(e.Player.MaxHealth,(float)d.Amount);e.IsAllowed=false; }
        }
        void Joined(PlayerJoinedEventArgs e)=>syncPending.Add(e.Player);
        void Role(PlayerChangedRoleEventArgs e){Clear(e.Player);Unfreeze(e.Player);syncPending.Add(e.Player);}
        void Death(PlayerDeathEventArgs e){Clear(e.Player);Unfreeze(e.Player);}
        void Left(PlayerLeftEventArgs e){Clear(e.Player);Unfreeze(e.Player);syncPending.Remove(e.Player);pressed.Remove(e.Player);}
        void Clear(Player p)
        {
            if(effects.TryGetValue(p,out var s)&&!p.IsDestroyed)
            {
                if(s.OwnsInvisible&&p.GetEffect<Invisible>().Intensity==1)p.DisableEffect<Invisible>();
                if(s.OwnsInvigorated&&p.GetEffect<Invigorated>().Intensity==1)p.DisableEffect<Invigorated>();
            }
            effects.Remove(p);
        }
        internal void Tick()
        {
            double now=Now;
            foreach(var pair in effects.ToArray())
            {
                var p=pair.Key;var s=pair.Value;
                if(!Live(p)){Clear(p);continue;}
                if(s.OwnsInvigorated && s.StaminaEnd<=now)
                {
                    if(p.GetEffect<Invigorated>().Intensity==1)p.DisableEffect<Invigorated>();
                    s.OwnsInvigorated=false;
                }
                if(s.RegenAt>0 && s.RegenAt<=now && s.RegenAt<=s.RegenEnd)
                {
                    int steps=(int)Math.Floor(Math.Min(now,s.RegenEnd)-s.RegenAt)+1;
                    p.Health=Math.Min(p.MaxHealth,p.Health+(float)(steps*s.RegenAmount));
                    s.RegenAt+=steps;
                }
                if(s.OwnsInvisible&&s.InvisibleEnd<=now)
                {
                    if(p.GetEffect<Invisible>().Intensity==1)p.DisableEffect<Invisible>();
                    s.OwnsInvisible=false;
                }
            }
            foreach(var pair in locked.ToArray()) if(pair.Value<=now||pair.Key.IsDestroyed)Unlock(pair.Key);
            foreach(var pair in frozen.ToArray()) if(pair.Value.Until<=now||!Live(pair.Key))Unfreeze(pair.Key);
            foreach(var p in syncPending.ToArray()) if(p==null||p.IsDestroyed)syncPending.Remove(p);else if(Connected(p)){Snapshot(p,p.Role==RoleTypeId.Scp939);syncPending.Remove(p);}
            foreach(var p in Player.ReadyList)
            {
                if(!Live(p))continue;
                if(p.CurrentItem is FirearmItem gun) Arm(gun);
                if(p.CurrentItem is MicroHIDItem item)
                {
                    var d=DeviceFor(item);
                    if(d?.Definition.Id!="zeus"||item.IsBroken)continue;
                    if(!d.Initialized){item.Energy=1;d.Initialized=true;}
                    if(item.Energy<.99f&&d.Reserve>0)
                    {
                        double fill=Math.Min(1-item.Energy,d.Reserve);
                        item.Energy+=(float)fill;d.Reserve-=fill;
                    }
                }
            }
            if(now<nextPrune)return;
            nextPrune=now+2;
            var present=new HashSet<ushort>(Pickup.List.Where(p=>!p.IsDestroyed).Select(p=>p.Serial));
            foreach(var p in Player.List)if(!p.IsDestroyed)foreach(var i in p.Items)present.Add(i.Serial);
            foreach(var serial in devices.Keys.Where(s=>!present.Contains(s)).ToArray())devices.Remove(serial);
            freshWeapons.RemoveWhere(s=>!present.Contains(s));
        }
    }
}
