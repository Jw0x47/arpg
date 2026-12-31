using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using static Ashenfall.Core.VaultRoomTemplate;

namespace Ashenfall.World
{
    // Room-local floor rectangles. Only the two ends of a stair are portals.
    public sealed class VaultRoomCatalog
    {
        public readonly struct Deck
        {
            public readonly float Left, Right, South, North, Floor, Rise;
            public Deck(float left, float right, float south, float north, float floor, float rise = 0)
            {
                Left = left; Right = right; South = south; North = north; Floor = floor; Rise = rise;
            }

            public bool Ramp => Rise > 0;
            public Vector3 Center => new((Left+Right)/2,Floor+Rise/2,(South+North)/2);
            public Vector3 Project(Vector3 p)
            {
                float z = Mathf.Clamp(p.z,South,North);
                return new Vector3(Mathf.Clamp(p.x,Left,Right),Floor + Rise*(z-South)/(North-South),z);
            }
        }

        public readonly List<Deck> Decks = new();
        public readonly List<(int a, int b, Vector3 point)> Links = new();
        public readonly List<Bounds> Walls = new();
        public readonly Vector3[] PoiClusters =
        {
            new(-11,0,8), new(-13,-6,8), new(17,6.5f,9), new(17,13,-9),
            new(17,6.5f,-9), new(-17,13,8), new(9,-6,-11), new(-17,13,-8)
        };
        public readonly Vector3 Pad = new(11,0,-6);
        public readonly Vector3 SecondPad = new(-12.5f,0,4);

        public VaultRoomCatalog(RoomData room, DungeonDoorData door = null)
        {
            Add(-20,20,-20,20,-6);
            Cut(-11,-7,-16,-4,-6);
            Add(-14,14,-14,14,0);
            Cut(-11,-7,-14,-4,0);
            Cut(7,11,3,14,0);
            Add(-4,4,-20,-14,0);
            Add(-4,4,14,20,0);
            Add(-20,-14,-4,4,0);
            Add(14,20,-4,4,0);
            foreach (float y in new[] { 6.5f,13 })
            {
                Add(-20,20,-20,-14,y);
                Add(-20,20,14,20,y);
                Add(-20,-14,-14,14,y);
                Add(14,20,-14,14,y);
            }
            Add(-14,-7,0,3,6.5f);
            Add(-14,14,-4,0,13);
            if (door != null)
            {
                var c = door.ChamberCenter-room.Center;
                Add(c.x-6,c.x+6,20,32,c.y);
            }

            if (room.Tier == VaultRoomTier.Boss)
            {
                // Four rotated elbows. Leave the central dais and south approach free.
                for (int k = 0; k < 4; ++k)
                {
                    var q = Quaternion.Euler(0,k*90,0);
                    var p = q*new Vector3(1,0,6);
                    Wall(Mathf.Round(p.x),Mathf.Round(p.z),k%2 == 0 ? 6 : 1,k%2 == 0 ? 1 : 6,3.5f);
                    p = q*new Vector3(3.5f,0,4);
                    Wall(Mathf.Round(p.x*2)/2,Mathf.Round(p.z*2)/2,k%2 == 0 ? 1 : 3,k%2 == 0 ? 3 : 1,3.5f);
                }
            }
            else if (room.Tier != VaultRoomTier.Entry) Interior(room.Template);

            foreach (var wall in Walls)
                foreach (float y in new[] { 0f,6.5f,13 })
                    if (wall.max.y > y && wall.min.y < y+2)
                        Cut(wall.min.x,wall.max.x,wall.min.z,wall.max.z,y);
            Decks.Add(new Deck(-11,-7,-16,-4,-6,6));
            Decks.Add(new Deck(7,11,3,14,0,6.5f));
            Decks.Add(new Deck(-11,-7,3,14,6.5f,6.5f));
            Connect();
        }

