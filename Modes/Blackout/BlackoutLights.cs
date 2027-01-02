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
        readonly Dictionary<Room,float> temporary=new();
        bool Lit(Room room,int stage,Progress progress) => progress.Lit(stage) ||
            temporary.TryGetValue(room,out float end) && UnityEngine.Time.realtimeSinceStartup<end;
        internal bool Illuminate(Room room,float end,Progress progress)
        {
            if (room==null || !Map.RoomLights.Any(l=>l.Room==room && !l.LightsEnabled)) return false;
            temporary[room]=end;
            Apply(progress);
            return true;
        }
        internal void ClearTemporary(Progress progress)
        {
            if (temporary.Count==0) return;
            temporary.Clear();
            Apply(progress);
        }

        internal BlackoutLights(BlackoutConfig config) =>
            order = config.LightOrder.Select(z => (FacilityZone)Enum.Parse(typeof(FacilityZone), z)).ToArray();

        internal void Apply(Progress progress)
        {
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
                        bool expected = Lit(light.Room,stage,progress);
                        if (value != expected && light.Base != null) light.LightsEnabled = expected;
                    }
                    original.Add(light, (light.LightsEnabled, Changed));
                    light.Base.OnLightsSet += Changed;
                }
                bool enabled = Lit(light.Room,stage,progress);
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
            temporary.Clear();
            original.Clear();
        }
    }
}
