using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Extensions;
using LabApi.Features.Wrappers;
using MapGeneration;
using PlayerRoles;
using UnityEngine;
using WWQ.Modes.Blackout;
using Random = System.Random;

namespace WWQ.Modes.ZombieApocalypse
{
    internal sealed class ZombieSpawns
    {
        readonly List<Vector3> points = new();
        readonly Random random = new();
        internal Vector3 Holding { get; private set; }

        internal void Clear() => points.Clear();

        internal void Prepare()
        {
            if (!RoleTypeId.Tutorial.TryGetRandomSpawnPoint(out var holding, out _))
                throw new ArgumentException("Немає ізольованої точки Tutorial.");
            Holding = holding;
            points.Clear();
            foreach (var entry in BatterySpawns.Entrances())
                if (entry.room.Zone == FacilityZone.HeavyContainment && entry.room.Name != RoomName.HczTesla)
                    points.Add(entry.floor + Vector3.up);
            if (points.Count == 0) throw new ArgumentException("Немає доступних точок HCZ.");
        }

        internal bool TryFind(ZombieRound state, out Vector3 position)
        {
            // Prefer 16 metres of separation. Defer the spawn if even the minimum cannot be met.
            var humans = state.Humans.Select(p => p.Position).ToArray();
            var zombies = state.Zombies.Select(p => p.Position).ToArray();
            position = default;
            float best = 36;
            foreach (var point in points.OrderBy(_ => random.Next()))
            {
                float distance = humans.Length == 0 ? float.MaxValue : humans.Min(p => (p - point).sqrMagnitude);
                if (distance <= best || zombies.Any(p => (p - point).sqrMagnitude < 4) || !Clear(point)) continue;
                if (distance < 256 && humans.Any(p => (p - point).sqrMagnitude < 256 &&
                    !Physics.Linecast(p, point, Physics.AllLayers, QueryTriggerInteraction.Ignore))) continue;
                position = point;
                best = distance;
                if (best >= 256) break;
            }
            return best > 36;
        }

        static bool Clear(Vector3 point) => !Physics.CheckCapsule(point - Vector3.up * 0.62f,
            point + Vector3.up * 0.55f, 0.32f, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        internal static bool CanStay(Player player)
        {
            var point = player.Position;
            var room = Room.GetRoomAtPosition(point);
            if (room == null || room.Name is RoomName.Pocket or RoomName.HczTesla ||
                !Physics.Raycast(point, Vector3.down, out var hit, 1.6f, Physics.AllLayers, QueryTriggerInteraction.Ignore)
                || hit.normal.y <= 0.85f || hit.rigidbody != null) return false;
            // A normal capsule test would reject the human's own character controller.
            foreach (var collider in Physics.OverlapCapsule(hit.point + Vector3.up * 0.38f,
                hit.point + Vector3.up * 1.55f, 0.32f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (!collider.transform.IsChildOf(player.ReferenceHub.transform)) return false;
            return true;
        }
    }
}
