using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Items;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        bool pinned;
        int bagIndex, equipped=-1, otherIndex=-1, page, tab;
        Slot gamble;
        EssenceType essence;
        static readonly StatId[] Stats=(StatId[])Enum.GetValues(typeof(StatId));
        static readonly Vector2[] Slots={
            new(14,93),new(255,93),new(134,0),new(134,70),new(14,0),new(255,0),
            new(134,140),new(134,210),new(14,186),new(255,186)
        };

        public void SelectItem(int index)
        {
            bagIndex=index;
            pinned=true;
            equipped=otherIndex=-1;
            confirm=null;
        }

        static ItemData Item(IReadOnlyList<ItemData> list,int index) =>
            list!=null && index>=0 && index<list.Count ? list[index] : null;

        void Inventory()
        {
            Header("Inventory");
            var h=d.Hero;
            Section(59,102,339,$"{h.Name}    /    Lv {h.Level}");
            Image(art.Ring,101,162,252,252,Tint(Gold));
            Image(art.Ring,119,180,216,216,Tint(Gold));
            for (int i=0;i<10;i++)
            {
                var slot=(Slot)i;
                float x=59+Slots[i].x,y=145+Slots[i].y;
                var item=h.Equipment[i];
                bool empty=ItemData.IsEmpty(item);
                Color c=empty?Grey:Rarities[(int)item.Rarity];
                bool hover=Over(x,y,70,64);
                Frame(x,y,70,64,empty?Ink:Tint(c),hover||equipped==i?Teal:empty?Border:c);
                Icon(UiArt.Gear(slot,empty?WeaponType.None:item.Weapon),x+16,y+4,38,empty?Tint(Grey,.55f):c);
                Label(x+3,y+42,64,20,Words(slot),14,empty?Grey:White);
                if (!empty && Click(x,y,70,64))
                    { equipped=i; pinned=true; confirm=null; }
            }
            Bag(421,102);
            ItemData selected=equipped>=0?h.Equipment[equipped]:Item(h.Inventory,bagIndex);
            Details(59,437,375,selected,equipped>=0?"EQUIPPED":"IN BAG");
            ItemData comparison=!ItemData.IsEmpty(selected) && equipped<0?h.Equipment[(int)selected.Slot]:null;
            Details(445,437,400,comparison,"EQUIPPED");
            bool harvest=d.Layout?.IsHarvest==true;
            if (harvest && page==0) SalvagePocket(h,selected);
            else
            {
                Section(871,102,349,"CHARACTER STATS");
                int start=(harvest?page-1:page)*18;
                for(int i=start;i<Math.Min(start+18,Stats.Length);i++)
                {
                    int y=144+(i-start)*25;
                    if ((i-start)%2==0) Fill(871,y,349,25,A(Ink,.48f));
                    Label(884,y,222,25,Words(Stats[i]),15,Grey,Left);
                    Label(1098,y,109,25,StatValue(d.Stats,Stats[i]),16,White,Right,true);
                }
            }
            if (harvest)
            {
                if (Button(871,598,111,31,"Salvage",page==0)) page=0;
                if (Button(990,598,111,31,"Defenses",page==1)) page=1;
                if (Button(1109,598,111,31,"Offense",page==2)) page=2;
            }
            else
            {
                for (int i=0;i<2;i++)
                    if (Button(871+i*179,598,170,31,i==0?"Core & defenses":"Offense & utility",page==i)) page=i;
            }
            if (equipped<0 && !ItemData.IsEmpty(selected))
            {
                if (Button(871,639,104,36,selected.Locked?"Unlock":"Lock",selected.Locked))
                    actions?.ToggleLock?.Invoke(bagIndex);
                if (Button(983,639,237,36,"Equip selected item",true))
                {
                    actions?.Equip?.Invoke(bagIndex);
                    SelectItem(0);
                }
            }
            else if (Button(871,639,349,36,equipped>=0?"Unequip item":"Equip selected item",true,!ItemData.IsEmpty(selected)))
            {
                if (equipped>=0) actions?.Unequip?.Invoke((Slot)equipped);
                else actions?.Equip?.Invoke(bagIndex);
                SelectItem(0);
            }
        }

        int bulkRule;
        static readonly BulkSalvageRule[] BulkRules =
            { BulkSalvageRule.CommonOnly, BulkSalvageRule.CommonAndMagic, BulkSalvageRule.BelowLevelMinus3 };
        static readonly string[] JunkShort = { "Nails", "Cloth", "Glass" };

        // Everything stays inside the 349px right column, y 102-590.
        void SalvagePocket(CharacterState h,ItemData item)
        {
            int used=h.JunkCount, capacity=h.BagCapacity();
            Section(871,102,349,$"JUNK POCKET     {used} / {capacity}");
            Fill(871,136,349,5,Tint(Grey));
            Fill(871,136,349f*used/capacity,5,used==capacity?Gold:Teal);
            for (int i=0;i<3;i++)
            {
                int x=871+i*118;
                int count=i==0?h.BentNails:i==1?h.TornCloth:h.BrokenGlass;
                Label(x+4,145,62,22,JunkShort[i],14,Grey,Left);
                Label(x+58,145,50,22,count.ToString(),15,White,Right,true);
            }
            FieldSalvage.RecyclePreview(h,out int scrap,out int dust,out int essence);
            string recycle=$"Recycle junk  •  +{scrap} Scrap"+(dust>0?$"  +{dust} Dust":"")+(essence>0?$"  +{essence} Essence":"");
            if (Button(871,170,349,30,recycle,false,used>0))
                actions?.SalvageJunk?.Invoke();

            int tier=h.SalvageTier;
            bool special=tier==2;
            Section(871,206,349,$"SALVAGE TOOL     {tier} / 2");
            Label(871,240,170,22,"I    One-hit smash",14,tier>0?Teal:Grey,Left);
            Label(1046,240,174,22,"II   Auto-recycle junk",14,tier>1?Teal:Grey,Left);
            int price=FieldSalvage.UpgradeCost(tier);
            if (Button(871,264,349,30,price>0?$"Upgrade tool  •  {price} Scrap":"Fully upgraded",
                       false,price>0 && h.Scrap>=price))
                actions?.UpgradeSalvageTool?.Invoke();
            for (int i=0;i<3;i++)
            {
                int spec=i+1;
                if (Button(871+i*118,298,113,28,FieldSalvage.SpecShort(spec),special&&h.SalvageSpec==spec,special))
                    actions?.SetSalvageSpec?.Invoke(spec);
            }
            string effect;
            if (!special) effect="Tier II unlocks a specialization: Compactor, Aludel or Lens.";
            else if (h.SalvageSpec==0) effect="Choose a specialization for the tool.";
            else
            {
                effect=FieldSalvage.SpecEffect(h.SalvageSpec);
                if (h.SalvageSpec==FieldSalvage.Compactor) effect+=$" ({FieldSalvage.CompactorProgress(h)}/4)";
                else if (h.SalvageSpec==FieldSalvage.Aludel)
                {
                    FieldSalvage.AludelProgress(h,out int glass,out int cloth);
                    effect+=$" (glass {glass}/3, cloth {cloth}/5)";
                }
            }
            Label(871,329,349,34,effect,13,special?Teal:Grey,Left,false,true);

            Section(871,366,349,"BULK GEAR SALVAGE");
            for (int i=0;i<3;i++)
                if (Button(871+i*118,399,113,26,FieldSalvage.RuleLabel(BulkRules[i]),bulkRule==i)) bulkRule=i;
            var rule=BulkRules[Mathf.Clamp(bulkRule,0,2)];
            var preview=actions?.PreviewHarvestBulk?.Invoke(rule)??FieldSalvage.PreviewBulk(h,rule);
            Label(871,428,349,22,$"{preview.Count} items  •  +{preview.Scrap} Scrap, +{preview.Dust} Dust, +{preview.Crystals} Crystals",
                15,preview.Count>0?White:Grey,Left);
            string undo=actions?.HarvestUndoLabel?.Invoke();
            bool canUndo=!string.IsNullOrEmpty(undo) && actions?.UndoHarvestSalvage!=null;
            if (Button(871,452,172,30,$"Bulk salvage ({preview.Count})",false,preview.Count>0 && actions?.HarvestBulkSalvage!=null))
                actions.HarvestBulkSalvage(rule);
            if (Button(1048,452,172,30,"Undo last salvage",canUndo,canUndo))
                actions.UndoHarvestSalvage();
            Label(871,485,349,18,canUndo?undo:"Locked gear is never salvaged. Bulk salvage can be undone.",13,canUndo?Gold:Grey,Left);

            Section(871,506,349,"SELECTED GEAR");
            bool valid=equipped<0 && !ItemData.IsEmpty(item) && !item.Locked;
            bool confirming=valid && confirm==item.Id;
            Label(871,538,349,20,confirming?"This destroys the selected item.":"Select unlocked gear in your bag.",15,confirming?Gold:Grey,Left);
            if (Button(871,560,349,30,confirming?"Confirm destruction":"Salvage selected gear",confirming,valid))
            {
                if (confirming)
                {
                    if (actions?.HarvestSalvageGear!=null) actions.HarvestSalvageGear(bagIndex);
                    else actions?.Salvage?.Invoke(bagIndex);
                    SelectItem(-1);
                }
                else { pinned=true; confirm=item.Id; }
            }
        }

        void Bag(int x,int y)
        {
            var h=d.Hero;
            Section(x,y,424,$"INVENTORY     {h.Inventory.Count} / {InventoryService.Capacity(h)}                    {h.Gold:N0} GOLD");
            Grid(x,y+43,h.Inventory,0,false);
            Label(x,y+298,424,29,$"Scrap  {h.Scrap}      •      Dust  {h.ArcaneDust}      •      Crystals  {h.VeiledCrystals}",16,Gold);
        }

        void Grid(int x,int y,List<ItemData> items,int start,bool other)
        {
            int capacity=other?GameLimits.BagSize:InventoryService.Capacity(d.Hero);
            for(int i=0;i<GameLimits.BagSize;i++)
            {
                int j=start+i;
                float u=x+i%10*42.5f,v=y+i/10*42;
                if (!other && j>=capacity)
                {
                    Frame(u,v,39,39,Ink,Tint(Grey,.16f));
                    Dot(u+19.5f,v+19.5f,3,Tint(Grey,.4f));
                    continue;
                }
                var item=Item(items,j);
                if (ItemData.IsEmpty(item)) { Frame(u,v,39,39,Ink,Tint(Grey)); continue; }
                bool hover=Over(u,v,39,39);
                bool selected=other?otherIndex==j:equipped<0 && bagIndex==j;
                Color c=Rarities[(int)item.Rarity];
                Frame(u,v,39,39,Tint(c,hover?.4f:.16f),selected?Teal:c);
                Icon(UiArt.Gear(item.Slot,item.Weapon),u+4,v+4,31,c);
                if (selected) { Fill(u,v+36,39,3,Teal); Diamond(u+20,v,4,Teal); }
                if (!other && item.Locked) { Fill(u+27,v+2,10,10,Ink); Diamond(u+32,v+7,4,Gold); }
                if (!other && Event.current.type==EventType.MouseDown && Event.current.button==1 && Over(u,v,39,39))
                {
                    confirm=null;
                    actions?.ToggleLock?.Invoke(j);
                    Event.current.Use();
                }
                // Hover to preview in inventory. Trades require an explicit selection.
                if (Click(u,v,39,39) || (Panel==PanelId.Inventory && hover && Event.current.type==EventType.Repaint))
                {
                    if (other) { otherIndex=j; confirm=null; }
                    else if (Panel!=PanelId.Inventory || Event.current.type==EventType.Used) SelectItem(j);
                    else if (!pinned) { bagIndex=j; equipped=-1; }
                }
            }
        }

        void Details(int x,int y,int width,ItemData item,string source)
        {
            if (ItemData.IsEmpty(item))
            {
                Frame(x,y,width,237,Ink,Border);
                Label(x,y,width,237,source=="EQUIPPED"?"No comparison":"Select an item",16,Grey);
                return;
            }
            Color c=Rarities[(int)item.Rarity];
            Frame(x,y,width,237,Ink,c);
            Fill(x+1,y+1,width-2,55,Tint(c,.13f));
            Icon(UiArt.Gear(item.Slot,item.Weapon),x+9,y+9,38,c);
            Label(x+54,y+3,width-65,27,item.Name,18,c,Left,true);
            bool compact=width<300;
            Label(x+54,y+29,compact?width-58:width-65,24,$"{(compact?"Eq.":source)} / {item.Rarity} • {Words(item.Slot)} • Lv {item.Level}" +
                (item.Sockets == 0 ? "" : $" • {item.Sockets} sockets") +
                (item.Locked ? " • LOCKED" : ""),compact?12:14,item.Locked ? Gold : Grey,Left);
            int cols=compact?1:2;
            float columnWidth=(width-24f)/cols;
            int rowH=compact?16:18;
            int affixH=compact?17:19;
            int fontSz=compact?13:14;
            int baseCount=0;
            foreach(var id in Stats)
            {
                float value=Read(item.BaseStats,id);
                if (value==0) continue;
                string label=Words(id).Replace(" Percent","");
                Label(x+12+baseCount%cols*columnWidth,y+57+baseCount/cols*rowH,columnWidth-5,rowH,
                    $"{label}  {StatValue(value,id)}",fontSz,White,Left,true);
                baseCount++;
            }
            int affixY=y+63+(baseCount+cols-1)/cols*rowH;
            for (int i=0;i<item.Affixes.Count;i++)
            {
                var a=item.Affixes[i];
                string sign=a.Value>0?"+":"";
                string label=Words(a.Stat).Replace(" Percent","");
                Label(x+12+i%cols*columnWidth,affixY+i/cols*affixH,columnWidth-5,affixH,
                    $"{sign}{StatValue(a.Value,a.Stat)}  {label}",fontSz,Teal,Left);
            }
            int top=affixY+(item.Affixes.Count+cols-1)/cols*affixH;
            foreach(var power in item.Powers)
            {
                string description=power==LegendaryPower.FrostNovaOnParry
                    ? "Frost Nova on block • 2.5s cooldown"
                    : d.PowerDescription?.Invoke(power)??Words(power);
                Label(x+13,top,width-26,20,description,15,c,Left,true);
                top+=20;
            }
            string lore=string.IsNullOrEmpty(item.SetId)?item.Lore:item.SetId+"   "+item.Lore;
            Label(x+13,top,width-26,y+231-top,lore,13,Grey,TextAnchor.MiddleLeft,false,true);
        }

        static bool HasUnlockedHighRarity(CharacterState hero) =>
            hero != null && hero.Inventory.Exists(i => !ItemData.IsEmpty(i) && !i.Locked && i.Rarity >= Rarity.Legendary);

        void Trade()
        {
            bool stash=Panel==PanelId.Stash, vendor=Panel==PanelId.Vendor, crafting=Panel==PanelId.Crafting;
            if (crafting && d.Layout?.IsHarvest==true) { Workshop(); return; }
            Header(stash?"Shared stash":vendor?"Quartermaster":crafting?"Forge-Master Brom":"Vesper   /   Gamble");
            var h=d.Hero;
            Bag(59,102);
            var item=Item(h.Inventory,bagIndex);
            bool valid=!ItemData.IsEmpty(item);
            Details(59,437,424,item,"IN BAG");
            if (stash || vendor)
            {
                var items=stash?d.Stash.Tabs[tab].Items:d.Stock;
                if(stash)
                {
                    for(int i=0;i<3;i++)
                        if(Button(515+i*143,102,136,32,"Tab "+(i+1),tab==i))
                        { tab=i; page=0; otherIndex=-1; confirm=null; return; }
                }
                else Section(515,102,424,"SUPPLIES");
                page=Mathf.Clamp(page,0,Mathf.Max(0,(items.Count-1)/60));
                Grid(515,145,items,page*60,true);
                if (Button(515,401,110,29,"Previous",false,page>0)) { page--; otherIndex=-1; confirm=null; }
                if (Button(829,401,110,29,"Next",false,items.Count>(page+1)*60)) { page++; otherIndex=-1; confirm=null; }
                Label(625,401,204,29,$"{items.Count} items   /   Page {page+1}",16,Gold);
                var other=Item(items,otherIndex);
                Details(515,437,424,other,stash?"STASH":"STOCK");
                Section(966,102,254,stash?"TRANSFER":"TRADE");
                if (stash)
                {
                    if (Button(966,158,254,50,"Deposit from bag",false,valid))
                    {
                        actions?.Deposit?.Invoke(tab,bagIndex);
                        bagIndex=-1;
                    }
                    if (Button(966,222,254,50,"Withdraw to bag",true,!ItemData.IsEmpty(other)))
                    {
                        actions?.Withdraw?.Invoke(tab,otherIndex);
                        otherIndex=-1;
                    }
                    Label(966,281,254,76,"Select an item in either grid to inspect it before trading.",16,Grey,Left,false,true);
                }
                else
                {
                    if (Button(966,140,254,40,"Sell"+Price(item,d.SellPrice),false,valid && !item.Locked))
                    {
                        confirm=null;
                        actions?.Sell?.Invoke(bagIndex);
                        bagIndex=-1;
                    }
                    if (Button(966,186,254,40,"Buy"+Price(other,d.BuyPrice),true,!ItemData.IsEmpty(other)))
                    {
                        confirm=null;
                        actions?.Buy?.Invoke(otherIndex);
                        otherIndex=-1;
                    }
                    if (Button(966,232,254,34,item?.Locked==true?"Unlock item  (RMB)":"Lock item  (RMB)",item?.Locked==true,valid))
                    {
                        confirm=null;
                        actions?.ToggleLock?.Invoke(bagIndex);
                    }
                    var (cmCount,cmGold)=InventoryService.PreviewSellBulk(h,Rarity.Magic);
                    if (Button(966,274,254,36,$"Sell ≤ Magic ({cmCount})  +{cmGold}g",false,cmCount>0))
                    {
                        actions?.SellBulk?.Invoke(Rarity.Magic);
                        bagIndex=-1;
                        confirm=null;
                    }
                    var (rCount,rGold)=InventoryService.PreviewSellBulk(h,Rarity.Rare);
                    if (Button(966,316,254,36,$"Sell ≤ Rare ({rCount})  +{rGold}g",false,rCount>0))
                    {
                        actions?.SellBulk?.Invoke(Rarity.Rare);
                        bagIndex=-1;
                        confirm=null;
                    }
                    var (allCount,allGold)=InventoryService.PreviewSellBulk(h,Rarity.Mythic);
                    bool confirmSellAll=confirm=="sell-all" && allCount>0;
                    string sellAllText=confirmSellAll?$"Confirm Sell All (+{allGold}g)":$"Sell All ({allCount})  +{allGold}g";
                    if (Button(966,358,254,38,sellAllText,confirmSellAll,allCount>0))
                    {
                        if (!confirmSellAll && HasUnlockedHighRarity(h)) confirm="sell-all";
                        else
                        {
                            actions?.SellBulk?.Invoke(Rarity.Mythic);
                            bagIndex=-1;
                            confirm=null;
                        }
                    }
                }
                ItemData preview=ItemData.IsEmpty(other)?item:other;
                Details(966,437,254,ItemData.IsEmpty(preview)?null:h.Equipment[(int)preview.Slot],"EQUIPPED");
                return;
            }
            Section(522,102,685,crafting?"CURRENCY   /   SELECT AN ORB TO APPLY":"MYSTERY EQUIPMENT");
            if(crafting)
            {
                for(int i=0;i<7;i++)
                {
                    int x=522+i%2*350,y=152+i/2*69;
                    if (Button(x,y,332,54,Words((CurrencyOrbId)i)+"    × "+h.Currency[i],false,valid && h.Currency[i]>0))
                    { confirm=null; actions?.Craft?.Invoke(bagIndex,(CurrencyOrbId)i,essence); }
                }
                for(int i=0;i<3;i++)
                    if (Button(872+i*112,359,108,54,((EssenceType)i).ToString(),(int)essence==i)) essence=(EssenceType)i;
                Section(522,448,685,"SALVAGE");
                bool canSalvage=valid && !item.Locked;
                if(Button(522,492,495,48,confirm==item?.Id && canSalvage?"Confirm destruction of "+item.Name:"Salvage selected item",false,canSalvage))
                {
                    if(confirm==item.Id) { actions?.Salvage?.Invoke(bagIndex); SelectItem(-1); }
                    else confirm=item.Id;
                }
                if (Button(1029,492,178,48,item?.Locked==true?"Unlock item":"Lock item",item?.Locked==true,valid))
                {
                    confirm=null;
                    actions?.ToggleLock?.Invoke(bagIndex);
                }
                int smCount=ItemGenerator.CountSalvageBulk(h,Rarity.Magic);
                if (Button(522,550,220,52,$"Salvage ≤ Magic ({smCount})",false,smCount>0))
                {
                    actions?.SalvageBulk?.Invoke(Rarity.Magic);
                    bagIndex=-1;
                    confirm=null;
                }
                int srCount=ItemGenerator.CountSalvageBulk(h,Rarity.Rare);
                if (Button(754,550,220,52,$"Salvage ≤ Rare ({srCount})",false,srCount>0))
                {
                    actions?.SalvageBulk?.Invoke(Rarity.Rare);
                    bagIndex=-1;
                    confirm=null;
                }
                int saCount=ItemGenerator.CountSalvageBulk(h,Rarity.Mythic);
                bool confirmSalvageAll=confirm=="salvage-all" && saCount>0;
                string saText=confirmSalvageAll?$"Confirm Salvage All ({saCount})":$"Salvage All ({saCount})";
                if (Button(986,550,220,52,saText,confirmSalvageAll,saCount>0))
                {
                    if (!confirmSalvageAll && HasUnlockedHighRarity(h)) confirm="salvage-all";
                    else
                    {
                        actions?.SalvageBulk?.Invoke(Rarity.Mythic);
                        bagIndex=-1;
                        confirm=null;
                    }
                }
                Label(522,610,685,30,"Right-click any bag item to lock/unlock it from bulk sell & salvage.",15,Grey,Left);
                return;
            }
            for(int i=0;i<10;i++)
            {
                int x=522+i%5*139,y=151+i/5*150;
                if(Button(x,y,129,135,"",(int)gamble==i)) gamble=(Slot)i;
                Icon(UiArt.Gear((Slot)i),x+32,y+13,66,Gold);
                Label(x,y+86,129,32,Words((Slot)i),16,White);
            }
            Label(522,465,685,48,"Choose a slot and receive a random item.",18,Grey);
            if(Button(522,550,685,56,"Gamble   /   "+Words(gamble)+(d.GamblePrice==null?"":$"    •    {d.GamblePrice(gamble)} gold"),true))
                actions.Gamble?.Invoke(gamble);
        }

        static string Price(ItemData item,Func<ItemData,int> price) =>
            ItemData.IsEmpty(item)||price==null?"":$"   /   {price(item)} gold";

        static string StatValue(StatBlock block,StatId id) => StatValue(Read(block,id),id);

        static string StatValue(float value,StatId id)
        {
            if (id==StatId.InventorySlots) return value.ToString("0");
            if (id==StatId.PickupRadius) return value.ToString("0.##")+"m";
            string suffix=id==StatId.CritMultiplier?"x":
                id.ToString().EndsWith("Percent") || id is StatId.CritChance or StatId.BlockChance or StatId.LifeLeech ||
                (id>=StatId.FireResistance && id<=StatId.ResistanceCap)?"%":"";
            return value.ToString("0.##")+suffix;
        }

        static float Read(StatBlock s,StatId id) => id switch
        {
            StatId.Strength => s.Strength,
            StatId.Dexterity => s.Dexterity,
            StatId.Intelligence => s.Intelligence,
            StatId.MaxLife => s.MaxLife,
            StatId.MaxMana => s.MaxMana,
            StatId.MaxWard => s.MaxWard,
            StatId.Armor => s.Armor,
            StatId.Evasion => s.Evasion,
            StatId.BlockChance => s.BlockChance,
            StatId.FireResistance => s.FireResistance,
            StatId.ColdResistance => s.ColdResistance,
            StatId.LightningResistance => s.LightningResistance,
            StatId.ChaosResistance => s.ChaosResistance,
            StatId.ResistanceCap => s.ResistanceCap,
            StatId.Damage => s.Damage,
            StatId.MeleePhysicalPercent => s.MeleePhysicalPercent,
            StatId.SpellDamagePercent => s.SpellDamagePercent,
            StatId.DamagePercent => s.DamagePercent,
            StatId.AttackSpeedPercent => s.AttackSpeedPercent,
            StatId.CastSpeedPercent => s.CastSpeedPercent,
            StatId.MoveSpeedPercent => s.MoveSpeedPercent,
            StatId.CritChance => s.CritChance,
            StatId.CritMultiplier => s.CritMultiplier,
            StatId.LifeLeech => s.LifeLeech,
            StatId.LifeRegen => s.LifeRegen,
            StatId.ManaRegen => s.ManaRegen,
            StatId.FireDamage => s.FireDamage,
            StatId.ColdDamage => s.ColdDamage,
            StatId.LightningDamage => s.LightningDamage,
            StatId.ChaosDamage => s.ChaosDamage,
            StatId.AreaPercent => s.AreaPercent,
            StatId.CooldownRecoveryPercent => s.CooldownRecoveryPercent,
            StatId.ItemRarityPercent => s.ItemRarityPercent,
            StatId.InventorySlots => s.InventorySlots,
            StatId.PickupRadius => s.PickupRadius,
            StatId.PlunderBonusPercent => s.PlunderBonusPercent,
            _ => 0
        };
    }
}
