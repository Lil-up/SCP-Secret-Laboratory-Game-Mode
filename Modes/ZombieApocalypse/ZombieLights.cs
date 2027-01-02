using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using LabApi.Features.Console;
using MapGeneration;

namespace WWQ.Modes.ZombieApocalypse
{
    internal sealed class ZombieLights
    {
        readonly Dictionary<LightsController,(bool enabled, Action<bool> changed)> previous = new();
        readonly ZombieConfig config;
        readonly Random random = new();
        double next;
        bool dark;

        internal ZombieLights(ZombieConfig config, double release)
        {
            this.config = config;
            Schedule(release);
        }

        void Schedule(double now) => next = now + random.Next(config.BlackoutMinInterval, config.BlackoutMaxInterval + 1);

        internal void Tick(double now)
        {
            if (!config.BlackoutEnabled || now < next) return;
            if (dark)
            {
                Restore();
                Schedule(now);
                return;
            }
            dark = true;
            next = now + config.BlackoutDuration;
            foreach (var light in Map.RoomLights)
            {
                if (light.Base == null || light.Room == null || previous.ContainsKey(light) ||
                    light.Room.Zone is not (FacilityZone.LightContainment or FacilityZone.HeavyContainment or FacilityZone.Entrance)) continue;
                void Changed(bool enabled)
                {
                    if (dark && enabled && light.Base != null) light.LightsEnabled = false;
                }
                previous.Add(light, (light.LightsEnabled, Changed));
                light.Base.OnLightsSet += Changed;
                light.LightsEnabled = false;
            }
        }

        internal void Restore()
        {
            dark = false;
            foreach (var pair in previous)
                try
                {
                    if (pair.Key.Base == null) continue;
                    pair.Key.Base.OnLightsSet -= pair.Value.changed;
                    pair.Key.LightsEnabled = pair.Value.enabled;
                }
                catch (Exception e) { Logger.Warn("[Zombie] Light restore: " + e.Message); }
            previous.Clear();
        }
    }
}
