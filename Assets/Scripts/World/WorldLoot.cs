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
        internal WorldRuntime World;
        internal WorldHooks Hooks;
        float retry;
        bool pulled;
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
            if (World.Paused || Collected || Time.deltaTime <= 0) return;
            elapsed += Time.deltaTime;
            if (!pulled && elapsed < Duration + Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / Duration);
                transform.position = Vector3.Lerp(Origin, Landing, t) + Vector3.up * (5 * t * (1 - t));
            }
            if (elapsed < .32f || elapsed < retry || !Hooks.Player ||
                !Matches(Item.Rarity, World.Filter)) return;

            float radius = Hooks.PickupRadius?.Invoke() ?? GameLimits.BasePickupRadius;
            Vector3 goal = Hooks.Player.position;
            if ((goal - transform.position).sqrMagnitude > radius * radius || Hooks.CanAutoPickup?.Invoke() == false) return;
            pulled = true;
            transform.position = Vector3.MoveTowards(transform.position, goal, (12f + radius * 3.5f) * Time.deltaTime);
            if ((goal - transform.position).sqrMagnitude > GameLimits.BasePickupRadius * GameLimits.BasePickupRadius) return;
            retry = elapsed + .5f;
            Interaction.Interact(Hooks.Player.gameObject);
        }
    }
}
