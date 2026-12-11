using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal enum VillageRole { Carpenter, Tailor, Captain, Mayor, Board, Portal }

    // Coordinates match the notebook: (x,z) maps to Unity (x,height,-z).
    internal static class VillageLayout
    {
        internal static readonly Vector2 Fountain = new Vector2(17,1.5f);
        internal static readonly Vector2[] Stalls = { new Vector2(14,-4), new Vector2(19,-4) };
        internal static readonly Vector2[] Benches = { new Vector2(14.8f,4.7f), new Vector2(19.4f,4.7f) };
        internal static readonly Vector2[] Lamps = { new Vector2(11.4f,-1), new Vector2(14,3.7f),
            new Vector2(20.3f,3.7f), new Vector2(22.6f,-1.4f), new Vector2(27,2.8f) };
        internal static readonly Vector2[] Trees = {new Vector2(11,-4.8f),new Vector2(16.6f,-5.4f),
            new Vector2(21.7f,-4.7f),new Vector2(11.5f,5.55f),new Vector2(22,5.7f),new Vector2(28.7f,5.1f)};
        internal static readonly Vector2[] Sites = { new Vector2(14,-2.35f), new Vector2(19,-2.35f),
            new Vector2(25.6f,.85f), new Vector2(15.45f,2.8f), new Vector2(12.55f,3.8f), new Vector2(27.7f,-.50f) };

        internal static float Height(float x) => 1.45f*Mathf.InverseLerp(22,26.5f,x);
        internal static Vector3 Ground(Vector2 p) => new Vector3(p.x,Height(p.x),-p.y);
        private static Vector4 Box(Vector2 center,float width,float depth) =>
            new Vector4(center.x-width,center.x+width,center.y-depth,center.y+depth);

        internal static IEnumerable<Vector4> Obstacles()
        {
            // Preserve the original yard rectangle. Only the strip through the gate joins the new land.
            yield return new Vector4(-8,7.05f,-8,-4.401f);
            yield return new Vector4(-8,7.05f,4.551f,8);
            yield return new Vector4(7.051f,9.999f,-8,.15f);
            yield return new Vector4(7.051f,9.999f,2.75f,8);
            yield return Box(Fountain,1.18f,1.18f);
            foreach(var p in Stalls) yield return Box(p,1.62f,1.03f);
            foreach(var p in Benches) yield return Box(p,.99f,.44f);
            foreach(var p in Lamps) yield return Box(p,.27f,.27f);
            foreach(var p in Trees) yield return Box(p,.40f,.40f);
            for(int i=0;i<Sites.Length;i++)
                yield return Box(Sites[i], i==(int)VillageRole.Portal ? 1.18f : i==(int)VillageRole.Board ? .72f : .35f,
                    i==(int)VillageRole.Portal ? .44f : .34f);
            yield return Box(new Vector2(11.4f,-5.7f),1.15f,.29f);
            yield return Box(new Vector2(20.8f,-5.7f),1.15f,.29f);
        }
    }
}
