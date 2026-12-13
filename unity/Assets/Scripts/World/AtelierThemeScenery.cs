using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    // A child of the yard in the same coordinate system as Scenery. No collider,
    // save, or independent clock. The source vertex buffers are read only once,
    // before the original meshes become GPU-only.
    internal sealed class AtelierThemeScenery : MonoBehaviour
    {
        private readonly List<Object> owned = new List<Object>();
        private readonly Dictionary<string, GameObject> decorations = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Texture2D> stamps = new Dictionary<string, Texture2D>();
        private readonly System.Random rng = new System.Random(337);
        private DungeonMesh snow = new DungeonMesh(), panes = new DungeonMesh();
        private Transform root;
        private Material paint, shine, glass, wash;
        private MeshRenderer field, windows;
        private GameObject dressing;
        private Transform wheel, shimmer;
        private Light porch;
        private AtelierMotes sparks, weather;
        private Camera view;
        private float nextBurst, nextWisp, night;
        private bool prime;
        internal string ActiveId { get; private set; }
        internal bool Dressed => dressing && dressing.activeInHierarchy;
        internal int WeatherCount => weather ? weather.Count : 0;
        internal int AccentCount => sparks ? sparks.Count : 0;
        private static readonly Color Snow = C(229,244,255), Ice = C(156,211,237), Frost = C(195,229,249);
        private static readonly Color Copper = C(166,91,48), Gold = C(247,188,85);
        private static readonly Vector3 Up = Vector3.up;
        private static readonly Vector3 Plaza = VillageLayout.Ground(VillageLayout.Fountain);
        private static Color C(byte r,byte g,byte b) => new Color32(r,g,b,255);
        private static Vector3 P(float x,float y,float z) => new Vector3(x,y,z);
        private static Vector3 Radial(float t) => P(Mathf.Cos(t),0,Mathf.Sin(t));
        private float Pick(float a, float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());

        internal void ReadSurface(string path, Vector3[] p, Vector3[] normals, Color32[] colors, int[] indices)
        {
            if (path.Contains("/금박 천 표지 지붕/") && p.Length == 4)
            {
                BookCover(p, normals[0]);
                return;
            }

            bool pine = path.Contains("/침엽수/");
            bool tree = pine || path.Contains("/열매나무/");
            bool glassWall = path.Contains("/회벽과 목재 골조/") || path.Contains("/현관/") || path.Contains("/현관등/");
            if (!tree && !glassWall) return;
            // Shared positions on the downward-facing skirt identify the outer
            // needles of every tier. Tuck only that edge under the green rim.
            var fringe = pine ? new HashSet<Vector3>() : null;
            if (pine) for (int i=0;i<p.Length;i++) if(normals[i].y<0) fringe.Add(p[i]);
            for (int k=0;k<indices.Length;k+=3)
            {
                int a=indices[k], b=indices[k+1], c=indices[k+2];
                var pigment=colors[a];
                if (glassWall)
                {
                    // Glaze the warm panes using the exact triangle silhouettes.
                    // Original wooden mullions remain in front of the glass.
                    if (pigment.r < 232 || pigment.g < 191 || pigment.b > 142) continue;
                    var n = normals[a]*.009f;
                    panes.Face(p[a]+n,p[b]+n,p[c]+n,C(255,111,19));
                    continue;
                }
                if (pigment.g <= pigment.r || normals[a].y+normals[b].y+normals[c].y < .43f) continue;
                if (!pine && Mathf.Min(normals[a].y, Mathf.Min(normals[b].y,normals[c].y)) < -.05f) continue;
                Vector3 Crust(int i)
                {
                    var v=p[i];
                    float scallop=.5f+.5f*Mathf.Sin(v.x*9+v.z*5);
                    float mask = pine ? (fringe.Contains(v) ? 0 : 1)
                        : Mathf.InverseLerp(.2f,.64f,normals[i].y);
                    // Recess the edge into the foliage instead of creating an
                    // exposed white seam on the lower side of the branch.
                    var inset = Vector3.ProjectOnPlane(normals[i],Up) * ((1-mask)*(pine ? .09f : .055f));
                    return v - inset + Up*Mathf.Lerp(-.018f-.018f*scallop,.076f+.037f*scallop,mask);
                }
                float t = Mathf.Clamp01((normals[a].y+normals[b].y+normals[c].y)*.43f);
                snow.Face(Crust(a),Crust(b),Crust(c),Color.Lerp(Frost,Snow,t));
            }
        }

        private void BookCover(Vector3[] p, Vector3 normal)
        {
            // The two covers have opposite UV directions. Trim the snowy band
            // around the stamped emblem and leave gold foil along both edges.
            bool reverse = p[0].y < p[1].y;
            Vector3 Surface(float u,float v)
            {
                u=reverse ? 1-u : u;
                return Vector3.Lerp(Vector3.Lerp(p[0],p[1],u), Vector3.Lerp(p[2],p[3],u),v);
            }
            for (int edge=0;edge<2;edge++)
            {
                Vector3 Edge(int i,int band)
                {
                    float v = .024f + .952f*i/46;
                    float wobble=.034f*Mathf.Sin(v*19+edge)+.018f*Mathf.Sin(v*37)+.008f*Mathf.Cos(v*93);
                    float depth = .16f+.17f*Mathf.Pow(Mathf.Abs(v*2-1),3)+wobble;
                    float u = band==0 ? .019f : band==1 ? depth*.67f : depth;
                    return Surface(edge==0 ? u : 1-u,v)+normal*(band==1 ? .095f : .047f);
                }
                for (int i=0;i<46;i++)
                {
                    for (int band=0;band<3;band++)
                    {
                        var a=Edge(i,band); var b=Edge(i+1,band);
                        var c=band==2 ? a-normal*.052f : Edge(i,band+1);
                        var d=band==2 ? b-normal*.052f : Edge(i+1,band+1);
                        var tint=band==2 ? Ice : band==1 ? Frost : Snow;
                        snow.Sheet(a,b,c,tint);
                        snow.Sheet(b,d,c,tint);
                        if (band!=0) continue;
                        snow.Sheet(a,b,a-normal*.052f,Frost);
                        snow.Sheet(b,b-normal*.052f,a-normal*.052f,Frost);
                    }
                }
            }
        }

        internal void SnowCap(Vector3 top, Vector3 a, Vector3 b, Vector3 outerA, Vector3 outerB)
        {
            Vector3 Rim(Vector3 inner, Vector3 outer) =>
                Vector3.Lerp(inner,outer,.31f+.18f*Mathf.Sin(outer.x*7f+outer.z*4f)) + Up*.045f;
            var r=Rim(a,outerA); var s=Rim(b,outerB);
            a+=Up*.067f; b+=Up*.067f;
            snow.Face(top+Up*.085f,a,b,Snow);
            snow.Face(r,b,a,Frost);
            snow.Face(r,s,b,Frost);
            snow.Face(r,r-Up*.051f,s,Ice);
            snow.Face(s,r-Up*.051f,s-Up*.051f,Ice);
        }

        private T Own<T>(T asset) where T : Object
        {
            owned.Add(asset);
            return asset;
        }

        private static GameObject Group(Transform parent, string label)
        {
            var part = new GameObject(label) { layer=parent.gameObject.layer };
            part.transform.SetParent(parent,false);
            return part;
        }

        private MeshRenderer Display(Transform parent,string label, Mesh mesh, Material material)
        {
            var part = Group(parent,label);
            part.AddComponent<MeshFilter>().sharedMesh=Own(mesh);
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=true;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return renderer;
        }

        private void Bind()
        {
            root=Group(transform,"Notebook scenery").transform;
            paint=Own(Scenery.Paint());
            wash=Own(Scenery.Paint());
            Scenery.Transparent(wash);
            wash.renderQueue=(int)RenderQueue.Transparent-12;
            field=Display(root,"Meadow tones",Field(),wash);
            shine=Own(new Material(Resources.Load<Shader>("Hideout/EvolutionGlow")));
            glass=Own(new Material(shine));
            windows=Display(root,"Lantern panes",panes.Bake("Warm cabin glass"),glass);
            panes=null;
            porch=Group(root,"Porch light").AddComponent<Light>();
            porch.type=LightType.Point;
            porch.transform.localPosition=P(-3.66f,1.7f,-1.16f);
            porch.range=4.8f;
            porch.shadows=LightShadows.None;
            porch.cullingMask=1<<gameObject.layer;
            sparks=AtelierMotes.Create(root,"Garden lights",132,true);
            weather=AtelierMotes.Create(root,"Outdoor weather",440,true,Stamp("icekingdom"));
        }

        // A thin, vertex-painted wash over the grass only. The channel remains
        // cut out, stones and bridge stay above it, the hill shares the path slope.
        private static Mesh Field()
        {
            var points=new List<Vector3>();
            var colors=new List<Color32>();
            var faces=new List<int>();
            void Strip(float left,float right,float start,float end,int columns,int rows,int bank=0)
            {
                for(int j=0;j<=rows;j++)
                {
                    float z=Mathf.Lerp(start,end,(float)j/rows);
                    float a=bank==1 ? HideoutPaths.CreekPoint(z,1,0).x : left;
                    float b=bank==-1 ? HideoutPaths.CreekPoint(z,0,0).x : right;
                    for(int i=0;i<=columns;i++)
                    {
                        float x=Mathf.Lerp(a,b,(float)i/columns);
                        var q=VillageLayout.Ground(new Vector2(x,z));
                        float grain=Mathf.PerlinNoise(x*.79f+12,z*.75f+9);
                        float weight=.72f+.32f*Mathf.SmoothStep(0,1,grain);
                        float edge=Mathf.Min(Mathf.Min(i,columns-i),Mathf.Min(j,rows-j));
                        if (bank!=0 && edge == 0) weight*=.65f;
                        float v=.91f+.09f*grain;
                        colors.Add(new Color(v,v,1,weight));
                        int id=points.Count;
                        points.Add(q+Up*(bank!=0 ? .012f : .006f));
                        if (j==0 || i==0) continue;
                        faces.Add(id-columns-2); faces.Add(id-columns-1); faces.Add(id);
                        faces.Add(id-columns-2); faces.Add(id); faces.Add(id-1);
                    }
                }
            }
            Strip(-7.53f,0,-4.96f,4.96f,35,35,-1);
            Strip(0,7.53f,-4.96f,4.96f,9,35,1);
            Strip(7.57f,9.7f,-.08f,2.98f,6,8);
            Strip(9.7f,22,-6.60f,7.60f,30,34);
            Strip(22,26.5f,-6.60f,7.60f,12,34);
            Strip(26.5f,30.6f,-6.60f,7.60f,10,34);
            var mesh=new Mesh { name="Bank and meadow overlay" };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal void ApplyTheme(AtelierWorldTheme theme,Camera camera)
        {
            view=camera;
            if (!root) Bind();
            if (ActiveId != theme.Id)
            {
                if (dressing) dressing.SetActive(false);
                ActiveId=theme.Id;
                if (!decorations.TryGetValue(ActiveId,out dressing))
                {
                    dressing=Group(root,"Garden "+ActiveId);
                    decorations.Add(ActiveId,dressing);
                    Decorate(dressing.transform);
                }
                dressing.SetActive(true);
                ClearWeather();
                weather.SetSprite(Stamp(ActiveId));
            }
            night=theme.Light.Night;
            float glow=theme.Glow;
            windows.enabled=porch.enabled=glow>.001f;
            porch.intensity=glow*5.75f;
            porch.color=theme.Lantern;
            glass.SetFloat("_Strength",glow*1.55f);
            shine.SetFloat("_Strength",ActiveId=="night" ? night*1.14f : .70f+night*.65f);
            field.enabled=theme.Ground.a>.001f;
            if (field.enabled) wash.SetColor("_Tint",theme.Ground);
        }

        private void Decorate(Transform parent)
        {
            if (ActiveId=="notebook") return;
            var shapes = ActiveId=="icekingdom" ? snow : new DungeonMesh();
            var glow=new DungeonMesh();
            switch(ActiveId)
            {
                case "night":
                    Moonlight(glow);
                    Display(parent,"Pools of light",LanternPools(),shine);
                    break;
                case "icekingdom": Winter(shapes,glow); snow=null; break;
                case "hellgate": Embers(shapes,glow); break;
                case "dreamforest": Flowers(shapes,glow); break;
                case "sunkenpalace": Reef(parent,shapes,glow); break;
                case "clockworkcity": Clock(parent,shapes,glow); break;
            }
            if (ActiveId!="night") Display(parent,"Garden relief",shapes.Bake("Details "+ActiveId),paint);
            Display(parent,"Garden accents",glow.Bake("Highlights "+ActiveId),shine);
        }

        private static void Moonlight(DungeonMesh glow)
        {
            // A cool reflected edge on the brass binding. The moon and the
            // highlights extinguish together in a daytime F6 preview.
            glow.Limb(P(-2,5.16f,-.81f),P(-2,5.16f,3.73f),.016f,1,new Color(.19f,.49f,1f,.42f));
            foreach (var side in new[]{-1,1})
                glow.Limb(P(-2+side*.137f,5.02f,-.815f),P(-2+side*3.38f,2.856f,-.815f),
                    .014f,1,new Color(.22f,.52f,1f,.33f));

            glow.Prism(Plaza+Up*.43f,1.85f,.012f,1.85f,new Color(.38f,.68f,1,.29f),24);
            glow.Prism(Plaza+Up*1.15f,1.05f,.012f,1.05f,new Color(.52f,.81f,1,.42f),20);
        }

        private static Mesh LanternPools()
        {
            var vertices=new List<Vector3>();
            var colors=new List<Color32>();
            var faces=new List<int>();
            foreach (var site in VillageLayout.Lamps)
            {
                const int sides=36;
                for(int band=0;band<=5;band++)
                {
                    float t=band/5f;
                    for(int i=0;i<=sides;i++)
                    {
                        var direction=Radial(i*2*Mathf.PI/sides);
                        var v=site+new Vector2(direction.x,direction.z)*(1.47f*t);
                        int k=vertices.Count;
                        vertices.Add(VillageLayout.Ground(v)+Up*.061f);
                        colors.Add(new Color(1,.47f,.081f,.29f*Mathf.Pow(1-t*t,3)));
                        if (band==0 || i==0) continue;
                        faces.Add(k); faces.Add(k-1); faces.Add(k-1-sides);
                        faces.Add(k-1); faces.Add(k-2-sides); faces.Add(k-1-sides);
                    }
                }
            }
            var mesh=new Mesh { name="Soft lantern halos" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces,0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static void Winter(DungeonMesh shapes,DungeonMesh glow)
        {
            for(int j=0;j<32;j++)
            {
                var rim=Plaza+Radial(j*Mathf.PI/16)*.992f+Up*.418f;
                shapes.Gem(rim,.27f,.083f+.019f*Mathf.Sin(j),.27f,Snow);
            }
            foreach(var lamp in VillageLayout.Lamps)
                shapes.Prism(VillageLayout.Ground(lamp)+Up*2.265f,.42f,.148f,.42f,Snow,8,.29f);
            for(int i=0;i<46;i++)
            {
                float z=-4.7f+i*.208f;
                if(z>.68f && z<2.04f) continue;
                int side=i%2;
                var p=HideoutPaths.CreekPoint(z,side,.034f);
                shapes.Gem(p,.62f+.22f*Mathf.Cos(i*2.32f),.14f,.75f,Frost);
                shapes.Gem(p+P((side==0?-1:1)*.13f,.04f,.10f),.48f,.13f,.62f,Snow);
            }
            foreach(var p in Borders())
                for(int j=-1;j<=1;j++)
                {
                    float h=j==0?.77f:.48f;
                    var start=p+P(j*.16f,0,-j*.08f);
                    var tip=start+P(j*.105f,h,-.073f);
                    var tone=j==0 ? C(105,206,253) : Ice;
                    shapes.Limb(start,tip,.185f,.70f,tone,5);
                    shapes.Limb(tip,tip+(tip-start)*.22f,.13f,0,Snow,5);
                    glow.Limb(start,tip,.189f,.72f,new Color(.13f,.55f,.89f,.21f),5);
                }
        }

        // Original planting pockets and creek banks. Keep the entrance, signs,
        // vendor positions, village gate and route to the portal clear.
        private static IEnumerable<Vector3> Borders()
        {
            yield return P(-5.08f,.02f,-.77f);
            yield return P(.82f,.02f,-.19f);
            yield return P(-5f,.02f,3.62f);
            yield return HideoutPaths.CreekPoint(3.65f,-.02f,.02f);
            yield return HideoutPaths.CreekPoint(-1.02f,.94f,.02f);
            yield return HideoutPaths.CreekPoint(-2.93f,0,.02f);
            foreach(var tree in VillageLayout.Trees)
                yield return VillageLayout.Ground(tree)+P(.39f,.016f,-.17f);
        }
        private static void Embers(DungeonMesh shapes,DungeonMesh glow)
        {
            var rock=C(67,50,67);
            var lava=C(255,60,6);
            void Crack(Vector3 start,Vector3 end)
            {
                var bend=Vector3.Lerp(start,end,.48f)+P(.046f,0,.091f);
                shapes.Limb(start,bend,.052f,.69f,lava,4);
                shapes.Limb(bend,end,.036f,.14f,lava,4);
                glow.Limb(start,bend,.061f,.69f,lava,4);
                glow.Limb(bend,end,.042f,.14f,lava,4);
            }
            foreach(var p in Borders())
            {
                for (int j=-1;j<=1;j++)
                {
                    var foot=p+P(.2f*j,0,Mathf.Abs(j)*.07f);
                    float h=(j==0 ? .64f : .35f)+.10f*Mathf.Sin(foot.x*7);
                    shapes.Prism(foot+Up*h*.5f,.305f,h,.318f,rock,6,.84f);
                    shapes.Prism(foot+Up*h,.26f,.052f,.29f,lava,6);
                    glow.Prism(foot+Up*h,.275f,.055f,.297f,lava,6);
                    shapes.Prism(foot+Up*(h+.091f),.28f,.14f,.30f,C(93,65,76),6,.63f);
                }
                Crack(p+P(.18f,.018f,-.15f),p+P(.53f,.018f,-.34f));
            }
            for(int j=0;j<16;j++)
            {
                float a=j*Mathf.PI/8;
                var p=Plaza+Radial(a)*1.13f;
                shapes.Prism(p+Up*.121f,.32f,.23f,.30f,rock,6,.79f);
                if(j%2==0) Crack(p+Up*.064f,Plaza+Radial(a+.083f)*2.1f+Up*.066f);
                glow.Prism(p+Up*.24f,.14f,.024f,.13f,lava,6);
            }
            foreach(var site in VillageLayout.Lamps)
            {
                var basePoint=VillageLayout.Ground(site);
                shapes.Prism(basePoint+Up*.45f,.55f,.83f,.55f,rock,6,.55f);
                glow.Prism(basePoint+Up*.76f,.344f,.09f,.344f,lava,6);
                glow.Gem(basePoint+Up*2.38f,.18f,.41f,.18f,lava);
            }
        }

        private static void Flowers(DungeonMesh shapes,DungeonMesh glow)
        {
            var lilac=C(206,147,242);
            var mint=C(121,231,186);
            int group=0;
            foreach(var p in Borders())
            {
                for (int j=-1;j<=1;j++)
                {
                    float height=(j==0 ? .79f : .45f)+.13f*Mathf.Sin(p.x*8+j);
                    float r=height*.31f;
                    var foot=p+P(j*.197f,0,j==0?.134f:-.112f);
                    var tip=foot+P(j*.093f,height*.72f,0);
                    var tint=(group+j)%2==0 ? lilac : mint;
                    shapes.Limb(foot,tip,r*.65f,.62f,C(218,222,180));
                    shapes.Prism(tip+Up*r*.35f,2*r,r*.78f,2*r,tint,10,.44f);
                    shapes.Prism(tip+Up*r*.86f,r,.33f*r,r,Color.Lerp(tint,Color.white,.36f),10,.57f);
                    glow.Prism(tip,2.04f*r,.16f*r,2.04f*r,tint,10,.98f);
                    for (int i=0;i<5;i++)
                    {
                        var q=tip+Radial(i*1.257f)*r*.66f+Up*.55f*r;
                        glow.Gem(q,r*.24f,r*.20f,r*.24f,C(255,237,180));
                    }
                    for(int i=0;i<4;i++)
                    {
                        var v=Radial(i*1.57f+j)*r;
                        shapes.Leaf(foot,foot+v+Up*r*.84f,Vector3.Cross(v,Up)*.34f,Up*.056f,
                            C(88,171,117),C(63,132,115));
                    }
                }
                group++;
            }
            void Bloom(Vector3 p, float radius)
            {
                for(int i=0;i<6;i++)
                {
                    var along=Radial(i*1.0472f)*radius;
                    shapes.Leaf(p,p+along+Up*radius*.36f,Vector3.Cross(along,Up)*.38f,Up*radius*.32f,
                        C(214,165,253),C(168,111,231));
                }
                glow.Gem(p+Up*radius*.34f,radius*.61f,radius*.55f,radius*.61f,C(255,219,94));
            }
            for(int i=0;i<9;i++) Bloom(Plaza+Up*.444f+Radial(i*.698f)*.72f, .174f);
            foreach(float x in new[]{11.4f,20.8f})
                for(int j=-2;j<=2;j++)
                    Bloom(VillageLayout.Ground(new Vector2(x+j*.37f,-5.7f))+Up*.51f,.23f);
        }

        private void Reef(Transform parent,DungeonMesh shapes,DungeonMesh glow)
        {
            var coral=C(251,125,114);
            var pearl=C(244,240,198);
            int cluster=0;
            foreach (var p in Borders())
            {
                var hue=cluster++%2==0 ? coral : C(239,152,197);
                var stem=p+Up*.41f;
                shapes.Limb(p,stem,.145f,.64f,hue);
                for (int i=0;i<5;i++)
                {
                    float h=.28f+.16f*Mathf.Sin(i*3.7f+p.x);
                    var fork=Radial(i*2.4f)*.26f;
                    var joint=p+fork*.72f+Up*h;
                    var tip=p+fork+Up*(h+.31f);
                    shapes.Limb(stem-Up*.22f,joint,.094f,.85f,hue,7);
                    shapes.Limb(joint,tip,.08f,.71f,hue,7);
                    shapes.Limb(joint+Up*.11f,tip+fork*.37f-Up*.063f,.058f,.74f,hue,6);
                    shapes.Gem(tip,.083f,.103f,.083f,pearl);
                }
                var orb=p+P(-.14f,.138f,-.13f);
                shapes.Oval(orb,P(.252f,.254f,.252f),pearl,8);
                glow.Gem(orb+P(.045f,.069f,-.075f),.092f,.092f,.092f,pearl);
            }
            for(int i=0;i<24;i++)
            {
                float angle=i*Mathf.PI/12;
                var p=Plaza+Up*.42f+Radial(angle);
                shapes.Block(p,.106f,.083f,.179f,Gold,90-angle*Mathf.Rad2Deg);
                if(i%3==0) shapes.Gem(p+Up*.1f,.144f,.21f,.144f,pearl);
            }
            // A shallow caustic net on the approaching shore and plaza stones.
            // It stays attached to the diorama and moves below the feet.
            var water=new DungeonMesh();
            for(int j=0;j<2;j++)
            {
                Vector3 Glint(int row,int column)
                {
                    float x=(j==0 ? -.31f : 13.66f)+column*.60f+.155f*Mathf.Cos(row*2.38f+column*1.36f);
                    float z=-4.31f+row*.57f+.14f*Mathf.Sin(row*4.3f+column*1.49f);
                    return P(x,j==0 ? .028f : .071f,z);
                }
                for(int row=0;row<=7;row++) for(int col=0;col<=7;col++)
                {
                    var start=Glint(row,col);
                    float intensity=.056f+.034f*Mathf.Cos(.7f*row+1.2f*col);
                    var reflection=new Color(.41f,.97f,1,intensity);
                    if(col<7) water.Limb(start,Glint(row,col+1),.038f,.57f,reflection,3);
                    if(row<7 && (row+col)%3!=0)
                        water.Limb(start,Glint(row+1,col),.026f,.45f,reflection,3);
                }
            }
            shimmer=Display(parent,"Refracted waterlight",water.Bake("Sea lace"),shine).transform;
        }

        private void Clock(Transform parent,DungeonMesh shapes,DungeonMesh glow)
        {
            foreach(var lamp in VillageLayout.Lamps)
            {
                var p=VillageLayout.Ground(lamp);
                for(int i=0;i<4;i++)
                    shapes.Prism(p+Up*(.13f+i*.132f),.65f-i*.104f,.105f,.65f-i*.104f,
                        i%2==0 ? Copper : Gold,12,.88f);
                for(int i=0;i<10;i++)
                    shapes.Block(p+Up*.128f+Radial(i*.628f)*.34f,.102f,.12f,.123f,Copper,-i*36);
                glow.Prism(p+Up*.59f,.22f,.045f,.22f,Gold);
            }
            for(int i=0;i<60;i++)
            {
                float angle=i*Mathf.PI/30;
                var v=Radial(angle);
                var p=Plaza+Up*.068f+v*1.77f;
                bool hour=i%5==0;
                shapes.Block(p,.072f,.011f,hour?.38f:.16f,hour ? Copper : Gold,90-angle*Mathf.Rad2Deg);
                if(hour) glow.Prism(p+v*.26f,.083f,.027f,.083f,Gold,8);
            }
            shapes.Prism(Plaza+Up*.381f,2.118f,.037f,2.118f,Gold,16);
            // Inner face and open spokes of a waterwheel on the bank, off the bridge.
            var axle=HideoutPaths.CreekPoint(2.54f,1.01f,.64f);
            shapes.Limb(axle,axle-Up*.637f,.123f,1.65f,Copper);
            shapes.Limb(axle-P(0,0,.15f),axle+P(0,0,.18f),.21f,1,Gold);
            foreach(var p in Borders())
            {
                shapes.Prism(p+Up*.23f,.20f,.46f,.2f,Copper,8);
                shapes.Prism(p+Up*.093f,.249f,.069f,.249f,Gold,8);
                shapes.Prism(p+Up*.47f,.26f,.068f,.26f,Gold,8);
                shapes.Prism(p+Up*.507f,.167f,.011f,.167f,C(70,49,53),10);
                shapes.Prism(p+P(.19f,.14f,.04f),.15f,.28f,.15f,Copper,8);
                shapes.Prism(p+P(.19f,.29f,.04f),.175f,.045f,.175f,Gold,8);
                shapes.Prism(p+P(.19f,.315f,.04f),.103f,.009f,.103f,C(72,44,38),8);
            }
            var gear=new DungeonMesh();
            Vector3 Rim(float a) => P(Mathf.Cos(a),Mathf.Sin(a),0);
            for(int j=0;j<16;j++)
            {
                float a=j*Mathf.PI/8;
                gear.Limb(Rim(a)*.48f,Rim(a+Mathf.PI/8)*.48f,.127f,1,Gold,6);
                gear.Form(Rim(a)*.571f,P(.126f,.12f,.138f),Copper,4,1,1,Quaternion.Euler(0,0,a*Mathf.Rad2Deg));
                if(j%2==0) gear.Limb(Vector3.zero,Rim(a)*.462f,.077f,1,Copper);
            }
            gear.Limb(P(0,0,-.14f),P(0,0,.14f),.245f,1,Gold,10);
            wheel=Display(parent,"Brass waterwheel",gear.Bake("Gear teeth"),paint).transform;
            wheel.localPosition=axle-P(0,0,.09f);
        }

        private Texture2D Stamp(string id)
        {
            if (id=="dreamforest") id="notebook";
            if (id=="night" || id=="hellgate") id="clockworkcity";
            if (stamps.TryGetValue(id,out var saved)) return saved;
            const int n=64;
            var pixels=new Color32[n*n];
            for(int j=0;j<n;j++) for(int i=0;i<n;i++)
            {
                float x=(i+.5f)/32-1, y=(j+.5f)/32-1;
                float r=Mathf.Sqrt(x*x+y*y);
                float alpha;
                switch(id)
                {
                    case "icekingdom":
                        float angle=Mathf.Atan2(y,x);
                        float flake=Mathf.Max(.26f,Mathf.Pow(Mathf.Abs(Mathf.Sin(3*angle)),7));
                        alpha=Mathf.Clamp01((.70f-r)*2f)+flake*Mathf.Clamp01((.94f-r)*6f);
                        break;
                    case "sunkenpalace":
                        float glint=Vector2.Distance(new Vector2(x,y),new Vector2(-.31f,.41f));
                        alpha=Mathf.Clamp01(1-Mathf.Abs(.81f-r)*9)*.82f+
                            Mathf.Clamp01(1-glint*5)*.98f+.13f*Mathf.Clamp01((.81f-r)*3);
                        break;
                    case "notebook":
                        alpha=Mathf.Clamp01((.44f*(1-y*y)-Mathf.Abs(x-.17f*y))*13)*Mathf.Clamp01((.96f-Mathf.Abs(y))*28);
                        break;
                    default: alpha=Mathf.Clamp01(1-r*r)*Mathf.Clamp01(1-r); break;
                }
                pixels[j*n+i]=new Color(1,1,1,Mathf.Clamp01(alpha));
            }
            var sprite=Own(new Texture2D(n,n,TextureFormat.RGBA32,true) {
                name="Weather stamp "+id, wrapMode=TextureWrapMode.Clamp
            });
            sprite.SetPixels32(pixels);
            sprite.Apply(true,true);
            stamps.Add(id,sprite);
            return sprite;
        }

        private void OnEnable() => prime=true;

        private void OnDisable() => ClearWeather();

        private void ClearWeather()
        {
            if (weather) weather.SetEmitting(false);
            if (sparks) sparks.SetEmitting(false);
            prime=true;
        }

        private void LateUpdate()
        {
            if (!root) return;
            if (!view || !view.isActiveAndEnabled)
            {
                if (!prime) ClearWeather();
                return;
            }
            // The emitter follows the visible patch. Released particles stay
            // in yard coordinates and continue their flight across camera moves.
            var lens=view.transform;
            var right=Vector3.ProjectOnPlane(lens.right,Up).normalized;
            var forward=Vector3.Cross(right,Up);
            float depth=(1.25f-lens.position.y)/Mathf.Min(-.1f,lens.forward.y);
            var focus=Vector3.ProjectOnPlane(lens.position+lens.forward*depth,Up);
            float size=view.orthographicSize;
            float width=size*view.aspect;
            if (prime)
            {
                weather.SetEmitting(true);
                sparks.SetEmitting(true);
                nextBurst=nextWisp=0;
                if (ActiveId=="icekingdom")
                    for(int i=0;i<268;i++) Flurry(focus,right,forward,width,size,true,i%3==0);
                else if (ActiveId=="sunkenpalace" || ActiveId=="hellgate" || ActiveId=="dreamforest")
                    for(int i=0;i<44;i++) GardenBreeze(focus,right,forward,width,size,true);
                prime=false;
            }
            float dt=Mathf.Min(.1f,Time.deltaTime);
            float clock=Time.time;
            nextBurst-=dt;
            nextWisp-=dt;
            if (nextWisp<=0)
            {
                nextWisp+=.13f;
                if (windows.enabled)
                {
                    var warm=new Color(1,.58f,.18f,Mathf.Min(.24f,porch.intensity*.041f));
                    sparks.Emit(P(-3.66f,1.66f,-.98f),Vector3.zero,warm,1.58f,.68f);
                    sparks.Emit(P(-2,3.42f,-.62f),Vector3.zero,warm,1.86f,.78f);
                    sparks.Emit(P(-.55f,1.57f,-.79f),Vector3.zero,warm,2.39f,.72f);
                }
                if (ActiveId=="night" && night>.05f)
                {
                    var p=HideoutPaths.CreekPoint(Pick(-4.3f,4.3f),Pick(.19f,.81f),.08f);
                    sparks.Emit(p,Vector3.right*.15f,new Color(.42f,.81f,1,.88f*night),.29f,.94f);
                }
            }
            if (ActiveId=="clockworkcity" && wheel)
                wheel.localRotation=Quaternion.Euler(0,-18,clock*12);
            if (ActiveId=="sunkenpalace" && shimmer)
                shimmer.localPosition=P(.24f*Mathf.Sin(clock*.7f),0,.12f*Mathf.Cos(clock));
            if (nextBurst>0) return;
            switch (ActiveId)
            {
                case "icekingdom":
                    nextBurst=Mathf.Max(-.066f,nextBurst)+.066f;
                    Flurry(focus,right,forward,width,size,false,false);
                    Flurry(focus,right,forward,width,size,false,false);
                    Flurry(focus,right,forward,width,size,false,true);
                    break;
                case "hellgate":
                case "dreamforest":
                case "sunkenpalace":
                case "notebook":
                    nextBurst=Mathf.Max(-.057f,nextBurst)+(ActiveId=="notebook" ? .33f : .057f);
                    GardenBreeze(focus,right,forward,width,size);
                    break;
                case "clockworkcity":
                    nextBurst+=.21f;
                    Steam(P(-3.24f,5.31f,2.24f));
                    Steam(HideoutPaths.CreekPoint(2.12f,1.1f,.42f));
                    Steam(Plaza+Up*1.49f);
                    break;
                default: nextBurst+=.24f; break;
            }
        }

        private void Flurry(Vector3 focus,Vector3 right,Vector3 forward,float width,float size,bool seed,bool near)
        {
            float z=Pick(near ? -.86f : -.25f,near ? .18f : 1.85f)*size;
            var p=focus+right*Pick(-1.15f,1.08f)*width+forward*z;
            float ground=VillageLayout.Height(p.x);
            float start=ground+size*1.13f+2.6f;
            p.y=seed ? Pick(ground+.25f,start) : start;
            float speed=near ? Pick(1.68f,2.22f) : Pick(.92f,1.58f);
            float span=near ? Pick(.118f,.21f) : Pick(.048f,.13f);
            float drift=.37f+.14f*Mathf.Sin(Time.time*1.3f+p.z);
            var color=new Color(.94f,1,1,near ? .98f : .86f);
            weather.Emit(p, P(drift,-speed,.08f),color,span,(p.y-ground+1.5f)/speed,Pick(0,60),Pick(-46,46));
        }

        private void GardenBreeze(Vector3 focus,Vector3 right,Vector3 forward,float width,float size,bool seed=false)
        {
            var p=focus+right*Pick(-.98f,.98f)*width+forward*Pick(-.79f,1.38f)*size;
            p.y=VillageLayout.Height(p.x)+.12f;
            if (ActiveId=="sunkenpalace")
            {
                if (Pick(0,1)<.24f)
                    p=focus.x<8 ? HideoutPaths.CreekPoint(Pick(-3,3),Pick(.22f,.78f),.08f)
                        : Plaza+Radial(Pick(0,6.28f))*.89f+Up*.53f;
                if (seed) p.y+=Pick(.15f,4.82f);
                weather.Emit(p,P(Pick(-.1f,.1f),Pick(.52f,1.10f),.03f),
                    new Color(.72f,.96f,1,.85f),Pick(.105f,.273f),Pick(3,7));
                return;
            }
            if (ActiveId=="hellgate")
            {
                if (seed) p.y+=Pick(.22f,3.23f);
                sparks.Emit(p,P(.18f,Pick(.65f,1.64f),.04f),new Color(1,.29f,.026f,.96f),Pick(.089f,.22f),Pick(2,5));
                return;
            }
            bool leaf=ActiveId=="notebook";
            p.y+=Pick(1.8f,4.89f);
            if (!leaf)
            {
                var spore = Pick(0,1)<.72f ? new Color(.62f,1,.19f,.93f) : new Color(.97f,.48f,1,.98f);
                sparks.Emit(p,P(.12f,.17f,.09f),spore,Pick(.104f,.27f),Pick(2.3f,4.7f));
            }
            if (leaf || Pick(0,1)<.15f)
                weather.Emit(p,P(.62f,-.57f,.14f),leaf ? new Color(.65f,.82f,.23f,.86f) : new Color(.98f,.61f,1,.88f),
                    Pick(.10f,.19f),4.5f,Pick(0,360),Pick(60,139));
        }

        private void Steam(Vector3 p) =>
            weather.Emit(p,P(.14f,.59f,0),new Color(1,.91f,.78f,.28f),.78f,2.16f);

#if UNITY_EDITOR
        internal void CollectAssets(List<Object> assets) => assets.AddRange(owned);
#endif

        private void OnDestroy()
        {
            foreach(var item in owned) if(item) Destroy(item);
        }
    }
}
