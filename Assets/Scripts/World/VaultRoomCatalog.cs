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
            public Vector3 Center => new((Left + Right) / 2, Floor + Rise / 2, (South + North) / 2);
            public Vector3 Project(Vector3 p)
            {
                float z = Mathf.Clamp(p.z, South, North);
                return new Vector3(Mathf.Clamp(p.x, Left, Right), Floor + Rise * (z - South) / (North - South), z);
            }
        }

        public readonly List<Deck> Decks = new();
        public readonly List<(int a, int b, Vector3 point)> Links = new();
        public readonly List<Bounds> Walls = new();
        public readonly List<Bounds> Roofs = new();
        public readonly List<Rect> BuildingFootprints = new();
        public readonly Vector3[] PoiClusters =
        {
            new(0, 0, -8), new(-14, -6, 8), new(0, 6.5f, -8), new(15, 13, 10),
            new(15, 6.5f, 6), new(-14, 13, 10), new(10, -6, -11), new(-14, 0, 8)
        };
        public Vector3 Pad = new(14.5f, 0, -7);
        public Vector3 SecondPad = new(-14.5f, 0, 4);
        public Vector3 PadLanding = new(15.2f, 13f, 2f);
        public Vector3 SecondPadLanding = new(-6.4f, 13f, 5.2f);

        public VaultRoomCatalog(RoomData room, DungeonDoorData door = null)
        {
            // Continuous -6m subterranean crypt & continuous y=0 open-air courtyard ground.
            Add(-20, 20, -20, 20, -6);
            Cut(-11, -7, -16, -4, -6);
            Add(-20, 20, -20, 20, 0);
            Cut(-11, -7, -16, -4, 0);
            Cut(7, 11, 3, 14, 0);

            // Crypt support pillars (y = -6..0) clear of stair channels and crypt POIs.
            Wall(-16.5f, -16.5f, 1.4f, 1.4f, 0, -6);
            Wall(16.5f, -16.5f, 1.4f, 1.4f, 0, -6);
            Wall(16.5f, 16.5f, 1.4f, 1.4f, 0, -6);
            Wall(-16.5f, 16.5f, 1.4f, 1.4f, 0, -6);
            Wall(-3.5f, 11, 1.4f, 1.4f, 0, -6);
            Wall(4.5f, -11, 1.4f, 1.4f, 0, -6);

            // Shared canonical stair landings & Altar/Skybridge walkways (no full 40x40 perimeter ring).
            Add(-18, -11, -13, 17, 6.5f);
            Add(-11, -7, 0, 3, 6.5f);
            Add(-11, 18.5f, 14, 17, 6.5f);
            Add(-18, -7, 5, 17, 13);
            Add(-11, 18.5f, 14, 17, 13);

            if (door != null)
            {
                var c = door.ChamberCenter - room.Center;
                Add(8, 12, 20, 21, c.y);
                Add(c.x - 6, c.x + 6, 21, 32, c.y);
                if (Mathf.Approximately(c.y, 13f))
                    Add(6, 14, 17, 20, 13);
            }

            if (room.Tier == VaultRoomTier.Entry)
            {
                EntryLayout();
            }
            else if (room.Tier == VaultRoomTier.Boss)
            {
                BossLayout();
            }
            else
            {
                Interior(room.Template);
            }

            foreach (var wall in Walls)
                foreach (float y in new[] { -6f, 0f, 6.5f, 13 })
                    if (wall.max.y > y && wall.min.y < y + 2)
                        Cut(wall.min.x, wall.max.x, wall.min.z, wall.max.z, y);

            // Ensure stair channels stay cleanly cut through any overlapping upper decks.
            Cut(7, 11, 3, 14, 6.5f);
            Cut(-11, -7, 3, 14, 6.5f);
            Cut(-11, -7, 3, 14, 13);

            Decks.Add(new Deck(-11, -7, -16, -4, -6, 6));
            Decks.Add(new Deck(7, 11, 3, 14, 0, 6.5f));
            Decks.Add(new Deck(-11, -7, 3, 14, 6.5f, 6.5f));
            Connect();
        }

        void EntryLayout()
        {
            // Open-sided pillared Portal Pavilion over ExtractionPortal (0, 0, -10).
            foreach (float sx in new[] { -3.2f, 3.2f })
                foreach (float sz in new[] { -12.8f, -7.2f })
                    Wall(sx, sz, .7f, .7f, 5.2f);
            Roof(0, 5.45f, -10, 7.6f, .5f, 6.6f);

            Add(12, 18, 2, 14, 6.5f);
            Add(12, 18.5f, 2, 14, 13);
            Add(-18, -12, -12, 5, 13);
            Pad = new Vector3(15.2f, 0, .1f);
            PadLanding = new Vector3(15.2f, 13f, 2.2f);
            PoiClusters[0] = new Vector3(0, 0, 2.5f);
            PoiClusters[1] = new Vector3(-14, -6, 8);
            PoiClusters[2] = new Vector3(15, 6.5f, 8);
            PoiClusters[3] = new Vector3(-15, 13, 8);
            PoiClusters[4] = new Vector3(-15, 6.5f, -3);
            PoiClusters[5] = new Vector3(-15, 13, -8);
            PoiClusters[6] = new Vector3(10, -6, -11);
            PoiClusters[7] = new Vector3(14, 0, 8);
        }

        void BossLayout()
        {
            // Open Fortress Courtyard with corner Bastion Guardhouses & Northern Hoard Vault.
            EnclosedBuilding(-5.5f, 8, 5.5f, 16, 0, 6.5f, true, (2, 0, 4.2f));
            EnclosedBuilding(-18.5f, -18, -11.5f, -9, 0, 6.5f, true, (0, -15f, 3.4f));
            EnclosedBuilding(11.5f, -18, 18.5f, -9, 0, 6.5f, true, (3, -13.5f, 3.4f));
            EnclosedBuilding(11.5f, 7, 18.5f, 16, 0, 6.5f, true, (2, 15, 3.4f));
            Wall(-14.5f, 0, 1.4f, 1.4f, 5.5f);

            Add(11.5f, 13.3f, -9, 7, 6.5f);
            Add(11.5f, 18.5f, 7, 14, 6.5f);
            Add(-18.5f, -11.5f, -18, 5, 13);
            Add(-11.5f, -11.2f, -4f, 5f, 13);
            Add(14f, 18.5f, 3f, 14, 13);
            Pad = new Vector3(16.1f, 0, 1.0f);
            PadLanding = new Vector3(16.1f, 13f, 3.1f);
            SecondPad = new Vector3(-9.3f, 0, -2.0f);
            SecondPadLanding = new Vector3(-11.5f, 13f, -2.0f);

            PoiClusters[0] = new Vector3(-15, 0, -13.5f);
            PoiClusters[1] = new Vector3(-14, -6, 8);
            PoiClusters[2] = new Vector3(15, 6.5f, 11.5f);
            PoiClusters[3] = new Vector3(-14, 13, 10);
            PoiClusters[4] = new Vector3(15, 6.5f, -13.5f);
            PoiClusters[5] = new Vector3(-15, 13, -13);
            PoiClusters[6] = new Vector3(10, -6, -11);
            PoiClusters[7] = new Vector3(15, 0, -13.5f);
        }

        void Interior(VaultRoomTemplate template)
        {
            switch (template)
            {
                case SunkenCistern:
                    // 2-story Stone Sluicehouse.
                    EnclosedBuilding(-3, -15, 6, 1, 0, 6.5f, true,
                        (0, 2.2f, 3.2f), (2, 2.2f, 3.2f), (3, -8.5f, 3.4f));
                    EnclosedBuilding(-3, -15, 6, 1, 6.5f, 13, true,
                        (0, 2.2f, 3.2f), (3, -8.5f, 3.4f));
                    Add(-11, -3, -11, 3, 6.5f);
                    Add(12, 18.5f, 1.5f, 14, 6.5f);
                    Add(12, 18.5f, 1.5f, 14, 13);
                    Add(-3, 3, 1, 14, 13);
                    Pad = new Vector3(15.2f, 0, -.4f);
                    PadLanding = new Vector3(15.2f, 13f, 1.6f);
                    PoiClusters[0] = new Vector3(1.5f, 0, -8);
                    PoiClusters[2] = new Vector3(1.5f, 6.5f, -8);
                    PoiClusters[3] = new Vector3(1.5f, 13, -5);
                    PoiClusters[4] = new Vector3(15, 6.5f, 7);
                    break;

                case CentralSpire:
                    // 3 Enterable Roofed Village Houses + Central 2-story Bell-Tower Chamber.
                    EnclosedBuilding(-4.5f, -4.5f, 4.5f, 4.5f, 0, 6.5f, true,
                        (0, 1.8f, 3.0f), (1, 1.8f, 3.0f), (2, 1.8f, 3.0f), (3, 1.8f, 3.0f));
                    EnclosedBuilding(-4.5f, -4.5f, 4.5f, 4.5f, 6.5f, 13, true,
                        (0, 1.8f, 3.0f), (3, 1.8f, 3.0f));
                    EnclosedBuilding(2, -15.5f, 12, -6.5f, 0, 6.5f, false,
                        (0, 7, 3.4f), (3, -11, 3.4f));
                    EnclosedBuilding(12, -2.5f, 18.5f, 9.5f, 0, 6.5f, true,
                        (3, 3f, 3.4f), (2, 15.25f, 3.4f));
                    EnclosedBuilding(-5.5f, 6.5f, 5.5f, 14.5f, 0, 6.5f, true,
                        (2, 0, 3.4f), (1, 10.5f, 3.4f));
                    Add(-11, -4.5f, -1, 4, 6.5f);
                    Add(-4.5f, 4.5f, 4.5f, 6.5f, 6.5f);
                    Add(12, 18.5f, 9.5f, 14, 6.5f);
                    Add(-4.5f, 4.5f, 4.5f, 14, 13);
                    Add(12, 18.5f, -2.5f, 14, 13);
                    Pad = new Vector3(15.5f, 0, -4.4f);
                    PadLanding = new Vector3(15.5f, 13f, -2.4f);
                    PoiClusters[0] = new Vector3(7, 0, -11.5f);
                    PoiClusters[2] = new Vector3(0, 6.5f, 0);
                    PoiClusters[3] = new Vector3(0, 13, 10);
                    PoiClusters[4] = new Vector3(0, 6.5f, 10.5f);
                    PoiClusters[7] = new Vector3(15.5f, 0, 3);
                    break;

                case SplitCanyon:
                    // Enclosed Cliffside Assay Cabin + Upper Watch-Shack + Canyon Crag Spires.
                    EnclosedBuilding(-4, -15.5f, 5, -5.5f, 0, 6.5f, true,
                        (0, .5f, 3.4f), (3, -10.5f, 3.4f));
                    EnclosedBuilding(11.5f, 2, 18.5f, 13, 6.5f, 13, true,
                        (0, 15, 3.4f), (2, 15, 3.4f));
                    // Corner piers supporting the Watch-Shack at y = 0..6.5.
                    Wall(12, 2.5f, 1, 1, 6.5f);
                    Wall(18, 2.5f, 1, 1, 6.5f);
                    Wall(12, 12.5f, 1, 1, 6.5f);
                    Wall(18, 12.5f, 1, 1, 6.5f);
                    // Tall canyon crag monoliths & courtyard arch pillars clear of stairs/POIs.
                    Wall(-3.5f, 9, 2.6f, 2.6f, 18);
                    Wall(3.5f, 9, 2.6f, 2.6f, 16);
                    Wall(-14.5f, 0, 1.4f, 1.4f, 5.5f);
                    Wall(0, 11.5f, 1.4f, 1.4f, 5.5f);
                    Add(-7, -4, -6, 3, 6.5f);
                    Add(11.5f, 18.5f, 13, 14, 6.5f);
                    Add(11.5f, 18.5f, 13, 14, 13);
                    Pad = new Vector3(15.0f, 0, .1f);
                    PadLanding = new Vector3(15.0f, 13f, 2.2f);
                    PoiClusters[0] = new Vector3(.5f, 0, -10.5f);
                    PoiClusters[2] = new Vector3(15, 6.5f, 7.5f);
                    PoiClusters[3] = new Vector3(15, 13, 7.5f);
                    PoiClusters[4] = new Vector3(.5f, 6.5f, -10.5f);
                    break;

                case CitadelAmphitheater:
                    // Reliquary Library Hall + Upper Scriptorium.
                    EnclosedBuilding(-5.5f, -13, 5.5f, 1, 0, 6.5f, true,
                        (0, 2.2f, 3.2f), (1, -6.5f, 3.4f), (2, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(-5.5f, -13, 5.5f, 1, 6.5f, 13, true,
                        (0, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    Add(-11, -5.5f, -10, 3, 6.5f);
                    Add(12, 18.5f, 1.5f, 14, 6.5f);
                    Add(-5.5f, 5.5f, 1, 14, 13);
                    Add(12, 18.5f, 1.5f, 14, 13);
                    Pad = new Vector3(15.2f, 0, -.4f);
                    PadLanding = new Vector3(15.2f, 13f, 1.6f);
                    PoiClusters[0] = new Vector3(0, 0, -6.5f);
                    PoiClusters[2] = new Vector3(0, 6.5f, -6.5f);
                    PoiClusters[3] = new Vector3(15, 13, 10);
                    PoiClusters[4] = new Vector3(15, 6.5f, 6);
                    PoiClusters[7] = new Vector3(14, 0, 6);
                    break;

                case ForgeFoundry:
                    // 2-Story Smeltery Hall + East Slag Kiln Annex.
                    EnclosedBuilding(-5.5f, -14, 5.5f, 1, 0, 6.5f, true,
                        (0, 2.2f, 3.2f), (1, -6.5f, 3.4f), (2, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(-5.5f, -14, 5.5f, 1, 6.5f, 13, true,
                        (0, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(12, -2, 18.5f, 12, 0, 6.5f, true,
                        (2, 15.25f, 3.4f), (3, 5, 3.4f));
                    Add(-11, -5.5f, -10, 3, 6.5f);
                    Add(12, 18.5f, 12, 14, 6.5f);
                    Add(-18, -7, -13, 5, 13);
                    Add(12, 18.5f, -2, 14, 13);
                    Add(-5.5f, 5.5f, 1, 14, 13);
                    Pad = new Vector3(15.2f, 0, -3.9f);
                    PadLanding = new Vector3(15.2f, 13f, -1.9f);
                    PoiClusters[0] = new Vector3(0, 0, -7);
                    PoiClusters[2] = new Vector3(0, 6.5f, -7);
                    PoiClusters[3] = new Vector3(15, 13, 9);
                    PoiClusters[4] = new Vector3(15, 6.5f, 5);
                    PoiClusters[7] = new Vector3(-15, 13, -7);
                    break;

                case FrozenGauntlet:
                    // Enclosed Frost Mausoleum + Ice Monolith Spires.
                    EnclosedBuilding(-5.5f, -14, 5.5f, 1, 0, 6.5f, true,
                        (0, 2.2f, 3.2f), (1, -6.5f, 3.4f), (2, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(-5.5f, -14, 5.5f, 1, 6.5f, 13, true,
                        (0, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    Wall(-3.5f, 8.5f, 2.2f, 2.2f, 19);
                    Wall(3.5f, 8.5f, 2.2f, 2.2f, 17);
                    Add(-11, -5.5f, -10, 3, 6.5f);
                    Add(12, 18.5f, 1.5f, 14, 6.5f);
                    Add(-18, -7, -13, 5, 13);
                    Add(12, 18.5f, 1.5f, 14, 13);
                    Add(-2, 2, 1, 14, 13);
                    Pad = new Vector3(15.2f, 0, -.4f);
                    PadLanding = new Vector3(15.2f, 13f, 1.6f);
                    PoiClusters[0] = new Vector3(0, 0, -7);
                    PoiClusters[2] = new Vector3(0, 6.5f, -7);
                    PoiClusters[3] = new Vector3(15, 13, 9);
                    PoiClusters[4] = new Vector3(15, 6.5f, 5);
                    PoiClusters[7] = new Vector3(-15, 13, -7);
                    break;

                case CursedOssuary:
                    // 2 Tomb Chapels + Central 2-Story Charnel Reliquary.
                    EnclosedBuilding(-5.5f, -14, 5.5f, 1, 0, 6.5f, true,
                        (0, 2.2f, 3.2f), (1, -6.5f, 3.4f), (2, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(-5.5f, -14, 5.5f, 1, 6.5f, 13, true,
                        (0, 2.2f, 3.2f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(12, -12, 18.5f, -1.6f, 0, 6.5f, false,
                        (3, -6.5f, 3.4f), (0, 15.25f, 3.4f));
                    EnclosedBuilding(-18.5f, 2, -12, 13, 0, 6.5f, true,
                        (1, 7.5f, 3.4f), (2, -15.25f, 3.4f));
                    Add(-11, -5.5f, -10, 3, 6.5f);
                    Add(-18, -7, -13, 5, 13);
                    Add(12, 18.5f, 2.8f, 14, 13);
                    Add(-5.5f, 5.5f, 1, 14, 13);
                    Pad = new Vector3(15.2f, 0, .9f);
                    PadLanding = new Vector3(15.2f, 13f, 2.9f);
                    PoiClusters[0] = new Vector3(0, 0, -7);
                    PoiClusters[2] = new Vector3(0, 6.5f, -7);
                    PoiClusters[3] = new Vector3(15, 13, 9);
                    PoiClusters[4] = new Vector3(-15.5f, 0, 7.5f);
                    PoiClusters[7] = new Vector3(15, 0, -6.5f);
                    break;

                case SkyForgeOmega:
                    // 2-Story Grand Smithy Guildhall crowned by open-sky +13m Master's Sky-Anvil Terrace.
                    EnclosedBuilding(-6, -14, 6, 1, 0, 6.5f, true,
                        (0, 2.4f, 3.4f), (1, -6.5f, 3.4f), (2, 2.4f, 3.4f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(-6, -14, 6, 1, 6.5f, 13, true,
                        (0, 2.4f, 3.4f), (3, -6.5f, 3.4f));
                    Add(-11, -6, -10, 3, 6.5f);
                    Add(12, 18, 2, 14, 6.5f);
                    Add(12, 18.5f, 2, 14, 13);
                    Add(-6, 6, 1, 14, 13);
                    Walls.Add(new Bounds(new Vector3(0, 14.15f, -2), new Vector3(2.6f, 2.3f, 1.6f)));
                    Pad = new Vector3(15.2f, 0, .1f);
                    PadLanding = new Vector3(15.2f, 13f, 2.2f);
                    PoiClusters[0] = new Vector3(0, 0, -7);
                    PoiClusters[2] = new Vector3(0, 6.5f, -7);
                    PoiClusters[3] = new Vector3(-3.5f, 13, -8);
                    PoiClusters[4] = new Vector3(15, 6.5f, 9);
                    PoiClusters[5] = new Vector3(3.5f, 13, -8);
                    break;

                case LivingCanopyOmega:
                    // Colossal Enclosed Hollow World-Tree (0..6.5m trunk + 6.5..13m heart-room + 13m canopy).
                    EnclosedBuilding(-6, -6, 6, 6, 0, 6.5f, true,
                        (0, 2.4f, 3.4f), (1, 2.4f, 3.4f), (2, 2.4f, 3.4f), (3, 2.4f, 3.4f));
                    EnclosedBuilding(-6, -6, 6, 6, 6.5f, 13, true,
                        (0, 2.4f, 3.4f), (3, 2.4f, 3.4f));
                    Add(-11, -6, -2, 4.5f, 6.5f);
                    Add(12, 18, 2, 14, 6.5f);
                    Add(12, 18.5f, 2, 14, 13);
                    Add(-18, -7, -12, 5, 13);
                    Add(-6, 6, 6, 14, 13);
                    Pad = new Vector3(15.2f, 0, .1f);
                    PadLanding = new Vector3(15.2f, 13f, 2.2f);
                    PoiClusters[0] = new Vector3(0, 0, 0);
                    PoiClusters[2] = new Vector3(0, 6.5f, 0);
                    PoiClusters[3] = new Vector3(-14, 13, -6);
                    PoiClusters[4] = new Vector3(15, 6.5f, 9);
                    PoiClusters[5] = new Vector3(0, 13, 10);
                    break;

                case MotherlodeOmega:
                    // Enclosed Crystal Geode Cavern (0..6.5m & 6.5..13m) + terraced quarry.
                    EnclosedBuilding(-6, -14, 6, 1, 0, 6.5f, true,
                        (0, 2.4f, 3.4f), (1, -6.5f, 3.4f), (2, 2.4f, 3.4f), (3, -6.5f, 3.4f));
                    EnclosedBuilding(-6, -14, 6, 1, 6.5f, 13, true,
                        (0, 2.4f, 3.4f), (3, -6.5f, 3.4f));
                    Add(-11, -6, -10, 3, 6.5f);
                    Add(12, 18.5f, 2, 14, 6.5f);
                    Add(12, 18.5f, 2, 14, 13);
                    Add(-18, -7, -12, 5, 13);
                    Add(-6, 6, 1, 14, 13);
                    Pad = new Vector3(15.2f, 0, .1f);
                    PadLanding = new Vector3(15.2f, 13f, 2.2f);
                    PoiClusters[0] = new Vector3(0, 0, -7);
                    PoiClusters[2] = new Vector3(0, 6.5f, -7);
                    PoiClusters[3] = new Vector3(0, 13, -8);
                    PoiClusters[4] = new Vector3(14.5f, 6.5f, 9);
                    PoiClusters[5] = new Vector3(-15, 13, 9);
                    break;
            }
        }

        // Builds 4 perimeter walls with wide enterable doorway gaps + lintels and records roof & footprint.
        void EnclosedBuilding(float x0, float z0, float x1, float z1, float minY, float maxY,
            bool flatRoofDeck, params (int side, float doorCoord, float doorWidth)[] doors)
        {
            const float T = .6f;
            const float DoorHeight = 4.0f;
            var footprint = Rect.MinMaxRect(x0, z0, x1, z1);
            if (!BuildingFootprints.Contains(footprint)) BuildingFootprints.Add(footprint);

            for (int side = 0; side < 4; side++)
            {
                bool ns = side == 0 || side == 2;
                float fixedCoord = side switch { 0 => z1 - T * .5f, 1 => x1 - T * .5f, 2 => z0 + T * .5f, _ => x0 + T * .5f };
                float start = ns ? x0 : z0 + T;
                float end = ns ? x1 : z1 - T;

                float doorCoord = 0, doorWidth = 0;
                bool hasDoor = false;
                foreach (var d in doors)
                {
                    if (d.side != side) continue;
                    doorCoord = d.doorCoord;
                    doorWidth = d.doorWidth;
                    hasDoor = true;
                    break;
                }

                void Span(float a, float b, float lo, float hi)
                {
                    if (b <= a || hi <= lo) return;
                    if (ns) Wall((a + b) * .5f, fixedCoord, b - a, T, hi, lo);
                    else Wall(fixedCoord, (a + b) * .5f, T, b - a, hi, lo);
                }

                if (!hasDoor)
                {
                    Span(start, end, minY, maxY);
                }
                else
                {
                    float d0 = Mathf.Max(start, doorCoord - doorWidth * .5f);
                    float d1 = Mathf.Min(end, doorCoord + doorWidth * .5f);
                    Span(start, d0, minY, maxY);
                    Span(d1, end, minY, maxY);
                    Span(d0, d1, Mathf.Min(maxY, minY + DoorHeight), maxY);
                }
            }

            if (minY > 0) Add(x0, x1, z0, z1, minY);
            if (flatRoofDeck)
            {
                Add(x0, x1, z0, z1, maxY);
                Roof((x0 + x1) * .5f, maxY - .25f, (z0 + z1) * .5f, x1 - x0, .5f, z1 - z0);
            }
            else
            {
                Roof((x0 + x1) * .5f, maxY + .75f, (z0 + z1) * .5f, x1 - x0 + .7f, 1.5f, z1 - z0 + .7f);
            }
        }

        void Roof(float x, float y, float z, float width, float height, float depth) =>
            Roofs.Add(new Bounds(new Vector3(x, y, z), new Vector3(width, height, depth)));

        void Wall(float x, float z, float width, float depth, float maxY, float minY = 0) =>
            Walls.Add(new Bounds(new Vector3(x, (minY + maxY) * .5f, z), new Vector3(width, maxY - minY, depth)));

        void AddPiece(float x0, float x1, float z0, float z1, float y)
        {
            if (x1 - x0 > 1e-3f && z1 - z0 > 1e-3f) Decks.Add(new Deck(x0, x1, z0, z1, y));
        }

        void Add(float x0, float x1, float z0, float z1, float y)
        {
            if (x1 > x0 && z1 > z0)
            {
                Cut(x0, x1, z0, z1, y);
                AddPiece(x0, x1, z0, z1, y);
            }
        }

        // Carve holes before building either colliders or navigation, so no
        // shortest path can cut through a wall or across a stairwell.
        void Cut(float left, float right, float south, float north, float y)
        {
            for (int i = Decks.Count - 1; i >= 0; i--)
            {
                var d = Decks[i];
                if (d.Ramp || !Mathf.Approximately(d.Floor, y) || d.Right <= left || d.Left >= right || d.South >= north || d.North <= south) continue;
                Decks.RemoveAt(i);
                AddPiece(d.Left, left, d.South, d.North, y);
                AddPiece(right, d.Right, d.South, d.North, y);
                float l = Mathf.Max(d.Left, left), r = Mathf.Min(d.Right, right);
                AddPiece(l, r, d.South, south, y);
                AddPiece(l, r, north, d.North, y);
            }
        }

        void Connect()
        {
            for (int i = 0; i < Decks.Count; i++)
            for (int j = i + 1; j < Decks.Count; j++)
            {
                var a = Decks[i];
                var b = Decks[j];
                float l = Mathf.Max(a.Left, b.Left), r = Mathf.Min(a.Right, b.Right);
                float s = Mathf.Max(a.South, b.South), n = Mathf.Min(a.North, b.North);
                if (l > r || s > n || (l == r && s == n)) continue;
                if ((a.Ramp || b.Ramp) && s != n) continue;
                var point = new Vector3((l + r) / 2, 0, (s + n) / 2);
                if (Mathf.Abs(a.Project(point).y - b.Project(point).y) > .01f) continue;
                if (s == 20 && n == 20) point.x = 10; // side dungeon doorway
                Links.Add((i, j, a.Project(point)));
            }
        }
    }
}
