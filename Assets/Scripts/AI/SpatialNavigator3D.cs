using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.AI
{
    // Vault deck portals supply local routes. Legacy rooms keep their flat
    // rectangles. Both use the same gate-aware passage graph.
    // The physics checks in MonsterDirector additionally handle pillars and doors.
    public sealed class SpatialNavigator3D
    {
        readonly DungeonLayoutData layout;
        readonly VaultSurfaces[] surfaces;
        readonly int[] queue, firstEdge;
        public Func<RoomConnection, bool> CanTraverse { get; set; }

        public SpatialNavigator3D(DungeonLayoutData layout)
        {
            this.layout = layout ?? throw new ArgumentNullException(nameof(layout));
            queue = new int[layout.Rooms.Count];
            firstEdge = new int[queue.Length];
            if (layout.IsVault)
            {
                surfaces = new VaultSurfaces[queue.Length];
                for (int i = 0; i < surfaces.Length; ++i)
                    surfaces[i] = new VaultSurfaces(layout,i);
            }
        }

        static Vector3 InRoom(RoomData room, Vector3 p)
        {
            var d = p - room.Center;
            float x = Mathf.Max(0, room.Size.x / 2);
            float z = Mathf.Max(0, room.Size.z / 2);
            return room.Center + new Vector3(Mathf.Clamp(d.x, -x, x), 0, Mathf.Clamp(d.z, -z, z));
        }

        Vector3 InPassage(RoomConnection link, Vector3 p, float margin)
        {
            Vector3 span = link.End - link.Start;
            if (link.PassageWidth > 0)
            {
                float fraction = Mathf.Clamp01(link.PassageAlongZ
                    ? (p.z - link.Start.z)/span.z : (p.x - link.Start.x)/span.x);
                Vector3 center = link.Start + fraction * span;
                Vector3 lateralAxis = link.PassageAlongZ ? Vector3.right : Vector3.forward;
                float half = Mathf.Max(0, link.PassageWidth/2 - margin - .2f);
                return center + lateralAxis * Mathf.Clamp(Vector3.Dot(p - center, lateralAxis), -half, half);
            }
            var axis = new Vector3(span.x, 0, span.z);
            float t = Mathf.Clamp01(Vector3.Dot(p - link.Start, axis) / Mathf.Max(.001f, axis.sqrMagnitude));
            var side = Vector3.Cross(Vector3.up, axis.normalized);
            bool causeway = surfaces != null && link.Type == ConnectionType.Passage;
            float width = Mathf.Max(0, (causeway ? 11.5f : 3) - margin);
            float lateral = Mathf.Clamp(Vector3.Dot(p - link.Start, side), -width, width);
            if (causeway)
            {
                // The 2.2 m square milestone monument sits 0.4 m to the right of the causeway axis.
                float clearance = 1.1f + margin;
                if (Mathf.Abs(t - .5f) * axis.magnitude < clearance && Mathf.Abs(lateral - .4f) < clearance)
                    lateral = .4f + (lateral > .4f ? clearance : -clearance);
            }
            return link.Start + t * span + side * lateral;
        }

        Vector3 PassageWaypoint(RoomConnection edge, Vector3 from, Vector3 goal)
        {
            if (surfaces == null || edge.Type != ConnectionType.Passage) return goal;
            Vector3 mid = (edge.Start + edge.End) * .5f;
            Vector3 axis = (edge.End - edge.Start).normalized;
            // Choose the same wider lane in both directions, including on a leash return.
            Vector3 lane = mid - Vector3.Cross(Vector3.up, axis) * 2.3f;
            if (Vector3.Dot(from - mid, axis) * Vector3.Dot(goal - mid, axis) >= 0 ||
                (lane - from).sqrMagnitude < 1) return goal;
            return lane;
        }

        float RoomDistance(int index, Vector3 p, float best, out Vector3 point)
        {
            if (surfaces != null) return surfaces[index].DistanceSquared(p,best,out point);
            point = InRoom(layout.Rooms[index],p);
            return (point-p).sqrMagnitude;
        }

        public Vector3 Project(Vector3 p, float margin = 0)
        {
            // Optional high parkour ledges are collider-defined. Never project
            // airborne targets onto an imaginary full floor at the 18 m roof.
            if (surfaces != null && p.y > 13.4f && p.y <= 18.5f &&
                Physics.Raycast(p+Vector3.up*.46f,Vector3.down,out var ledge,.92f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                ledge.normal.y > .7f && ledge.collider is BoxCollider && ledge.point.y <= 18.01f)
                return ledge.point;

            float best = float.PositiveInfinity;
            Vector3 result = p;
            for (int i = 0; i < layout.Rooms.Count; ++i)
            {
                float distance = RoomDistance(i,p,best,out var candidate);
                if (distance >= best) continue;
                best = distance;
                result = candidate;
            }
            foreach (var link in layout.Connections)
            {
                var candidate = InPassage(link, p, margin);
                float distance = (candidate - p).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                result = candidate;
            }
            if (layout.IsHarvest)
            {
                var hits = Physics.RaycastAll(new Vector3(result.x, p.y + .55f, result.z), Vector3.down, 3.6f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float bestDy = float.PositiveInfinity;
                float hitY = result.y;
                for (int i = 0; i < hits.Length; i++)
                {
                    var h = hits[i];
                    if (h.normal.y <= .65f || !h.collider || h.collider is CharacterController ||
                        h.collider.GetComponentInParent<IDamageable>() != null) continue;
                    float dy = Mathf.Abs(h.point.y - p.y);
                    if (dy < bestDy) { bestDy = dy; hitY = h.point.y; }
                }
                if (bestDy < float.PositiveInfinity) result.y = hitY;
            }
            return result;
        }

        int NearestRoom(Vector3 p)
        {
            int index = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < layout.Rooms.Count; ++i)
            {
                float d = RoomDistance(i,p,best,out _);
                if (d >= best) continue;
                index = i;
                best = d;
            }
            return index;
        }

        public Vector3 Waypoint(Vector3 from, Vector3 target)
        {
            int start = NearestRoom(from), goal = NearestRoom(target);
            if (start == goal)
            {
                if (surfaces == null || start < 0) return target;
                var local = surfaces[start].Waypoint(from,target);
                // A player halfway along a tunnel still belongs to the closer
                // room. Walk past its floor boundary once we reach the mouth.
                if ((local-from).sqrMagnitude < .49f || Mathf.Abs(from.y) < .5f)
                {
                    foreach (var edge in layout.Connections)
                    {
                        if (edge.From != start && edge.To != start) continue;
                        var aim = InPassage(edge,target,0);
                        if ((aim-target).sqrMagnitude > .01f || CanTraverse?.Invoke(edge) == false) continue;
                        if ((InPassage(edge,from,0)-from).sqrMagnitude < .49f) return PassageWaypoint(edge,from,aim);
                    }
                }
                return local;
            }
            Array.Fill(firstEdge, -1);
            firstEdge[start] = -2;
            queue[0] = start;
            int tail = 1;
            for (int head = 0; head < tail; ++head)
            {
                int room = queue[head];
                for (int i = 0; i < layout.Connections.Count; ++i)
                {
                    var link = layout.Connections[i];
                    int next = room == link.From ? link.To : room == link.To ? link.From : -1;
                    if (next < 0 || firstEdge[next] != -1 || CanTraverse?.Invoke(link) == false) continue;
                    firstEdge[next] = room == start ? i : firstEdge[room];
                    if (next == goal)
                    {
                        var edge = layout.Connections[firstEdge[next]];
                        Vector3 near = start == edge.From ? edge.Start : edge.End;
                        Vector3 far = start == edge.From ? edge.End : edge.Start;
                        var delta = from - near;
                        // Once inside the doorway keep advancing across the ramp.
                        if (delta.sqrMagnitude < .36f || (Vector3.Dot(delta, far - near) > 0 &&
                            (surfaces == null || Mathf.Abs(delta.y) < .5f))) return PassageWaypoint(edge,from,far);
                        return surfaces == null ? near : surfaces[start].Waypoint(from, near);
                    }
                    queue[tail++] = next;
                }
            }
            return from;
        }
    }
}
