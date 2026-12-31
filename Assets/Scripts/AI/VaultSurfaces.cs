using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.AI
{
    // Convex walkable pieces in room-local metres. Only explicit portals join
    // stacked surfaces. In particular, a ramp over the cellar is not a shortcut
    // from the floor below it. Match World's 40 m vault kit.
    internal sealed class VaultSurfaces
    {
        readonly struct Deck
        {
            readonly float left, right, bottom, top, floor, slope;

            public Deck(float x0, float x1, float z0, float z1, float y, float rise)
            {
                left = x0;
                right = x1;
                bottom = z0;
                top = z1;
                floor = y;
                slope = rise / (z1-z0);
            }

            public Vector3 Project(Vector3 p)
            {
                float z = Mathf.Clamp(p.z,bottom,top);
                return new Vector3(Mathf.Clamp(p.x,left,right),floor + (z-bottom)*slope,z);
            }

            public bool Ramp => slope > 0;
            public Vector3 Center => Project(new Vector3((left+right)/2,0,(bottom+top)/2));
        }

        readonly RoomData room;
        readonly List<Deck> decks = new();
        readonly List<(int a, int b, Vector3 point)> links = new();
        readonly Vector3[,] portals;
        readonly int[,] next;
        readonly int[,] distance;

        int Add(float x0, float x1, float z0, float z1, float floor, float rise = 0)
        {
            decks.Add(new Deck(x0,x1,z0,z1,floor,rise));
            return decks.Count-1;
        }

        void Join(int a, int b, float x, float y, float z) => links.Add((a,b,new Vector3(x,y,z)));

        (int north, int south, int east, int west) Ring(float y)
        {
            int north = Add(-20,20,14,20,y), south = Add(-20,20,-20,-14,y);
            int east = Add(14,20,-20,20,y), west = Add(-20,-14,-20,20,y);
            Join(north,east,16,y,16);
            Join(north,west,-16,y,16);
            Join(south,east,16,y,-16);
            Join(south,west,-16,y,-16);
            return (north,south,east,west);
        }

        public VaultSurfaces(DungeonLayoutData layout, int index)
        {
            room = layout.Rooms[index];
            // Keep the low end of the cellar ramp clear. Approaches from the
            // north must circle around it before turning uphill.
            int cellar = Add(-20,20,-8,20,-6);
            int left = Add(-20,-11,-20,-8,-6);
            int right = Add(-7,20,-20,-8,-6);
            int approach = Add(-11,-7,-20,-16,-6);
            Join(cellar,left,-13,-6,-8);
            Join(cellar,right,-5,-6,-8);
            Join(left,approach,-11,-6,-18);
            Join(right,approach,-7,-6,-18);
            int horizontal = Add(-20,20,-4,4,0);
            int vertical = Add(-4,4,-20,20,0);
            Join(horizontal,vertical,0,0,0);
            Join(horizontal,Add(4,14,-12,-4,0),9,0,-4);
            if (room.Tier == VaultRoomTier.Boss)
            {
                Join(horizontal,Add(-14,-4,4,14,0),-9,0,4);
                Join(horizontal,Add(4,14,4,14,0),9,0,4);
            }
            var mid = Ring(6.5f);
            var high = Ring(13);
            int landing = Add(-14,-7,0,3,6.5f);
            Join(mid.west,landing,-14,6.5f,1.5f);
            int bridge = Add(-14,14,-4,0,13);
            Join(high.west,bridge,-14,13,-2);
            Join(high.east,bridge,14,13,-2);
            if (room.Template == VaultRoomTemplate.SplitCanyon)
            {
                int span = Add(-2,2,-14,14,6.5f);
                Join(mid.north,span,0,6.5f,14);
                Join(mid.south,span,0,6.5f,-14);
            }
            int stairs = Add(-11,-7,-16,-4,-6,6);
            Join(approach,stairs,-9,-6,-16);
            Join(stairs,horizontal,-9,0,-4);
            stairs = Add(7,11,3,14,0,6.5f);
            Join(horizontal,stairs,9,0,3);
            Join(stairs,mid.north,9,6.5f,14);
            stairs = Add(-11,-7,3,14,6.5f,6.5f);
            Join(landing,stairs,-9,6.5f,3);
            Join(stairs,high.north,-9,13,14);
            foreach (var door in layout.DungeonDoors)
            {
                if (door.RoomIndex != index) continue;
                var c = door.ChamberCenter - room.Center;
                Join(c.y < 0 ? cellar : high.north, Add(c.x-6,c.x+6,c.z-6,c.z+6,c.y),c.x,c.y,c.z-6);
            }

            // Compute first hops once. All agents share these tables for the run.
            int n = decks.Count;
            next = new int[n,n];
            distance = new int[n,n];
            portals = new Vector3[n,n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    distance[i,j] = i == j ? 0 : n;
            foreach (var (a,b,point) in links)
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
