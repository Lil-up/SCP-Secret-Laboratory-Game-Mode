using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using YamlDotNet.RepresentationModel;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp914Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerStatsSystem;
using Scp914;
using UnityEngine;
using UserSettings.ServerSpecific;
using WWQ;
using WWQ.Modes.Upgrader;
using Sync=UserSettings.ServerSpecific.ServerSpecificSettingsSync;

internal static class UpgraderTests
{
    static void Check(bool ok,string test) {if(!ok)throw new Exception("Upgrader: "+test);}
    static readonly ItemCatalogConfig Native=new();
    static readonly CustomCatalogConfig Custom=new();
    static Catalog All()=>new(Native,Custom,_=>true);
    sealed class Fixed(double value):Random(1) {public override double NextDouble()=>value;}
    static bool Same(object a,object b)
    {
        if(a==null||b==null)return a==b;
        if(a.GetType()!=b.GetType())return false;
        if(a is string || a.GetType().IsValueType)return a.Equals(b);
        if(a is IEnumerable x && b is IEnumerable y)
        {
            var first=x.Cast<object>().ToArray();var second=y.Cast<object>().ToArray();
            return first.Length==second.Length&&first.Zip(second,Same).All(equal=>equal);
        }
        return a.GetType().GetProperties(BindingFlags.Instance|BindingFlags.Public)
            .Where(p=>p.CanRead).All(p=>Same(p.GetValue(a),p.GetValue(b)));
    }
    static void Yaml()
    {
        var parser=new DeserializerBuilder().WithNamingConvention(UnderscoredNamingConvention.Instance).Build();
        T Read<T>(string file) where T:new()
        {
            using var r=File.OpenText("Modes/Upgrader/"+file);
            var obj=parser.Deserialize<T>(r);
            Check(Same(obj,new T()),file+" matches defaults");
            return obj;
        }
        Check(Catalog.Valid(Read<ItemCatalogConfig>("items.yml"),Read<CustomCatalogConfig>("custom_items.yml"))&&
            Read<UpgraderConfig>("upgrader.yml").Valid(),"deserialized YAML valid");
        foreach(var file in Directory.GetFiles("Modes","*.yml",SearchOption.AllDirectories))
        {
            using var r=File.OpenText(file);var stream=new YamlStream();stream.Load(r);
            Check(stream.Documents.Count==1&&stream.Documents[0].RootNode is YamlMappingNode,file+" syntax");
        }
        var managed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Servers/scpsl/SCPSL_Data/Managed");
        AssemblyLoadContext.Default.Resolving+=(context,name)=>
        {
            string path=Path.Combine(managed,name.Name+".dll");
            return File.Exists(path)?context.LoadFromAssemblyPath(path):null;
        };
        var game=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(managed,"Assembly-CSharp.dll"));
        var real=Enum.GetNames(game.GetType("ItemType",true));
        Check(real.OrderBy(x=>x).SequenceEqual(Native.Items.Select(x=>x.Id).OrderBy(x=>x)),"real game ItemType catalog");
        Console.WriteLine("Upgrader YAML and real ItemType coverage OK ("+real.Length+" enum values)");
    }
    static void Economy()
    {
        Check(Catalog.Valid(Native,Custom)&&new UpgraderConfig().Valid(),"valid defaults");
        Check(Native.Items.Select(x=>x.Id).OrderBy(x=>x).SequenceEqual(Enum.GetNames<ItemType>().OrderBy(x=>x)),"enum coverage");
        var invalid=new ItemCatalogConfig(); invalid.Items.RemoveAt(0);
        Check(!Catalog.Valid(invalid,Custom)&&!new UpgraderConfig{FineChance=101}.Valid(),"invalid config");
        var catalog=All();var config=new UpgraderConfig{JackpotChance=0};
        var test=new UpgradeEconomy(config,catalog,new Random(43));
        foreach(var input in Native.Items.Concat<ItemDefinition>(Custom.Items).Where(x=>x.Input))
            for(int i=0;i<100;i++)
                foreach(var setting in Enum.GetValues<Setting>())
                {
                    var r=test.Roll(input,setting);
                    Check(r.Output.Length<=2&&r.Chance>=0&&r.Chance<=100,"bounded outputs");
                    if(setting is Setting.Rough or Setting.Coarse or Setting.OneToOne)
                        Check(r.ResultValue<=input.Value,"no certain gain");
                    if(setting==Setting.Rough && r.Outcome==Outcome.Success)Check(r.Output.Length==2&&r.Output.All(x=>x.Value<input.Value),"rough");
                    if(setting==Setting.Coarse&&r.Outcome==Outcome.Success)Check(r.ResultValue>=input.Value*.3m&&r.ResultValue<=input.Value*.8m,"coarse");
                    if(setting==Setting.Fine)Check(r.Target.Sum(x=>x.Value)<=input.Value*2&&r.Chance==50,"fine");
                    if(setting==Setting.VeryFine)
                        Check(r.Target.Sum(x=>x.Value)<=input.Value*r.RequestedMultiplier&&
                            r.Chance==Math.Min(100,100/r.ActualMultiplier),"actual mystic odds");
                }
        // Repeatedly split every resulting item until no exchange remains.
        var stack=new Stack<ItemDefinition>();stack.Push(catalog.Get("Jailbird"));
        int finalValue=0, nodes=0;
        while(stack.Count>0)
        {
            var item=stack.Pop();var split=test.Roll(item,Setting.Rough);
            Check(++nodes<=800,"finite split tree");
            if(split.Outcome==Outcome.Unchanged)finalValue+=item.Value;
            else foreach(var result in split.Output)stack.Push(result);
        }
        Check(finalValue<=4000,"recursive Rough value invariant");
        var rotating=catalog.Get("GunAK");
        for(int n=0;n<10000;n++)
        {
            var r=test.Roll(rotating,Setting.OneToOne);
            if(r.Output.Length>0)rotating=r.Output[0];
            Check(rotating.Value<=500,"repeated 1:1 value invariant");
        }
        var max=catalog.Get("midas_touch");var coin=catalog.Get("Coin");
        var success=new UpgradeEconomy(config,catalog,new Fixed(.25)).Roll(max,Setting.Fine);
        Check(success.Output.Length==2&&success.ResultValue==20000,"two maximum outputs");
        var burn=new UpgradeEconomy(new UpgraderConfig{JackpotChance=0,FineChance=0,BurnoutChanceOnFailure=100},catalog,new Random(5))
            .Roll(catalog.Get("GunCOM15"),Setting.Fine);
        Check(burn.Outcome==Outcome.Burnout&&burn.ResultValue is >=15 and <=75,"burnout");
        var fail=new UpgradeEconomy(config,catalog,new Fixed(.99));
        Check(fail.Roll(coin,Setting.Fine).Outcome==Outcome.Failed&&fail.Roll(coin,Setting.Fine,true).Outcome==Outcome.Insured,"loss/insurance");
        var jackpot=new UpgradeEconomy(new UpgraderConfig{JackpotChance=100},catalog,new Fixed(.99)).Roll(coin,Setting.Fine);
        Check(jackpot.Outcome==Outcome.Jackpot&&jackpot.ResultValue==10000,"jackpot maximum");
        Check(fail.Roll(coin,Setting.Fine,lucky:10).Chance==60&&fail.Roll(coin,Setting.Fine,midas:5).Outcome==Outcome.Success,"perks");
        var noPair=new UpgradeEconomy(config,catalog,new Random(1)).Roll(coin,Setting.Rough);
        Check(noPair.Outcome==Outcome.Unchanged,"no valid pair");
        var stats=new UpgradeStatistics();stats.Record("p","<p>",success,0);stats.Record("p","<p>",burn,0);
        Check(stats.Render().Contains("Total Upgrades: 2")&&stats.Render().Contains("Most Valuable Item: Midas Touch")&&!stats.Render().Contains("<p>"),"statistics");
    }

    static void Simulate()
    {
        var catalog=All();
        var values=new[]{"Coin","GunCOM15","GunAK","KeycardO5","Jailbird","midas_touch"};
        var settings=new[]{Setting.Fine,Setting.VeryFine};
        const int samples=10000;
        Console.WriteLine("Upgrader economy: input | setting | modifiers | gross return % | net return % | jackpot | burnout | insured");
        int seed=117,total=0;
        foreach(var id in values)
        foreach(var setting in settings)
        foreach(var modifier in new[]{"none","insurance","lucky","midas","no_jackpot","no_burnout"})
        {
            var cfg=new UpgraderConfig();
            if(modifier=="no_jackpot")cfg.JackpotChance=0;
            if(modifier=="no_burnout")cfg.BurnoutChanceOnFailure=0;
            var econ=new UpgradeEconomy(cfg,catalog,new Random(seed++));var item=catalog.Get(id);
            long gross=0,net=0;int jackpots=0,burnouts=0,insured=0;
            for(int i=0;i<samples;i++)
            {
                // Insurance cannot insure itself. Perks are priced when used, not treated as free.
                var r=econ.Roll(item,setting,modifier=="insurance"&&id!="insurance",
                    modifier=="lucky"?10:0,modifier=="midas"?5:0);
                gross+=r.ResultValue;net+=r.ResultValue;
                if(r.Outcome==Outcome.Jackpot)jackpots++;
                if(r.Outcome==Outcome.Burnout)burnouts++;
                if(r.Outcome==Outcome.Insured){insured++;net-=900;}
                if(r.LuckyUsed)net-=790;
                if(r.MidasUsed)net-=10000;
                Check(r.ResultValue<=20000,"return cap");
            }
            total+=samples;
            Console.WriteLine(FormattableString.Invariant($"{id} | {setting} | {modifier} | {100.0*gross/(samples*(double)item.Value):0.00} | {100.0*net/(samples*(double)item.Value):0.00} | {jackpots} | {burnouts} | {insured}"));
        }
        Console.WriteLine("Upgrader simulated "+total+" independent risky upgrades (all registered catalog outputs assumed available).");
    }

    static Player New(int id,RoleTypeId role)=>new(id){Role=role,Health=100,MaxHealth=100};
    static void Reset()
    {
        Player.List.Clear();Pickup.List.Clear();GameCore.RoundStart.singleton=new();
        Time.realtimeSinceStartup=0;Time.realtimeSinceStartupAsDouble=0;
        Sync.DefinedSettings=[new SSGroupHeader(99,"Other")];
    }
    static void Step(UpgraderMode mode,float sec=1)
    {Time.realtimeSinceStartup+=sec;Time.realtimeSinceStartupAsDouble+=sec;mode.Tick();}
    static void Process(Player p,Scp914KnobSetting setting)
    {
        var e=new Scp914ProcessingPlayerEventArgs{Player=p,NewPosition=new Vector3(10,1,0),KnobSetting=setting};
        Scp914Events.ProcessingPlayer(e);
        Check(e.IsAllowed,"native teleport allowed");
        p.Position=e.NewPosition;
        var inventory=new Scp914ProcessingInventoryItemEventArgs{Player=p,Item=p.CurrentItem};
        Scp914Events.ProcessingInventoryItem(inventory);Check(!inventory.IsAllowed,"native recipe veto");
    }
    static void Transactions()
    {
        Reset();var a=New(1,RoleTypeId.ClassD);var b=New(2,RoleTypeId.ClassD);
        a.CurrentItem=a.AddItem(ItemType.GunCOM15);b.CurrentItem=b.AddItem(ItemType.GunCOM15);
        var other=a.AddItem(ItemType.Medkit);
        var source=a.CurrentItem;var sourceB=b.CurrentItem;
        var loot=Pickup.Create(ItemType.Jailbird,Vector3.up);var key=Pickup.Create(ItemType.KeycardO5,Vector3.up);
        var items=new ItemCatalogConfig();foreach(var i in items.Items)i.Output=i.Id=="Coin";
        var customs=new CustomCatalogConfig();foreach(var i in customs.Items)i.Output=false;
        LabApi.Loader.ConfigurationLoader.ItemCatalogOverride=items;
        LabApi.Loader.ConfigurationLoader.CustomCatalogOverride=customs;
        var mode=new UpgraderMode(new Manual());
        LabApi.Loader.ConfigurationLoader.ItemCatalogOverride=null;
        LabApi.Loader.ConfigurationLoader.CustomCatalogOverride=null;
        mode.Start([a,b]);
        Check(loot.IsDestroyed&&!key.IsDestroyed&&Decontamination.Offset==-600&&a.Items.Contains(source),"natural only");
        var floor=new Scp914ProcessingPickupEventArgs{Pickup=key};Scp914Events.ProcessingPickup(floor);Check(!floor.IsAllowed&&!key.IsDestroyed,"floor preserved");
        Scp914Events.Activated(new());Process(a,Scp914KnobSetting.Rough);Process(a,Scp914KnobSetting.Rough);Process(b,Scp914KnobSetting.Rough);
        var drop=new PlayerDroppingItemEventArgs{Player=a,Item=source};PlayerEvents.DroppingItem(drop);
        Check(!drop.IsAllowed,"drop blocked during transaction");
        var change=new PlayerChangingItemEventArgs{Player=a,NewItem=other};PlayerEvents.ChangingItem(change);
        Check(!change.IsAllowed,"switch blocked");
        Step(mode);
        Check(a.Items.Count==3&&a.Items.Contains(other)&&!a.Items.Contains(source)&&b.Items.Count==2&&!b.Items.Contains(sourceB),"two independent deduplicated exchanges");
        a.CurrentItem=a.AddItem(ItemType.GunCOM15);
        while(a.Items.Count<8)a.AddItem(ItemType.Medkit);
        int ground=Pickup.List.Count;
        Scp914Events.Activated(new());Process(a,Scp914KnobSetting.Rough);Step(mode);
        Check(a.Items.Count==8&&Pickup.List.Count==ground+1,"overflow spawn one");
        b.CurrentItem=b.AddItem(ItemType.GunCOM15);source=b.CurrentItem;
        Scp914Events.Activated(new());Process(b,Scp914KnobSetting.Rough);
        Pickup.RejectCreation=true;Step(mode);Pickup.RejectCreation=false;
        Check(b.Items.Contains(source),"allocation failure preserves input");
        Scp914Events.Activated(new());Process(b,Scp914KnobSetting.Rough);PlayerEvents.Death(new(){Player=b});Step(mode);
        Check(b.Items.Contains(source),"death cancels transaction");
        Scp914Events.Activated(new());Process(b,Scp914KnobSetting.Rough);PlayerEvents.Left(new(){Player=b});Step(mode);
        Check(b.Items.Contains(source),"leave cancels transaction");
        InventorySystem.Configs.InventoryLimits.Limit=0;
        Scp914Events.Activated(new());Process(b,Scp914KnobSetting.Rough);ground=Pickup.List.Count;Step(mode);
        InventorySystem.Configs.InventoryLimits.Limit=8;
        Check(Pickup.List.Count==ground+2&&!b.Items.Contains(source),"category limit floor fallback");
        mode.Ended();Check(a.Result.Contains("Total Upgrades: 4"),"round stats");
        mode.Stop();mode.Stop();
        Check(Decontamination.Offset==0&&Scp914Events.ProcessingPlayer==null&&PlayerEvents.Hurting==null&&Sync.DefinedSettings.Length==1,"mode cleanup");
    }

    static void InsuranceTransactions()
    {
        Reset();var p=New(1,RoleTypeId.ClassD);
        var cfg=new UpgraderConfig{FineChance=100,JackpotChance=0,BurnoutChanceOnFailure=0};
        var items=new ItemCatalogConfig();foreach(var i in items.Items)i.Output=false;
        var customs=new CustomCatalogConfig();foreach(var i in customs.Items)i.Output=i.Id=="insurance";
        LabApi.Loader.ConfigurationLoader.UpgraderOverride=cfg;
        LabApi.Loader.ConfigurationLoader.ItemCatalogOverride=items;
        LabApi.Loader.ConfigurationLoader.CustomCatalogOverride=customs;
        var mode=new UpgraderMode(new Manual());
        LabApi.Loader.ConfigurationLoader.UpgraderOverride=null;
        LabApi.Loader.ConfigurationLoader.ItemCatalogOverride=null;
        LabApi.Loader.ConfigurationLoader.CustomCatalogOverride=null;
        mode.Start([p]);
        Item Craft()
        {
            cfg.FineChance=100;
            p.CurrentItem=p.AddItem(ItemType.GunAK);
            Scp914Events.Activated(new());Process(p,Scp914KnobSetting.Fine);Step(mode);
            return p.Items.Single(i=>i.Type==ItemType.Coin);
        }
        var policy=Craft();
        var input=p.AddItem(ItemType.KeycardO5);p.CurrentItem=input;
        cfg.FineChance=0;Scp914Events.Activated(new());Process(p,Scp914KnobSetting.Fine);Step(mode);
        Check(!p.Items.Contains(policy)&&p.Items.Contains(input),"insurance single consumption restores input");
        policy=Craft();cfg.FineChance=0;p.CurrentItem=policy;
        Scp914Events.Activated(new());Process(p,Scp914KnobSetting.Fine);Step(mode);
        Check(!p.Items.Contains(policy),"insurance cannot protect itself");
        mode.Stop();
    }
    static void Abilities()
    {
        Reset();var p=New(11,RoleTypeId.ClassD);var q=New(12,RoleTypeId.ClassD);var dog=New(13,RoleTypeId.Scp939);
        var cat=All();var a=new UpgraderAbilities(cat,new UpgraderConfig(),_=>false);a.Start();
        Item Give(string id,Player owner)
        {
            var d=cat.Get(id);var pick=Pickup.Create(Enum.Parse<ItemType>(d.NativeType),owner.Position);
            a.Register(pick,d);var item=owner.AddItem(pick);pick.Destroy();owner.CurrentItem=item;return item;
        }
        void Press(Player user,int key=731141)
        {
            var entry=Sync.DefinedSettings.OfType<SSKeybindSetting>().Single(k=>k.SettingId==key);
            entry.SyncIsPressed=true;Sync.ServerOnSettingValueReceived(user.ReferenceHub,entry);
            entry.SyncIsPressed=false;Sync.ServerOnSettingValueReceived(user.ReferenceHub,entry);
        }
        void Advance(float seconds){Time.realtimeSinceStartup+=seconds;Time.realtimeSinceStartupAsDouble+=seconds;a.Tick();}
        p.Health=10;Give("super_medkit",p);Press(p);Check(p.Health==100&&p.Items.Count==0,"healing");
        Give("energy_shot",p);Press(p);Advance(1);Check(p.StaminaRemaining==1&&p.GetEffect<CustomPlayerEffects.Invigorated>().IsEnabled,"native stamina");
        Give("regeneration",p);p.Health=20;Press(p);Advance(10);Check(p.Health==40,"regeneration");
        Give("flash_shield",p);Press(p);var hit=new PlayerHurtingEventArgs{Player=p,Attacker=dog};PlayerEvents.Hurting(hit);Check(!hit.IsAllowed,"shield");
        var env=new PlayerHurtingEventArgs{Player=p,DamageHandler=new WarheadDamageHandler()};PlayerEvents.Hurting(env);Check(env.IsAllowed,"warhead bypasses");
        Give("second_life",p);p.Health=0;var dying=new PlayerDyingEventArgs{Player=p};PlayerEvents.Dying(dying);
        Check(!dying.IsAllowed&&p.Health==50,"second life");
        Give("immortality",p);Press(p);var hurt=new PlayerHurtingEventArgs{Player=p,Attacker=q};PlayerEvents.Hurting(hurt);Check(!hurt.IsAllowed,"immortality");
        env=new PlayerHurtingEventArgs{Player=p,DamageHandler=new UniversalDamageHandler{TranslationId=DeathTranslations.Decontamination.Id}};PlayerEvents.Hurting(env);Check(env.IsAllowed,"decon bypass");
        Give("lucky_coin",p);Press(p);Give("midas_touch",p);Press(p);Check(a.Lucky(p)==10&&a.Midas(p)==5,"bonuses");
        var phantom=Give("phantom",p);Press(p);Check(p.GetEffect<CustomPlayerEffects.Invisible>().IsEnabled,"phantom");
        p.Items.Remove(phantom);q.Items.Add(phantom);q.CurrentItem=phantom;Press(q);Check(!q.GetEffect<CustomPlayerEffects.Invisible>().IsEnabled,"serial cooldown transfer");
        Give("ghost_light",q);var light=(FlashlightItem)q.CurrentItem;
        var toggle=new PlayerTogglingFlashlightEventArgs{Player=q,LightItem=light,NewState=true};PlayerEvents.TogglingFlashlight(toggle);
        Check(!toggle.IsAllowed&&light.IsEmitting&&dog.Connection.Lights.Last().NewState==false&&p.Connection.Lights.Last().NewState,"selective light");
        var stunner=(FirearmItem)Give("stunner",q);Physics.Hits=[new(3,new(){Target=new(){TargetHub=dog.ReferenceHub}})];
        PlayerEvents.DryFiredWeapon(new(){Player=q,FirearmItem=stunner});Physics.Hits=[];
        Check(dog.GetEffect<CustomPlayerEffects.Ensnared>().IsEnabled,"stunner");
        Advance(6);Check(!dog.GetEffect<CustomPlayerEffects.Ensnared>().IsEnabled,"stunner release");
        q.Items.Clear();var rifle=Give("vampire_rifle",q);q.Health=30;
        PlayerEvents.Hurt(new(){Player=dog,Attacker=q,DamageHandler=new FirearmDamageHandler{Firearm=new(){ItemSerial=rifle.Serial},WeaponType=rifle.Type,DealtHealthDamage=40}});
        Check(q.Health==38,"vampire actual damage");
        var dragon=(FirearmItem)Give("dragon_lore",q);
        PlayerEvents.ShotWeapon(new(){Player=q,FirearmItem=dragon});
        var shot=new PlayerShootingWeaponEventArgs{Player=q,FirearmItem=dragon};PlayerEvents.ShootingWeapon(shot);Check(!shot.IsAllowed,"dragon cooldown");
        var damage=new FirearmDamageHandler{Firearm=new(){ItemSerial=dragon.Serial},WeaponType=dragon.Type,Damage=10};
        PlayerEvents.Hurting(new(){Player=dog,Attacker=q,DamageHandler=damage});Check(damage.Damage==300,"dragon damage");
        var zeus=(MicroHIDItem)Give("zeus",q);Advance(1);zeus.Energy=.25f;Advance(1);Check(zeus.Energy==1,"finite reserve refill");
        zeus.Energy=.25f;Advance(1);Check(Math.Abs(zeus.Energy-.5f)<.001,"reserve exhaustion");
        zeus.IsBroken=true;
        var key=Give("skeleton_key",q);var door=new Door(0);
        var interaction=new PlayerInteractingDoorEventArgs{Player=q,Door=door};PlayerEvents.InteractingDoor(interaction);Check(interaction.CanOpen,"skeleton");
        Physics.Hits=[new(1,new(){DoorTarget=door})];Press(q,731142);Physics.Hits=[];
        Check(door.LockReason!=0,"door lock");Advance(16);Check(door.LockReason==0,"door unlock");
        a.Stop();
        Check(PlayerEvents.Hurting==null&&Sync.ServerOnSettingValueReceived==null&&Sync.DefinedSettings.Length==1,"ability cleanup");
    }

    internal static void Run()
    {
        Yaml();Economy();Transactions();InsuranceTransactions();Abilities();Simulate();
        Console.WriteLine("Upgrader catalog, economy, transactions, abilities, and cleanup OK");
    }
}
