using System;
using System.Linq;

namespace WWQ.Modes.Blackout
{
    public sealed partial class BlackoutConfig
    {
        public bool GeneratorWeakeningEnabled { get; set; } = true;
        public double[] GeneratorSpeedMultipliers { get; set; } = new double[] { 1, .95, .90, .85 };
        public double[] GeneratorDamageMultipliers { get; set; } = new double[] { 1, .90, .80, .70 };
        public bool ProximityDetectorEnabled { get; set; } = true;
        public double ProximityFarDistance { get; set; } = 20;
        public double ProximityMediumDistance { get; set; } = 10;
        public double ProximityCloseDistance { get; set; } = 5;
        public double ProximityFarInterval { get; set; } = 4;
        public double ProximityMediumInterval { get; set; } = 2;
        public double ProximityCloseInterval { get; set; } = 1.5;
        public double ProximityFarDuration { get; set; } = .1;
        public double ProximityMediumDuration { get; set; } = .2;
        public double ProximityCloseDuration { get; set; } = .4;
        public bool LastSurvivorEnabled { get; set; } = true;
        public int LastSurvivorSpeedBonus { get; set; } = 15;
        public int LastSurvivorStaminaBonus { get; set; } = 30;
        public double LastSurvivorBatteryMultiplier { get; set; } = .5;
        public bool LastSurvivorShowHud { get; set; } = true;

        static bool Stages(double[] values) => values?.Length == 4 && values[0] == 1 &&
            values.All(v => v > 0 && v <= 1) &&
            values[0] >= values[1] && values[1] >= values[2] && values[2] >= values[3];
        static bool Timing(double duration, double interval) =>
            duration >= .1 && duration < interval && interval <= 86400;
        internal bool ValidBalance() => Stages(GeneratorSpeedMultipliers) &&
            GeneratorSpeedMultipliers.All(v => Math.Abs(v*100 - Math.Round(v*100)) < 1e-8) &&
            Stages(GeneratorDamageMultipliers) && ProximityCloseDistance > 0 &&
            ProximityCloseDistance < ProximityMediumDistance && ProximityMediumDistance < ProximityFarDistance &&
            ProximityFarDistance <= 10000 && Timing(ProximityFarDuration, ProximityFarInterval) &&
            Timing(ProximityMediumDuration, ProximityMediumInterval) && Timing(ProximityCloseDuration, ProximityCloseInterval) &&
            LastSurvivorSpeedBonus is >= 0 and <= 100 && LastSurvivorStaminaBonus is >= 0 and <= 100 &&
            LastSurvivorBatteryMultiplier is > 0 and <= 1;

        internal (double interval, double duration) Pulse(double squared)
        {
            if (!ProximityDetectorEnabled) return default;
            if (squared <= ProximityCloseDistance * ProximityCloseDistance)
                return (ProximityCloseInterval, ProximityCloseDuration);
            if (squared <= ProximityMediumDistance * ProximityMediumDistance)
                return (ProximityMediumInterval, ProximityMediumDuration);
            if (squared <= ProximityFarDistance * ProximityFarDistance)
                return (ProximityFarInterval, ProximityFarDuration);
            return default;
        }
    }
}
