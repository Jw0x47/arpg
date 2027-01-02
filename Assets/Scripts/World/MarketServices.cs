using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    public sealed partial class WorldRuntime
    {
        WorldObject returnArch;
        public void RegisterMarket(Vector3 point, Action bank, Action stash, List<string> claims, Func<Vector3,bool> inMarket)
        {
            var gate = new Stonework(Palette,transform,"Market arch",point);
            WorldSculpture.Portal(gate,true);
            gate.FinishMesh();
            gate.Root.localScale = new Vector3(.79f,.86f,.79f);
            returnArch = Add(gate,WorldObjectKind.Exit,"Choose a contract",_ => bank(), 1.65f);
            var box = new Stonework(Palette,transform,"Market storage",Layout.PlayerSpawn + left*3);
            WorldSculpture.Chest(box,false);
            box.FinishMesh();
            Add(box,WorldObjectKind.Stash,"Open storage",_ => stash(),1.12f);
            foreach (var obj in objects)
                if (obj.Kind == WorldObjectKind.Chest && claims.Contains("market/"+obj.name) &&
                    inMarket(obj.transform.position))
                {
                    obj.Use = null;
                    if (obj.TryGetComponent<WorldTarget>(out var breakable)) breakable.enabled = false;
                    obj.gameObject.SetActive(false);
                }
        }
        public void SetReturnReady()
        {
            if (returnArch) returnArch.Prompt = "Bank haul and finish";
        }
    }
}
