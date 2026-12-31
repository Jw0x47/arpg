using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.AI
{
    // Room rectangles and six-metre passage strips form the walkable surface.
    // The physics checks in MonsterDirector additionally handle pillars and doors.
    public sealed class SpatialNavigator3D
    {
        readonly DungeonLayoutData layout;
        readonly int[] queue, firstEdge;
        public Func<RoomConnection, bool> CanTraverse { get; set; }

        public SpatialNavigator3D(DungeonLayoutData layout)
        {
            this.layout = layout ?? throw new ArgumentNullException(nameof(layout));
            queue = new int[layout.Rooms.Count];
            firstEdge = new int[queue.Length];
        }

        static Vector3 InRoom(RoomData room, Vector3 p)
        {
            var d = p - room.Center;
            float x = Mathf.Max(0, room.Size.x / 2);
            float z = Mathf.Max(0, room.Size.z / 2);
            return room.Center + new Vector3(Mathf.Clamp(d.x, -x, x), 0, Mathf.Clamp(d.z, -z, z));
        }

        static Vector3 InPassage(RoomConnection link, Vector3 p, float margin)
        {
            Vector3 span = link.End - link.Start;
            var axis = new Vector3(span.x, 0, span.z);
            float t = Mathf.Clamp01(Vector3.Dot(p - link.Start, axis) / Mathf.Max(.001f, axis.sqrMagnitude));
            var side = Vector3.Cross(Vector3.up, axis.normalized);
            float width = Mathf.Max(0, 3 - margin);
            return link.Start + t * span + side * Mathf.Clamp(Vector3.Dot(p - link.Start, side), -width, width);
        }

        public Vector3 Project(Vector3 p, float margin = 0)
        {
            float best = float.PositiveInfinity;
            Vector3 result = p;
            foreach (var room in layout.Rooms)
            {
                var candidate = InRoom(room, p);
                float distance = (candidate - p).sqrMagnitude;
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
            return result;
        }

        int NearestRoom(Vector3 p)
        {
            int index = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < layout.Rooms.Count; ++i)
            {
                float d = (p - InRoom(layout.Rooms[i], p)).sqrMagnitude;
                if (d >= best) continue;
                index = i;
                best = d;
            }
            return index;
        }

        public Vector3 Waypoint(Vector3 from, Vector3 target)
        {
            int start = NearestRoom(from), goal = NearestRoom(target);
            if (start == goal) return target;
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
                        return delta.sqrMagnitude < .36f || Vector3.Dot(delta, far - near) > 0 ? far : near;
                    }
                    queue[tail++] = next;
                }
            }
            return from;
        }
    }
}
