using System;
using System.Linq;
using UnityEngine;

namespace WWQ.Modes.Blackout.Support
{
    internal enum Job { Operator, Engineer, Supplier, Electrician, Medic }
    public sealed class SupportConfig
    {
        public bool FacilitySupportEnabled { get; set; } = false;
        public bool OperatorEnabled { get; set; } = true;
        public bool EngineerEnabled { get; set; } = true;
        public bool SupplierEnabled { get; set; } = true;
        public bool ElectricianEnabled { get; set; } = true;
        public bool MedicEnabled { get; set; } = true;
        public bool GlobalSupportVoice { get; set; } = true;
        public bool ShowSupportHud { get; set; } = true;
        public bool OperatorInfiniteEnergy { get; set; } = true;
        public bool OperatorMaxTier { get; set; } = true;
        public bool OperatorAllowDoorOpening { get; set; } = true;
        public bool OperatorAllowElevators { get; set; } = true;
        public bool OperatorTrackScp939 { get; set; } = true;
        public int EngineerHealth { get; set; } = 75;
        public float EngineerGeneratorMultiplier { get; set; } = 1.5f;
        public float EngineerGeneratorRange { get; set; } = 3f;
        public int EngineerCheckpointCooldown { get; set; } = 90;
        public int SupplierHealth { get; set; } = 80;
        public int SupplierBatteryCooldown { get; set; } = 120;
        public int ElectricianHealth { get; set; } = 75;
        public int ElectricianLightDuration { get; set; } = 20;
        public int ElectricianLightCooldown { get; set; } = 90;
        public int ElectricianStunnerCooldown { get; set; } = 120;
        public int ElectricianFlashlightCooldown { get; set; } = 60;
        public int MedicHealth { get; set; } = 80;
        public int MedicHealAmount { get; set; } = 40;
        public int MedicHealCooldown { get; set; } = 60;
        public int MedicRevivesPerRound { get; set; } = 1;
        public int MedicReviveWindow { get; set; } = 30;
        public int MedicReviveHealth { get; set; } = 50;
        public bool LastChanceEnabled { get; set; } = true;
        public int LastChanceDuration { get; set; } = 30;
        public int[] HelperThresholds { get; set; } = new int[] { 3, 6, 9, 12 };
        public float AbilityRange { get; set; } = 3f;
        public string[] EngineerInventory { get; set; } = new string[] { "Flashlight", "Radio" };
        public string[] SupplierInventory { get; set; } = new string[] { "Coin", "Coin", "Coin", "Medkit", "Medkit", "Flashlight", "Radio" };
        public string[] ElectricianInventory { get; set; } = new string[] { "Flashlight", "Radio" };
        public string[] MedicInventory { get; set; } = new string[] { "Medkit", "Medkit", "Medkit", "Adrenaline", "Adrenaline", "Flashlight", "Radio" };
        public string[] SelectionKeys { get; set; } = new string[] { "Alpha1", "Alpha2", "Alpha3", "Alpha4", "Alpha5" };
        public string[] AbilityKeys { get; set; } = new string[] { "J", "K", "L" };

        internal bool Enabled(Job job) => job switch {
            Job.Operator => OperatorEnabled, Job.Engineer => EngineerEnabled, Job.Supplier => SupplierEnabled,
            Job.Electrician => ElectricianEnabled, Job.Medic => MedicEnabled, _ => false };
        internal int Limit(int initial) => HelperThresholds.Count(n => initial >= n);
        internal int Health(Job job) => job switch {
            Job.Engineer => EngineerHealth, Job.Supplier => SupplierHealth,
            Job.Electrician => ElectricianHealth, _ => MedicHealth };
        internal string[] Kit(Job job) => job switch {
            Job.Engineer => EngineerInventory, Job.Supplier => SupplierInventory,
            Job.Electrician => ElectricianInventory, _ => MedicInventory };

        static bool Keys(string[] keys, int n) => keys?.Length == n &&
            keys.All(k => !string.IsNullOrEmpty(k) && Enum.IsDefined(typeof(KeyCode),k) && k!="None") &&
            keys.Select(k=>Enum.Parse(typeof(KeyCode),k)).Distinct().Count()==n;
        internal bool Valid() =>
            HelperThresholds?.Length==4 && HelperThresholds.All(n=>n>=1 && n<=255) &&
            HelperThresholds.SequenceEqual(HelperThresholds.Distinct().OrderBy(n=>n)) &&
            Keys(SelectionKeys,5) && Keys(AbilityKeys,3) && !SelectionKeys.Intersect(AbilityKeys).Any() &&
            new[]{Job.Engineer,Job.Supplier,Job.Electrician,Job.Medic}.All(j=>
                Health(j) is >=1 and <=100 && Kit(j)!=null && Kit(j).Length<=8 &&
                Kit(j).All(i=>i is "Coin" or "Flashlight" or "Medkit" or "Radio" or "Adrenaline")) &&
            EngineerGeneratorMultiplier is >=1 and <=5 && EngineerGeneratorRange is >0 and <=15 &&
            AbilityRange is >0 and <=10 && MedicRevivesPerRound is >=0 and <=1 &&
            MedicHealAmount is >=1 and <=100 && MedicReviveHealth is >=1 and <=100 &&
            MedicReviveWindow is >=1 and <=30 && LastChanceDuration>=1 && LastChanceDuration<=MedicReviveWindow &&
            new[]{EngineerCheckpointCooldown,SupplierBatteryCooldown,ElectricianLightDuration,ElectricianLightCooldown,
                ElectricianStunnerCooldown,ElectricianFlashlightCooldown,MedicHealCooldown}.All(n=>n>=1 && n<=3600);
    }
}
