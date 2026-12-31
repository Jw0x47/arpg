using System;
using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Presentation
{
    public sealed class ArticulatedModelBuilder
    {
        enum Form
        {
            Swarmer, Archer, Summoner, Hound, ShieldKnight, Wisp, Bomber, Golem,
            BeamCultist, Gargoyle, Revenant, Brute, TreasureGoblin,
            Malakor, Vaelith, Ignaroth, AstralRiftGuardian, Brom, Lyra, Vesper, Quartermaster
        }
        static readonly Dictionary<(Form, MonsterRank, string), Mesh> cache = new();
        static Color Ink(int rgb, float light = 0) =>
            new Color((rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, light);
        static readonly Color
            Dark = Ink(0x20192b), Steel = Ink(0x748298), Silver = Ink(0xc8d8e0),
            Gold = Ink(0xdba550), Leather = Ink(0x763e29), Bone = Ink(0xdec594);
        readonly Form form;
        readonly MonsterRank rank;
        readonly Color cloth, armor, glow, trim;
        readonly bool bulky, robed, boss, npc;
        ProceduralMeshLibrary batch;
        Vector3 pivot;

        ArticulatedModelBuilder(Form form, MonsterRank rank)
        {
            this.form = form;
            this.rank = rank;
            boss = rank == MonsterRank.Boss;
            npc = form >= Form.Brom;
            bulky = form is Form.Brom or Form.Golem or Form.Brute or Form.ShieldKnight or Form.Ignaroth;
            robed = form is Form.Lyra or Form.Vesper or Form.BeamCultist or Form.Summoner or Form.Vaelith or Form.Malakor or Form.AstralRiftGuardian;
            (int fabric, int shell, int fire) = form switch
            {
                Form.Brom => (0x953414,0x4c3d40,0xff8528),
                Form.Lyra => (0x177d83,0x252858,0x41fffc),
                Form.Vesper => (0x792854,0x311e42,0xe67aff),
                Form.Quartermaster => (0x2d546c,0x684537,0xffd76c),
                Form.Summoner or Form.Malakor => (0x65205e,0x423147,0x36ffd4),
                Form.Hound or Form.Bomber => (0xc33219,0x45242a,0xff7418),
                Form.Wisp or Form.Revenant => (0x23676e,0x253248,0x45fff1),
                Form.Golem or Form.Ignaroth => (0xcd3e0e,0x41363e,0xff6710),
                Form.Gargoyle => (0x482750,0x595379,0xfd4372),
                Form.Vaelith => (0x1e5da1,0x8acdef,0x66faff),
                Form.BeamCultist or Form.AstralRiftGuardian => (0x6029af,0x282553,0xff64ee),
                Form.Archer => (0x426336,0x653842,0xb3fa39),
                Form.TreasureGoblin => (0x992642,0x87a342,0xffce1f),
                _ => (0x9f2435,0x44506a,0xff432e)
            };
            cloth = Ink(fabric);
            armor = Ink(shell);
            trim = rank switch
            {
                MonsterRank.Champion => Ink(0x378cff,.58f),
                MonsterRank.Rare => Ink(0xffb219,.56f),
                _ => boss || npc || robed ? Gold : Steel
            };
            glow = Ink(fire,1);
        }

        public static ArticulatedModel Monster(Transform parent, MonsterSpawnData data, float height = 0)
        {
            bool boss = data.Rank == MonsterRank.Boss;
            var form = Enum.Parse<Form>(boss ? data.Boss.ToString() : data.Archetype.ToString());
            return new ArticulatedModelBuilder(form, data.Rank).Build(parent,
                height > 0 ? height : boss ? 4.2f : form == Form.Hound ? 1.15f : 1.85f);
        }

        static Mesh crown;

        public static Transform Crown(Transform parent, float height)
        {
            var joint = new GameObject("Champion Crown").transform;
            joint.SetParent(parent, false);
            joint.localPosition = Vector3.up * (height + .38f);
            if (!crown)
            {
                var mesh = new ProceduralMeshLibrary();
                var gilded = Ink(0xffb12e,.85f);
                var ruby = Ink(0xff123b,1);
                for (int i = 0; i < 8; ++i)
                {
                    float yaw = i*45;
                    Vector3 dir = Quaternion.Euler(0,yaw,0)*Vector3.forward;
                    bool tall = i%2 == 0;
                    float h = tall ? .37f : .21f;
                    mesh.Plate(dir*.31f,new Vector3(.28f,.11f,.075f),gilded,new Vector3(0,yaw,0));
                    mesh.Plate(dir*.355f + Vector3.up*h*.55f,new Vector3(.22f,h,.092f),
                        gilded,new Vector3(15,yaw,0),.05f);
                    mesh.Plate(dir*.374f + Vector3.up*.035f,new Vector3(.094f,.094f,.06f),
                        ruby,new Vector3(0,yaw,45));
                }
                crown = mesh.Bake("Eight-point ruby diadem");
            }
            ProceduralTextureLibrary.Dress(joint,crown);
            return joint;
        }

        public static ArticulatedModel Npc(Transform parent, string name, float height = 1.9f)
        {
            Form form = name.Contains("Brom") ? Form.Brom : name.Contains("Lyra") ? Form.Lyra :
                name.Contains("Vesper") ? Form.Vesper : Form.Quartermaster;
            return new ArticulatedModelBuilder(form, MonsterRank.Normal).Build(parent, height);
        }

        Transform Part(Transform parent, string name, Vector3 anchor, Action sculpt)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = anchor;
            var key = (form, rank, name);
            if (!cache.TryGetValue(key, out var mesh) || !mesh)
            {
                batch = new ProceduralMeshLibrary();
                pivot = anchor;
                sculpt();
                mesh = cache[key] = batch.Bake(form + " " + name);
            }
            ProceduralTextureLibrary.Dress(joint, mesh);
            return joint;
        }

        void Plate(Color c, float x, float y, float z, float w, float h, float d,
            float roll = 0, float pitch = 0, float taper = 1, float yaw = 0)
        {
            batch.Plate(new Vector3(x,y,z) - pivot, new Vector3(w,h,d), c,
                new Vector3(pitch,yaw,roll), taper);
        }

        void Gem(Color c, float x, float y, float z, float size)
        {
            Plate(Dark,x,y,z,size*1.35f,size*1.35f,size*.6f,45);
            Plate(c,x,y,z+size*.23f,size,size,size*.65f,45);
        }

        ArticulatedModel Build(Transform parent, float height)
        {
            var model = new GameObject(form.ToString()).AddComponent<ArticulatedModel>();
            model.transform.SetParent(parent,false);
            model.Quadruped = form == Form.Hound;
            model.Floating = form is Form.Wisp or Form.Vaelith or Form.AstralRiftGuardian;
            float nominal = model.Quadruped ? 1.22f : boss ? 2.34f : 2;
            model.transform.localScale = Vector3.one * Mathf.Max(.05f,height) / nominal;
            Transform body = model.Body = Part(model.transform,"Mantle",Vector3.zero, Torso);
            if (form != Form.Wisp)
            {
                model.Head = Part(body,"Mask",model.Quadruped ? new Vector3(0,.81f,.61f) :
                    new Vector3(0,1.55f,.07f), Mask);
                float span = model.Quadruped ? .22f : bulky ? .49f : .345f;
                float y = model.Quadruped ? .65f : 1.39f;
                float z = model.Quadruped ? .38f : 0;
                model.LeftArm = Part(body,"Guard",new Vector3(-span,y,z),()=>Arm(-1));
                model.RightArm = Part(body,"Strike",new Vector3(span,y,z),()=>Arm(1));
                if (Loadout != WeaponType.None)
                {
                    var offset = new Vector3(0,.79f-y,.232f);
                    model.Weapon = Grip(model.RightArm,Loadout,span,offset);
                    model.Ranged = Loadout is WeaponType.Staff or WeaponType.Wand or WeaponType.Bow;
                    model.Weapon.localRotation = Quaternion.Euler(20,0,-11);
                }
                if (!model.Floating)
                {
                    float hip = model.Quadruped ? .2f : bulky ? .23f : .16f;
                    model.LeftLeg = Part(body,"Left",new Vector3(-hip,.69f,-z),()=>Leg(-1));
                    model.RightLeg = Part(body,"Right",new Vector3(hip,.69f,-z),()=>Leg(1));
                }
            }
            if (boss || form is Form.Wisp or Form.Summoner)
                model.Halo = Part(body,"Orrery",new Vector3(0,boss ? 1.57f : 1.38f,-.38f), Halo);
            return model;
        }

        void Halo()
        {
            float radius = boss ? .82f : .56f;
            for (int i = 0; i < 16; i++)
            {
                float a = Mathf.PI * i / 8;
                float x = -Mathf.Sin(a), y = Mathf.Cos(a);
                Plate(trim,radius*x,pivot.y+radius*y,pivot.z,radius*.41f,.034f,.06f,i*22.5f);
                if (i % 2 == 0)
                    Plate(i%4 == 0 ? glow : armor,radius*x,pivot.y+radius*y,pivot.z,
                        .085f,boss ? .39f : .23f,.1f,i*22.5f,0,.09f);
            }
        }

        void Torso()
        {
            if (form == Form.Hound)
            {
                Plate(armor,0,.63f,0,.55f,.49f,1.35f,0,-7);
                for (int i = 0; i < 4; i++)
                    Plate(i%2==0 ? trim : cloth,0,.87f-i*.05f,.37f-i*.2f,.24f,.52f-i*.055f,.24f,0,-39,.05f);
                Plate(cloth,0,.92f,-.89f,.13f,.93f,.15f,0,-49,.18f);
                return;
            }
            if (form == Form.Wisp)
            {
                Plate(armor,0,1.34f,0,.59f,.59f,.55f,45,25);
                Gem(glow,0,1.34f,.3f,.28f);
                for (int i = 0; i < 4; i++)
                    Plate(i%2 == 0 ? glow : cloth,Mathf.Sin(i*2)*.09f,.9f-i*.17f,0,.21f-i*.038f,.2f,.18f,45);
                return;
            }

            float w = bulky ? .75f : .5f;
            Plate(Dark,0,1.07f,0,w,.85f,.39f);
            Plate(cloth,0,robed ? .64f : .76f,0,w*1.5f,robed ? .93f : .43f,.6f,0,0,.65f);
            Plate(trim,0,robed ? .21f : .59f,0,w*1.51f,.054f,.61f);
            Plate(armor,0,1.25f,0,w*.85f,.5f,.42f,0,0,1.56f);
            Plate(Leather,0,.98f,0,w*1.08f,.14f,.53f);
            Gem(trim,0,.98f,.28f,.116f);
            Plate(cloth,0,1.51f,0,w*1.35f,.146f,.56f,-4);
            for (int s = -1; s <= 1; s += 2)
            {
                Plate(trim,s*w*.245f,1.36f,.297f,w*.59f,.051f,.065f,s*26);
                Plate(cloth,s*.09f,.69f,.299f,.15f,.41f,.047f,s*7,0,.78f);
                if (form is Form.Malakor or Form.Swarmer or Form.Revenant)
                    for (int i = 0; i < 3; i++)
                        Plate(Bone,s*.112f,1.14f+i*.073f,.284f,.22f,.044f,.068f,s*14);
                if (form == Form.AstralRiftGuardian)
                {
                    // A second pair of detached gauntlets supports floating stars.
                    Plate(armor,s*.78f,1.16f,-.13f,.26f,.55f,.28f,-s*22,0,1.38f);
                    Plate(trim,s*.87f,1.35f,-.13f,.389f,.094f,.339f,-s*22);
                    Gem(glow,s*.947f,1.69f,-.107f,.207f);
                    Plate(trim,s*.267f,.485f,.034f,.033f,.72f,.154f,-s*14,0,4);
                }
                if (form == Form.Ignaroth)
                    for (int i = 0; i < 3; i++)
                    {
                        float x = s*(.358f+i*.153f);
                        Plate(armor,x,1.744f,-.376f,.211f,1.17f-i*.17f,.327f,-s*(12+i*14),-16,.259f);
                        Plate(glow,x,1.744f,-.203f,.062f,1.09f-i*.17f,.07f,-s*(12+i*14),-16,.156f);
                    }
                if (form is Form.Gargoyle or Form.Vaelith)
                    for (int i = 0; i < 5; i++)
                    {
                        float x = s*(.45f+i*.154f);
                        Plate(i%2==0 ? armor : cloth,x,1.21f+i*.097f,-.37f,.25f,1.23f-i*.085f,.12f,
                            -s*(15+i*6),-14,.18f);
                        Plate(trim,x,1.34f+i*.097f,-.28f,.221f,.043f,.056f,s*31);
                    }
                if (form is Form.Golem or Form.Ignaroth)
                    for (int i = 0; i < 4; i++)
                        Plate(glow,s*(.09f+i*.06f),1.1f+i*.096f,.251f+i*.021f,.044f,.155f,.045f,
                            i%2==0 ? 18*s : -61*s);
            }
            Gem(glow,0,1.31f,.33f,boss ? .2f : .099f);
            if (form is Form.TreasureGoblin or Form.Bomber or Form.Quartermaster)
            {
                Plate(Leather,0,1.31f,-.43f,.93f,1.04f,.7f,0,-18,.82f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Plate(form==Form.Bomber ? glow : Gold,s*.25f,1.31f,-.43f,.074f,1.08f,.74f,0,-18);
                    Plate(Gold,s*.26f,1.83f,-.57f,.34f,.18f,.37f,15*s);
                }
                if (form==Form.Bomber) Plate(glow,0,2,-.5f,.14f,.54f,.15f,-17,16,.1f);
            }
            if (form == Form.Brom)
                Plate(Leather,0,.92f,.327f,.55f,.87f,.055f,0,0,.67f);
            if (form is Form.Archer or Form.Quartermaster)
                for (int i=0;i<3;i++)
                    Plate(Bone,-.46f-i*.077f,1.55f,-.32f,.048f,.91f,.061f,23);
        }

        void Mask()
        {
            if (form == Form.Hound)
            {
                Plate(armor,0,.83f,.66f,.53f,.52f,.56f);
                Plate(Dark,0,.74f,.98f,.36f,.23f,.35f);
                for (int s=-1;s<=1;s+=2)
                {
                    Plate(armor,.17f*s,1.1f,.62f,.19f,.41f,.17f,-23*s,-19,.05f);
                    Plate(glow,.15f*s,.92f,.95f,.155f,.059f,.055f,s*21);
                    Plate(Bone,.147f*s,.635f,1.08f,.021f,.19f,.055f,0,0,3);
                }
                return;
            }
            bool human = npc && form != Form.Vesper;
            bool skull = form is Form.Malakor or Form.Swarmer or Form.Archer;
            bool goblin = form == Form.TreasureGoblin;
            Color face = human ? Ink(form==Form.Quartermaster ? 0xbd7853 : 0xe7a16b) :
                skull ? Bone : goblin ? armor : Dark;
            Color hair = form == Form.Lyra ? Silver : form == Form.Brom ? Ink(0x9d451c) : Dark;
            Plate(face,0,1.76f,.082f,.39f,.425f,.384f,0,0,1.15f);
            if (human)
            {
                Plate(hair,0,1.879f,-.021f,.46f,.29f,.38f);
                Plate(hair,0,1.956f,.13f,.48f,.129f,.33f,-8);
                Plate(face,0,1.721f,.301f,.078f,.094f,.089f);
                Plate(Dark,0,1.64f,.281f,.111f,.021f,.021f);
                if (form == Form.Lyra)
                    Plate(hair,-.241f,1.58f,.265f,.119f,.74f,.119f,7,-16,.86f);
                if (form == Form.Brom)
                    Plate(hair,0,1.56f,.327f,.17f,.319f,.177f,0,0,2.39f);
                if (form == Form.Quartermaster)
                {
                    Plate(cloth,0,1.978f,.075f,.61f,.196f,.587f,-11);
                    Plate(Gold,0,1.904f,.34f,.36f,.037f,.045f);
                }
            }
            else
            {
                Plate(robed || form == Form.Archer ? cloth : armor,0,1.837f,-.044f,.532f,.5f,.51f,0,-12,.85f);
                Plate(trim,0,1.936f,.226f,.507f,.081f,.16f);
                if (skull)
                    for (int i=-2;i<=2;i++)
                        Plate(Bone,i*.06f,1.59f,.28f,.042f,.13f,.077f);
                if (boss || robed) Gem(glow,0,1.931f,.302f,.086f);
            }
            for (int s=-1;s<=1;s+=2)
            {
                Plate(Dark,s*.104f,1.792f,.289f,.171f,.101f,.059f,s*14);
                Plate(human ? Bone : glow,s*.101f,1.78f,.322f,.125f,human ? .038f : .061f,.022f,s*(human ? 0 : 14));
                if (human) Plate(Dark,s*.093f,1.779f,.34f,.04f,.05f,.021f);
                Plate(human ? hair : armor,.106f*s,1.85f,.307f,.195f,.042f,.055f,s*(human ? 7 : 17));
                if (goblin)
                    Plate(armor,s*.365f,1.81f,.09f,.152f,.37f,.132f,-s*65,0,.03f);
                if (boss || form is Form.Brute or Form.Gargoyle or Form.ShieldKnight)
                {
                    Plate(trim,s*.268f,1.96f,0,.124f,.35f,.151f,-48*s,0,.7f);
                    Plate(form==Form.Ignaroth ? glow : trim,s*.389f,2.15f,-.053f,.093f,.302f,.1f,8*s,-22,.05f);
                }
                if (robed || form == Form.Revenant)
                    Plate(trim,s*.184f,1.657f,.284f,.041f,.296f,.067f,-s*12);
            }
            if (form == Form.AstralRiftGuardian)
            {
                Plate(armor,0,1.834f,.318f,.377f,.599f,.169f,0,0,.115f);
                Gem(glow,0,1.768f,.419f,.142f);
            }
            if (form == Form.Malakor)
                for (int i=-1;i<=1;i++)
                    Plate(Gold,i*.121f,2.105f,.181f,.137f,.4f-.11f*Mathf.Abs(i),.09f,-i*12,0,.07f);
        }

        void Leg(int s)
        {
            float x = pivot.x, z = pivot.z;
            float w = bulky ? .326f : .203f;
            Plate(Dark,x,.48f,z,w,.53f,w);
            Plate(armor,x,.284f,z,w*1.12f,.329f,w*1.18f,0,0,1.13f);
            Plate(trim,x,.399f,z,w*1.23f,.062f,w*1.3f);
            Plate(Leather,x,.104f,z+.054f,w*1.19f,.208f,w*1.68f,0,0,.89f,s*9);
        }

        void Arm(int s)
        {
            if (form == Form.Hound) { Leg(s); return; }
            float x = pivot.x, w = bulky ? .334f : .213f;
            Plate(Dark,x,1.137f,0,w,.58f,w);
            Plate(armor,x,.99f,.055f,w*1.28f,.35f,w*1.4f,0,-19);
            Plate(trim,x,.859f,.107f,w*1.34f,.062f,w*1.47f,0,-19);
            Plate(Leather,x,.79f,.141f,w*1.18f,.23f,w*1.23f);
            Plate(armor,x,1.407f,0,w*1.77f,.264f,w*1.91f,-s*13,0,.73f);
            Plate(trim,x,1.309f,0,w*1.81f,.061f,w*1.93f,-s*13);
            if (boss || form is Form.Brute or Form.Golem or Form.Gargoyle)
            {
                Plate(trim,x+s*.12f,1.63f,0,.18f,.452f,.216f,-s*36,0,.04f);
                Gem(glow,x,1.44f,w,.105f);
            }
            if (s == -1)
            {
                if (form == Form.ShieldKnight) Weapon(WeaponType.TowerShield,x);
                if (form == Form.Quartermaster) Weapon(WeaponType.HeaterShield,x);
                if (form == Form.Vesper) Gem(glow,x,1.035f,.335f,.169f);
                return;
            }
        }

        WeaponType Loadout => form switch
            {
                Form.Brom or Form.Ignaroth => WeaponType.Warhammer,
                Form.Brute => WeaponType.Axe,
                Form.Malakor or Form.BeamCultist or Form.Summoner or Form.Vaelith => WeaponType.Staff,
                Form.Lyra or Form.Vesper => WeaponType.Wand,
                Form.ShieldKnight or Form.Revenant => WeaponType.Greatsword,
                Form.Archer => WeaponType.Bow,
                Form.Swarmer or Form.TreasureGoblin => WeaponType.Dagger,
                _ => WeaponType.None
            };

        // Independent prop with the grip at its origin, +Y along the blade.
        public static Transform WeaponProp(Transform parent, WeaponType type)
        {
            if (type == WeaponType.None) return null;
            return new ArticulatedModelBuilder(Form.Quartermaster,MonsterRank.Normal)
                .Grip(parent,type,0,Vector3.zero);
        }

        Transform Grip(Transform parent, WeaponType type, float x, Vector3 offset)
        {
            var anchor = new Vector3(x,.79f,.232f);
            var grip = Part(parent,type.ToString(),anchor,()=>Weapon(type,x));
            grip.localPosition = offset;
            return grip;
        }

        void Weapon(WeaponType weapon, float x)
        {
            if (weapon == WeaponType.None) return;
            if (weapon is WeaponType.TowerShield or WeaponType.HeaterShield)
            {
                float h = weapon == WeaponType.TowerShield ? 1.22f : .87f;
                Plate(Leather,x,.79f,.28f,.086f,.395f,.23f);
                Plate(trim,x,.85f,.424f,.52f,h,.161f,0,0,1.41f);
                Plate(cloth,x,.85f,.48f,.47f,h*.92f,.097f,0,0,1.39f);
                Plate(trim,x,.85f,.55f,.066f,h*.93f,.047f);
                Gem(glow,x,.907f,.585f,.189f);
                return;
            }
            float z = .232f;
            Plate(Leather,x,.79f,z,.078f,.49f,.078f);
            if (weapon == WeaponType.Bow)
            {
                for (int s=-1;s<=1;s+=2)
                {
                    Plate(Gold,x,.79f+s*.401f,z-.122f,.063f,.441f,.067f,0,-s*34);
                    Plate(Bone,x,.79f+s*.613f,z-.307f,.049f,.217f,.056f,0,-s*39);
                }
                Plate(Silver,x,.79f,z-.374f,.012f,1.39f,.012f);
                return;
            }
            Plate(Gold,x,.563f,z,.107f,.119f,.105f,45);
            if (weapon is WeaponType.Wand or WeaponType.Staff)
            {
                bool tall = weapon == WeaponType.Staff;
                float y = tall ? 1.83f : 1.238f;
                Plate(Gold,x,tall ? .969f : .978f,z,.066f,tall ? 1.64f : .39f,.071f);
                for (int i=-1;i<=1;i+=2)
                    Plate(trim,x+i*.108f,y,z,.072f,.362f,.08f,-i*33,0,.291f);
                Gem(glow,x,y+.133f,z,.166f);
                return;
            }
            if (weapon is WeaponType.Axe or WeaponType.Warhammer)
            {
                Plate(Leather,x,1.192f,z,.091f,.61f,.092f);
                if (weapon == WeaponType.Axe)
                {
                    Plate(Steel,x+.117f,1.42f,z,.41f,.21f,.12f);
                    Plate(Silver,x+.293f,1.42f,z,.522f,.138f,.131f,-90,0,.6f);
                }
                else
                {
                    Plate(armor,x,1.42f,z,.567f,.31f,.31f);
                    for (int i=-1;i<=1;i+=2)
                        Plate(trim,x+i*.233f,1.42f,z,.11f,.35f,.35f);
                }
                Gem(glow,x,1.42f,z+.163f,.104f);
                return;
            }
            float length = weapon == WeaponType.Dagger ? .463f : 1.065f;
            Plate(Gold,x,1,z,.414f,.072f,.107f);
            Plate(Silver,x,1+length*.5f,z,.186f,length,.087f,0,0,.048f);
            Plate(armor,x,1+length*.29f,z+.034f,.048f,length*.51f,.031f,0,0,.15f);
            Gem(glow,x,1,z+.071f,.08f);
        }
    }
}
