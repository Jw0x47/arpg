using System.Collections;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Items;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    public sealed partial class WorldRuntime
    {
        static readonly string[] Debris = { "nails", "cloth", "glass" };

        readonly List<(Vector3 center, HarvestDesign.Room room, WorldObject prize)> treasuries = new();
        // Every district block seen while binding props, so kills can resolve a city-state from a point.
        readonly Dictionary<string, (Vector3 center, HarvestDesign.Room room)> districtBlocks = new();

        // Seals belong to the city-state whose block the source sits in. Unknown points fall back to the nearest block.
        int FactionAt(Vector3 point)
        {
            HarvestDesign.Room best = null;
            float nearest = float.MaxValue;
            foreach (var (center, room) in districtBlocks.Values)
            {
                var delta = point - center;
                if (Mathf.Abs(delta.x) <= room.width/2 && Mathf.Abs(delta.z) <= room.depth/2)
                    return Mathf.Max(0,FactionSealCatalog.Index(room.faction));
                float distance = new Vector3(delta.x,0,delta.z).sqrMagnitude;
                if (distance < nearest) { nearest = distance; best = room; }
            }
            int index = best == null ? 0 : FactionSealCatalog.Index(best.faction);
            return index < 0 ? 0 : index;
        }

        bool Defended(Vector3 center, HarvestDesign.Room room)
        {
            foreach (var guard in room.objects)
                if (guard.kind == "enemy" && hooks.LivingGuard?.Invoke(center + guard.Position) == true) return true;
            return false;
        }

        public string TreasuryHint(Vector3 player)
        {
            bool claimed = false;
            foreach (var (center, room, prize) in treasuries)
            {
                var delta = player-center;
                if (Mathf.Abs(delta.x)>room.width/2 || Mathf.Abs(delta.z)>room.depth/2) continue;
                if (!prize.Available) { claimed = true; continue; }
                return Defended(center,room) ? "Defeat this block’s defenders to unseal the treasury."
                    : "Treasury unlocked • Look for the arch with a colored lintel.";
            }
            if (claimed) return "Treasury claimed • Explore the workshops and hidden bays.";
            return "Explore the district and collect supplies.";
        }

        void BindReward(Stonework shape, HarvestDesign.Prop prop, HarvestDesign.Room room, Vector3 size)
        {
            var profile = prop.reward;
            var root = shape.Root;
            bool smash = profile.action == "smash";
            bool gather = profile.action == "gather";
            if (gather)
            {
                for (int i = -1; i <= 1; i++)
                    Block(shape, new Vector3(size.x*i*.3f, size.y*.35f, 0),
                        Scale(size, new Vector3(.24f, i == 0 ? 1 : .7f, .64f)), false);
            }
            else
            {
                Block(shape, up*size.y*.39f, Scale(size,new Vector3(.95f,.78f,.95f)), smash);
                Block(shape, up*size.y*.91f, Scale(size,new Vector3(1,.18f,1)), false);
            }

            if (root.parent && !districtBlocks.ContainsKey(room.id))
                districtBlocks[room.id] = (root.parent.position, room);
            bool claimed = false;
            void Claim()
            {
                if (claimed) return;
                if (profile.role == "guarded" && Defended(root.parent.position, room))
                {
                    hooks.Notify?.Invoke("Sealed • Defeat this block’s defenders");
                    return;
                }
                claimed = true;
                root.gameObject.SetActive(false);
                hooks.SourceOpened?.Invoke(prop.id, profile.role, root.position);
                Spill(root.position, profile, room);
            }
            string verb = smash ? "Smash" : gather ? "Gather" : profile.role == "guarded" ? "Unseal" : "Open";
            var obj = Add(shape, WorldObjectKind.Chest, verb + " " + profile.label, _ => Claim(), Mathf.Clamp(size.y,.4f,1.6f));
            if (profile.role == "guarded") treasuries.Add((root.parent.position,room,obj));
            if (!smash) return;
            // Both melee and the interaction key use the same hit counter.
            var target = root.gameObject.AddComponent<WorldTarget>();
            targets.Add(target);
            target.Initialize(TargetKind.Plunder,bus,_ => Claim());
            target.ToolTier = hooks.ToolTier;
            target.Plunder(2, () => Sparks(root.position));
            obj.Use = _ => target.TakeDamage(new CombatHitInfo { Faction = Faction.Player, Damage = 1 });
        }

        public void DistrictSpoils(Vector3 point, MonsterRank rank)
        {
            if (!Layout.IsHarvest || Paused) return;
            bool boss = rank == MonsterRank.Boss;
            bool elite = rank != MonsterRank.Normal;
            int count = boss ? 6 : elite ? 3 : rng.Range(1,3);
            LooseResource(point,"gold",0,count);
            for (int i=1; i<count; i++)
            {
                if (i==1 && (elite || rng.Chance(.16f))) Drop(hooks.RollEquipment(boss?"guarded":"field"),point);
                else if (boss && i==2) LooseResource(point,"relic",i,count);
                // Keeper trophies replace two material slots: one seal, and a second half the time.
                else if (boss && (i==3 || (i==4 && rng.Chance(.5f)))) LooseResource(point,FactionSealCatalog.Kind(FactionAt(point)),i,count);
                else LooseResource(point,rng.Chance(.5f) ? "materials" : Debris[rng.Range(0,3)],i,count);
            }
        }

        void Spill(Vector3 origin, HarvestDesign.Reward reward, HarvestDesign.Room room)
        {
            int count = (reward.Cost switch { 1 => 3, 2 => 4, 3 => 6, _ => 7 }) + rng.Range(0,3);
            // Guarded treasuries always hold their city's seal. Discovery caches sometimes do. The seal
            // takes the place of a random find, so the total number of drops never changes.
            string seal = FactionSealCatalog.Kind(Mathf.Max(0,FactionSealCatalog.Index(room?.faction)));
            for (int i = 0; i < count; i++)
            {
                string kind = i switch
                {
                    0 => reward.family,
                    1 or 2 => Debris[rng.Range(0,Debris.Length)],
                    3 when reward.role == "guarded" => "gear",
                    3 when rng.Chance(.12f) => "gear",
                    4 when reward.family != "gear" => reward.family,
                    5 when reward.role == "guarded" => seal,
                    5 when reward.role == "discovery" && rng.Chance(.5f) => seal,
                    _ => rng.Range(0,6) switch
                    {
                        0 => "materials", 1 => "crystal", 2 => Debris[rng.Range(0,3)], _ => "gold"
                    }
                };
                if (kind == "gear") Drop(hooks.RollEquipment(reward.role),origin);
                else LooseResource(origin,kind,i,count);
            }
            // Assayer's Lens: a little extra scrap from every container smashed open.
            if (reward.action == "smash") hooks.CollectResource?.Invoke("smashbonus",1);
        }

        // Unlike the cosmetic vault fountain, every token here owns its payout.
        void LooseResource(Vector3 origin,string kind,int index,int count)
        {
            int junk = System.Array.IndexOf(Debris,kind);
            int amount = kind switch { "gold" => rng.Range(3,14), "knowledge" => rng.Range(14,34), "materials" => rng.Range(1,4), _ => 1 };
            bool seal = FactionSealCatalog.TryParseKind(kind, out int sealFaction);
            string label = seal ? FactionSealCatalog.Name(sealFaction) : junk >= 0 ? FieldSalvage.Label(junk) : kind switch
            {
                "materials" => "Arcane dust", "knowledge" => "Study XP", "supplies" => "Essence + potion",
                "relic" => "Relic orb", "crystal" => "Veiled crystal", _ => "Gold"
            };
            Color tint = seal ? FactionSealCatalog.Tint(sealFaction) : kind switch
            {
                "gold" => new Color(1,.74f,.1f), "knowledge" => new Color(.8f,.44f,1),
                "supplies" => new Color(.42f,1,.46f), "relic" => new Color(1,.33f,.55f),
                "nails" => Color.gray, "cloth" => new Color(.75f,.54f,.35f), "glass" => new Color(.63f,.8f,.8f),
                _ => Color.cyan
            };
            var token = new Stonework(Palette,transform,label,origin + up*.55f);
            if (junk >= 0)
                token.Box(zero,junk switch { 0 => new Vector3(.075f,.075f,.32f), 1 => new Vector3(.32f,.09f,.22f),
                    _ => new Vector3(.14f,.24f,.1f) },Finish.White);
            else if (kind == "gold") token.Pillar(down*.04f,.16f,.16f,.08f,Finish.White,8);
            else
            {
                token.Pillar(down*.18f,0,.14f,.18f,Finish.White,5);
                token.Pillar(zero,.14f,0,.18f,Finish.White,5);
            }
            FinishHarvest(token,tint);
            WorldObject obj = null;
            obj = Add(token,WorldObjectKind.Loot,label+" ×"+amount,_ =>
            {
                if (hooks.CollectResource?.Invoke(kind,amount) != true) return;
                obj.Use = null;
                objects.Remove(obj);
                bus.Publish(new PlunderPopEvent { Position = obj.transform.position, Pitch = 1+.38f*index/count });
                WorldPalette.Release(obj.gameObject);
            },0);
            StartCoroutine(FlyResource(obj,LandingPoint(origin,.22f)+up*.22f,index));
        }

        // A cache can sit beside a shelf or through a narrow partition.
        // Test both the path out and sight from the opener to each candidate,
        // using the actual prompt height for gear and loose goods respectively.
        Vector3 StreetLanding(Vector3 source, Vector3 randomDirection, float scatter, float aimHeight)
        {
            Vector3 toward = hooks.Player ? hooks.Player.position - source : zero;
            toward.y = 0;
            float range = toward.magnitude;
            bool nearby = hooks.Player && range < 5;
            var eye = nearby ? hooks.Player.position + up*1.62f : zero;
            var direction = nearby && range > .4f ? toward.normalized : randomDirection;
            float arc = nearby ? randomDirection.x*61 : 0;
            float distance = nearby ? Mathf.Min(scatter, Mathf.Max(.5f, range*.67f)) : scatter;
            for (int attempt=0;attempt<10;attempt++)
            {
                float offset = attempt switch { 0 => arc, 1 => -arc, 2 => 0, 3 => 90, 4 => -90,
                    5 => arc*.5f, 6 => -arc*.5f, 7 => 0, 8 => 180, _ => 0 };
                float radius = attempt < 5 ? distance : attempt < 9 ? distance*.48f : 0;
                var candidate = source + (Quaternion.Euler(0,offset,0)*direction)*radius;
                if (Blocked(source + up*.4f, candidate + up*.4f)) continue;
                // Start just above the sill, well below a roof. A shelf or cot
                // cannot become a floor even if the scatter crossed a low wall.
                if (!Physics.Raycast(candidate + up*.44f, down, out var floor, 4,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    floor.normal.y < .75f || !floor.transform.IsChildOf(transform) ||
                    floor.point.y > source.y + .23f) continue;
                var aim = floor.point + up*aimHeight;
                if (nearby && ((aim-eye).sqrMagnitude > 4.48f*4.48f || Blocked(eye,aim))) continue;
                if (Physics.CheckCapsule(floor.point + up*.18f, floor.point + up*.94f,
                    .16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                return floor.point;
            }
            // The player's feet are a known reachable point when a tight
            // corner leaves no free patch. Ranged attacks stay at the source.
            return nearby && range <= 4.5f && !Blocked(source + up*.4f,eye)
                ? hooks.Player.position : source;

            bool Blocked(Vector3 from, Vector3 to)
            {
                if (!Physics.Linecast(from,to,out var hit,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;
                return hit.transform != hooks.Player;
            }
        }

        IEnumerator FlyResource(WorldObject obj,Vector3 landing,int index)
        {
            var start = obj.transform.position;
            float time = 0, retry = 0, duration = .42f + index*.033f;
            bool pulling = false;
            while (obj && obj.Available)
            {
                yield return null;
                if (!obj || !obj.Available || Paused || !hooks.Player) continue;
                time += Time.deltaTime;
                var token = obj.transform;
                if (time < duration)
                {
                    float t = time/duration;
                    token.position = Lerp(start,landing,t) + up*(4*t*(1-t));
                    token.Rotate(0,Time.deltaTime*450,Time.deltaTime*360);
                    continue;
                }
                var player = hooks.Player.position;
                float radius = hooks.PickupRadius?.Invoke() ?? GameLimits.BasePickupRadius;
                if (!pulling) token.position = landing;
                if (time < retry || (!pulling && (player-landing).sqrMagnitude > radius*radius)) continue;
                pulling = true;
                token.position = MoveTowards(token.position,player+up*.8f,Time.deltaTime*16);
                if ((token.position-player-up*.8f).sqrMagnitude > .04f) continue;
                obj.Interact(hooks.Player.gameObject);
                retry = time+1;
                pulling = false;
            }
        }
    }
}
