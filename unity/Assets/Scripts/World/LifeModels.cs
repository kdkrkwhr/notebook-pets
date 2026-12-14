using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    // One batch per moving part, shared materials per set. No colliders or scene assets.
    internal sealed class LifeModels : System.IDisposable
    {
        private readonly List<Object> owned = new List<Object>();
        private readonly Material paint;
        private Material light;
        internal readonly Transform Root;
        internal static Vector3 P(float x, float y, float z) => new Vector3(x,y,z);
        internal static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        internal static readonly Color Ink = C(0x453246), Walnut = C(0x794541), Oak = C(0xb46a44),
            Honey = C(0xe5a262), Brass = C(0xffbd50), Flame = C(0xffed9a), Ivory = C(0xffecc2),
            Rose = C(0xd75052), Mint = C(0x65cbb1), Pine = C(0x29796a), Marine = C(0x43568a),
            Snow = C(0xe9fcff), Ice = C(0x87d8fa), Lilac = C(0xba96ee), Leaf = C(0x8fca58);
        internal static readonly Color[] Tints = { Rose, Brass, Pine, Lilac, Marine, Honey, Mint };

        internal LifeModels(Transform parent, string label)
        {
            Root = new GameObject(label).transform;
            Root.SetParent(parent,false);
            paint = StorybookScenery.Surface(StorybookScenery.Finish.Timber,owned);
        }

        internal Transform Piece(string label, DungeonMesh model, Vector3 at, bool glow = false, Transform parent = null)
        {
            var part = new GameObject(label);
            part.transform.SetParent(parent ? parent : Root,false);
            part.transform.localPosition = at;
            var mesh = model.Bake(label);
            owned.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            if (glow && !light)
            {
                light = Scenery.Paint();
                owned.Add(light);
            }
            renderer.sharedMaterial = glow ? light : paint;
            if (glow) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part.transform;
        }

        // Each contact patch is one quad. A scene shares the radial falloff, mesh and material.
        internal void ContactShadows(params (Vector3 point,float x,float z)[] shadows)
        {
            var vertices=new Vector3[shadows.Length*4];
            var coords=new Vector2[vertices.Length];
            var triangles=new int[shadows.Length*6];
            int v=0,t=0;
            foreach(var (point,x,z) in shadows)
            {
                vertices[v]=point+P(-x,0,-z);
                vertices[v+1]=point+P(-x,0,z);
                vertices[v+2]=point+P(x,0,z);
                vertices[v+3]=point+P(x,0,-z);
                coords[v]=Vector2.zero;
                coords[v+1]=Vector2.up;
                coords[v+2]=Vector2.one;
                coords[v+3]=Vector2.right;
                triangles[t++]=v;
                triangles[t++]=v+1;
                triangles[t++]=v+2;
                triangles[t++]=v;
                triangles[t++]=v+2;
                triangles[t++]=v+3;
                v+=4;
            }
            var mesh=new Mesh { name="Contact shadows",vertices=vertices,uv=coords,triangles=triangles };
            var shadow=new Material(Resources.Load<Shader>("Hideout/PetContactShadow"));
            shadow.color=new Color(.16f,.07f,.12f,.47f);
            owned.Add(shadow);
            mesh.UploadMeshData(true);
            StorybookScenery.Mount(Root,owned,mesh,shadow,false);
        }

        public void Dispose()
        {
            if (Root) { Root.gameObject.SetActive(false); Object.Destroy(Root.gameObject); }
            foreach (var item in owned) if (item) Object.Destroy(item);
            owned.Clear();
        }

        internal static void Star(DungeonMesh m, Vector3 p, float r, Color color)
        {
            for (int i=0;i<5;i++)
            {
                float a = i*Mathf.PI*.4f;
                var d = P(Mathf.Sin(a), Mathf.Cos(a), 0);
                m.Limb(p+d*.12f*r,p+d*r,.67f*r,.045f,color,5);
            }
            m.Gem(p,r*.84f,r*.87f,r*.66f,color);
        }

        internal static void Ring(DungeonMesh m, Vector3 p, float radius, float thickness,
            Color color, int sections = 24, bool upright = false)
        {
            var a = p + Vector3.right*radius;
            for (int i=1;i<=sections;i++)
            {
                float t = i*Mathf.PI*2/sections, h = radius*Mathf.Sin(t);
                var b = p + P(radius*Mathf.Cos(t),upright?h:0,upright?0:h);
                m.Limb(a,b,thickness,1,color,5);
                a = b;
            }
        }

        internal static void Bloom(DungeonMesh m, Vector3 p, float r, Color petals)
        {
            for (int i=0;i<5;i++)
            {
                float a = i*Mathf.PI*.4f;
                m.Gem(p+P(Mathf.Cos(a),.36f*Mathf.Sin(a),Mathf.Sin(a))*r*.64f,r,.52f*r,r,petals);
            }
            m.Gem(p+P(0,.24f,-.18f)*r,r*.87f,r*.8f,r*.87f,Brass);
        }

        internal static void Book(DungeonMesh m,Vector3 p,float scale)
        {
            for (int i=-1;i<=1;i+=2)
            {
                var rot = Quaternion.Euler(0,0,12*i);
                void Page(float x,float y,float z,float w,float h,float d,Color tint) =>
                    m.Form(p+rot*P(x*i,y,z)*scale, P(w,h,d)*scale,tint,4,1,1,rot);
                Page(.245f,0,0,.50f,.055f,.66f, Pine);
                Page(.24f,.062f,0,.46f,.075f,.59f,Ivory);
                Page(.236f,.113f,0,.45f,.022f,.575f,Snow);
                for (int j=0;j<4;j++) Page(.23f,.129f,.18f-j*.107f,j==0?.22f:.32f,.012f,.026f,j==0?Rose:Honey);
            }
            m.Block(p+P(-.05f,.125f,-.21f)*scale,.064f*scale,.018f*scale,.35f*scale,Rose);
        }

        internal static void Lantern(DungeonMesh g, Vector3 p, float s, Color shade)
        {
            g.Prism(p+Vector3.up*.07f*s,.42f*s,.14f*s,.42f*s,Ink,8,.84f);
            g.Prism(p+Vector3.up*.34f*s,.34f*s,.45f*s,.34f*s,shade,8);
            for (int i=0;i<4;i++)
                g.Block(p+P(i%2==0?-.13f:.13f,.33f,i<2?-.13f:.13f)*s,.035f*s,.47f*s,.035f*s,Walnut);
            g.Prism(p+Vector3.up*.64f*s,.55f*s,.20f*s,.55f*s,Pine,8,.24f);
            g.Gem(p+Vector3.up*.77f*s,.13f*s,.13f*s,.13f*s,Brass);
        }
    }
}
