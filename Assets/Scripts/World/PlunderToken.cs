using System.Collections;
using Ashenfall.Core;
using UnityEngine;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    public sealed partial class WorldRuntime
    {
        Mesh sparkMesh, coinMesh, gemMesh;

        void Sparks(Vector3 p)
        {
            if (!Application.isPlaying) return;
            var s = new Stonework(Palette,transform,"Plunder sparks",p+up);
            if (!sparkMesh)
            {
                for (int j = 0; j < 12; j++)
                    s.Box(Quaternion.Euler(0,j*30,0)*forward*.9f+up*(j%3*.3f),
                        new Vector3(.04f,.05f,.35f),j%2 == 0 ? Finish.Flame : Finish.Heart,j*30,pitch:-24);
                sparkMesh = s.FinishMesh();
            }
            else s.FinishMesh(sparkMesh);
            StartCoroutine(Burst(s.Root));
        }

        IEnumerator Burst(Transform root)
        {
            for (float t = 0; t < .22f; t += Paused ? 0 : Time.deltaTime)
            {
                root.localScale = one*(.75f+t*5);
                root.position += up*(Paused ? 0 : Time.deltaTime*3);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        void Fountain(Vector3 p, VaultInteractionKind kind)
        {
            if (!Application.isPlaying || !hooks.Player) return;
            int count = rng.Range(4,8);
            for (int i = 0; i < count; i++)
            {
                bool gem = kind == VaultInteractionKind.VaultOre || (kind == VaultInteractionKind.Chest && i%2 == 0);
                var s = new Stonework(Palette,transform,"PlunderToken",p+up*.65f);
                if (gem)
                {
                    if (!gemMesh)
                    {
                        s.Pillar(down*.19f,0,.14f,.2f,Finish.Violet,5);
                        s.Pillar(zero,.14f,0,.24f,Finish.Cyan,5);
                        gemMesh = s.FinishMesh();
                    }
                    else s.FinishMesh(gemMesh);
                }
                else if (!coinMesh)
                {
                    s.Pillar(down*.04f,.16f,.16f,.08f,Finish.Gold);
                    s.Pillar(down*.05f,.12f,.12f,.1f,Finish.Yellow);
                    coinMesh = s.FinishMesh();
                }
                else s.FinishMesh(coinMesh);
                StartCoroutine(Magnet(s.Root,i,count));
            }
        }

        // The synchronous loot event already paid out. Even distant or
        // interrupted flights can expire without changing inventory.
        IEnumerator Magnet(Transform token,int index,int count)
        {
            var start = token.position;
            var radial = Quaternion.Euler(0,index*360f/count,0)*forward;
            float fraction = index/(count-1f);
            token.gameObject.SetActive(false);
            float wait = index*.045f;
            for (float t = 0; t < 3+wait; t += Paused ? 0 : Time.deltaTime)
            {
                if (!hooks.Player) break;
                if (t >= wait && !Paused)
                {
                    token.gameObject.SetActive(true);
                    float age = t-wait;
                    token.Rotate(480*Time.deltaTime,150*Time.deltaTime,0);
                    var goal = hooks.Player.position+up;
                    float pull = Mathf.Max(2.2f, (hooks.PickupRadius?.Invoke() ?? GameLimits.BasePickupRadius) * 1.6f);
                    if (age < .24f)
                        token.position = start+radial*(age*4)+up*(age*(10-22*age));
                    else if ((goal-start).sqrMagnitude <= pull * pull)
                    {
                        token.position = MoveTowards(token.position,goal,Time.deltaTime*(18+10*fraction));
                        if ((goal-token.position).sqrMagnitude < .01f)
                        {
                            bus.Publish(new PlunderPopEvent { Position = goal, Pitch = 1+.36f*fraction });
                            break;
                        }
                    }
                }
                yield return null;
            }
            Destroy(token.gameObject);
        }
    }
}
