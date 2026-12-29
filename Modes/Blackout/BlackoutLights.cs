using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using MapGeneration;

namespace WWQ.Modes.Blackout
{
    internal sealed class BlackoutLights
    {
        readonly Dictionary<LightsController, (bool enabled, Action<bool> changed)> original = new();
        readonly FacilityZone[] order;

        internal BlackoutLights(BlackoutConfig config) =>
            order = config.LightOrder.Select(z => (FacilityZone)Enum.Parse(typeof(FacilityZone), z)).ToArray();

        internal void Apply(Progress progress)
        {
            progress.Power(Generator.List.Count(g => g.Engaged));
            foreach (var light in Map.RoomLights)
            {
                if (light.Base == null || light.Room == null) continue;
                int stage = Array.IndexOf(order, light.Room.Zone);
                if (stage < 0) continue;
                if (!original.ContainsKey(light))
                {
                    // Native SetLights notifies after a flicker starts or expires. The network
                    // property setter does not raise OnLightsSet again on the server.
                    void Changed(bool value)
                    {
                        bool expected = progress.Lit(stage);
                        if (value != expected && light.Base != null) light.LightsEnabled = expected;
                    }
                    original.Add(light, (light.LightsEnabled, Changed));
                    light.Base.OnLightsSet += Changed;
                }
                bool enabled = progress.Lit(stage);
                // A temporary outage can end after a generator event. Reconcile only mismatches.
                if (light.LightsEnabled != enabled) light.LightsEnabled = enabled;
            }
        }

        internal void Restore()
        {
            foreach (var pair in original)
                if (pair.Key.Base != null)
                {
                    pair.Key.Base.OnLightsSet -= pair.Value.changed;
                    pair.Key.LightsEnabled = pair.Value.enabled;
                }
            original.Clear();
        }
    }
}
