using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    public sealed partial class WorldRuntime
    {
        void PaintSky()
        {
            var shader = Resources.Load<Shader>("Shaders/HarvestSky");
            if (!shader || !shader.isSupported) return;
            var material = new Material(shader);
            harvestMaterials.Add((Color.clear, Surface.Sky), material);
            var sky = new Stonework(Palette,transform,"Sky",zero);
            sky.Box(zero,one * 2,Finish.White);
            var mesh = sky.FinishMesh();
            mesh.bounds = new Bounds(zero,one * 16384);
            sky.Root.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Bridge and facade plaques are physical signs, depth tested against geometry.
        void StreetSign(Transform root, Vector3 at, float yaw, float width, string title, string subtitle = null,
            string backTitle = null, string backSubtitle = null)
        {
            var panel = new Stonework(Palette, root, title + " sign", at, yaw);
            float height = subtitle == null && backSubtitle == null ? .52f : .92f;
            panel.Box(zero, new Vector3(width, height, .12f), Finish.Wood);
            panel.Box(back * .069f, new Vector3(width - .1f, height - .1f, .035f), Finish.Abyss);
            if (backTitle != null)
                panel.Box(forward * .078f, new Vector3(width - .1f, height - .1f, .032f), Finish.Abyss);
            for (int s = -1; s <= 1; s += 2)
            {
                panel.Box(up * (s * height / 2), new Vector3(width + .16f, .062f, .18f), Finish.Bronze);
                panel.Box(right * (s * (width / 2 - .06f)) + back * .097f, new Vector3(.16f, .16f, .045f), Finish.Gold, tilt:45);
                if (backTitle != null)
                    panel.Box(right * (s * (width / 2 - .06f)) + forward * .102f, new Vector3(.16f, .16f, .024f), Finish.Gold, tilt:45);
            }
            panel.FinishMesh();
            var shader = Resources.Load<Shader>("Shaders/StreetInk");
            if (!shader || !shader.isSupported) return;
            var font = Ashenfall.Core.RuntimeTypeface.Get();
            var key = (Color.clear, Surface.Ink);
            if (!harvestMaterials.TryGetValue(key, out var ink))
            {
                ink = new Material(shader) { mainTexture = font.material.mainTexture };
                harvestMaterials.Add(key, ink);
            }
            Write(title, subtitle == null ? 0 : .16f, new Color(1,.92f,.72f), .31f, false);
            if (subtitle != null) Write(subtitle, -.18f, new Color(.52f,1,.93f), .235f, false);
            if (backTitle != null)
            {
                Write(backTitle, backSubtitle == null ? 0 : .16f, new Color(1,.92f,.72f), .31f, true);
                if (backSubtitle != null) Write(backSubtitle, -.18f, new Color(.52f,1,.93f), .235f, true);
            }
            void Write(string text, float y, Color color, float size, bool backFace)
            {
                var letters = new GameObject("Lettering").AddComponent<TextMesh>();
                letters.transform.SetParent(panel.Root,false);
                letters.transform.localPosition = (backFace ? forward : back) * .103f + up * y;
                if (backFace) letters.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                letters.font = font;
                letters.fontSize = 56;
                letters.color = color;
                letters.richText = false;
                letters.anchor = TextAnchor.MiddleCenter;
                letters.alignment = TextAlignment.Center;
                letters.characterSize = Mathf.Min(size,(width-.5f)/Mathf.Max(1,text.Length*.61f)) * 10f/56;
                letters.text = text;
                letters.GetComponent<MeshRenderer>().sharedMaterial = ink;
            }
        }

        void StreetFurniture(Transform root, HarvestDesign design, HarvestDesign.Room room)
        {
            int current = Array.IndexOf(design.Data.rooms,room);
            foreach (var exit in room.exits)
            {
                var target = Array.Find(design.Data.rooms,r=>r.id==exit.to);
                int index = Array.IndexOf(design.Data.rooms,target);
                bool market = index == design.Start;
                bool homeward = design.StepsHome[index] < design.StepsHome[current];
                string district = (target.faction ?? "harvest").ToUpperInvariant();
                string detail = market ? "RETURN TO MARKET" :
                    homeward ? "MARKET VIA " + district :
                    target.objects.Any(o=>o.kind=="enemy" && o.id=="keeper" && !o.inactive) ? "KEEPER'S ARENA" :
                    target.objects.Any(o=>o.kind=="objective" && !o.inactive) ? "ALCHEMY BEACON" : district;
                float yaw = Mathf.Atan2(exit.Direction.x,exit.Direction.z) * Mathf.Rad2Deg;
                var at = exit.Mouth(room) - exit.Direction * .2f;
                string backSubtitle = current == design.Start ? "SAFE HAVEN  •  BANK ARCH" : (room.faction ?? "harvest").ToUpperInvariant();
                float signOffset = Mathf.Max(0, exit.width * .5f - 1.85f);
                var signAt = at + Quaternion.Euler(0, yaw, 0) * right * signOffset;
                StreetSign(root, signAt + up * 2.85f, yaw, 3.5f,
                    target.name, detail, room.name, backSubtitle);
                var standard = new Stonework(Palette, root, "Curb sign posts", signAt, yaw);
                for (int s = -1; s <= 1; s += 2)
                {
                    var postPos = right * (s * 1.35f) + up * .008f;
                    standard.Pillar(postPos, .085f, .072f, 2.372f, Finish.Oak);
                    standard.Pillar(postPos + up * 2.372f, .11f, .11f, .06f, Finish.Bronze);
                }
                standard.FinishMesh();
                var frame = new Stonework(Palette,root,"Bridge lights",at,yaw);
                for(int s=-1;s<=1;s+=2)
                {
                    var foot = right * s * (exit.width/2+.22f);
                    // Lifted 4 mm so the pillar base never shares a plane with the perimeter wall beside the exit.
                    frame.Pillar(foot + up*.004f,.21f,.13f,4.196f,Finish.Oak);
                    frame.Pillar(foot+up*3.92f,.26f,.26f,.18f,Finish.Bronze);
                    frame.Pillar(foot+up*4.1f,.16f,.16f,.39f,homeward?Finish.Cyan:Finish.Heart);
                    frame.Pillar(foot+up*4.49f,.24f,.02f,.33f,Finish.Bronze);
                    frame.Halo(foot+up*4.28f,.9f,homeward?Color.cyan:new Color(1,.65f,.13f));
                }
                frame.FinishMesh();
            }
            if (room.lots == null) return;
            foreach (var lot in room.lots)
            {
                string trade = design.Trade(room,lot);
                if (string.IsNullOrEmpty(trade)) continue;
                var lintel = Array.Find(room.objects,p=>p.id=="bld_"+lot.id+"__entry_beam");
                if (lintel == null) continue;
                var location = lintel.Position + Quaternion.Euler(0,lot.yaw,0) * back * .35f;
                StreetSign(root, location + up * .51f, lot.yaw, Mathf.Clamp(lintel.w+.74f,2.8f,5),trade);
                // Hip roofs emit roof_cap. Flat parapet, cupola and monitor roofs emit a plain cap slab.
                var roof = Array.Find(room.objects,p=>p.id=="roof_bld_"+lot.id+"__cap" || p.id=="bld_"+lot.id+"__cap");
                if (roof != null) Crest(root,roof,room.faction);
            }
        }

        // Readable silhouettes distinct even when the lettering is too small.
        void Crest(Transform root, HarvestDesign.Prop roof, string faction)
        {
            var crest = new Stonework(Palette, root, "Guild crest", roof.Position + up * roof.h, roof.yaw);
            crest.Pillar(down*.15f,.37f,.32f,.29f,Finish.Bronze);
            switch (faction)
            {
                case "forge":
                    crest.Pillar(zero,.66f,.42f,1.45f,Finish.Iron);
                    crest.Pillar(up*1.45f,.58f,.58f,.16f,Finish.Bronze);
                    crest.Pillar(up*1.61f,.42f,.18f,.75f,Finish.Flame);
                    crest.Halo(up*1.9f,1.33f,new Color(1,.33f,.07f));
                    break;
                case "vanguard":
                    crest.Pillar(zero,.092f,.067f,3.2f,Finish.Bronze);
                    crest.Box(new Vector3(.88f,2.2f,0),new Vector3(1.78f,1.23f,.082f),Finish.Banner);
                    crest.Box(new Vector3(.88f,2.2f,0),new Vector3(.58f,.58f,.12f),Finish.Gold,tilt:45);
                    crest.Pillar(up*3.2f,.18f,0,.55f,Finish.Gold);
                    break;
                case "arcana":
                    crest.Ring(up*1.28f,1.22f,.085f,.12f,Finish.Gold);
                    crest.Ring(up*1.28f,.84f,.063f,.08f,Finish.Bronze);
                    crest.Pillar(up*.79f,.035f,.4f,.5f,Finish.Violet);
                    crest.Pillar(up*1.29f,.4f,.035f,.5f,Finish.Cyan);
                    crest.Halo(up*1.29f,1.85f,new Color(.31f,.38f,1));
                    break;
                case "merchant":
                    crest.Pillar(zero,.088f,.075f,1.79f,Finish.Bronze);
                    crest.Box(up*1.46f,new Vector3(2.46f,.105f,.12f),Finish.Gold);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var plate = right * s;
                        crest.Pillar(plate + up*.68f,.036f,.036f,.79f,Finish.Bronze);
                        crest.Pillar(plate + up*.49f,.18f,.49f,.19f,Finish.Gold);
                    }
                    break;
                case "divine":
                    crest.Pillar(zero,.57f,.32f,1.58f,Finish.Snow);
                    crest.Pillar(up*1.58f,.6f,.04f,1.32f,Finish.Blue);
                    crest.Ring(up*3.34f,.5f,.085f,.11f,Finish.Gold);
                    crest.Halo(up*3.34f,1.16f,new Color(.96f,.76f,.42f));
                    break;
                default:
                    crest.Pillar(zero,.074f,.046f,1.84f,Finish.Bronze);
                    // Each chevron bar gets its own thickness so overlapping bars never share a face plane.
                    for(int i=0;i<3;i++)
                    for(int s=-1;s<=1;s+=2)
                        crest.Box(new Vector3(.23f*s,.56f+i*.45f,0),new Vector3(.65f,.19f,.17f+.008f*(i*2+(s>0?1:0))),Finish.Gold,tilt:s*43);
                    crest.Pillar(up*1.83f,.14f,.04f,.46f,Finish.Gold);
                    break;
            }
            crest.FinishMesh();
        }

        void PrizeTrim(Stonework shape, HarvestDesign.Prop prop)
        {
            var decoration = new Stonework(Palette, shape.Root, "Inlay", zero);
            if (prop.kind == "objective")
            {
                decoration.Ring(up*.05f,1.02f,.055f,.06f,Finish.Gold,flat:true);
                decoration.Ring(up*2.72f,.68f,.06f,.08f,Finish.Gold);
                decoration.Pillar(up*2.21f,.02f,.35f,.53f,Finish.Cyan,5);
                decoration.Pillar(up*2.74f,.35f,.02f,.53f,Finish.Cyan,5);
                decoration.Halo(up*2.74f,2.1f,new Color(.1f,.83f,1));
                decoration.Halo(up*1.05f,1.22f,new Color(.08f,.7f,1));
            }
            else
            {
                var p = prop.reward;
                var size = prop.Size;
                if (p.action != "gather")
                {
                    var trim = p.action == "smash" ? Finish.Wood : Finish.Bronze;
                    for(int s=-1;s<=1;s+=2)
                        decoration.Box(Scale(size,new Vector3(.31f*s,.51f,0)),Scale(size,new Vector3(.09f,1.025f,1.025f)),trim);
                    decoration.Box(Scale(size,new Vector3(0,.78f,0)),Scale(size,new Vector3(1.03f,.08f,1.03f)),trim);
                    for(int s=-1;s<=1;s+=2)
                        decoration.Box(Scale(size,new Vector3(0,.68f,.52f*s)),new Vector3(.19f,.19f,.045f),Finish.Gold,tilt:45);
                }
                if (p.role == "guarded")
                {
                    decoration.Ring(up*.05f,1.14f,.06f,.06f,Finish.Gold,flat:true);
                    decoration.Pillar(up*size.y,.12f,.06f,2.9f,Finish.Heart,6);
                    decoration.Halo(up*(size.y+.34f),1.65f,new Color(1,.6f,.18f));
                }
                decoration.Halo(up*size.y,.67f,new Color(.74f,.49f,.19f));
            }
            decoration.FinishMesh();
        }

        // Keep each original collider and gameplay object. Merge only immutable
        // render geometry by room and material for independent room culling.
        void BatchStreet(Transform root)
        {
            var groups = new Dictionary<Material,List<MeshFilter>>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || filter.sharedMesh.vertexCount == 0 ||
                    filter.GetComponentInParent<WorldObject>() || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var material = renderer.sharedMaterial;
                if (!material || material == Palette.HaloMaterial) continue;
                if (!groups.TryGetValue(material, out var list)) groups[material] = list = new();
                list.Add(filter);
            }
            var toRoom = root.worldToLocalMatrix;
            foreach (var pair in groups)
            {
                if (pair.Value.Count < 2) continue;
                int vertices = 0;
                var parts = new CombineInstance[pair.Value.Count];
                for (int i=0;i<parts.Length;i++)
                {
                    var filter = pair.Value[i];
                    parts[i] = new CombineInstance { mesh = filter.sharedMesh, transform = toRoom * filter.transform.localToWorldMatrix };
                    vertices += filter.sharedMesh.vertexCount;
                    filter.GetComponent<MeshRenderer>().enabled = false;
                }
                var mesh = Palette.NewMesh();
                if (vertices > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(parts);
                var batch = new GameObject("Street surfaces");
                batch.transform.SetParent(root,false);
                batch.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = batch.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key;
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }
        }
    }
}
