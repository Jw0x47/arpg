using Ashenfall.Items;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        float junkReminder;

        public bool TryCollectJunk(int kind, int count)
        {
            if (!InHarvest || !Playing || !Combat.IsAlive) return false;
            if (!FieldSalvage.Collect(Hero, kind, count))
            {
                if (Time.unscaledTime >= junkReminder)
                {
                    junkReminder = Time.unscaledTime + 5f;
                    UI.Notify(Hero.SalvageTier == 2 ? "Scrap storage full." : "Junk pocket full • I to salvage");
                }
                return false;
            }
            TrainScavenging();
            RecordFind("junk");
            if (Hero.SalvageTier == 2) Feed("Scrap", count, Color.yellow);
            else Feed(FieldSalvage.Label(kind), count, Color.gray);
            return true;
        }
    }
}
