using System;
using System.Collections.Generic;
using System.Linq;

namespace WWQ.Modes.Upgrader
{
    public class ItemDefinition
    {
        public string Id {get;set;}
        public string Name {get;set;}
        public int Value {get;set;}
        public string Category {get;set;}
        public bool Input {get;set;} = true;
        public bool Output {get;set;} = true;
        public bool NaturalSpawn {get;set;} = true;
        public int AmmoPack {get;set;}
        public string Notes {get;set;}
        internal virtual string NativeType => Id;
    }
    public sealed class CustomDefinition : ItemDefinition
    {
        public string BaseType {get;set;}
        public string Description {get;set;}
        public double Duration {get;set;}
        public double Cooldown {get;set;}
        public double Amount {get;set;}
        internal override string NativeType => BaseType;
    }
    public sealed class ItemCatalogConfig
    {
        public List<ItemDefinition> Items {get;set;}=new List<ItemDefinition>
        {
            new ItemDefinition { Id = "None", Name = "None", Value = 0, Category = "technical", Input = false, Output = false, NaturalSpawn = false, AmmoPack = 0, Notes = "Sentinel; no item" },
            new ItemDefinition { Id = "KeycardJanitor", Name = "Janitor Keycard", Value = 50, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardScientist", Name = "Scientist Keycard", Value = 100, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardResearchCoordinator", Name = "Research Coordinator Keycard", Value = 150, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardZoneManager", Name = "Zone Manager Keycard", Value = 200, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardGuard", Name = "Guard Keycard", Value = 230, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardMTFPrivate", Name = "MTF Private Keycard", Value = 300, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardContainmentEngineer", Name = "Containment Engineer Keycard", Value = 350, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardMTFOperative", Name = "MTF Operative Keycard", Value = 420, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardMTFCaptain", Name = "MTF Captain Keycard", Value = 600, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardFacilityManager", Name = "Facility Manager Keycard", Value = 720, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardChaosInsurgency", Name = "Chaos Insurgency Keycard", Value = 550, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "KeycardO5", Name = "O5 Keycard", Value = 1000, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Radio", Name = "Radio", Value = 40, Category = "utility", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunCOM15", Name = "COM-15", Value = 150, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Medkit", Name = "Medkit", Value = 75, Category = "medical", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Flashlight", Name = "Flashlight", Value = 25, Category = "utility", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "MicroHID", Name = "Micro H.I.D.", Value = 2500, Category = "special_weapon", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP500", Name = "SCP-500", Value = 800, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP207", Name = "SCP-207", Value = 450, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Ammo12gauge", Name = "12 Gauge (20)", Value = 90, Category = "ammo", Input = false, Output = true, NaturalSpawn = true, AmmoPack = 20, Notes = "Native item" },
            new ItemDefinition { Id = "GunE11SR", Name = "E-11-SR", Value = 650, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunCrossvec", Name = "Crossvec", Value = 350, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Ammo556x45", Name = "5.56x45mm (20)", Value = 55, Category = "ammo", Input = false, Output = true, NaturalSpawn = true, AmmoPack = 20, Notes = "Native item" },
            new ItemDefinition { Id = "GunFSP9", Name = "FSP-9", Value = 250, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunLogicer", Name = "Logicer", Value = 850, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GrenadeHE", Name = "HE Grenade", Value = 220, Category = "grenade", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GrenadeFlash", Name = "Flashbang", Value = 90, Category = "grenade", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Ammo44cal", Name = ".44 Caliber (20)", Value = 95, Category = "ammo", Input = false, Output = true, NaturalSpawn = true, AmmoPack = 20, Notes = "Native item" },
            new ItemDefinition { Id = "Ammo762x39", Name = "7.62x39mm (20)", Value = 65, Category = "ammo", Input = false, Output = true, NaturalSpawn = true, AmmoPack = 20, Notes = "Native item" },
            new ItemDefinition { Id = "Ammo9x19", Name = "9x19mm (20)", Value = 35, Category = "ammo", Input = false, Output = true, NaturalSpawn = true, AmmoPack = 20, Notes = "Native item" },
            new ItemDefinition { Id = "GunCOM18", Name = "COM-18", Value = 220, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP018", Name = "SCP-018", Value = 700, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP268", Name = "SCP-268", Value = 950, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Adrenaline", Name = "Adrenaline", Value = 175, Category = "medical", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Painkillers", Name = "Painkillers", Value = 35, Category = "medical", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Coin", Name = "Coin", Value = 10, Category = "utility", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "ArmorLight", Name = "Light Armor", Value = 125, Category = "armor", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "ArmorCombat", Name = "Combat Armor", Value = 300, Category = "armor", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "ArmorHeavy", Name = "Heavy Armor", Value = 600, Category = "armor", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunRevolver", Name = "Revolver", Value = 450, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunAK", Name = "AK", Value = 500, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunShotgun", Name = "Shotgun", Value = 680, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP330", Name = "SCP-330 Candy Bag", Value = 250, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Output contains one standard candy" },
            new ItemDefinition { Id = "SCP2176", Name = "SCP-2176", Value = 380, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP244a", Name = "SCP-244-A", Value = 425, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP244b", Name = "SCP-244-B", Value = 425, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP1853", Name = "SCP-1853", Value = 380, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "ParticleDisruptor", Name = "Particle Disruptor", Value = 3500, Category = "special_weapon", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunCom45", Name = "COM-45", Value = 900, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP1576", Name = "SCP-1576", Value = 220, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Jailbird", Name = "Jailbird", Value = 4000, Category = "special_weapon", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "AntiSCP207", Name = "Anti-SCP-207", Value = 500, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunFRMG0", Name = "FR-MG-0", Value = 3000, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunA7", Name = "A7", Value = 750, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Lantern", Name = "Lantern", Value = 45, Category = "utility", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "SCP1344", Name = "SCP-1344", Value = 800, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "Snowball", Name = "Snowball", Value = 15, Category = "seasonal", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
            new ItemDefinition { Id = "Coal", Name = "Coal", Value = 20, Category = "seasonal", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
            new ItemDefinition { Id = "SpecialCoal", Name = "Special Coal", Value = 200, Category = "seasonal", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
            new ItemDefinition { Id = "SCP1507Tape", Name = "SCP-1507 Tape", Value = 350, Category = "seasonal", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
            new ItemDefinition { Id = "DebugRagdollMover", Name = "Debug Ragdoll Mover", Value = 0, Category = "technical", Input = false, Output = false, NaturalSpawn = false, AmmoPack = 0, Notes = "Developer tool; excluded" },
            new ItemDefinition { Id = "SurfaceAccessPass", Name = "Surface Access Pass", Value = 250, Category = "keycard", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Native item" },
            new ItemDefinition { Id = "GunSCP127", Name = "SCP-127", Value = 1200, Category = "firearm", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
            new ItemDefinition { Id = "KeycardCustomTaskForce", Name = "Custom Task Force Keycard", Value = 450, Category = "keycard", Input = true, Output = false, NaturalSpawn = true, AmmoPack = 0, Notes = "Requires native card customization; input only" },
            new ItemDefinition { Id = "KeycardCustomSite02", Name = "Custom Site-02 Keycard", Value = 400, Category = "keycard", Input = true, Output = false, NaturalSpawn = true, AmmoPack = 0, Notes = "Requires native card customization; input only" },
            new ItemDefinition { Id = "KeycardCustomManagement", Name = "Custom Management Keycard", Value = 700, Category = "keycard", Input = true, Output = false, NaturalSpawn = true, AmmoPack = 0, Notes = "Requires native card customization; input only" },
            new ItemDefinition { Id = "KeycardCustomMetalCase", Name = "Custom Metal Case Keycard", Value = 800, Category = "keycard", Input = true, Output = false, NaturalSpawn = true, AmmoPack = 0, Notes = "Requires native card customization; input only" },
            new ItemDefinition { Id = "MarshmallowItem", Name = "Marshmallow", Value = 20, Category = "seasonal", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
            new ItemDefinition { Id = "SCP1509", Name = "SCP-1509", Value = 1700, Category = "scp", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
            new ItemDefinition { Id = "Scp021J", Name = "SCP-021-J", Value = 250, Category = "seasonal", Input = true, Output = true, NaturalSpawn = true, AmmoPack = 0, Notes = "Conditional: only if registered with a valid pickup prefab" },
        };
    }
    public sealed class CustomCatalogConfig
    {
        public List<CustomDefinition> Items {get;set;}=new List<CustomDefinition>
        {
            new CustomDefinition { Id = "super_medkit", Name = "Super Medkit", Value = 600, BaseType = "Medkit", Category = "medical", Input = true, Output = true, NaturalSpawn = false, Description = "Full heal", Duration = 0, Cooldown = 0, Amount = 100 },
            new CustomDefinition { Id = "energy_shot", Name = "Energy Shot", Value = 700, BaseType = "Adrenaline", Category = "medical", Input = true, Output = true, NaturalSpawn = false, Description = "Unlimited stamina", Duration = 30, Cooldown = 0, Amount = 0 },
            new CustomDefinition { Id = "ghost_light", Name = "Ghost Light", Value = 750, BaseType = "Flashlight", Category = "utility", Input = true, Output = true, NaturalSpawn = false, Description = "Hidden from SCP-939", Duration = 0, Cooldown = 0, Amount = 0 },
            new CustomDefinition { Id = "lucky_coin", Name = "Lucky Coin", Value = 790, BaseType = "Coin", Category = "utility", Input = true, Output = true, NaturalSpawn = false, Description = "Next risky upgrade bonus", Duration = 0, Cooldown = 0, Amount = 10 },
            new CustomDefinition { Id = "stunner", Name = "Stunner", Value = 1200, BaseType = "GunCOM15", Category = "special_weapon", Input = true, Output = true, NaturalSpawn = false, Description = "Immobilize SCP", Duration = 5, Cooldown = 60, Amount = 5 },
            new CustomDefinition { Id = "regeneration", Name = "Regeneration", Value = 1400, BaseType = "Painkillers", Category = "medical", Input = true, Output = true, NaturalSpawn = false, Description = "HP per second", Duration = 60, Cooldown = 0, Amount = 2 },
            new CustomDefinition { Id = "skeleton_key", Name = "Skeleton Key", Value = 1500, BaseType = "KeycardJanitor", Category = "keycard", Input = true, Output = true, NaturalSpawn = false, Description = "Open door or lock with K", Duration = 15, Cooldown = 30, Amount = 3 },
            new CustomDefinition { Id = "flash_shield", Name = "Flash Shield", Value = 1800, BaseType = "GrenadeFlash", Category = "utility", Input = true, Output = true, NaturalSpawn = false, Description = "Damage protection", Duration = 5, Cooldown = 0, Amount = 0 },
            new CustomDefinition { Id = "vampire_rifle", Name = "Vampire Rifle", Value = 3000, BaseType = "GunE11SR", Category = "firearm", Input = true, Output = true, NaturalSpawn = false, Description = "Heal percent of damage dealt", Duration = 0, Cooldown = 0, Amount = 20 },
            new CustomDefinition { Id = "phantom", Name = "Phantom", Value = 3500, BaseType = "SCP268", Category = "scp", Input = true, Output = true, NaturalSpawn = false, Description = "Invisibility", Duration = 20, Cooldown = 90, Amount = 0 },
            new CustomDefinition { Id = "second_life", Name = "Second Life", Value = 3900, BaseType = "SCP500", Category = "medical", Input = true, Output = true, NaturalSpawn = false, Description = "Survive lethal damage", Duration = 0, Cooldown = 0, Amount = 50 },
            new CustomDefinition { Id = "dragon_lore", Name = "Dragon Lore", Value = 5000, BaseType = "GunRevolver", Category = "firearm", Input = true, Output = true, NaturalSpawn = false, Description = "Powerful shot", Duration = 0, Cooldown = 10, Amount = 300 },
            new CustomDefinition { Id = "zeus", Name = "Zeus", Value = 6500, BaseType = "MicroHID", Category = "special_weapon", Input = true, Output = true, NaturalSpawn = false, Description = "Extra finite energy capacity", Duration = 0, Cooldown = 0, Amount = 1 },
            new CustomDefinition { Id = "immortality", Name = "Immortality", Value = 8000, BaseType = "SCP500", Category = "medical", Input = true, Output = true, NaturalSpawn = false, Description = "Damage protection", Duration = 15, Cooldown = 0, Amount = 0 },
            new CustomDefinition { Id = "midas_touch", Name = "Midas Touch", Value = 10000, BaseType = "Coin", Category = "utility", Input = true, Output = true, NaturalSpawn = false, Description = "Guaranteed upgrade up to x5", Duration = 0, Cooldown = 0, Amount = 5 },
            new CustomDefinition { Id = "insurance", Name = "Insurance", Value = 900, BaseType = "Coin", Category = "utility", Input = true, Output = true, NaturalSpawn = false, Description = "Protect another item on failure", Duration = 0, Cooldown = 0, Amount = 0 },
        };
    }

    internal sealed class Catalog
    {
        readonly Dictionary<string,ItemDefinition> definitions;
        internal ItemDefinition[] Outputs {get;}
        internal Catalog(ItemCatalogConfig native,CustomCatalogConfig custom,Func<ItemDefinition,bool> usable)
        {
            definitions=native.Items.Concat<ItemDefinition>(custom.Items).ToDictionary(i=>i.Id,StringComparer.Ordinal);
            Outputs=definitions.Values.Where(i=>i.Output && usable(i)).OrderBy(i=>i.Value).ToArray();
        }
        internal ItemDefinition Get(string id) => id!=null && definitions.TryGetValue(id,out var item)?item:null;
        internal static bool Valid(ItemCatalogConfig native, CustomCatalogConfig custom)
        {
            if (native?.Items==null || custom?.Items==null || native.Items.Any(i=>i==null) || custom.Items.Any(i=>i==null)) return false;
            var expected=new ItemCatalogConfig().Items;
            var customs=new CustomCatalogConfig().Items;
            if (!native.Items.Select(i=>i.Id).OrderBy(x=>x).SequenceEqual(expected.Select(i=>i.Id).OrderBy(x=>x)) ||
                !custom.Items.Select(i=>i.Id).OrderBy(x=>x).SequenceEqual(customs.Select(i=>i.Id).OrderBy(x=>x))) return false;
            foreach (var i in native.Items)
            {
                var original=expected.Single(x=>x.Id==i.Id);
                if (string.IsNullOrWhiteSpace(i.Name) || i.Name.Length>80 || i.Name.IndexOfAny(new[]{'<','>','{','}'})>=0 ||
                    i.Category!=original.Category || i.Value<0 || i.Value>1000000 ||
                    (original.Value==0 ? i.Value!=0 || i.Input || i.Output : i.Value==0) ||
                    (!original.Input && i.Input) || (!original.Output && i.Output) ||
                    (original.AmmoPack>0 ? i.AmmoPack<1 || i.AmmoPack>20 : i.AmmoPack!=0)) return false;
            }
            foreach(var i in custom.Items)
            {
                var original=customs.Single(x=>x.Id==i.Id);
                if (i.BaseType!=original.BaseType || i.Category!=original.Category || i.NaturalSpawn || i.AmmoPack!=0 ||
                    i.Value<1 || i.Value>1000000 || string.IsNullOrWhiteSpace(i.Name) || i.Name.Length>80 ||
                    string.IsNullOrWhiteSpace(i.Description) || i.Description.Length>120 ||
                    (i.Name+i.Description).IndexOfAny(new[]{'<','>','{','}'})>=0 ||
                    !(i.Duration>=0 && i.Duration<=3600) || !(i.Cooldown>=0 && i.Cooldown<=3600) ||
                    !(i.Amount>=0 && i.Amount<=10000)) return false;
                if ((original.Duration==0)!=(i.Duration==0) ||
                    (original.Cooldown==0)!=(i.Cooldown==0) || (original.Amount==0)!=(i.Amount==0)) return false;
                if (i.Id=="zeus" && i.Amount>10 || i.Id=="vampire_rifle" && i.Amount>100 ||
                    i.Id=="super_medkit" && i.Amount>100 || i.Id=="lucky_coin" && i.Amount>100 || i.Id=="midas_touch" && i.Amount>100 ||
                    i.Id=="stunner" && i.Amount>100 || i.Id=="skeleton_key" && i.Amount>10) return false;
            }
            return native.Items.Any(i=>i.Output) || custom.Items.Any(i=>i.Output);
        }
    }
}
