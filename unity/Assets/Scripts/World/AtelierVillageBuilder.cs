using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    internal sealed class AtelierVillageBuilder : MonoBehaviour
    {
        private readonly List<Object> owned = new List<Object>();
        private readonly List<Light> lamps = new List<Light>();
        internal readonly List<VillageNpcInteractable> Targets = new List<VillageNpcInteractable>();
        private readonly List<VillageNpcInteractable> residents = new List<VillageNpcInteractable>();
        private MeshCollider ground;
        private Material paint, glow;
        private Mesh fleck;
        private Font font;
        private float clock;
        private static readonly Color Wood = C(120,77,52), Rail = C(181,128,75), Leaf = C(99,148,99),
            Brass = C(211,163,77), Cream = C(251,228,184), Stone = C(149,144,135), Aqua = C(102,196,192),
            Teal = C(42,114,112), Rose = C(180,81,86), Moss = C(157,183,113);
        private static Color C(byte r,byte g,byte b) => new Color32(r,g,b,255);
        private static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        private static Vector3 G(float x,float z) => VillageLayout.Ground(new Vector2(x,z));

        internal static AtelierVillageBuilder Build(Scenery yard,HideoutPaths paths)
        {
            var village = new GameObject("Atelier Village").AddComponent<AtelierVillageBuilder>();
            village.transform.SetParent(yard.transform,false);
            village.Construct(yard,paths);
            return village;
        }

        private MeshRenderer PlaceMesh(string label,DungeonMesh model,Vector3 at,bool floor=false)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform,false);
            obj.transform.localPosition = at;
            var mesh = model.Bake(label,floor);
            owned.Add(mesh);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            if (floor) { ground = obj.AddComponent<MeshCollider>(); ground.sharedMesh = mesh; }
            return renderer;
        }

        private void Construct(Scenery yard,HideoutPaths paths)
        {
            paint=Scenery.Paint(); owned.Add(paint);
            glow=new Material(Resources.Load<Shader>("Hideout/PetLit"));
            glow.SetColor("_BaseColor",new Color(.59f,1f,.97f)); owned.Add(glow);
            var spark=new DungeonMesh(); spark.Gem(Vector3.zero,.72f,1,.72f,Color.white);
            fleck=spark.Bake("Water droplets",true); owned.Add(fleck);
            font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Noto Sans CJK KR","Arial"},32);
            if(font) owned.Add(font); else font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var terrain=new DungeonMesh();
            Strip(terrain,7.57f,9.70f,-.08f,2.98f,C(185,171,132));
            foreach(var span in new[]{new Vector2(9.70f,22),new Vector2(22,26.5f),new Vector2(26.5f,30.6f)})
                Strip(terrain,span.x,span.y,-6.60f,7.60f,Moss);
            PlaceMesh("Village ground",terrain,Vector3.zero,true); yard.AddFloor(ground);

            var market=new DungeonMesh();
            var random=new System.Random(417);
            // A joint between pavers keeps the old bridge visible and leads the eye to the fountain.
            for(float x=7.65f;x<29.4f;x+=.65f)
                for(int row=-1;row<=1;row++)
                {
                    float px=x+.16f*(row&1), z=1.36f+row*.49f;
                    var tile=G(px,z)+Vector3.up*.019f;
                    market.Form(tile,V(.624f,.048f,.47f),Color.Lerp(C(192,170,133),Cream,(float)random.NextDouble()*.57f),
                        4,1,1,Quaternion.Euler(0,0,px>22&&px<26.5f?17.86f:0));
                }
            var center=VillageLayout.Ground(VillageLayout.Fountain);
            PavePlaza(market,center,random);
            Gate(market,G(8.1f,1.43f));
            Fountain(market,center);
            Market(market,VillageLayout.Ground(VillageLayout.Stalls[0]),false);
            Market(market,VillageLayout.Ground(VillageLayout.Stalls[1]),true);
            Board(market,VillageLayout.Ground(VillageLayout.Sites[(int)VillageRole.Board]));
            foreach(var p in VillageLayout.Benches) Bench(market,VillageLayout.Ground(p));
            foreach(var p in VillageLayout.Lamps) Lamp(market,VillageLayout.Ground(p));
            foreach(var p in VillageLayout.Trees) Tree(market,VillageLayout.Ground(p),random);
            foreach(float x in new[]{11.4f,20.8f}) FlowerBed(market,G(x,-5.7f),random);
            for(int i=0;i<75;i++)
            {
                float x=10.2f+(float)random.NextDouble()*19.8f;
                float z=(i%2==0?6.45f:-6.12f)+(float)random.NextDouble()*.30f;
                var tuft=G(x,z);
                market.Limb(tuft,tuft+V(.064f,.13f,0),.047f,.04f,Leaf);
                if(i%3==0) market.Gem(tuft+V(.03f,.14f,0),.095f,.07f,.09f,i%2==0?Cream:Rose);
            }
            Portal(market,VillageLayout.Ground(VillageLayout.Sites[(int)VillageRole.Portal]));
            PlaceMesh("Plaza, market and adventurers' hill",market,Vector3.zero);
            for(int i=0;i<VillageLayout.Sites.Length;i++)
                Targets.Add(VillageNpcInteractable.Create(transform,(VillageRole)i,VillageLayout.Sites[i],font));
            residents.Add(VillageNpcInteractable.Resident(transform,new Vector2(12,.65f),0,paths));
            residents.Add(VillageNpcInteractable.Resident(transform,new Vector2(20.5f,2.9f),1,paths));
            SetNight(DateTime.Now.Hour);
        }

        // Top and exposed soil along the perimeter of each strip form the village diorama.
        private static void Strip(DungeonMesh m,float left,float right,float back,float front,Color top)
        {
            var a=G(left,back); var b=G(right,back); var c=G(right,front); var d=G(left,front);
            m.Face(a,b,c,top); m.Face(a,c,d,top);
            var corners=new[]{a,b,c,d};
            for(int i=0;i<4;i++)
            {
                var p=corners[i]; var q=corners[(i+1)%4];
                var bottomP=V(p.x,-.68f,p.z); var bottomQ=V(q.x,-.68f,q.z);
                m.Face(p,bottomP,bottomQ,Rail); m.Face(p,bottomQ,q,Rail);
            }
        }

        private static void PavePlaza(DungeonMesh m,Vector3 p,System.Random rng)
        {
            for(int band=0;band<5;band++)
            {
                float inside=.94f+band*.58f,outside=inside+.565f;
                int count=12+band*5;
                for(int i=0;i<count;i++)
                {
                    float start=(i+.4f*(band%2)+.016f)*2*Mathf.PI/count;
                    float end=start+.965f*2*Mathf.PI/count;
                    Vector3 Ring(float a,float r) => p+V(Mathf.Cos(a)*r,.053f,Mathf.Sin(a)*r);
                    var tone=Color.Lerp(C(165,155,146),Cream,.20f+.39f*(float)rng.NextDouble());
                    var a=Ring(start,inside);var b=Ring(end,inside);var c=Ring(end,outside);var d=Ring(start,outside);
                    m.Face(a,b,c,tone); m.Face(a,c,d,tone);
                }
            }
        }

        private static void Gate(DungeonMesh m,Vector3 p)
        {
            foreach(int s in new[]{-1,1})
            {
                m.Block(p+V(0,1.0f,s*1.22f),.23f,2.0f,.23f,Wood);
                m.Prism(p+V(0,.15f,s*1.22f),.45f,.30f,.45f,Stone);
                m.Limb(p+V(0,1.52f,s*1.22f),p+V(0,2.18f,s*.72f),.18f,1,Rail);
                m.Limb(p+V(0,2.18f,s*.72f),p+V(0,2.37f,0),.20f,1,Rail);
                for(int j=0;j<5;j++) m.Gem(p+V(-.07f,.8f+j*.29f,s*(1.21f-.10f*j)),.25f,.20f,.30f,Leaf);
            }
            m.Gem(p+V(0,2.36f,0),.30f,.39f,.27f,Brass);
        }

        private void Fountain(DungeonMesh m,Vector3 p)
        {
            m.Prism(p+V(0,.15f,0),2.22f,.27f,2.22f,Stone,16);
            m.Prism(p+V(0,.31f,0),2.10f,.17f,2.10f,C(222,201,169),16);
            m.Prism(p+V(0,.407f,0),1.86f,.04f,1.86f,Aqua,24);
            m.Prism(p+V(0,.68f,0),.48f,.60f,.48f,Stone,10,.62f);
            m.Prism(p+V(0,1f,0),.87f,.25f,.87f,Cream,12,1.37f);
            m.Prism(p+V(0,1.13f,0),1.07f,.032f,1.07f,Aqua,18);
            m.Gem(p+V(0,1.32f,0),.27f,.40f,.27f,Brass);
            Spray("Fountain spray",p+V(0,1.45f,0),false);
        }

        private static void Market(DungeonMesh m,Vector3 p,bool tailor)
        {
            Color fabric=tailor?Teal:Rose;
            m.Block(p+V(0,.14f,0),2.97f,.26f,1.79f,Rail);
            foreach(float x in new[]{-1.32f,1.32f}) foreach(float z in new[]{-.7f,.64f})
                m.Block(p+V(x,1.13f,z),.11f,2.17f,.11f,Wood);
            m.Block(p+V(0,.57f,-.48f),2.65f,.77f,.50f,Wood);
            for(int k=0;k<9;k++)
                m.Block(p+V((k-4)*.28f,.55f,-.743f),.262f,.66f,.028f,k%3==0?Rail:C(159,103,66));
            m.Block(p+V(0,1.0f,-.48f),2.83f,.11f,.68f,Rail);
            for(int i=0;i<9;i++)
            {
                float x=(i-4)*.346f;
                Color c=i%2==0?fabric:Cream;
                m.Form(p+V(x,2.27f,.40f),V(.349f,.11f,1.14f),c,4,1,1,Quaternion.Euler(21,0,0));
                m.Form(p+V(x,2.27f,-.62f),V(.349f,.11f,1.14f),c,4,1,1,Quaternion.Euler(-21,0,0));
                m.Block(p+V(x,1.99f,-1.13f),.34f,.20f,.09f,c);
                m.Gem(p+V(x,1.90f,-1.13f),.32f,.13f,.09f,c);
            }
            for(int i=0;i<5;i++)
            {
                var h=p+V(-.96f+i*.39f,1.19f,-.48f);
                if(tailor)
                {
                    m.Prism(h,.23f,.33f,.23f,i%2==0?Rose:Aqua,12);
                    m.Prism(h+V(0,.17f,0),.28f,.044f,.28f,Rail);
                }
                else
                {
                    m.Block(h,.31f,.28f,.27f,i%2==0?Rail:Cream,-9+i*5);
                    m.Block(h+V(0,.15f,0),.34f,.055f,.29f,Wood);
                }
            }
        }

        private static void Board(DungeonMesh m,Vector3 p)
        {
            foreach(float x in new[]{-.47f,.47f}) m.Block(p+V(x,.74f,0),.13f,1.48f,.14f,Wood);
            m.Block(p+V(0,1.16f,0),1.46f,1.01f,.17f,Wood);
            m.Block(p+V(0,1.17f,-.10f),1.30f,.85f,.06f,Rail);
            for(int i=0;i<3;i++)
            {
                var q=p+V((i-1)*.38f,1.20f+.08f*(i%2),-.144f);
                m.Block(q,.30f,.42f,.02f,Cream);
                m.Gem(q+V(0,.15f,-.016f),.05f,.05f,.03f,Rose);
                for(int j=0;j<3;j++) m.Block(q+V(0,.045f-.07f*j,-.013f),.17f-.017f*j,.015f,.01f,Wood);
            }
            m.Block(p+V(0,1.75f,0),1.66f,.13f,.48f,Teal);
        }

        private static void Bench(DungeonMesh m,Vector3 p)
        {
            foreach(float x in new[]{-.66f,.66f}) m.Block(p+V(x,.23f,0),.15f,.46f,.44f,Wood);
            for(int i=0;i<3;i++) m.Block(p+V(0,.46f,i*.15f-.15f),1.74f,.11f,.13f,Rail);
            foreach(float x in new[]{-.66f,.66f}) m.Block(p+V(x,.64f,.20f),.09f,.58f,.09f,Wood);
            m.Block(p+V(0,.83f,.2f),1.72f,.19f,.085f,Rail);
        }

        private void Lamp(DungeonMesh m,Vector3 p)
        {
            m.Prism(p+V(0,.13f,0),.42f,.26f,.42f,Stone);
            m.Prism(p+V(0,1.04f,0),.13f,1.88f,.13f,Teal);
            m.Prism(p+V(0,1.96f,0),.38f,.36f,.38f,Cream,6,.85f);
            m.Prism(p+V(0,2.20f,0),.50f,.19f,.50f,Teal,6,.15f);
            var lamp=new GameObject("Village lantern").AddComponent<Light>();
            lamp.transform.SetParent(transform,false); lamp.transform.localPosition=p+V(0,1.83f,-.22f);
            lamp.type=LightType.Point; lamp.color=C(255,198,105); lamp.range=5.2f; lamp.intensity=2.9f;
            lamps.Add(lamp);
        }

        private static void Tree(DungeonMesh m,Vector3 p,System.Random r)
        {
            m.Limb(p,p+V(0,1.55f,0),.31f,.70f,Wood,8);
            for(int i=0;i<5;i++)
            {
                float angle=i*2.40f;
                var q=p+V(Mathf.Cos(angle)*.36f,1.72f+(i%3)*.24f,Mathf.Sin(angle)*.37f);
                m.Gem(q,1.23f,.99f,1.23f,Color.Lerp(Leaf,Moss,(float)r.NextDouble()*.62f));
            }
        }

        private static void FlowerBed(DungeonMesh m,Vector3 p,System.Random r)
        {
            m.Block(p+V(0,.09f,0),2.14f,.17f,.45f,Wood);
            m.Block(p+V(0,.19f,0),2.0f,.07f,.37f,Leaf);
            foreach(float x in new[]{-1f,0,1f}) m.Block(p+V(x,.43f,.20f),.09f,.85f,.09f,Rail);
            m.Block(p+V(0,.57f,.20f),2.08f,.09f,.08f,Rail);
            for(int i=0;i<12;i++)
            {
                float x=-.96f+i*.17f,h=.32f+(float)r.NextDouble()*.19f;
                var q=p+V(x,h,-.04f);m.Limb(q-Vector3.up*.24f,q,.035f,.82f,Leaf);
                m.Gem(q,.14f,.11f,.14f,i%2==0?Rose:Cream);
            }
        }

        private void Portal(DungeonMesh m,Vector3 p)
        {
            m.Prism(p+V(0,.08f,0),2.44f,.16f,1.05f,Stone,8);
            for(int i=0;i<13;i++)
            {
                float a=i*Mathf.PI/12;
                var q=p+V(1.02f*Mathf.Cos(a),1.06f+1.16f*Mathf.Sin(a),0);
                m.Form(q,V(.29f,.36f,.43f),i%2==0?C(88,95,134):C(132,121,155),4,1,1,Quaternion.Euler(0,0,a*Mathf.Rad2Deg));
                m.Gem(q+V(0,0,-.24f),.082f,.12f,.066f,Aqua);
            }
            foreach(int s in new[]{-1,1}) m.Block(p+V(s, .59f,0),.3f,1.04f,.43f,C(91,95,127));
            var veil=new DungeonMesh();
            for(int i=0;i<32;i++)
            {
                Vector3 Edge(int j) { float a=j*Mathf.PI/16; return V(.84f*Mathf.Cos(a),1.12f+.98f*Mathf.Sin(a),0); }
                veil.Face(V(0,1.16f,-.09f),Edge(i+1),Edge(i),Color.Lerp(Teal,Aqua,.5f+.5f*Mathf.Sin(i*.6f)));
                veil.Face(V(0,1.16f,.09f),Edge(i),Edge(i+1),Aqua);
            }
            var portal=PlaceMesh("Portal light",veil,p);
            var shimmer=Scenery.Paint(); owned.Add(shimmer); Scenery.Transparent(shimmer);
            shimmer.SetColor("_Tint",new Color(.84f,.96f,1,.66f)); portal.sharedMaterial=shimmer;
            Spray("Portal motes",p+V(0,.22f,-.15f),true);
        }

        private void Spray(string label,Vector3 origin,bool portal)
        {
            var obj=new GameObject(label); obj.transform.SetParent(transform,false); obj.transform.localPosition=origin;
            obj.transform.localRotation=Quaternion.Euler(-90,0,0);
            var sys=obj.AddComponent<ParticleSystem>();
            sys.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=sys.main; main.loop=true; main.startLifetime=portal?1.9f:1.05f;
            main.startSpeed=portal?.86f:2.30f; main.gravityModifier=portal?0:.68f; main.maxParticles=60;
            main.startSize=new ParticleSystem.MinMaxCurve(.045f,portal?.11f:.085f);
            var shape=sys.shape; shape.shapeType=ParticleSystemShapeType.Cone; shape.radius=portal?.68f:.05f; shape.angle=portal?7:20;
            var emission=sys.emission; emission.rateOverTime=portal?15:31;
            var renderer=sys.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
            renderer.mesh=fleck; renderer.sharedMaterial=glow; renderer.shadowCastingMode=ShadowCastingMode.Off;
            sys.Play();
        }

        internal bool GroundHit(Ray ray,out RaycastHit hit) => ground.Raycast(ray,out hit,200f);

        internal void SetNight(int hour)
        {
            foreach(var lamp in lamps) lamp.enabled=hour>=18 || hour<6;
        }

        internal void Tick(float dt,Vector2 player,Camera camera,bool canTalk)
        {
            clock-=dt;
            if(clock<=0) { SetNight(DateTime.Now.Hour); clock=15; }
            var nearest=Nearest(player);
            foreach(var site in Targets) site.Tick(dt,player,camera,canTalk && site==nearest);
            foreach(var resident in residents) resident.Stroll(dt);
        }

        internal VillageNpcInteractable Nearest(Vector2 player)
        {
            VillageNpcInteractable nearest=null;
            float best=9.00001f;
            foreach(var site in Targets)
            {
                float d=(player-site.Position).sqrMagnitude;
                if(d<best){best=d;nearest=site;}
            }
            return nearest;
        }

        internal VillageNpcInteractable Pick(Ray ray)
        {
            VillageNpcInteractable closest=null; float distance=float.PositiveInfinity;
            foreach(var site in Targets)
                if(site.Hit(ray,out float at) && at<distance){distance=at;closest=site;}
            return closest;
        }

        private void OnDestroy() { foreach(var obj in owned) if(obj) Destroy(obj); }
    }
}
