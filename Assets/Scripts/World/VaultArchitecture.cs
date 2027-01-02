using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using static Ashenfall.World.Finish;
using static Ashenfall.Core.VaultRoomTemplate;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    internal sealed partial class Architecture
    {
        static Finish Accent(RoomData room) => room.Tier switch
        {
            VaultRoomTier.Entry => Cyan, VaultRoomTier.Boss => Flame,
            VaultRoomTier.Omega => Yellow, VaultRoomTier.Challenge => Crimson, _ => Rune
        };

        static void Block(Stonework s, Vector3 center, Vector3 size, Finish finish, Vector3? visualSize = null)
        {
            s.Solid(center, size);
            s.Box(center, visualSize ?? size, finish);
        }

        void VaultHorizon()
        {
            var bounds = new Bounds(map.Rooms[0].Center, map.Rooms[0].Size);
            for (int i = 1; i < map.Rooms.Count; i++)
                bounds.Encapsulate(new Bounds(map.Rooms[i].Center, map.Rooms[i].Size));
            var center = new Vector3(bounds.center.x, 0, bounds.center.z);
            var s = Batch("Vault Horizon", zero);

            bool forge = map.Theme == VaultTheme.CinderforgeFoundry;
            bool frost = map.Theme == VaultTheme.FrostspireCaverns;
            bool verdant = map.Theme == VaultTheme.VerdantOvergrowth;
            bool astral = map.Theme == VaultTheme.AstralCitadel;

            // Sunken abyss / water / magma basin at y = -18m surrounding the valley causeways.
            s.Box(center + down * 18, new Vector3(620, 1, 620), forge ? Coal : astral ? Abyss : Pool);
            if (forge)
            {
                for (int r = -3; r <= 3; r++)
                    s.Box(center + new Vector3(r * 45, -17.3f, 0), new Vector3(6, .4f, 520), Flame);
            }

            // Distant mountain crags and ruined aqueduct silhouettes around radius 215-255m.
            int crags = 36;
            for (int i = 0; i < crags; i++)
            {
                float angle = i * (360f / crags);
                var q = Quaternion.Euler(0, angle, 0);
                float dist = 232f + Mathf.Lerp(-14f, 22f, rng.NextFloat());
                var pos = center + q * forward * dist + down * (18f + i * .012f);
                float h = Mathf.Lerp(48f, 92f, rng.NextFloat());
                float baseR = Mathf.Lerp(16f, 26f, rng.NextFloat());
                var cragFinish = frost ? Basalt : verdant ? Wall : Basalt;
                s.Pillar(pos, baseR, baseR * .28f, h, cragFinish, 6);
                s.Pillar(pos + up * h, baseR * .28f, .1f, Mathf.Lerp(10f, 22f, rng.NextFloat()),
                    frost ? Snow : forge ? Flame : verdant ? Banner : astral ? Violet : Stone, 6);
            }

            // Ruined aqueduct silhouettes framing the mid-horizon (radius ~ 210m).
            for (int k = 0; k < 8; k++)
            {
                float yaw = k * 45f + 18f;
                var q = Quaternion.Euler(0, yaw, 0);
                var arcCenter = center + q * forward * 210f;
                int spans = k % 2 == 0 ? 5 : 4;
                for (int j = 0; j < spans; j++)
                {
                    var pier = arcCenter + q * right * ((j - spans * .5f + .5f) * 14f) + down * (18.7f + k * .013f);
                    float pierH = 38f + (j % 2 == 0 ? 6f : 0f);
                    s.Box(pier + up * (pierH * .5f), new Vector3(3.4f, pierH, 4.2f), Wall, yaw);
                    if (j < spans - 1 && (j != 2 || k % 3 != 0))
                    {
                        var lintel = pier + q * right * 7f + up * (pierH - 2.12f);
                        s.Box(lintel, new Vector3(14f, 4f, 3.6f), Stone, yaw);
                    }
                }
            }
            s.FinishMesh();
        }

        void VaultRoom(int index)
        {
            var room = map.Rooms[index];
            var s = Batch($"{room.Tier} • {room.Template}", room.Center);
            var trim = Accent(room);
            bool canopy = room.Template == LivingCanopyOmega;

            void Deck(float x, float y, float z, float width, float depth, Finish surface)
            {
                var p = new Vector3(x, y, z);
                s.Solid(p + down * .3f, new Vector3(width, .6f, depth));
                s.Box(p + down * .42f, new Vector3(width - .006f, .36f, depth - .006f), canopy ? Wood : Basalt);
                s.Box(p + down * .22f, new Vector3(width - .004f, .04f, depth - .004f), Bronze);
                int nx = Mathf.Max(1, Mathf.CeilToInt(width / 3));
                int nz = Mathf.Max(1, Mathf.CeilToInt(depth / 3));
                for (int a = 0; a < nx; a++)
                for (int b = 0; b < nz; b++)
                {
                    var tile = p + new Vector3(width * ((a + .5f) / nx - .5f), -.099f, depth * ((b + .5f) / nz - .5f));
                    s.Box(tile, new Vector3(width / nx - .022f, .198f, depth / nz - .022f),
                        !canopy && rng.Chance(.25f) ? Stone : surface);
                }
            }

            var chamber = map.DungeonDoors.Find(d => d.RoomIndex == index);
            var plan = new VaultRoomCatalog(room, chamber);
            Finish CryptSurface() => room.Template == SunkenCistern ? Pool :
                room.Template == ForgeFoundry ? Coal : Wall;

            // Emit continuous physical floors beneath ground-supported stairs without altering plan.Decks cuts.
            Deck(-9f, -6f, -10f, 4f, 12f, CryptSurface());
            Deck(9f, 0f, 8.5f, 4f, 11f, Paver);

            foreach (var deck in plan.Decks)
            {
                var p = deck.Center;
                float depth = deck.North - deck.South;
                if (deck.Ramp)
                {
                    Stair(s, new Vector3(p.x, deck.Floor, deck.South), deck.Rise, depth, trim);
                    if (deck.Floor < 1f)
                    {
                        for (int slice = 0; slice < 6; slice++)
                        {
                            float z0 = deck.South + depth * slice / 6f;
                            float z1 = deck.South + depth * (slice + 1) / 6f;
                            float topY = deck.Floor + deck.Rise * ((z0 - deck.South) / depth) - .36f;
                            if (topY <= deck.Floor + .18f) continue;
                            float h = topY - deck.Floor;
                            Block(s, new Vector3(p.x, deck.Floor + h * .5f, (z0 + z1) * .5f),
                                new Vector3(3.92f, h, z1 - z0), Basalt, visualSize: new Vector3(3.78f, h, z1 - z0 - .006f));
                        }
                    }
                }
                else
                {
                    var surface = deck.Floor switch
                    {
                        -6 => CryptSurface(),
                        0 => Paver,
                        13 => canopy ? Oak : Wood,
                        _ => Wall
                    };
                    Deck(p.x, p.y, p.z, deck.Right - deck.Left, depth, surface);
                }
            }

            void SkyLandingGateposts(Vector3 pad, Vector3 landing)
            {
                var dir = new Vector3(landing.x - pad.x, 0, landing.z - pad.z);
                if (dir.sqrMagnitude < .001f) dir = forward;
                dir.Normalize();
                var side = Cross(up, dir).normalized;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var basePos = landing + side * (1.25f * sign);
                    s.Box(basePos + up * .16f, new Vector3(.44f, .32f, .44f), Basalt);
                    s.Box(basePos + up * .92f, new Vector3(.3f, 1.2f, .3f), Basalt);
                    s.Box(basePos + up * 1.59f, new Vector3(.42f, .14f, .42f), Gold);
                    s.Pillar(basePos + up * 1.66f, .17f, .02f, .24f, Cyan, 6);
                    s.Solid(basePos + up * .95f, new Vector3(.34f, 1.9f, .34f));
                    s.Halo(basePos + up * 1.8f, 1.8f, new Color(.1f, .75f, 1f));
                }
            }

            SkyLandingGateposts(plan.Pad, plan.PadLanding);
            if (room.Tier == VaultRoomTier.Boss)
                SkyLandingGateposts(plan.SecondPad, plan.SecondPadLanding);

            var slabs = new List<VaultRoomCatalog.Deck>(plan.Decks.Count + 2);
            foreach (var d in plan.Decks)
                if (!d.Ramp) slabs.Add(d);
            slabs.Add(new VaultRoomCatalog.Deck(-11, -7, -16, -4, -6));
            slabs.Add(new VaultRoomCatalog.Deck(7, 11, 3, 14, 0));

            foreach (var wall in plan.Walls)
            {
                s.Solid(wall.center, wall.size);
                // Upper story sculpted sky-forge anvil uses collider only.
                if (room.Template == SkyForgeOmega && wall.min.y > 13f) continue;

                float visMaxY = wall.max.y;
                foreach (var slab in slabs)
                {
                    if (Mathf.Abs(slab.Floor - wall.max.y) < .02f &&
                        wall.max.x > slab.Left - .12f && wall.min.x < slab.Right + .12f &&
                        wall.max.z > slab.South - .12f && wall.min.z < slab.North + .12f)
                    {
                        visMaxY = wall.max.y - .602f;
                        break;
                    }
                }

                if (visMaxY > wall.min.y + .15f)
                {
                    var visualBounds = new Bounds(
                        new Vector3(wall.center.x, (wall.min.y + visMaxY) * .5f, wall.center.z),
                        new Vector3(wall.size.x, visMaxY - wall.min.y, wall.size.z));
                    FacadeVisual(s, room, visualBounds);
                }
            }

            foreach (var roof in plan.Roofs)
                BuildRoof(s, room, roof, trim);

            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0, k * 90, 0);
                var link = map.Connections.Find(c => (c.From == index && Dot(c.Start - room.Center, q * forward) > 19) ||
                    (c.To == index && Dot(c.End - room.Center, q * forward) > 19));
                bool open = (room.CompassExits & (CompassDirection)(1 << k)) != 0;
                var destination = open ? map.Rooms[link.From == index ? link.To : link.From] : null;
                var door = k == 0 ? chamber : null;
                Boundary(s, k, room, destination, door);
            }

            Landmark(s, room);
            s.FinishMesh();
        }

        static void BuildRoof(Stonework s, RoomData room, Bounds roof, Finish trim)
        {
            bool peaked = roof.size.y > .9f;
            if (!peaked && room.Tier != VaultRoomTier.Entry) return;
            s.Solid(roof.center, roof.size);
            var t = room.Template;
            if (peaked)
            {
                // Pitched gable roof with ridge beam and timber eaves.
                float spanX = roof.size.x;
                float spanZ = roof.size.z;
                float baseY = roof.min.y;
                var finish = t == CursedOssuary ? Basalt : t == CentralSpire ? Cloth : Wood;
                s.Box(new Vector3(roof.center.x, baseY + .2f, roof.center.z),
                    new Vector3(spanX + .3f, .38f, spanZ + .3f), Oak);
                int steps = 4;
                for (int i = 0; i < steps; i++)
                {
                    float frac = (i + .5f) / steps;
                    float w = spanX * (1f - frac * .72f);
                    float y = baseY + .55f + i * .45f;
                    s.Box(new Vector3(roof.center.x, y, roof.center.z), new Vector3(w, .45f, spanZ * (1f - frac * .15f)),
                        i % 2 == 0 ? finish : Stone);
                }
                s.Box(new Vector3(roof.center.x, baseY + 2.3f, roof.center.z),
                    new Vector3(.35f, .35f, spanZ + .2f), Bronze);
                return;
            }

            var capFinish = t switch
            {
                LivingCanopyOmega => Oak,
                MotherlodeOmega or FrozenGauntlet => Cyan,
                ForgeFoundry or SkyForgeOmega => Iron,
                CursedOssuary => Basalt,
                _ => Stone
            };
            s.Box(roof.center, roof.size, capFinish);
            s.Box(new Vector3(roof.center.x, roof.max.y - .05f, roof.center.z),
                new Vector3(roof.size.x + .3f, .14f, roof.size.z + .3f), trim);
            if (room.Tier == VaultRoomTier.Entry)
            {
                // Sloped pavilion crown above Portal Pavilion.
                s.Box(roof.center + up * .55f, new Vector3(roof.size.x * .72f, .6f, roof.size.z * .72f), Cloth);
                s.Box(roof.center + up * 1.0f, new Vector3(roof.size.x * .35f, .45f, roof.size.z * .35f), Gold);
            }
        }

        static void Stair(Stonework s, Vector3 start, float rise, float run, Finish trim)
        {
            float pitch = -Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float length = Mathf.Sqrt(run * run + rise * rise);
            var q = Quaternion.Euler(pitch, 0, 0);
            var middle = start + q * forward * (length / 2);
            s.Solid(middle + q * down * .22f, new Vector3(4, .44f, length), pitch);
            s.Box(middle + q * down * .4f, new Vector3(3.88f, .4f, length), Basalt, pitch: pitch);
            for (int i = 0; i < 26; ++i)
            {
                var p = start + q * forward * (length * (i + .5f) / 26);
                s.Box(p + down * .19f, new Vector3(3.92f, .38f, run / 26 - .018f), i % 2 == 0 ? Stone : Ash);
                s.Box(p + back * (run / 52 - .035f) + up * .008f, new Vector3(3.84f, .025f, .046f), Bronze);
            }
            for (int a = -1; a <= 1; a += 2)
                s.Box(middle + right * 1.90f * a + q * up * .08f, new Vector3(.11f, .14f, length - .24f), trim, pitch: pitch);
        }

        void Boundary(Stonework s, int side, RoomData room, RoomData destination, DungeonDoorData door)
        {
            int yaw = side * 90;
            var q = Quaternion.Euler(0, yaw, 0);
            void WallSpan(float leftEdge, float rightEdge, float low, float high, Finish finish = Wall, float? visualHigh = null, float? visualLeft = null, float? visualRight = null)
            {
                if (high <= low || rightEdge <= leftEdge) return;
                var size = new Vector3(rightEdge - leftEdge, high - low, 1);
                var center = q * new Vector3((leftEdge + rightEdge) / 2, (low + high) / 2, 20.5f);
                s.Solid(center, side % 2 == 0 ? size : new Vector3(1, size.y, size.x));
                float vHigh = Mathf.Min(high, visualHigh ?? high);
                float vLeft = visualLeft ?? leftEdge;
                float vRight = visualRight ?? rightEdge;
                if (vHigh > low + .05f && vRight > vLeft)
                {
                    var vSize = new Vector3(vRight - vLeft, vHigh - low, 1);
                    var vCenter = q * new Vector3((vLeft + vRight) / 2, (low + vHigh) / 2, 20.5f);
                    s.Box(vCenter, side % 2 == 0 ? vSize : new Vector3(1, vSize.y, vSize.x), finish);
                }
            }

            void InvisibleBound(float leftEdge, float rightEdge, float low, float high)
            {
                if (high <= low || rightEdge <= leftEdge) return;
                var size = new Vector3(rightEdge - leftEdge, high - low, 1);
                var center = q * new Vector3((leftEdge + rightEdge) / 2, (low + high) / 2, 20.5f);
                s.Solid(center, side % 2 == 0 ? size : new Vector3(1, size.y, size.x));
            }

            // Enclose the -6m subterranean crypt perimeter (y = -6..0).
            float cryptVisualHigh = destination != null ? -.82f : -.02f;
            if (door != null && door.Position.y < 0)
            {
                float y = door.Position.y;
                WallSpan(-20, 8, -6, 0, Basalt, cryptVisualHigh);
                WallSpan(12, 20, -6, 0, Basalt, cryptVisualHigh);
                WallSpan(8, 12, -6, y, Basalt, cryptVisualHigh);
                WallSpan(8, 12, y + 4, 0, Basalt, cryptVisualHigh);
            }
            else
            {
                WallSpan(-20, 20, -6, 0, Basalt, cryptVisualHigh);
            }

            if (door != null)
            {
                var p = door.ChamberCenter - room.Center;
                Block(s, p + up * 4.5f + forward * 1.01f, new Vector3(14, 1, 11.98f), Basalt);
                Block(s, p + up * 2 + forward * 6.51f, new Vector3(14, 4, .98f), Wall);
                for (int sign = -1; sign <= 1; sign += 2)
                    Block(s, p + up * 2 + sign * right * 6.5f + forward * .51f, new Vector3(1, 4, 10.98f), Wall);
                s.Ring(p + up * .04f, 3, .1f, .04f, Crimson, 16, true);
                LightPool(s, p + up * 3, Color.red, 10);
                if (door.Position.y > 0)
                {
                    // Flying stone arch support connecting the elevated y=13 chamber to the NE corner pier.
                    s.Box(new Vector3(16.5f, 6.17f, 22), new Vector3(1.6f, 12.34f, 1.6f), Basalt);
                    s.Box(new Vector3(13.5f, 11.94f, 22), new Vector3(6, .9f, 2.4f), Stone);
                }
            }

            if (destination != null)
            {
                // Connected sector edge: open 24m causeway [-12, 12] to the sky above y=0!
                // Flanking corner ruin piers on [-20, -12] and [12, 20], height ~8.5m, with invisible collider to y=22m.
                foreach (float sign in new[] { -1f, 1f })
                {
                    float a = sign < 0 ? -20 : 12;
                    float b = sign < 0 ? -12 : 20;
                    WallSpan(a, b, 0, 8.2f, Wall);
                    WallSpan(a + 1, b - 1, 8.2f, 9.5f, Stone);
                    if (door != null && door.Position.y > 0 && sign > 0)
                    {
                        InvisibleBound(a, b, 8.2f, 13);
                        InvisibleBound(a, b, 17, 22);
                    }
                    else
                    {
                        InvisibleBound(a, b, 8.2f, 22);
                    }

                    // Flanking causeway lantern plinth & compass plaque pillar at x = +-12.4m (no overhead lintel!).
                    var pier = q * new Vector3(sign * 12.4f, 0, 19.6f);
                    s.Box(pier + up * 2.21f, new Vector3(1.1f, 4.38f, 1.1f), Basalt, yaw);
                    s.Box(pier + up * 4.55f, new Vector3(1.35f, .3f, 1.35f), Gold, yaw);
                    s.Box(pier + up * 5.05f, new Vector3(.55f, .65f, .55f), Accent(room), yaw);
                }
                if (door != null && door.Position.y > 0)
                {
                    InvisibleBound(-12, 8, 13, 22);
                    InvisibleBound(8, 12, 17, 22);
                }

                // Compass plaque inlaid onto the east/right side pier face so N/E/S/W remains legible.
                var plaque = q * new Vector3(12.4f, 3.0f, 18.9f);
                var arch = destination.Tier == VaultRoomTier.Common ? room : destination;
                s.Box(plaque, new Vector3(1.4f, 1.4f, .25f), Gold, yaw, 45);
                s.Box(plaque, new Vector3(1.2f, 1.2f, .3f), Abyss, yaw, 45);
                void Stroke(float x, float y, float length, float angle = 0, float relief = 0)
                    => s.Box(plaque + q * new Vector3(x * .65f, y * .65f, -.22f - relief),
                        new Vector3(.08f, length * .65f, .1f), Accent(arch), yaw, angle);
                if (side == 0) { Stroke(-.33f, 0, 1); Stroke(.33f, 0, 1); Stroke(0, 0, 1.17f, 34, .025f); }
                else if (side == 3) { Stroke(-.41f, 0, .94f, 14); Stroke(.41f, 0, .94f, -14); Stroke(-.15f, -.17f, .67f, -28, .025f); Stroke(.15f, -.17f, .67f, 28, .05f); }
                else { Stroke(0, .46f, .68f, 90); Stroke(0, 0, .68f, 90); Stroke(0, -.46f, .68f, 90); Stroke(-.31f, .23f, .44f, relief: .025f); Stroke(side == 1 ? -.31f : .31f, -.23f, .44f, relief: .025f); }
                return;
            }

            // Unconnected outer valley edge: sculpted 8m-11.5m crenelated ramparts & corner watch-turrets
            // backed by invisible BoxCollider up to y=22m so flying dashes cannot exit the valley.
            WallSpan(-20, 20, 0, 8.0f, Wall);
            for (int m = -4; m <= 4; m++)
            {
                if (m % 2 == 0)
                    WallSpan(m * 4 - 1.5f, m * 4 + 1.5f, 8.0f, 9.8f, Stone,
                        visualLeft: m == -4 ? -15.294f : null, visualRight: m == 4 ? 15.294f : null);
            }
            foreach (float sign in new[] { -1f, 1f })
            {
                float tx = sign * 17.5f;
                WallSpan(tx - 2.2f, tx + 2.2f, 8.0f, 11.4f, Basalt);
                s.Box(q * new Vector3(tx, 11.8f, 20.26f), new Vector3(4.8f, .6f, .69f), Accent(room), yaw);
            }

            if (door != null)
            {
                float y = door.Position.y;
                InvisibleBound(-20, 8, 8.0f, 22);
                InvisibleBound(12, 20, 8.0f, 22);
                InvisibleBound(8, 12, 8.0f, y);
                InvisibleBound(8, 12, y + 4, 22);
            }
            else
            {
                InvisibleBound(-20, 20, 8.0f, 22);
            }

            var medallion = q * new Vector3(0, 3.6f, 19.45f);
            var hue = room.Tier == VaultRoomTier.Boss ? Flame : Accent(room);
            s.Box(medallion, new Vector3(3.6f, 3.6f, .5f), Bronze, yaw, 45);
            s.Box(medallion, new Vector3(3.2f, 3.2f, .6f), Basalt, yaw, 45);
            s.Box(medallion, new Vector3(1.3f, 1.3f, .85f), Gold, yaw, 45);
            s.Box(medallion, new Vector3(1.0f, 1.0f, .95f), hue, yaw, 45);
            if (room.Tier == VaultRoomTier.Boss || room.Tier == VaultRoomTier.Challenge)
            {
                for (int j = -1; j <= 1; j += 2)
                {
                    var p = q * new Vector3(j * 3, 0, 17.5f);
                    s.Halo(p + up * 2.9f, 4.2f, new Color(.68f, .17f, .02f));
                    s.Pillar(p + up * .015f, .62f, .4f, 1.485f, Iron);
                    s.Pillar(p + up * 1.5f, .34f, .88f, .55f, Gold);
                    s.Pillar(p + up * 2, .7f, .01f, 2.5f, hue);
                }
            }
        }

        void OpenCauseway(RoomConnection link)
        {
            var s = Batch("Vault causeway", (link.Start + link.End) * .5f,
                Quaternion.LookRotation(link.End - link.Start).eulerAngles.y);
            // 24m-wide, 16m-long open-air stone bridge/street at y = 0, no roof.
            // Central 2.2m milestone monument at right * .4f preserves wide 10m+ open lanes on both sides.
            s.Solid(down * .4f, new Vector3(24, .8f, 16));
            s.Box(down * .4f, new Vector3(24, .8f, 15.96f), Stone);
            var pier = right * .4f;
            Block(s, pier + up * 2.1f, new Vector3(2.2f, 4.2f, 2.2f), Wall, new Vector3(2.2f, 4.174f, 2.2f));
            s.Pillar(pier + up * 4.2f, 1.0f, .1f, 1.4f, Gold, 4);
            for (int i = 0; i < 4; i++)
                s.Box(pier + up * (.3f + i * 1.2f), new Vector3(2.26f, .12f, 2.26f), i % 3 == 0 ? Gold : Rune);
            // Split the transverse pavers at the runner.
            for (int row = -2; row <= 2; row++)
            for (int sign = -1; sign <= 1; sign += 2)
                s.Box(new Vector3(sign * 6.16f, .018f, row * 3.2f), new Vector3(10.08f, .03f, .24f), Paver);
            s.Box(new Vector3(0, .02f, 0), new Vector3(2.2f, .034f, 15.96f), Ash);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var curb = right * (12.2f * sign);
                s.Solid(curb + up * 1.1f, new Vector3(.6f, 2.2f, 16));
                s.Box(curb + up * .58f, new Vector3(.55f, 1.15f, 14.4f), Basalt);
                s.Box(curb + up * 1.18f, new Vector3(.68f, .12f, 14.42f), Bronze);
                for (int j = -2; j <= 2; j++)
                {
                    var post = curb + forward * (j * 3.5f);
                    s.Box(post + up * .708f, new Vector3(.85f, 1.384f, .85f), Stone);
                    if (j is -2 or 2)
                    {
                        s.Pillar(post + up * 1.4f, .28f, .18f, 1.4f, Iron);
                        s.Box(post + up * 2.95f, new Vector3(.45f, .55f, .45f), Rune);
                        LightPool(s, post + up * 3.0f, new Color(1, .76f, .38f), 11);
                    }
                }
            }
            s.FinishMesh();
        }

        static void Landmark(Stonework s, RoomData room)
        {
            var feature = room.Template;
            var hue = feature switch
            {
                ForgeFoundry => Flame, FrozenGauntlet => Cyan, CursedOssuary => Violet,
                SkyForgeOmega => Yellow, LivingCanopyOmega => Green, MotherlodeOmega => Blue,
                CentralSpire => Heart, SplitCanyon => Orange, SunkenCistern => Cyan, _ => Accent(room)
            };
            var tint = hue switch
            {
                Flame or Orange => new Color(1, .24f, .04f), Green => new Color(.16f, 1, .38f),
                Blue or Cyan => new Color(.1f, .63f, 1), Violet => new Color(.75f, .1f, 1), _ => new Color(1, .69f, .22f)
            };
            // Warm crypt torch pools at y = -3.2m inside the roofed -6m subterranean crypt.
            LightPool(s, new Vector3(-11, -3.2f, 8), new Color(1, .68f, .28f), 15);
            LightPool(s, new Vector3(10, -3.2f, -10), new Color(1, .68f, .28f), 15);
            LightPool(s, new Vector3(0, -3.2f, 0), tint, 14);
            // Courtyard & upper interior pools.
            LightPool(s, new Vector3(0, 3.2f, -7), tint, 15);
            LightPool(s, new Vector3(0, 9.8f, -7), tint, 15);
            LightPool(s, new Vector3(-8, 4, 0), new Color(1, .75f, .4f), 16);

            float radius = room.Tier == VaultRoomTier.Boss ? 3.7f : 3;
            s.Ring(up * .03f, radius, .22f, .04f, Gold, 24, true);
            s.Ring(up * .025f, radius - .25f, .08f, .06f, hue, 24, true);
            if (room.Tier == VaultRoomTier.Boss)
            {
                for (int k = 0; k < 12; k++)
                {
                    var q = Quaternion.Euler(0, k * 30, 0);
                    var p = q * forward * 3.5f;
                    s.Box(p + up * .08f, new Vector3(.41f, .045f, .41f), Heart, k * 30 + 45);
                    s.Box(q * forward * 5.9f + up * .055f, new Vector3(.09f, .035f, 3.8f), Gold, k * 30);
                }
                foreach (var turret in new[] { new Vector3(-17, 6.5f, -16), new Vector3(17, 6.5f, -16), new Vector3(17, 6.5f, 15) })
                {
                    s.Pillar(turret, 1.5f, 1.1f, 9f, Basalt);
                    s.Pillar(turret + up * 9f, 1.6f, .05f, 3.2f, Flame);
                }
                return;
            }

            if (room.Tier == VaultRoomTier.Entry)
            {
                s.Pillar(new Vector3(0, 5.72f, -10), 1.4f, .08f, 5.5f, Cyan);
                return;
            }

            switch (feature)
            {
                case SunkenCistern:
                    s.Pillar(new Vector3(1.5f, 13f, -13.5f), 1.4f, 1.0f, 5.5f, Stone);
                    s.Pillar(new Vector3(1.5f, 18.5f, -13.5f), 1.2f, .05f, 3.2f, Cyan);
                    break;
                case CentralSpire:
                    s.Box(new Vector3(0, 16, 0), new Vector3(3.4f, 6, 3.4f), Stone);
                    s.Box(new Vector3(0, 16.5f, 0), new Vector3(1.4f, 2.2f, 3.6f), Heart);
                    s.Pillar(new Vector3(0, 19, 0), 2.3f, .05f, 4.2f, Gold);
                    break;
                case SplitCanyon:
                    foreach (int sign in new[] { -1, 1 })
                    {
                        s.Box(new Vector3(5 * sign, -5.98f, 0), new Vector3(2, .035f, 39), Coal);
                        s.Pillar(new Vector3(sign * 3.5f, 15.5f, 9), 1.5f, .08f, 4.5f, Ash);
                    }
                    break;
                case CitadelAmphitheater:
                    s.Pillar(new Vector3(0, 13, -6.5f), 3.6f, 2.8f, 3.4f, Stone);
                    s.Pillar(new Vector3(0, 16.4f, -6.5f), 3.1f, .1f, 3.2f, Gold);
                    break;
                case ForgeFoundry:
                    // Twin 22m-tall brick furnace chimneys visible across the valley.
                    foreach (var pos in new[] { new Vector3(-3.5f, 13, -11.5f), new Vector3(3.5f, 13, -11.5f) })
                    {
                        float h = 22f - pos.y;
                        s.Pillar(pos, 1.5f, 1.05f, h, Crimson, 8);
                        s.Pillar(pos + up * h, 1.2f, 1.35f, .8f, Iron, 8);
                        s.Halo(pos + up * (h + 1.1f), 2.4f, new Color(1, .35f, .05f));
                    }
                    break;
                case FrozenGauntlet:
                    s.Pillar(new Vector3(-3.5f, 18.5f, 8.5f), 1.5f, .05f, 4.2f, Cyan, 5);
                    s.Pillar(new Vector3(3.5f, 16.5f, 8.5f), 1.5f, .05f, 4.2f, White, 5);
                    s.Pillar(new Vector3(0, 13, -8), 2.1f, .1f, 6.5f, Cyan, 6);
                    break;
                case CursedOssuary:
                    s.Pillar(new Vector3(0, 13, -8), 2.0f, 1.0f, 4.5f, Basalt);
                    s.Pillar(new Vector3(0, 17.5f, -8), 1.3f, .05f, 3.5f, Violet);
                    break;
                case SkyForgeOmega:
                    var anvil = new Vector3(0, 13, -2);
                    s.Ring(anvil + up * .04f, 1.85f, .12f, .06f, hue, 16, true);
                    s.Pillar(anvil + up * .012f, 1.5f, .67f, 1.188f, Iron);
                    s.Pillar(anvil + up * .12f, 1.5f, 1.36f, .17f, Gold);
                    s.Pillar(anvil + up * .94f, .94f, .86f, .12f, Bronze);
                    s.Pillar(anvil + up * 1.2f, .65f, 1.45f, .64f, Flame);
                    s.Halo(anvil + up * 2.35f, 4, new Color(.65f, .25f, .04f));
                    s.Box(anvil + up * 2, new Vector3(3.6f, .55f, 1.7f), Iron);
                    s.Box(anvil + up * 2.3f, new Vector3(3.58f, .07f, 1.68f), Flame);
                    s.Box(anvil + up * 1.81f, new Vector3(3.63f, .08f, 1.74f), Gold);
                    var wheel = anvil + up * 2.45f + forward * 1.2f;
                    s.Ring(wheel, 2.15f, .34f, .34f, Bronze, 24);
                    s.Ring(wheel, 1.99f, .08f, .39f, hue, 24);
                    for (int i = 0; i < 12; i++)
                    {
                        var d = Quaternion.Euler(0, 0, i * 30) * up;
                        s.Box(wheel + d * 2.28f, new Vector3(.39f, .43f, .41f), Gold, tilt: i * 30);
                    }
                    LightPool(s, anvil + up * 3 + back * 2, new Color(1, .5f, .12f), 11);
                    break;
                case LivingCanopyOmega:
                    // Towering 23m leafy World-Tree crown visible across the valley.
                    s.Pillar(new Vector3(0, 13, 0), 3.2f, 1.6f, 5.5f, Oak, 10);
                    for (int k = 0; k < 12; ++k)
                    {
                        var dir = Quaternion.Euler(0, k * 30, 0) * forward;
                        s.Box(dir * 7 + up * 16, new Vector3(.6f, .6f, 6), Oak, k * 30, pitch: -18);
                        s.Pillar(dir * 9.5f + up * (16.4f + (k % 3) * .035f), 3.2f, .45f, 2.4f, k % 2 == 0 ? Green : Cloth);
                    }
                    s.Pillar(new Vector3(0, 18.2f, 0), 7.5f, .6f, 5.0f, Green, 10);
                    break;
                case MotherlodeOmega:
                    s.Pillar(new Vector3(0, 13, -11.5f), 2.1f, .15f, 8.2f, Cyan, 6);
                    s.Pillar(new Vector3(-3.2f, 13, -10f), 1.4f, .1f, 6.2f, Violet, 6);
                    s.Pillar(new Vector3(3.2f, 13, -10f), 1.4f, .1f, 6.8f, Blue, 6);
                    break;
            }
        }

        // Insets sit just outside the matching solid. Keep the collision plane
        // continuous across individual courses, windows and luminous grilles.
        static void FacadeVisual(Stonework s, RoomData room, Bounds bounds)
        {
            var feature = room.Template;
            var skin = feature switch
            {
                FrozenGauntlet => Snow, LivingCanopyOmega => Wood,
                CentralSpire => Stone, SplitCanyon => Ash,
                ForgeFoundry or SkyForgeOmega => Iron,
                CursedOssuary or MotherlodeOmega => Basalt,
                CitadelAmphitheater when room.Tier == VaultRoomTier.Common => Wood,
                _ => Wall
            };
            var light = feature switch
            {
                SunkenCistern or FrozenGauntlet => Cyan, CentralSpire => Heart,
                LivingCanopyOmega => Green, MotherlodeOmega or CursedOssuary => Violet,
                ForgeFoundry => Flame, _ => Accent(room)
            };
            s.Box(bounds.center, bounds.size, skin);
            float h = bounds.size.y;
            for (int side = 0; side < 4; side++)
            {
                int yaw = side * 90;
                var q = Quaternion.Euler(0, yaw, 0);
                float w = side % 2 == 0 ? bounds.size.x : bounds.size.z;
                float depth = side % 2 == 0 ? bounds.size.z : bounds.size.x;
                var face = bounds.center + q * forward * (depth / 2) - up * (h / 2);
                void Panel(float x, float y, float width, float height, float relief, Finish finish, float tilt = 0, float baseDepth = 0) =>
                    s.Box(face + q * (right * x + forward * (baseDepth + relief * .5f + .002f)) + up * y,
                        new Vector3(width, height, relief), finish, yaw, tilt);
                if (w < .9f) continue;
                float band = Mathf.Max(.2f, w - .36f);
                for (float y = .3f; y < h - .42f; y += feature == SplitCanyon ? 1.3f : 3)
                    Panel(0, y, band, .22f, .065f, feature == LivingCanopyOmega ? Oak : Bronze);
                Panel(0, h - .25f, band, .1f, .09f, light);
                if (w < 1.5f) continue;
                // Leave room for the relief on the perpendicular wall at an inside corner.
                w -= .68f;
                int bays = Mathf.Max(1, Mathf.RoundToInt(w / 2));
                float span = w / bays;
                for (int j = 0; j < bays; j++)
                {
                    float x = (j + .5f) * span - w / 2;
                    const float ornament = .095f;
                    switch (feature)
                    {
                        case CentralSpire:
                            Panel(x - span * .29f, h / 2, .14f, h - .18f, .13f, Wood, baseDepth: .011f);
                            if (h >= 3.5f)
                            {
                                Panel(x, h * .55f, 1, 1.65f, .08f, Wood, baseDepth: ornament);
                                Panel(x, h * .55f, .72f, 1.35f, .045f, light, baseDepth: .18f);
                                Panel(x, h * .55f, .1f, 1.4f, .045f, Iron, baseDepth: .23f);
                                Panel(x, h * .55f, .85f, .12f, .045f, Iron, baseDepth: .28f);
                            }
                            break;
                        case CitadelAmphitheater when room.Tier == VaultRoomTier.Common:
                            for (float y = .55f; y < h - .45f; y += .8f)
                            {
                                Panel(x, y - .25f, span - .36f, .1f, .21f, Oak, baseDepth: .095f);
                                for (int book = 0; book < 6; book++)
                                    Panel(x + (book - 2.5f) * (span - .36f) / 6, y + .1f, (span - .36f) / 7, .48f + .05f * (book % 3), .2f,
                                        (book + j) % 3 == 0 ? Cloth : book % 2 == 0 ? Gold : Iron, baseDepth: ornament);
                            }
                            break;
                        case ForgeFoundry:
                        case SkyForgeOmega:
                            Panel(x, h / 2, span * .8f, h - .8f, .10f, Basalt, baseDepth: ornament);
                            Panel(x, h * .4f, .72f, h * .62f, .04f, light, baseDepth: .20f);
                            for (float y = 1; y < h * .73f; y += .7f)
                                Panel(x, y, 1, .23f, .07f, Iron, baseDepth: .245f);
                            break;
                        case CursedOssuary:
                            if (h >= 3f)
                            {
                                Panel(x, h * .48f, 1.27f, 2.2f, .08f, Abyss, baseDepth: ornament);
                                Panel(x, h * .48f, .8f, .8f, .05f, Snow, 45, .18f);
                                Panel(x, h * .48f, .45f, .45f, .04f, Violet, 45, .235f);
                            }
                            break;
                        case FrozenGauntlet:
                        case MotherlodeOmega:
                            Panel(x, h * .52f, .75f, h * .72f, .11f, j % 2 == 0 ? light : Blue, j % 2 == 0 ? 6 : -6, ornament);
                            Panel(x, h * .4f, .26f, h * .4f, .045f, White, -5, .21f);
                            break;
                        case SplitCanyon:
                            Panel(x, h * .45f, .1f, h * .72f, .10f, Basalt, 7, ornament);
                            break;
                        default:
                            Panel(x, h / 2, span * .64f, h - .8f, .08f, feature == LivingCanopyOmega ? Oak : Basalt, baseDepth: ornament);
                            Panel(x, h / 2, .15f, h - .9f, .04f, light, baseDepth: .18f);
                            Panel(x, h * .55f, .75f, .75f, .04f, Gold, 45, .225f);
                            Panel(x, h * .55f, .5f, .5f, .04f, light, 45, .27f);
                            break;
                    }
                }
            }
        }
    }
}
