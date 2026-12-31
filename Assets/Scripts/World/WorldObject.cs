using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.World
{
    public enum WorldObjectKind
    {
        Npc, Stash, Waypoint, MapDevice, Exit, BossGate, Shrine, Chest, CursedChest, Loot, Vault, BountyTable
    }

    public sealed class WorldObject : MonoBehaviour, IInteractable
    {
        public WorldObjectKind Kind { get; internal set; }
        public VaultInteractionKind? VaultKind { get; internal set; }
        public int VaultIndex { get; internal set; } = -1;
        public ShrineType? Shrine { get; internal set; }
        public string Prompt { get; internal set; }
        public Vector3 LabelPosition => transform.position + Vector3.up * LabelHeight;
        internal float LabelHeight = 1.4f;
        internal Action<GameObject> Use;
        public bool Available => isActiveAndEnabled && Use != null;
        public void Interact(GameObject actor)
        {
            if (Available) Use(actor);
        }
    }
}
