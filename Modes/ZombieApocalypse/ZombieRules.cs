using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WWQ.Modes.ZombieApocalypse
{
    public sealed class ZombieConfig
    {
        public int DurationSeconds { get; set; } = 1200;
        public int PreparationSeconds { get; set; } = 60;
        public int ZombiePercentage { get; set; } = 20;
        public int ZombieHealth { get; set; } = 500;
        public int ZombieRespawnSeconds { get; set; } = 60;
        public bool ZombieGlobalVoice { get; set; } = true;
        public float ZombieHumanVoiceRange { get; set; } = 18;
        public int InfectionSeconds { get; set; } = 60;
        public bool InfectionCurable { get; set; } = true;
        public bool InfectionSymptoms { get; set; } = true;
        public bool InfectedEscapeAllowed { get; set; } = true;
        public int ExtraScp500Count { get; set; } = 10;
        public int Scp500LczPercent { get; set; } = 50;
        public int Scp500HczPercent { get; set; } = 30;
        public int Scp500EzPercent { get; set; } = 20;
        public bool InfiniteFlashlights { get; set; } = true;
        public bool FriendlyFire { get; set; } = true;
        public bool EnableScp914 { get; set; } = true;
        public bool BlackoutEnabled { get; set; } = true;
        public int BlackoutMinInterval { get; set; } = 120;
        public int BlackoutMaxInterval { get; set; } = 180;
        public int BlackoutDuration { get; set; } = 60;
        public bool WarheadEnabled { get; set; } = true;
        public int WarheadSecondsBeforeEnd { get; set; } = 90;
        public bool DisableDecontamination { get; set; } = true;
        public bool ShowHud { get; set; } = true;
        public int HudSize { get; set; } = 22;
        public string TitleColor { get; set; } = "#F5AB42";
        public string TextColor { get; set; } = "#FFFFFF";
        public string HealthyColor { get; set; } = "#4ADE80";
        public string WarningColor { get; set; } = "#FACC15";
        public string DangerColor { get; set; } = "#F97316";
        public string CriticalColor { get; set; } = "#EF4444";

        internal bool Valid() =>
            DurationSeconds > 0 && PreparationSeconds >= 0 &&
            ZombiePercentage is >= 1 and <= 100 && ZombieHealth is > 0 and <= 65535 &&
            ZombieRespawnSeconds > 0 && InfectionSeconds > 0 &&
            ZombieHumanVoiceRange > 0 && !float.IsInfinity(ZombieHumanVoiceRange * ZombieHumanVoiceRange) &&
            ExtraScp500Count is >= 0 and <= 1000 &&
            Scp500LczPercent >= 0 && Scp500HczPercent >= 0 && Scp500EzPercent >= 0 &&
            (long)Scp500LczPercent + Scp500HczPercent + Scp500EzPercent == 100 &&
            BlackoutMinInterval > 0 && BlackoutMaxInterval >= BlackoutMinInterval &&
            BlackoutMaxInterval < int.MaxValue && BlackoutDuration > 0 &&
            WarheadSecondsBeforeEnd > 0 && (!WarheadEnabled || WarheadSecondsBeforeEnd <= DurationSeconds) &&
            HudSize is >= 12 and <= 36 &&
            new[]{TitleColor,TextColor,HealthyColor,WarningColor,DangerColor,CriticalColor}
                .All(c => c != null && Regex.IsMatch(c, @"\A#[0-9a-fA-F]{6}\z"));

        internal int[] Pills()
        {
            int[] weights = { Scp500LczPercent, Scp500HczPercent, Scp500EzPercent };
            var counts = weights.Select(w => w * ExtraScp500Count / 100).ToArray();
            foreach (int i in Enumerable.Range(0,3).OrderByDescending(i => weights[i] * ExtraScp500Count % 100)
                .Take(ExtraScp500Count - counts.Sum())) counts[i]++;
            return counts;
        }

        internal int Count(int n) => Math.Max(1, Math.Min(n - 1, (n * ZombiePercentage + 50) / 100));

        internal Dictionary<string,string> Draw(Plan plan, string[] users, Random rng, ISet<string> refused)
        {
            if (users.Length < 2) throw new ArgumentException("Zombie Apocalypse потребує щонайменше двох гравців.");
            var roles = new Dictionary<string,string>(plan.Pins);
            if (roles.Keys.Except(users).Any()) throw new ArgumentException("Призначений гравець вийшов. Виконай ms clear.");
            int need = Count(users.Length);
            foreach (var pin in roles)
            {
                if (pin.Value == "d") continue;
                if (pin.Value != "zombie" || !plan.MayAssignScp(pin.Key, pin.Value, refused))
                    throw new ArgumentException("Перевір призначення. Для відмови від SCP потрібне ms assign ID zombie confirm.");
                need--;
            }
            var pool = users.Where(u => !roles.ContainsKey(u) && !refused.Contains(u)).OrderBy(_ => rng.Next()).ToArray();
            if (need < 0 || need > pool.Length) throw new ArgumentException("Забагато призначень або недостатньо кандидатів у зомбі.");
            foreach (var u in pool.Take(need)) roles.Add(u, "zombie");
            foreach (var u in users) if (!roles.ContainsKey(u)) roles.Add(u, "d");
            return roles;
        }
    }
}
