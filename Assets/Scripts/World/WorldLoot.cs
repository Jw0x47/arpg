using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.World
{
    public sealed class WorldLoot : MonoBehaviour
    {
        public ItemData Item { get; internal set; }
        public WorldObject Interaction { get; internal set; }
        public bool Star => Item.Rarity == Rarity.Legendary || Item.Rarity == Rarity.Mythic;
        public bool Visible => !Collected && gameObject.activeInHierarchy;
        public bool Collected { get; internal set; }
        public Vector3 Landing { get; internal set; }
        public bool Landed => elapsed >= Duration;
        internal Vector3 Origin;
        float elapsed;
        const float Duration = .62f;

        public static bool Matches(Rarity rarity, LootFilterLevel filter) => (int)rarity >= (int)filter;

        public void Land()
        {
            elapsed = Duration;
            transform.position = Landing;
        }

        void Update()
        {
            if (Landed) return;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);
            transform.position = Vector3.Lerp(Origin, Landing, t) + Vector3.up * (5 * t * (1 - t));
        }
    }
}
