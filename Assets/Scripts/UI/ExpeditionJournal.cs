using System;
using UnityEngine;

namespace Ashenfall.UI
{
    // Both the field book and the receipt read the same counters. No inventory writes from UI.
    public sealed class ExpeditionJournal
    {
        public readonly string[] Titles = { "Beacon circuit", "Trade routes", "Nine marks", "The reservoir" };
        public readonly string[] Descriptions = {
            "Attune four alchemy beacons. Begin in Market Square, then visit the Ruined Sluice, Abandoned Checkpoint and Ancient Reservoir.",
            "Collect supplies, arcane dust and gold outside the market. Try the herb patches and workshops. The first pickup of each type earns its stamp.",
            "Complete any row, column or diagonal. Each extra line earns another 25 gold. Check the board as you explore.",
            "Follow the north road to the Ancient Reservoir. Defeat the keeper. Step out of its attack circles and save a dash for the final phase."
        };
        public readonly string[] Marks = { "2 caches", "1 beacon", "5 foes", "3 areas", "10 finds", "Collect dust", "1 treasury", "1 secret", "Find gold" };
        public readonly bool[] Marked = new bool[9];
        public int Choice, Areas, Caches, Secrets, Treasuries, Beacons, BeaconGoal, Lines, Gear, Junk, Bonus, Xp;
        public bool Supplies, Dust, Gold, Boss, Banked, Ready;
        public string Prize;
        public Action<int> Select;
        public Action Continue;
        public int Stamps => (Supplies ? 1 : 0) + (Dust ? 1 : 0) + (Gold ? 1 : 0);
        public string Status => Choice switch
        {
            0 => $"Beacons attuned   {Beacons} / {BeaconGoal}",
            1 => $"Trade stamps   {Stamps} / 3",
            2 => $"Lines finished   {Lines} / 8",
            _ => Boss ? "Keeper defeated" : "Hunt the reservoir keeper"
        };
        public void UpdateMarks(int kills, int finds)
        {
            Marked[0] = Caches >= 2;
            Marked[1] = Beacons > 0;
            Marked[2] = kills >= 5;
            Marked[3] = Areas >= 3;
            Marked[4] = finds >= 10;
            Marked[5] = Dust;
            Marked[6] = Treasuries > 0;
            Marked[7] = Secrets > 0;
            Marked[8] = Gold;
            Lines = 0;
            for (int i=0; i<3; ++i)
            {
                Line(i,i+3,i+6);
                Line(3*i,3*i+1,3*i+2);
            }
            Line(0,4,8);
            Line(2,4,6);
            Ready = Choice switch
            {
                0 => BeaconGoal > 0 && Beacons == BeaconGoal, 1 => Stamps == 3, 2 => Lines > 0, _ => Boss
            };
        }
        void Line(int a,int b,int c) { if (Marked[a] && Marked[b] && Marked[c]) Lines++; }
    }
}
