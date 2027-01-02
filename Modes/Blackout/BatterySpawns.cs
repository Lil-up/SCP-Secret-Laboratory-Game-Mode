using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using MapGeneration;
using MapGeneration.Distributors;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;
using Random = System.Random;

namespace WWQ.Modes.Blackout
{
    // One placement pass per round. Never call TryGeneratePickup on the game's spawnpoints.
    internal static class BatterySpawns
    {
        static readonly FacilityZone[] Zones = { FacilityZone.LightContainment, FacilityZone.HeavyContainment, FacilityZone.Entrance };
        static readonly Vector3[] Sides = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;
        const int Mask = Physics.AllLayers;

        internal static void Place(int[] targets, ItemType type = ItemType.Coin)
        {
            string label = type == ItemType.Coin ? "[Blackout] Extra batteries" : "[Zombie] Extra SCP-500";
            var actual = new int[3];
            try
            {
                if (targets.Sum() == 0) return;
                var random = new Random();
                var occupied = Pickup.List.Where(p => !p.IsDestroyed && p.IsSpawned).Select(p => p.Position).ToList();
                var entrances = Entrances().ToLookup(e => e.room);
                var anchors = NativePoints().Concat(occupied).Distinct().ToArray();
                for (int i = 0; i < Zones.Length; i++)
                {
                    var points = Candidates(anchors, entrances, Zones[i], random);
                    int before = occupied.Count;
                    try
                    {
                        BatteryPlacement.Fill(targets[i], points, occupied, (a, b) => (a - b).sqrMagnitude, point => Spawn(type, point));
                    }
                    catch (Exception error)
                    {
                        Logger.Error($"{label} placement interrupted in {Zones[i]}: {error}");
                    }
                    finally { actual[i] = occupied.Count - before; }
                }
            }
            catch (Exception error)
            {
                Logger.Error(label + " placement interrupted: " + error);
            }
            finally
            {
                string report = $"{label} placed/requested: LCZ {actual[0]}/{targets[0]}, " +
                    $"HCZ {actual[1]}/{targets[1]}, EZ {actual[2]}/{targets[2]}.";
                if (actual.SequenceEqual(targets)) Logger.Info(report);
                else Logger.Warn(report + " Target not reached. Remaining items skipped.");
            }
        }

        static bool Spawn(ItemType type, Vector3 point)
        {
            var coin = Pickup.Create(type, point);
            if (coin == null || coin.IsDestroyed) return false;
            if (coin.IsSpawned) return true;
            coin.Destroy();
            return false;
        }

        static IEnumerable<Vector3> NativePoints()
        {
            foreach (var point in ItemSpawnpointBase.Instances)
            {
                if (point == null || !point.isActiveAndEnabled) continue;
                if (point is PredefinedItemSpawnpoint fixedPoint && fixedPoint.PossibleSpawnpoints != null)
                {
                    foreach (var t in fixedPoint.PossibleSpawnpoints)
                        if (t != null) yield return t.position;
                }
                else if (point is RandomItemSpawnpoint random && random.Presets != null)
                {
                    foreach (var preset in random.Presets)
                        if (preset.PossibleSpawnpoints != null)
                            foreach (var t in preset.PossibleSpawnpoints)
                                if (t != null) yield return t.position;
                }
                else if (point is RandomItemGroupSpawnpoint group && group.Presets != null)
                {
                    foreach (var preset in group.Presets)
                        if (preset.Items != null)
                            foreach (var item in preset.Items)
                                if (item.Position != null) yield return item.Position.position;
                }
            }
        }

