using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WWQ.Modes.Blackout
{
    public sealed partial class BlackoutConfig
    {
        public bool LockSurfaceElevators { get; set; } = true;
        public bool ShowElevatorMessages { get; set; } = true;
        public int DurationSeconds { get; set; } = 1200;
        public int InitialCharge { get; set; } = 100;
        public int FlashlightSeconds { get; set; } = 300;
        public int BatteryRestore { get; set; } = 50;
        public bool HideFlashlightsFromScp939 { get; set; } = true;
        public bool AllowKeycardUpgrades { get; set; } = true;
        public int StartingBatteries { get; set; } = 1;
        public int BatteriesPerPlayer { get; set; } = 3;
        public int BatterySpawnLczPercent { get; set; } = 50;
        public int BatterySpawnHczPercent { get; set; } = 35;
        public int BatterySpawnEzPercent { get; set; } = 15;
        public int Scp939Count { get; set; } = 1;
        public string[] LightOrder { get; set; } = new[] { "LightContainment", "HeavyContainment", "Entrance" };
        public bool ShowHud { get; set; } = true;
        public int HudSize { get; set; } = 22;
        public string TitleColor { get; set; } = "#F5AB42";
        public string TextColor { get; set; } = "#FFFFFF";
        public string GoodColor { get; set; } = "#4ADE80";
        public string LowColor { get; set; } = "#FACC15";
        public string CriticalColor { get; set; } = "#EF4444";

        internal bool ValidBatteries() => StartingBatteries >= 0 && StartingBatteries <= 7 &&
            BatteriesPerPlayer >= 0 && BatteriesPerPlayer <= int.MaxValue / 255 &&
            BatterySpawnLczPercent >= 0 && BatterySpawnHczPercent >= 0 && BatterySpawnEzPercent >= 0 &&
            (long)BatterySpawnLczPercent + BatterySpawnHczPercent + BatterySpawnEzPercent == 100;

        internal int[] BatteryCounts(int classD)
        {
            if (!ValidBatteries() || classD < 0 || classD > 255) throw new ArgumentOutOfRangeException();
            int total = classD * BatteriesPerPlayer;
            var quotas = new[] { BatterySpawnLczPercent, BatterySpawnHczPercent, BatterySpawnEzPercent }
                .Select(percent => (long)total * percent).ToArray();
            var counts = quotas.Select(q => (int)(q / 100)).ToArray();
            // Stable order breaks equal remainders in LCZ, HCZ, EZ order.
            foreach (int i in Enumerable.Range(0, 3).OrderByDescending(i => quotas[i] % 100).Take(total - counts.Sum()))
                counts[i]++;
            return counts;
        }

        internal bool Valid() => ValidBalance() && ValidStunner() && ValidBatteries() && DurationSeconds > 0 && FlashlightSeconds > 0 &&
            InitialCharge >= 0 && InitialCharge <= 100 && BatteryRestore > 0 && BatteryRestore <= 100 &&
            Scp939Count > 0 && Scp939Count < 255 && HudSize >= 12 && HudSize <= 36 &&
            LightOrder?.Length == 3 && !new[]{"LightContainment","HeavyContainment","Entrance"}.Except(LightOrder).Any() &&
            new[]{TitleColor, TextColor, GoodColor, LowColor, CriticalColor}
                .All(c => c != null && Regex.IsMatch(c, @"\A#[0-9a-fA-F]{6}\z"));

        internal string BatteryColor(int percent) => percent > 50 ? GoodColor : percent > 15 ? LowColor : CriticalColor;
    }

    internal static class BatteryPlacement
    {
        // Share the occupied positions across zones. Failed attempts do not consume a slot.
        internal static int Fill<T>(int target, IEnumerable<T> candidates, List<T> occupied,
            Func<T, T, float> squaredDistance, Func<T, bool> spawn)
        {
            if (target <= 0) return 0;
            int count = 0;
            foreach (var point in candidates)
            {
                if (occupied.Any(p => squaredDistance(p, point) < 0.4f * 0.4f) || !spawn(point)) continue;
                occupied.Add(point);
                if (++count == target) break;
            }
            return count;
        }
    }

    internal static class Scp914Policy
    {
        internal static bool Allows(string itemType, bool enabled) =>
            enabled && itemType != null && itemType.StartsWith("Keycard", StringComparison.Ordinal);
    }

    internal static class BlackoutRoster
    {
        internal static Dictionary<string,string> Make(Plan plan, string[] users, Random rng, ISet<string> optedOut, int count)
        {
            if (users.Length < 2 || count < 1 || users.Length <= count)
                throw new ArgumentException("Blackout потребує щонайменше одного Class-D та " + count + " SCP-939.");
            if (plan.Pins.Keys.Except(users).Any()) throw new ArgumentException("Призначений гравець вийшов. Виконай ms clear.");
            var result = new Dictionary<string,string>(plan.Pins);
            foreach (var pin in result)
            {
                if (pin.Value == "d") continue;
                if (pin.Value != "939") throw new ArgumentException("Blackout підтримує лише 939 та d.");
                if (!plan.MayAssignScp(pin.Key, pin.Value, optedOut))
                    throw new ArgumentException("Гравець відмовився від SCP. Виконай ms assign ID 939 confirm.");
                count--;
            }
            if (count < 0) throw new ArgumentException("Забагато ручних призначень SCP-939.");
            var available = users.Where(u => !result.ContainsKey(u) && !optedOut.Contains(u)).ToList();
            if (count > available.Count) throw new ArgumentException($"Недостатньо кандидатів SCP-939. Потрібно {count}, доступно {available.Count}.");
            while (count-- > 0)
            {
                int i = rng.Next(available.Count);
                result.Add(available[i], "939");
                available.RemoveAt(i);
            }
            foreach (var user in users) if (!result.ContainsKey(user)) result.Add(user, "d");
            return result;
        }
    }

    internal sealed class Progress
    {
        readonly HashSet<string> survivors;
        readonly HashSet<string> escaped = new();
        internal int Total { get; }
        internal int Alive => survivors.Count;
        internal int Escaped => escaped.Count;
        internal bool ScpWins => Escaped == 0;
        internal int Powered { get; private set; }
        internal bool CanEscape => Powered == 3;
        internal bool Lit(int stage) => stage >= 0 && stage < Powered;
        internal Progress(IEnumerable<string> humans)
        {
            survivors = new HashSet<string>(humans);
            Total = Alive;
        }
        internal void Power(int engaged) => Powered = Math.Max(0, Math.Min(3, engaged));
        internal bool AlivePlayer(string id) => survivors.Contains(id);
        internal bool Won(string id) => escaped.Contains(id);
        internal void Revive(string id) { if (!escaped.Contains(id)) survivors.Add(id); }
        internal void Lose(string id) => survivors.Remove(id);
        internal bool Escape(string id) => CanEscape && survivors.Remove(id) && escaped.Add(id);
        internal bool Finished(double remaining) => remaining <= 0 || Alive == 0;
    }

    internal sealed class Battery
    {
        readonly BlackoutConfig config;
        double remainingSeconds;
        double FullSeconds => config.FlashlightSeconds;
        internal double RemainingSeconds => remainingSeconds;
        internal double Charge => FullSeconds <= 0 ? 0 : remainingSeconds * 100 / FullSeconds;
        internal int Percent => Empty ? 0 : Math.Max(1, (int)Math.Floor(Charge));
        internal bool Empty => remainingSeconds <= 0;
        internal bool Flickering => !Empty && Charge < 15;
        internal Battery(BlackoutConfig config)
        {
            this.config = config;
            remainingSeconds = FullSeconds * config.InitialCharge / 100.0;
        }
        internal void Drain(double elapsed)
        {
            if (elapsed <= 0 || Empty) return;
            remainingSeconds = elapsed >= remainingSeconds ? 0 : remainingSeconds - elapsed;
            if (remainingSeconds < 1e-9) remainingSeconds = 0;
        }
        internal bool Refill(int? amount=null)
        {
            if (Charge >= 100) return false;
            remainingSeconds = Math.Min(FullSeconds,
                remainingSeconds + config.FlashlightSeconds * (amount ?? config.BatteryRestore) / 100.0);
            return true;
        }
    }

    internal sealed class LampBank
    {
        readonly BlackoutConfig config;
        readonly Dictionary<ushort,Lamp> lamps = new();
        internal LampBank(BlackoutConfig config) => this.config = config;
        internal Lamp Get(ushort serial)
        {
            if (!lamps.TryGetValue(serial, out var lamp)) lamps.Add(serial, lamp = new Lamp(config));
            return lamp;
        }
        internal void Clear() => lamps.Clear();
    }

    internal sealed class Lamp
    {
        internal readonly Battery Battery;
        readonly BlackoutConfig config;
        double last, blinkUntil, rate = 1;
        double previousBlink = double.NegativeInfinity;
        bool initialized, draining;
        internal bool Blinking;
        internal Lamp(BlackoutConfig config)
        {
            this.config = config;
            Battery = new Battery(config);
        }
        internal void SetRate(double now, double multiplier)
        {
            if (initialized && draining) Battery.Drain((now - last) * rate);
            last = now;
            rate = multiplier;
        }
        internal void Sample(double now, bool held, bool emitting, double? multiplier = null)
        {
            SetRate(now, multiplier ?? rate);
            initialized = true;
            draining = held && emitting && !Battery.Empty;
        }
        internal void Stop(double now)
        {
            Sample(now, false, false);
            rate = 1;
            previousBlink = double.NegativeInfinity;
            Blinking = false;
        }
        // Returns a value only when the server must change the actual flashlight state.
        internal bool? Update(double now, bool held, bool emitting, double squared = double.PositiveInfinity, double? multiplier = null)
        {
            Sample(now, held, emitting, multiplier);
            if (Battery.Empty)
            {
                Blinking = false;
                draining = false;
                return emitting ? false : null;
            }
            if (!held)
            {
                Blinking = false;
                return null;
            }
            if (Blinking)
            {
                if (now + .0001 < blinkUntil) return null;
                Blinking = false;
                draining = true;
                return true;
            }
            if (!emitting) return null;
            var (interval, duration) = config.Pulse(squared);
            if (Battery.Flickering)
            {
                interval = interval == 0 ? 3 : Math.Min(3, interval);
                duration = Math.Max(.2, duration);
            }
            if (interval > 0 && now + .0001 >= previousBlink + interval)
            {
                Blinking = true;
                previousBlink = now;
                blinkUntil = now + duration;
                draining = false;
                return false;
            }
            return null;
        }
    }
}
