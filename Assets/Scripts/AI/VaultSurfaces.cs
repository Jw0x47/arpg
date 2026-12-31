using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.AI
{
    // Convex walkable pieces in room-local metres. Only explicit portals join
    // stacked surfaces. In particular, a ramp over the cellar is not a shortcut
    // from the floor below it. Match World's 40 m vault kit.
    internal sealed class VaultSurfaces
    {
        readonly RoomData room;
        readonly List<VaultRoomCatalog.Deck> decks;
        readonly Vector3[,] portals;
        readonly int[,] next;
        readonly int[,] distance;

        public VaultSurfaces(DungeonLayoutData layout, int index)
        {
            room = layout.Rooms[index];
            var plan = new VaultRoomCatalog(room,layout.DungeonDoors.Find(d => d.RoomIndex == index));
            decks = plan.Decks;
            // Compute first hops once. All agents share these tables for the run.
            int n = decks.Count;
            next = new int[n,n];
            distance = new int[n,n];
            portals = new Vector3[n,n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    distance[i,j] = i == j ? 0 : n;
            foreach (var (a,b,point) in plan.Links)
            {
                next[a,b] = b;
                next[b,a] = a;
                distance[a,b] = distance[b,a] = 1;
                portals[a,b] = portals[b,a] = point;
            }
            for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                int length = distance[i,k] + distance[k,j];
                if (length >= distance[i,j]) continue;
                distance[i,j] = length;
                next[i,j] = next[i,k];
            }
        }

        int Locate(Vector3 p, out Vector3 foot, int goal = -1)
        {
            float best = float.PositiveInfinity;
            int selected = 0;
            foot = p;
            for (int i = 0; i < decks.Count; ++i)
            {
                Vector3 q = decks[i].Project(p);
                float error = (q-p).sqrMagnitude;
                // Give the low lip of the incline priority over the floor it
                // overlaps so even a short horizontal step starts the ascent.
                if (decks[i].Ramp && q.x == p.x && q.z == p.z && error < .18f)
                    error = -.001f;
                if (error > best || (error == best && (goal < 0 || distance[i,goal] >= distance[selected,goal])))
                    continue;
                selected = i;
                foot = q;
                best = error;
            }
            return selected;
        }

        public float DistanceSquared(Vector3 p, float best, out Vector3 foot)
        {
            // Reject distant rooms with a conservative envelope including
            // the side chamber. No per-actor allocations or physics queries.
            var offset = p-room.Center;
            float x = Mathf.Max(0,Mathf.Abs(offset.x)-20);
            float z = Mathf.Max(0,Mathf.Abs(offset.z-6)-26);
            if (x*x + z*z >= best)
            {
                foot = default;
                return float.PositiveInfinity;
            }
            Locate(offset,out foot);
            foot += room.Center;
            return (p-foot).sqrMagnitude;
        }

        public Vector3 Waypoint(Vector3 from, Vector3 target)
        {
            if (from.y > 13.4f && Mathf.Abs(from.y-target.y) < .46f) return target;
            int goal = Locate(target-room.Center,out var end);
            int start = Locate(from-room.Center,out var foot,goal);
            if (start == goal) return end + room.Center;
            int step = next[start,goal];
            var portal = portals[start,step];
            // Aim slightly past a seam once aligned so fixed-length strides
            // cannot oscillate back and forth at the portal.
            if ((portal-foot).sqrMagnitude < .49f)
                portal = Vector3.MoveTowards(portal,decks[step].Center,1);
            return portal + room.Center;
        }
    }
}
