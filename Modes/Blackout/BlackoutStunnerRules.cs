using System;

namespace WWQ.Modes.Blackout
{
    public sealed partial class BlackoutConfig
    {
        public bool StunnerEnabled { get; set; } = true;
        public int StunnerPercentage { get; set; } = 30;
        public int StunnerMinimumCount { get; set; } = 1;
        public float StunnerRange { get; set; } = 5;
        public float StunnerDuration { get; set; } = 15;
        public int StunnerMaxCharges { get; set; } = 2;
        public int StunnerInitialCharges { get; set; } = 2;
        public int StunnerRechargeSeconds { get; set; } = 90;
        public bool StunnerConsumeOnMiss { get; set; } = true;
        public bool StunnerRefreshDuration { get; set; } = true;
        public bool StunnerBlockAttacks { get; set; } = true;
        public bool StunnerShowHud { get; set; } = true;

        internal bool ValidStunner() => StunnerPercentage is >= 0 and <= 100 &&
            StunnerMinimumCount is >= 0 and <= 255 && StunnerRange is > 0 and <= 100 &&
            StunnerDuration is >= 0.1f and <= 3600 && StunnerMaxCharges is >= 1 and <= 255 &&
            StunnerInitialCharges >= 0 && StunnerInitialCharges <= StunnerMaxCharges &&
            StunnerRechargeSeconds is >= 1 and <= 86400;

        internal int Stunners(int humans) => !StunnerEnabled ? 0 :
            Math.Min(humans, Math.Max(StunnerMinimumCount, (humans * StunnerPercentage + 50) / 100));
    }

    // One deadline per serial. Catch up lazily even if the pickup spent several intervals on the floor.
    internal sealed class StunnerCharges
    {
        readonly BlackoutConfig config;
        internal int Count { get; private set; }
        internal double Next { get; private set; }

        internal StunnerCharges(BlackoutConfig config, double now)
        {
            this.config = config;
            Count = config.StunnerInitialCharges;
            if (Count < config.StunnerMaxCharges) Next = now + config.StunnerRechargeSeconds;
        }

        internal void Sync(double now)
        {
            while (Count < config.StunnerMaxCharges && now >= Next)
            {
                Count++;
                Next = Count == config.StunnerMaxCharges ? 0 : Next + config.StunnerRechargeSeconds;
            }
        }

        internal bool Supply(double now)
        {
            Sync(now);
            if (Count>=Math.Min(2,config.StunnerMaxCharges)) return false;
            if (++Count==config.StunnerMaxCharges) Next=0;
            return true;
        }

        internal void Spend(double now, bool hit)
        {
            if (Count == 0 || (!hit && !config.StunnerConsumeOnMiss)) return;
            if (Count == config.StunnerMaxCharges) Next = now + config.StunnerRechargeSeconds;
            Count--;
        }
    }
}