        void Interior(VaultRoomTemplate template)
        {
            switch (template)
            {
                case SunkenCistern:
                    Wall(0,0,12,12,12.4f);
                    Wall(3,10,6,1,4);
                    Add(6,7,-14,14,6.5f);
                    Wall(-3,-10,6,1,4);
                    break;
                case CentralSpire:
                    Wall(0,0,7,6,12.4f);
                    House(-3,-9);
                    House(5,-9);
                    House(-3,9);
                    break;
                case SplitCanyon:
                    // A stepped diagonal spine, with open shafts on either bank.
                    for (int j = -2; j <= 2; j++) Wall(j*2,j*3,4,3,8+j);
                    Cut(-7,-3,2,11,0);
                    Cut(3,7,-11,-2,0);
                    Add(-2,2,-14,-4,13);
                    Add(-2,2,0,14,13);
                    break;
                case CitadelAmphitheater:
                    Wall(0,0,2,9,10);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Wall(4*j,-3*j,1,11,5);
                        Wall(-1*j,8*j,6,1,5);
                    }
                    break;
                case ForgeFoundry:
                    Wall(0,-4.5f,10,10,15);
                    Wall(1,8,10,10,15);
                    Cut(-7,-5,-12,12,0);
                    Add(-7,-5,-2,2,0);
                    break;
                case FrozenGauntlet:
                    Wall(0,0,3,7,11);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Wall(j*4,j*5,2,8,8);
                        Wall(-2*j,7*j,5,2,5);
                        Cut(j < 0 ? -7 : 2,j < 0 ? -2 : 7,j < 0 ? 10 : -12,j < 0 ? 12 : -10,0);
                    }
                    break;
                case CursedOssuary:
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Wall(6*j,0,1,16,6);
                        Wall(j*2,j*8,8,1,6);
                        Wall(j*3,j*1,1,7,4);
                        Wall(-j,4*j,4,1,4);
                    }
                    Wall(0,0,2,2,9);
                    break;
                case SkyForgeOmega:
                    Wall(0,0,6,8,12.4f);
                    Wall(-5,-6,3,3,8);
                    Wall(5,6,3,3,8);
                    Add(-7,7,-12,-4,13);
                    PoiClusters[3] = new Vector3(-4,13,-6);
                    PoiClusters[5] = new Vector3(4,13,-6);
                    Walls.Add(new Bounds(new Vector3(0,14.15f,-2),new Vector3(2.6f,2.3f,1.6f)));
                    break;
                case LivingCanopyOmega:
                    Wall(-4.5f,0,2,8,17);
                    Wall(4.5f,0,2,8,17);
                    Wall(0,4.5f,8,2,12.4f);
                    Wall(-2,-4.5f,4,2,17);
                    Wall(3.5f,-4.5f,1,2,17);
                    Add(-14,-6,-10,-4,13);
                    Add(-3,3,0,14,13);
                    PoiClusters[3] = new Vector3(-10,13,-6);
                    PoiClusters[5] = new Vector3(0,13,9);
                    break;
                case MotherlodeOmega:
                    Wall(0,0,5,5,10);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Wall(4*j,-4*j,3,5,6);
                        Wall(-2*j,9*j,5,3,8);
                    }
                    break;
            }
        }

        void House(float x, float z)
        {
            // The mezzanine connects both storeys to the gallery. The roof
            // extends to the high ring. Through doors connect to the street.
            float sign = Mathf.Sign(z);
            foreach (float y in new[] { 6.5f,13 })
                Add(x-3,x+3,z < 0 ? -14 : 6,z < 0 ? -6 : 14,y);
            foreach (int side in new[] { -1,1 })
            {
                Wall(x+side*2.75f,z,.5f,5,12.4f);
                Wall(x+side*2,z-sign*2.75f,2,.5f,12.4f);
                Wall(x+side*2,z+sign*2.75f,2,.5f,12.4f);
            }
            Add(x-1,x+1,z < 0 ? -6 : 3,z < 0 ? -3 : 6,6.5f);
        }

        void Wall(float x,float z,float width,float depth,float height) =>
            Walls.Add(new Bounds(new Vector3(x,height/2,z),new Vector3(width,height,depth)));

        void Add(float x0,float x1,float z0,float z1,float y)
        {
            if (x1 > x0 && z1 > z0) Decks.Add(new Deck(x0,x1,z0,z1,y));
        }

        // Carve holes before building either colliders or navigation, so no
        // shortest path can cut through a furnace or across a crevasse.
        void Cut(float left,float right,float south,float north,float y)
        {
            for (int i = Decks.Count-1; i >= 0; i--)
            {
                var d = Decks[i];
                if (d.Floor != y || d.Right <= left || d.Left >= right || d.South >= north || d.North <= south) continue;
                Decks.RemoveAt(i);
                Add(d.Left,left,d.South,d.North,y);
                Add(right,d.Right,d.South,d.North,y);
                float l = Mathf.Max(d.Left,left), r = Mathf.Min(d.Right,right);
                Add(l,r,d.South,south,y);
                Add(l,r,north,d.North,y);
            }
        }

        void Connect()
        {
            for (int i = 0; i < Decks.Count; i++)
            for (int j = i+1; j < Decks.Count; j++)
            {
                var a = Decks[i];
                var b = Decks[j];
                float l = Mathf.Max(a.Left,b.Left), r = Mathf.Min(a.Right,b.Right);
                float s = Mathf.Max(a.South,b.South), n = Mathf.Min(a.North,b.North);
                if (l > r || s > n || l == r && s == n) continue;
                if ((a.Ramp || b.Ramp) && s != n) continue;
                var point = new Vector3((l+r)/2,0,(s+n)/2);
                if (a.Project(point).y != b.Project(point).y) continue;
                if (s == 20 && n == 20) point.x = 10; // side dungeon doorway
                Links.Add((i,j,a.Project(point)));
            }
        }
    }
}
