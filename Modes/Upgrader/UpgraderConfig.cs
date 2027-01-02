using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace WWQ.Modes.Upgrader
{
    public sealed class RarityBand
    {
        public string Name {get;set;}
        public int Minimum {get;set;}
        public string Color {get;set;}
    }
    public sealed class MultiplierBand
    {
        public decimal Min {get;set;}
        public decimal Max {get;set;}
        public int Weight {get;set;}
    }
    public sealed class UpgraderConfig
    {
        public int NaturalValueLimit {get;set;}=2000;
        public int DecontaminationDelay {get;set;}=600;
        public decimal CoarseMinimum {get;set;}=.30m;
        public decimal CoarseMaximum {get;set;}=.80m;
        public decimal EqualMinimum {get;set;}=.80m;
        public decimal FineMultiplier {get;set;}=2;
        public decimal FineChance {get;set;}=50;
        public decimal BurnoutChanceOnFailure {get;set;}=20;
        public decimal BurnoutMinimum {get;set;}=.10m;
        public decimal BurnoutMaximum {get;set;}=.50m;
        public decimal JackpotChance {get;set;}=.1m;
        public decimal AnnouncementMultiplier {get;set;}=10;
        public bool ShowHud {get;set;}=true;
        public bool ShowRoulette {get;set;}=true;
        public int HudSize {get;set;}=22;
        public string AbilityKey {get;set;}="J";
        public string SecondaryKey {get;set;}="K";
        public List<MultiplierBand> MysticBands {get;set;}=new()
        {
            new(){Min=1.01m,Max=1.50m,Weight=35},new(){Min=1.51m,Max=2m,Weight=25},
            new(){Min=2.01m,Max=3m,Weight=18},new(){Min=3.01m,Max=5m,Weight=12},
            new(){Min=5.01m,Max=10m,Weight=6},new(){Min=10.01m,Max=25m,Weight=3},
            new(){Min=25.01m,Max=100m,Weight=1}
        };
        public List<RarityBand> Rarities {get;set;}=new()
        {
            new(){Name="Common",Minimum=1,Color="#FFFFFF"},new(){Name="Uncommon",Minimum=50,Color="#4ADE80"},
            new(){Name="Rare",Minimum=150,Color="#3B82F6"},new(){Name="Epic",Minimum=400,Color="#A855F7"},
            new(){Name="Legendary",Minimum=800,Color="#F59E0B"},new(){Name="Mythic",Minimum=2000,Color="#EF4444"},
            new(){Name="Exclusive",Minimum=4000,Color="#FFD700"},new(){Name="Divine",Minimum=10000,Color="#FF69B4"}
        };
        static bool Chance(decimal n)=>n>=0 && n<=100;
        internal bool Valid() =>
            NaturalValueLimit>=1 && NaturalValueLimit<=1000001 && DecontaminationDelay>=0 && DecontaminationDelay<=3600 &&
            CoarseMinimum>0 && CoarseMinimum<=CoarseMaximum && CoarseMaximum<1 &&
            EqualMinimum>0 && EqualMinimum<=1 && FineMultiplier>1 && FineMultiplier<=100 &&
            Chance(FineChance) && Chance(BurnoutChanceOnFailure) && Chance(JackpotChance) &&
            BurnoutMinimum>0 && BurnoutMinimum<=BurnoutMaximum && BurnoutMaximum<1 &&
            AnnouncementMultiplier>=1 && HudSize>=12 && HudSize<=36 &&
            AbilityKey!=SecondaryKey && AbilityKey!=null && SecondaryKey!=null &&
            Enum.IsDefined(typeof(KeyCode),AbilityKey) && Enum.IsDefined(typeof(KeyCode),SecondaryKey) &&
            AbilityKey!="None" && SecondaryKey!="None" &&
            MysticBands!=null && MysticBands.Count>0 && MysticBands.All(b=>b!=null && b.Min>1 && b.Max<=100 &&
                b.Min<=b.Max && b.Weight>0 && b.Weight<=100 &&
                b.Min*100==decimal.Truncate(b.Min*100) && b.Max*100==decimal.Truncate(b.Max*100)) &&
            MysticBands.Sum(b=>b.Weight)==100 &&
            MysticBands.Zip(MysticBands.Skip(1),(a,b)=>a.Max<b.Min).All(x=>x) &&
            Rarities!=null && Rarities.Count==8 && Rarities.All(b=>b!=null && b.Minimum>0 &&
                b.Name!=null && Regex.IsMatch(b.Name,"^[A-Za-z ]{1,24}$") && b.Color!=null &&
                Regex.IsMatch(b.Color,"^#[0-9A-Fa-f]{6}$")) && Rarities[0].Minimum==1 &&
            Rarities.Zip(Rarities.Skip(1),(a,b)=>a.Minimum<b.Minimum).All(x=>x);
        internal RarityBand Rarity(int price)=>Rarities.LastOrDefault(b=>b.Minimum<=price)??Rarities[0];
    }
}
