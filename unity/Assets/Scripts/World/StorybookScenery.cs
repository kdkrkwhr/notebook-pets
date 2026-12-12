using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    // Visual dressing only. All generated coordinates are local to the same diorama as the baked NBW1 mesh.
    internal static class StorybookScenery
    {
        internal enum Finish { Timber, Meadow, Paving, Leaves }
        private static readonly int Lattice=Shader.PropertyToID("_BrushLattice");

        internal static Material Surface(Finish finish,List<Object> owned)
        {
            var material=new Material(Resources.Load<Shader>("Hideout/StorybookSurface")) { name="Storybook "+finish };
            material.SetTexture(Lattice,Resources.Load<Texture2D>("Hideout/BrushLattice"));
            material.SetFloat("_Finish",(int)finish);
            if (finish==Finish.Leaves) material.SetFloat("_Cull",(int)CullMode.Off);
            owned.Add(material);
            return material;
        }

        internal static void Mount(Transform parent, List<Object> owned, Mesh mesh, Material material, bool casts=true)
        {
            owned.Add(mesh);
            var obj=new GameObject(mesh.name);
            obj.transform.SetParent(parent,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            if (!casts) renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        internal static void Creek(Transform parent,List<Object> owned,Vector3[] vertices,Color32[] colors)
        {
            // The authored creek shares its mesh with the planks, rocks and riverbed. Recover each left/right
            // shoreline pair from the original flat turquoise surface and keep its bends and clipped ends.
            var banks=new SortedDictionary<float,Vector2>();
            for(int i=0;i<vertices.Length;i++)
            {
                var p=vertices[i];
                var c=colors[i];
                if (c.r!=116 || c.g!=165 || c.b!=160 || Mathf.Abs(p.y-.021f)>.001f) continue;
                banks.TryGetValue(p.z,out var span);
                if (span==Vector2.zero) span=new Vector2(p.x,p.x);
                banks[p.z]=new Vector2(Mathf.Min(span.x,p.x),Mathf.Max(span.y,p.x));
            }
            if (banks.Count<2) return;
            var positions=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new List<int>();
            foreach(var bank in banks)
            {
                int k=positions.Count;
                positions.Add(new Vector3(bank.Value.x,.046f,bank.Key));
                positions.Add(new Vector3(bank.Value.y,.046f,bank.Key));
                uv.Add(new Vector2(0,-bank.Key));
                uv.Add(new Vector2(1,-bank.Key));
                if(k==0) continue;
                triangles.Add(k-2); triangles.Add(k); triangles.Add(k-1);
                triangles.Add(k); triangles.Add(k+1); triangles.Add(k-1);
            }
            var mesh=new Mesh { name="Creek current" };
            mesh.SetVertices(positions); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0);
            mesh.UploadMeshData(true);
            var water=new Material(Resources.Load<Shader>("Hideout/StorybookCreek"));
            water.SetTexture(Lattice,Resources.Load<Texture2D>("Hideout/BrushLattice"));
            owned.Add(water);
            Mount(parent,owned,mesh,water,false);
        }

        private static Color Ink(byte r,byte g,byte b) => new Color32(r,g,b,255);
        private static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        private static readonly Color DeepLeaf=Ink(64,109,82), Sage=Ink(115,155,97),
            SunLeaf=Ink(169,183,99), Reed=Ink(133,151,85), Butter=Ink(244,200,112), Ivory=Ink(245,227,184),
            Coral=Ink(196,108,102), Berry=Ink(149,77,77), Bark=Ink(118,87,62), Brass=Ink(187,145,79);
        [Serializable] private sealed class HousingMask { public string[] yard=null; }

        internal static void PlantYard(Transform parent,List<Object> owned,Material timber)
        {
            var planting=new Planting(7601);
            var mask=JsonUtility.FromJson<HousingMask>(Resources.Load<TextAsset>("Hideout/HousingGrid").text).yard;
            bool ClearOfFurniture(Vector3 point)
            {
                // Reserve a whole tuft (including the outer mushroom) around each placeable cell.
                // The notebook's Z axis is mirrored when it is drawn.
                const float radius=.34f;
                var cell=V((point.x+7)*2,0,(-point.z+4.5f)*2);
                for(int z=Mathf.Max(0,Mathf.FloorToInt(cell.z-radius*2));z<=Mathf.Min(mask.Length-1,Mathf.FloorToInt(cell.z+radius*2));z++)
                    for(int x=Mathf.Max(0,Mathf.FloorToInt(cell.x-radius*2));x<=Mathf.Min(mask[z].Length-1,Mathf.FloorToInt(cell.x+radius*2));x++)
                        if(mask[z][x]=='1') return false;
                return Mathf.Abs(point.x)<7.43f && Mathf.Abs(point.z)<4.87f;
            }
            // Pockets at fence feet, conifer roots, the reading bench and the outside bends of the stream.
            // Sparse stretches of grass between pockets keep the approach to the bridge and door readable.
            foreach(var patch in new[] {
                V(-5.00f,.02f,3.62f),V(-4.95f,.02f,4.42f),V(-.10f,.02f,4.36f),V(1.72f,.02f,3.83f),
                V(-5.05f,.02f,-2.59f),V(-5.08f,.02f,-.77f),V(-1.54f,.02f,-4.70f),V(3.06f,.02f,-4.7f),
                V(-4.86f,.02f,.31f),V(.82f,.02f,-.19f)})
                planting.Border(patch,.69f,.36f,ClearOfFurniture);
            foreach(var bank in new[]{V(3.35f,.02f,.71f),V(3.85f,.02f,-3.6f),V(6.04f,.02f,-3.45f),V(6.04f,.02f,3.65f)})
                planting.Border(bank,.18f,.42f,ClearOfFurniture);
            planting.Vine(V(-6.27f,.11f,4.02f),V(-4.78f,.92f,4.00f),10,false);
            planting.Vine(V(1.11f,.11f,4.03f),V(2.86f,.91f,4.00f),13,false);
            planting.Vine(V(.48f,.16f,-.62f),V(.82f,2.79f,-.69f),16,true);
            planting.Vine(V(.72f,1.84f,-.69f),V(-.79f,2.37f,-.68f),11,true);
            planting.Render(parent,owned,timber,"Cottage garden");
        }

        internal static void PlantVillage(Transform parent,List<Object> owned,Material timber)
        {
            var planting=new Planting(3574);
            // A low understory follows existing edges and objects. The two long approaches, plaza and portal stay open.
            foreach(var site in new[] { new Vector2(11.0f,-5.6f),new Vector2(16.6f,-5.87f),new Vector2(21.7f,-5.35f),
                new Vector2(24.2f,-5.85f),new Vector2(28.8f,-5.21f),new Vector2(11.2f,5.95f),
                new Vector2(14.4f,6.23f),new Vector2(19.1f,6.31f),new Vector2(22.3f,6.31f),new Vector2(28.3f,5.94f) })
            {
                var p=VillageLayout.Ground(site);
                planting.Border(p,.97f,.38f,null,true);
            }
            foreach(float x in new[]{11.4f,20.8f})
            {
                var p=VillageLayout.Ground(new Vector2(x,-5.7f));
                planting.Vine(p+V(-1,.13f,.14f),p+V(.82f,.61f,.13f),12,false);
            }
            var gate=VillageLayout.Ground(new Vector2(8.1f,1.43f));
            planting.Vine(gate+V(-.14f,.16f,1.22f),gate+V(-.14f,1.56f,1.21f),10,false);
            planting.Render(parent,owned,timber,"Market borders");
        }

        internal static void Cabin(Transform parent,List<Object> owned,Material timber)
        {
            // A dyer's rack on the empty wall right of the drawing. All pieces sit against the back wall.
            var p=new Planting(117);
            var m=p.hardscape;
            var shelf = AtelierRoom.Shelf;
            m.Block(shelf+V(3.63f,1.90f,3.05f),1.08f,.075f,.31f,Bark);
            foreach(float x in new[]{3.24f,3.98f})
                m.Limb(shelf+V(x,1.71f,3.18f),shelf+V(x,1.87f,2.93f),.053f,.80f,Brass,5);
            for(int i=0;i<3;i++)
            {
                var foot=shelf+V(3.28f+i*.32f,1.94f,3.02f);
                float h=i==1?.26f:.20f;
                Color glaze=i==0?Ink(66,126,125):i==1?Ink(163,108,84):Ink(112,146,125);
                m.Prism(foot+Vector3.up*h*.42f,.17f,h*.84f,.17f,glaze,9,1.06f);
                m.Prism(foot+Vector3.up*h*.92f,.18f,h*.17f,.18f,glaze,9,.62f);
                m.Prism(foot+Vector3.up*(h+.017f),.12f,.043f,.12f,Brass,9);
                m.Block(foot+V(0,h*.45f,-.083f),.074f,.064f,.008f,Ivory);
            }
            // Sprigs tied to twine hang below the shelf in three uneven bunches.
            for(int i=0;i<3;i++)
            {
                var peg=shelf+V(3.32f+.27f*i,1.89f,2.92f);
                var tie=peg+V(.021f,-.10f-.035f*(i%2),-.015f);
                m.Limb(peg,tie,.014f,.9f,Brass,4);
                for(int j=0;j<4;j++)
                {
                    var tip=tie+V((j-1.5f)*.058f,-.19f-.042f*(j%3),-.025f);
                    m.Limb(tie,tip,.013f,.55f,Reed,4);
                    p.Leaf(tip, V((j-1.5f)*.045f,-.11f,-.036f),.032f,
                        i==1?Berry:Sage,i==1?Coral:SunLeaf,0);
                }
            }
            // A trailing pothos comes from the pot already on the top shelf.
            p.Vine(AtelierRoom.Bedside+V(-1.02f,2.58f,2.61f),AtelierRoom.Bedside+V(-1.38f,1.91f,2.33f),8,false,true);
            p.Render(parent,owned,timber,"Pigment shelf and dried herbs");
        }

        private sealed class Planting
        {
            internal readonly DungeonMesh hardscape=new DungeonMesh();
            private readonly List<Vector3> positions=new List<Vector3>(),normals=new List<Vector3>();
            private readonly List<Vector2> wind=new List<Vector2>();
            private readonly List<Color32> colors=new List<Color32>();
            private readonly List<int> indices=new List<int>();
            private readonly System.Random rng;
            public Planting(int seed) => rng=new System.Random(seed);
            private float R(float min,float max) => Mathf.Lerp(min,max,(float)rng.NextDouble());
            private Vector3 Radial(float angle) => V(Mathf.Cos(angle),0,Mathf.Sin(angle));

            // A folded, tapered leaf made of five vertices. The ridge and the pigment gradient read at diorama scale.
            internal void Leaf(Vector3 root,Vector3 delta,float width,Color shade,Color tip,float bend)
            {
                int k=positions.Count;
                var side=Vector3.Cross(Vector3.up,delta).normalized*width;
                if(side.sqrMagnitude<.000001f) side=Vector3.right*width;
                var mid=root+delta*.51f;
                float phase=root.x*4.14f-root.z*1.31f;
                void Add(Vector3 at,Color color,float weight,Vector3 normal)
                {
                    positions.Add(at); normals.Add(normal.normalized); wind.Add(new Vector2(phase,bend*weight)); colors.Add(color);
                }
                var slope=Vector3.up+delta.normalized*.27f;
                Add(root,shade,0,slope); Add(mid-side,Color.Lerp(shade,tip,.40f),.35f,slope-side.normalized*.31f);
                Add(mid+Vector3.up*width*.49f,Color.Lerp(shade,tip,.78f),.41f,slope);
                Add(mid+side,Color.Lerp(shade,tip,.65f),.36f,slope+side.normalized*.31f); Add(root+delta,tip,1,slope);
                indices.Add(k);indices.Add(k+1);indices.Add(k+2); indices.Add(k);indices.Add(k+2);indices.Add(k+3);
                indices.Add(k+1);indices.Add(k+4);indices.Add(k+2); indices.Add(k+2);indices.Add(k+4);indices.Add(k+3);
            }

            private void Tuft(Vector3 root,float size,bool broad)
            {
                float spin=R(0,6.28f);
                int blades=broad?7:5;
                for(int i=0;i<blades;i++)
                {
                    var dir=Radial(spin+i*2.40f);
                    float h=size*R(.57f,1.15f);
                    var foot=root+dir*R(.012f,.043f);
                    var end=dir*h*(broad?.83f:R(.36f,.82f))+Vector3.up*h;
                    var tint=Color.Lerp(Sage,SunLeaf,R(.04f,.84f));
                    Leaf(foot,end,h*(broad?.16f:.08f),Color.Lerp(DeepLeaf,Reed,R(0,.35f)),tint,h*.24f);
                }
            }

            private void Daisy(Vector3 foot,float h,Color petal)
            {
                var top=foot+V(.025f,h,0);
                hardscape.Limb(foot,top,.015f,.61f,Sage,4);
                Leaf(foot+Vector3.up*h*.31f,V(-.055f,.06f,.02f),.018f,DeepLeaf,Sage,0);
                float spin=R(0,6.28f);
                for(int i=0;i<6;i++)
                    Leaf(top,Radial(spin+i*Mathf.PI/3)*.071f+Vector3.up*.019f,.029f,
                        Color.Lerp(petal,Butter,.39f),petal,0);
                hardscape.Prism(top+Vector3.up*.011f,.055f,.033f,.055f,Butter,6,.48f);
            }

            private void Stones(Vector3 p,float scale)
            {
                for(int j=0;j<3;j++)
                {
                    var q=p+V(R(-.13f,.13f),0,R(-.08f,.08f));
                    float d=scale*R(.48f,1f);
                    var tone=Color.Lerp(Ink(133,144,132),Ink(187,175,149),R(0,1));
                    hardscape.Prism(q+Vector3.up*(d*.11f),d,d*.24f,d*.72f,tone,7,1.13f);
                    hardscape.Prism(q+Vector3.up*(d*.29f),d*1.13f,d*.15f,d*.81f,Color.Lerp(tone,Ivory,.13f),7,.57f);
                }
            }

            private void Mushrooms(Vector3 p)
            {
                for(int j=0;j<3;j++)
                {
                    float h=R(.095f,.19f);
                    var foot=p+V(.10f*j,0,R(-.06f,.06f));
                    var cap=foot+Vector3.up*h;
                    hardscape.Prism(foot+Vector3.up*h*.5f,h*.31f,h,h*.31f,Ivory,6,.74f);
                    hardscape.Prism(cap,h*1.14f,h*.18f,h*1.14f,Ink(211,161,121),8,1.15f);
                    hardscape.Prism(cap+Vector3.up*h*.26f,h*1.31f,h*.34f,h*1.31f,Coral,8,.40f);
                    hardscape.Prism(cap+V(-.005f,h*.45f,0),h*.22f,h*.03f,h*.22f,Ivory,5);
                }
            }

            internal void Border(Vector3 center,float rx,float rz,Func<Vector3,bool> permits,bool village=false)
            {
                for(int j=0;j<24;j++)
                {
                    float a=R(0,6.283f),r=Mathf.Sqrt(R(0,1));
                    var p=center+V(rx*r*Mathf.Cos(a),0,rz*r*Mathf.Sin(a));
                    if(village) p.y=VillageLayout.Height(p.x)+.012f;
                    if(permits!=null && !permits(p)) continue;
                    if(j==2) Stones(p,.23f);
                    else if(j==4) Mushrooms(p);
                    else if(j%7==0) Daisy(p,R(.16f,.26f),j%2==0?Ivory:Coral);
                    else Tuft(p,R(.12f,.30f)*(1-.33f*r),j%4==0);
                }
            }

            internal void Vine(Vector3 start,Vector3 end,int steps,bool bloom,bool indoor=false)
            {
                var previous=start;
                float wobble=R(0,5);
                for(int i=1;i<=steps;i++)
                {
                    float f=(float)i/steps;
                    var point=Vector3.Lerp(start,end,f)+
                        V(.067f*Mathf.Sin(i*1.10f+wobble),.074f*Mathf.Sin(i*.73f+wobble),-.020f*Mathf.Sin(i*.8f));
                    hardscape.Limb(previous,point,.025f-f*.011f,.83f,Bark,5);
                    float side=i%2==0?1:-1;
                    for(int j=0;j<2;j++)
                    {
                        var direction=V(side*R(.105f,.21f),R(.055f,.14f)*(j==0?1:-1),-.060f);
                        Leaf(point,direction,.056f,DeepLeaf,Color.Lerp(Sage,SunLeaf,R(.02f,.75f)),indoor?0:.016f);
                    }
                    if(bloom && i%4==1)
                    {
                        hardscape.Prism(point+V(0,.008f,-.05f),.128f,.077f,.12f,Coral,7,.66f);
                        hardscape.Prism(point+V(.006f,.048f,-.060f),.078f,.04f,.081f,Ivory,6,.65f);
                    }
                    previous=point;
                }
            }

            internal void Render(Transform parent,List<Object> owned,Material timber,string label)
            {
                Mount(parent,owned,hardscape.Bake(label+" details"),timber);
                var mesh=new Mesh { name=label+" foliage" };
                mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetColors(colors);
                mesh.SetUVs(0,wind); mesh.SetTriangles(indices,0);
                var bounds=mesh.bounds; bounds.Expand(.17f); mesh.bounds=bounds;
                mesh.UploadMeshData(true);
                Mount(parent,owned,mesh,Surface(Finish.Leaves,owned),false);
            }
        }
    }
}