        // Start from a walkable threshold between rooms, never an isolated chamber or elevator.
        internal static IEnumerable<(Room room, Vector3 floor, Vector3 forward)> Entrances()
        {
            foreach (var door in Door.List)
            {
                if (door.IsDestroyed) continue;
                var rooms = door.Rooms;
                if (rooms.Length != 2) continue;
                foreach (int sign in new[] { 1, -1 })
                {
                    Vector3 forward = door.Transform.forward * sign;
                    if (Math.Abs(forward.y) > 0.05f) continue;
                    if (!Ground(door.Position + forward * 0.9f, out var floor)) continue;
                    var room = Room.GetRoomAtPosition(floor + Vector3.up);
                    if (room == null || !rooms.Contains(room) || !Zones.Contains(room.Zone)) continue;
                    if (Physics.CheckCapsule(floor + Vector3.up * 0.36f, floor + Vector3.up * 1.5f, 0.31f, Mask, Ignore)) continue;
                    yield return (room, floor, forward);
                }
            }
        }

        static IEnumerable<Vector3> Candidates(Vector3[] anchors,
            ILookup<Room, (Room room, Vector3 floor, Vector3 forward)> entrances, FacilityZone zone, Random rng)
        {
            // Prefer raised surfaces at or beside native loot, including occupied tabletops.
            foreach (var anchor in anchors.OrderBy(_ => rng.Next()))
            {
                var room = Room.GetRoomAtPosition(anchor);
                if (room == null || room.Zone != zone || !entrances.Contains(room)) continue;
                foreach (var offset in Sides.OrderBy(_ => rng.Next()).Prepend(Vector3.zero))
                {
                    if (!Surface(anchor + offset * 0.46f, out var point)) continue;
                    if (Room.GetRoomAtPosition(point) != room) continue;
                    foreach (var entry in entrances[room])
                    {
                        float height = point.y - entry.floor.y;
                        if (height < 0.35f || height > 1.45f || !Reachable(entry.floor, point, true)) continue;
                        yield return point;
                        break;
                    }
                }
            }

            // Fall back to unobstructed floor along the room's approach paths.
            var paths = entrances.Where(g => g.Key.Zone == zone).SelectMany(g => g).ToArray();
            foreach (int row in Enumerable.Range(0, 10).OrderBy(_ => rng.Next()))
            {
                foreach (var path in paths.OrderBy(_ => rng.Next()))
                {
                    var side = Vector3.Cross(Vector3.up, path.forward);
                    var target = path.floor + path.forward * (0.9f + row * 0.65f) +
                        side * ((float)rng.NextDouble() * 1.4f - 0.7f);
                    if (!Surface(target, out var point) || Math.Abs(point.y - target.y) > 0.18f) continue;
                    if (Room.GetRoomAtPosition(point) == path.room && Reachable(path.floor, point, false))
                        yield return point;
                }
            }
        }

        static bool Ground(Vector3 at, out Vector3 floor)
        {
            bool hit = Physics.Raycast(at + Vector3.up * 0.45f, Vector3.down, out var surface, 0.9f, Mask, Ignore);
            floor = surface.point;
            return hit && surface.rigidbody == null && surface.normal.y > 0.98f;
        }

        static bool Surface(Vector3 at, out Vector3 point)
        {
            point = default;
            if (!Ground(at, out var floor)) return false;
            foreach (var dir in Sides)
                if (!Ground(floor + dir * 0.09f, out var edge) || Math.Abs(edge.y - floor.y) > 0.015f) return false;
            point = floor + Vector3.up * 0.09f;
            return !Physics.CheckSphere(point, 0.075f, Mask, Ignore);
        }

        static bool Reachable(Vector3 from, Vector3 point, bool raised)
        {
            var delta = point - from;
            delta.y = 0;
            float distance = Math.Max(0, delta.magnitude - (raised ? 0.95f : 0));
            var direction = delta.normalized;
            if (Physics.CapsuleCast(from + Vector3.up * 0.36f, from + Vector3.up * 1.5f,
                0.31f, direction, distance, Mask, Ignore)) return false;
            for (float step = 0; step < distance; step += 0.45f)
            {
                var sample = from + direction * (distance - step);
                if (!Ground(sample, out var floor) || Math.Abs(floor.y - from.y) > 0.1f) return false;
            }
            var eyes = from + direction * distance + Vector3.up * 1.55f;
            return !Physics.Linecast(eyes, point, Mask, Ignore);
        }
    }
}
