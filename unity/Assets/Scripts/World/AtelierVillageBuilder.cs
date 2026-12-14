using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    internal sealed class AtelierVillageBuilder : MonoBehaviour
    {
        private LifeModels festival;
        private string festivalHost;
        private int shiftHour = -1;
        internal void SetFestival(string host,int hour)
        {
            if (host==festivalHost && hour==shiftHour) return;
            festivalHost = host;
            shiftHour = hour;
            festival?.Dispose();
            festival = new LifeModels(transform,"Plaza festival");
            var display = new DungeonMesh();
            var lamps = new DungeonMesh();
            var tint = host switch {
                "luna" => LifeModels.Rose, "oliver" => LifeModels.Honey, "bram" => LifeModels.Lilac, _ => LifeModels.Mint
            };
            foreach(var site in Targets)
            {
                site.SetShift(hour,host);
                if (!site.HasActor) continue;
                string id=VillageHours.Key(site.Role);
                var pos=site.transform.localPosition;
                if (id==host)
                {
                    // The banner marks the host without moving the interaction anchor or blocking a route.
                    var staff = pos+V(-.72f,0,.25f);
                    display.Limb(staff,staff+V(0,2.35f,0),.058f,1,LifeModels.Honey);
                    display.Block(staff+V(-.32f,1.84f,0),.64f,.69f,.05f,tint);
                    LifeModels.Star(lamps,staff+V(-.32f,1.88f,-.07f),.229f,LifeModels.Flame);
                    LifeModels.Star(lamps,staff+V(0,2.45f,0),.19f,LifeModels.Brass);
                }
                if (!VillageHours.Orders(id,hour)) continue;
                var stand = pos+V(.61f,0,.06f);
                display.Block(stand+V(0,.39f,0),.54f,.72f,.47f,LifeModels.Pine);
                display.Block(stand+V(0,.77f,0),.61f,.08f,.50f,LifeModels.Honey);
                LifeModels.Book(display,stand+V(0,.83f,0),.56f);
                LifeModels.Lantern(display,stand+V(0,.81f,.23f),.52f,LifeModels.Flame);
            }
            var center=VillageLayout.Ground(VillageLayout.Fountain);
            for(int i=0;i<18;i++)
            {
                float a=i*Mathf.PI/9;
                var p=center+V(1.42f*Mathf.Cos(a),.32f,1.42f*Mathf.Sin(a));
                LifeModels.Bloom(display,p,.165f,i%2==0?tint:LifeModels.Ivory);
            }
            festival.Piece("Festival wreath and signs",display,Vector3.zero);
            festival.Piece("Festival lights",lamps,Vector3.zero,true);
        }

        private readonly List<Object> owned = new List<Object>();
        private readonly List<Light> lamps = new List<Light>();
        internal readonly List<VillageNpcInteractable> Targets = new List<VillageNpcInteractable>();
        private readonly List<VillageNpcInteractable> residents = new List<VillageNpcInteractable>();
        private MeshCollider ground;
        private Material paint, glow;
        private Mesh fleck;
        private Font font;
        private Light fountainLight;
        private readonly System.Random ambience = new System.Random(816);
        private AtelierMotes glints, fireflies, lanterns, portalSparks;
        private float lightLevel, lampDelay, portalDelay;
        private Vector3 portalCenter;
        private Light portalLight;
        private Material portalPaint;
        private float night, sparkleDelay, fireflyDelay;
        private string themeId;
        private Color lampColor;
        private MeshRenderer plazaGlow;
        private static readonly Color Wood = C(120,84,63), Rail = C(181,133,89), Leaf = C(81,137,101),
            Brass = C(204,163,87), Cream = C(246,227,190), Stone = C(145,147,137), Aqua = C(107,177,174),
            Teal = C(62,127,123), Rose = C(177,101,104), Moss = C(158,181,115);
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

        private MeshRenderer PlaceMesh(string label,DungeonMesh model,Vector3 at,bool floor=false,Material finish=null)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform,false);
            obj.transform.localPosition = at;
            var mesh = model.Bake(label,floor);
            owned.Add(mesh);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = finish ? finish : paint;
            if (floor) { ground = obj.AddComponent<MeshCollider>(); ground.sharedMesh = mesh; }
            return renderer;
        }

        private void Construct(Scenery yard,HideoutPaths paths)
        {
            paint=StorybookScenery.Surface(StorybookScenery.Finish.Timber,owned);
            glints = AtelierMotes.Create(transform, "Creek and fountain glints", 48);
            fireflies = AtelierMotes.Create(transform, "Creek fireflies", 32, true);
            lanterns = AtelierMotes.Create(transform, "Lantern halos and moths", 72);
            portalSparks = AtelierMotes.Create(transform, "Portal stardust", 40, true);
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
            PlaceMesh("Village ground",terrain,Vector3.zero,true,StorybookScenery.Surface(StorybookScenery.Finish.Meadow,owned));
            yard.AddVillageFloor(ground);

            var market=new DungeonMesh();
            var paving=new DungeonMesh();
            var random=new System.Random(417);
            var center=VillageLayout.Ground(VillageLayout.Fountain);
            // Cut corners, varied mortar gaps and a shallow bevel catch the light along the approach.
            for(float x=7.65f;x<29.4f;x+=.65f)
                for(int row=-1;row<=1;row++)
                {
                    float px=x+.19f*(row&1), z=1.36f+row*.49f;
                    if((G(px,z)-center).sqrMagnitude < 13.6f) continue;
                    PaveStreet(paving,px,z,random);
                }
            PavePlaza(paving,center,random);
            PlaceMesh("Chiselled sandstone paving",paving,Vector3.zero,false,StorybookScenery.Surface(StorybookScenery.Finish.Paving,owned));
            Gate(market,G(8.1f,1.43f));
            Fountain(market,center);
            Market(market,VillageLayout.Ground(VillageLayout.Stalls[0]),false);
            Market(market,VillageLayout.Ground(VillageLayout.Stalls[1]),true);
            MarketBunting(market);
            Board(market,VillageLayout.Ground(VillageLayout.Sites[(int)VillageRole.Board]));
            foreach(var p in VillageLayout.Benches) Bench(market,VillageLayout.Ground(p));
            var lenses = new DungeonMesh();
            foreach(var site in VillageLayout.Lamps)
            {
                var p = VillageLayout.Ground(site);
                Lamp(market,p);
                lenses.Prism(p+V(0,1.96f,0),.386f,.365f,.386f,C(255,114,19),6,.85f);
            }
            lenses.Gem(center+V(0,1.32f,0),.278f,.41f,.278f,C(99,229,242));
            var radiance = new Material(Resources.Load<Shader>("Hideout/EvolutionGlow"));
            owned.Add(radiance);
            plazaGlow = PlaceMesh("Lantern glass and fountain jewel",lenses,Vector3.zero,false,radiance);
            plazaGlow.shadowCastingMode = ShadowCastingMode.Off;
            plazaGlow.receiveShadows = false;
            foreach(var p in VillageLayout.Trees) Tree(market,VillageLayout.Ground(p),random,yard.Themes);
            foreach(float x in new[]{11.4f,20.8f}) FlowerBed(market,G(x,-5.7f),random);
            Portal(market,VillageLayout.Ground(VillageLayout.Sites[(int)VillageRole.Portal]));
            PlaceMesh("Plaza, market and adventurers' hill",market,Vector3.zero);
            StorybookScenery.PlantVillage(transform,owned,paint);
            for(int i=0;i<VillageLayout.Sites.Length;i++)
                Targets.Add(VillageNpcInteractable.Create(transform,(VillageRole)i,VillageLayout.Sites[i],font));
            residents.Add(VillageNpcInteractable.Resident(transform,new Vector2(12,.65f),0,paths));
            residents.Add(VillageNpcInteractable.Resident(transform,new Vector2(20.5f,2.9f),1,paths));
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

        private static Color Sandstone(System.Random rng)
        {
            var baseColor=rng.Next(4)==0?C(168,159,149):C(181,165,138);
            return Color.Lerp(baseColor,C(227,213,184),.17f+.70f*(float)rng.NextDouble());
        }

        private static void StoneTop(DungeonMesh m,Vector3[] outline,Color tone)
        {
            var center=Vector3.zero;
            foreach(var point in outline) center+=point;
            center/=outline.Length;
            for(int i=0;i<outline.Length;i++)
            {
                var a=outline[i]; var b=outline[(i+1)%outline.Length];
                var topA=Vector3.Lerp(a,center,.085f)+Vector3.up*VillageLayout.BevelHeight;
                var topB=Vector3.Lerp(b,center,.085f)+Vector3.up*VillageLayout.BevelHeight;
                m.Face(a,b,topB,tone*.86f); m.Face(a,topB,topA,tone*.86f);
                m.Face(center+Vector3.up*VillageLayout.BevelHeight,topA,topB,tone);
            }
        }

        private static void PaveStreet(DungeonMesh m,float x,float z,System.Random rng)
        {
            float notch=.042f+.067f*(float)rng.NextDouble();
            Vector3 Edge(float dx,float dz) => G(x+dx,z+dz)+Vector3.up*VillageLayout.StreetBase;
            var outline=new[]{Edge(-.31f,-.22f+notch),Edge(-.31f+notch,-.225f),Edge(.265f,-.22f),
                Edge(.312f,-.14f),Edge(.307f,.225f-notch),Edge(.306f-notch,.225f),Edge(-.27f,.22f),Edge(-.311f,.16f)};
            StoneTop(m,outline,Sandstone(rng));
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
                    Vector3 Ring(float a,float r) => p+V(Mathf.Cos(a)*r,VillageLayout.PlazaBase,Mathf.Sin(a)*r);
                    var tone=Sandstone(rng);
                    if(band==4 && i%2==0) tone=Color.Lerp(tone,C(130,157,146),.50f);
                    var a=Ring(start,inside);var b=Ring(end,inside);var c=Ring(end,outside);var d=Ring(start,outside);
                    StoneTop(m,new[]{a,b,c,d},tone);
                }
            }
        }

        private static void MarketBunting(DungeonMesh m)
        {
            var left=VillageLayout.Ground(VillageLayout.Stalls[0])+V(1.35f,2.73f,-.70f);
            var right=VillageLayout.Ground(VillageLayout.Stalls[1])+V(-1.35f,2.73f,-.70f);
            m.Limb(left-Vector3.up*.51f,left,.058f,.73f,Wood);
            m.Limb(right-Vector3.up*.51f,right,.058f,.73f,Wood);
            Vector3 Cord(float t) => Vector3.Lerp(left,right,t)-Vector3.up*(.74f*t*(1-t));
            var palette=new[]{Rose,Cream,Teal,Brass};
            for(int i=0;i<8;i++)
            {
                float f=i/8f;
                m.Limb(Cord(f),Cord(f+.125f),.018f,.98f,Wood,4);
                var a=Cord(f+.02f); var b=Cord(f+.103f); var tip=(a+b)*.5f+V(.017f,-.23f,-.024f);
                m.Face(a,b,tip,palette[i%4]); m.Face(b,a,tip,palette[i%4]);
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
            fountainLight = new GameObject("Fountain light").AddComponent<Light>();
            fountainLight.transform.SetParent(transform,false);
            fountainLight.transform.localPosition = p+V(0,.95f,0);
            fountainLight.type = LightType.Point;
            fountainLight.range = 3.8f;
            fountainLight.color = C(126,205,228);
            fountainLight.shadows = LightShadows.None;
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

        private static void Tree(DungeonMesh m,Vector3 p,System.Random r,AtelierThemeScenery themes)
        {
            float twist=(float)r.NextDouble()*6.28f;
            var fork=p+V(.11f*Mathf.Cos(twist),1.13f,.10f*Mathf.Sin(twist));
            m.Limb(p,fork,.36f,.71f,Wood,8);
            for(int root=0;root<4;root++)
            {
                float a=twist+root*1.57f;
                m.Limb(p+V(.33f*Mathf.Cos(a),.035f,.33f*Mathf.Sin(a)),p+V(0,.25f,0),.071f,2.15f,Wood,6);
            }
            for(int i=0;i<5;i++)
            {
                float angle=twist+i*2.40f;
                var q=p+V(Mathf.Cos(angle)*.51f,1.64f+(i%3)*.24f,Mathf.Sin(angle)*.49f);
                m.Limb(fork,q,.16f,.44f,Wood,6);
                Crown(m,q,.66f+.09f*(float)r.NextDouble(),.88f,angle,
                    Color.Lerp(Leaf,Moss,(float)r.NextDouble()*.58f),themes);
            }
            Crown(m,p+V(.08f,2.36f,-.05f),.81f,.93f,twist+.7f,Color.Lerp(Leaf,Moss,.67f),themes);
        }

        private static void Crown(DungeonMesh m,Vector3 p,float radius,float h,float phase,Color hue,AtelierThemeScenery themes)
        {
            // Scalloped outlines and broad connected planes of color keep the sunlit and shaded masses readable.
            const int sides=14;
            Vector3 Point(int index,int ring)
            {
                float a=phase+index*2*Mathf.PI/sides;
                float lobe=1+.073f*Mathf.Sin(5*a+phase)+.052f*Mathf.Cos(3*a);
                float r=radius*lobe*(ring==0?.73f:ring==1?1f:.69f);
                float y=h*(ring==0?-.37f:ring==1?-.05f:.29f)+.05f*Mathf.Sin(a*3+phase);
                return p+V(r*Mathf.Cos(a),y,r*Mathf.Sin(a)*.93f);
            }
            var baseTone=Color.Lerp(C(61,107,88),hue,.52f);
            var light=Color.Lerp(hue,C(187,194,124),.39f);
            var top=p+V(-.08f,h*.49f,.04f);
            var bottom=p-Vector3.up*h*.49f;
            for(int i=0;i<sides;i++)
            {
                var a=Point(i,0); var b=Point(i+1,0); var c=Point(i,1); var d=Point(i+1,1);
                var e=Point(i,2); var f=Point(i+1,2);
                m.Face(bottom,a,b,baseTone); m.Face(a,c,d,baseTone); m.Face(a,d,b,baseTone);
                m.Face(c,e,f,hue); m.Face(c,f,d,hue); m.Face(top,f,e,light);
                themes.SnowCap(top, f, e, d, c);
                if(i%3!=0) continue;
                var spot=(c+e+f)/3;
                var outwards=new Vector3(spot.x-p.x,0,spot.z-p.z).normalized;
                var tangent=Vector3.Cross(Vector3.up,outwards);
                var mark=Color.Lerp(hue,light,.65f);
                for(int j=0;j<2;j++)
                {
                    var root=spot+outwards*.054f+tangent*(j*.09f);
                    var tip=root+tangent*(.058f*j-.042f)+Vector3.up*.078f;
                    m.Face(root,root+tangent*.036f+Vector3.up*.037f,tip,mark);
                    m.Face(root,tip,root-tangent*.025f+Vector3.up*.028f,mark);
                }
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
            portalCenter = p + V(0,1.16f,-.26f);
            portalLight = new GameObject("Amethyst portal light").AddComponent<Light>();
            portalLight.transform.SetParent(transform, false);
            portalLight.transform.localPosition = portalCenter;
            portalLight.type = LightType.Point;
            portalLight.color = C(192, 126, 255);
            portalLight.range = 3.5f;
            portalLight.shadows = LightShadows.None;
            portalPaint = new Material(glow);
            portalPaint.SetColor("_BaseColor", new Color(1.18f,.74f,1.62f));
            owned.Add(portalPaint);
            var veil=new DungeonMesh();
            for(int i=0;i<32;i++)
            {
                Vector3 Edge(int j) { float a=j*Mathf.PI/16; return V(.84f*Mathf.Cos(a),1.12f+.98f*Mathf.Sin(a),0); }
                veil.Face(V(0,1.16f,-.09f),Edge(i+1),Edge(i),Color.Lerp(C(91,51,177),C(208,137,247),.5f+.5f*Mathf.Sin(i*.6f)));
                veil.Face(V(0,1.16f,.09f),Edge(i),Edge(i+1),C(168,113,237));
            }
            var portal=PlaceMesh("Portal light",veil,p);
            var shimmer=Scenery.Paint(); owned.Add(shimmer); Scenery.Transparent(shimmer);
            shimmer.SetColor("_Tint",new Color(1f,.86f,1.2f,.82f)); portal.sharedMaterial=shimmer;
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
            renderer.mesh=fleck; renderer.sharedMaterial=portal ? portalPaint : glow;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            main.prewarm = true;
            var size = sys.sizeOverLifetime;
            size.enabled = true;
            var curve = portal ? new AnimationCurve(new Keyframe(0,.1f), new Keyframe(.32f,1.35f),
                new Keyframe(.53f,.28f),new Keyframe(.73f,1.12f),new Keyframe(1,0)) :
                new AnimationCurve(new Keyframe(0,.4f),new Keyframe(.28f,1.25f),new Keyframe(.83f,.74f),new Keyframe(1,0));
            size.size = new ParticleSystem.MinMaxCurve(1, curve);
            sys.Play();
        }

        private float Sample(float min, float max) => Mathf.Lerp(min, max, (float)ambience.NextDouble());

        private void Update()
        {
            if (!glints) return;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            LightMotes(dt);
            sparkleDelay -= dt;
            if (sparkleDelay <= 0)
            {
                sparkleDelay = Sample(.065f, .12f);
                float z = Sample(-4.7f, 4.65f);
                if (z < .85f || z > 1.75f)
                {
                    var water = HideoutPaths.CreekPoint(z, Sample(.17f, .83f), .025f);
                    glints.Emit(water, Vector3.back * .065f, new Color(.69f, .94f, 1, .89f), Sample(.065f, .15f), Sample(.54f, .98f));
                }
                // Fine splashes in a ring where the upper bowl spills into the basin.
                float a = Sample(0f, 2f * Mathf.PI);
                var radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var at = VillageLayout.Ground(VillageLayout.Fountain) + radial * Sample(.49f, .69f);
                glints.Emit(at + Vector3.up * .44f, radial * .22f + Vector3.up * Sample(.21f, .5f),
                    new Color(.55f, .91f, 1, .95f), Sample(.06f, .105f), .48f);
            }
            fireflyDelay -= dt;
            if (night > .05f && fireflyDelay <= 0)
            {
                fireflyDelay = Sample(.12f, .23f);
                float bank = ambience.Next(2) == 0 ? -.08f : 1.08f;
                var point = HideoutPaths.CreekPoint(Sample(-4.5f, 4.5f), bank, Sample(.22f,.8f));
                fireflies.Emit(point, new Vector3(Sample(-.1f, .1f), .09f, .04f),
                    new Color(1f, .94f, .35f, night), Sample(.10f, .18f), Sample(2f, 4.25f));
            }
        }

        private void LightMotes(float dt)
        {
            portalDelay -= dt;
            if (portalDelay <= 0)
            {
                portalDelay = Sample(.06f, .12f);
                float angle = Sample(0, Mathf.PI*2);
                var rim = new Vector3(.88f*Mathf.Cos(angle), .97f*Mathf.Sin(angle), -.03f);
                portalSparks.Emit(portalCenter + rim, Vector3.up*.32f + .12f*rim,
                    new Color(.87f,.57f,1,.94f), Sample(.09f,.19f), Sample(.8f,1.45f));
                portalSparks.Emit(portalCenter, Vector3.up*.12f, new Color(.67f,.39f,.98f,.105f), 1.3f, .62f);
            }
            if (portalLight) portalLight.intensity = 1.9f + .44f*Mathf.Sin(Time.time*2.6f) + lightLevel;
            lampDelay -= dt;
            if (lampDelay > 0) return;
            lampDelay = .22f;
            foreach (var lamp in lamps)
            {
                var bulb = lamp.transform.localPosition + Vector3.up * .13f;
                if (lightLevel > .02f)
                {
                    lanterns.Emit(bulb, Vector3.zero, new Color(lampColor.r,lampColor.g,lampColor.b,.29f*lightLevel), 1.42f, .81f);
                    lanterns.Emit(bulb, Vector3.zero, new Color(lampColor.r,lampColor.g,lampColor.b,.56f*lightLevel), .61f, .78f);
                }
                float a = Sample(0, Mathf.PI*2);
                var point = bulb + new Vector3(.43f*Mathf.Sin(a), Sample(-.59f,.16f), .34f*Mathf.Cos(a));
                var drift = new Vector3(.24f*Mathf.Cos(a), .22f, -.21f*Mathf.Sin(a));
                lanterns.Emit(point, drift, new Color(1f,.9f,.43f,.20f+.73f*lightLevel), Sample(.045f,.11f), 1.3f);
            }
        }

        internal bool GroundHit(Ray ray,out RaycastHit hit) => ground.Raycast(ray,out hit,200f);

        internal void SetDaylight(AtelierDaylight value) =>
            ApplyTheme(AtelierWorldTheme.At("notebook", value));

        internal void ApplyTheme(AtelierWorldTheme value)
        {
            if (themeId != value.Id)
            {
                themeId = value.Id;
                fireflies.SetEmitting(false);
                lanterns.SetEmitting(false);
                if (isActiveAndEnabled) lanterns.SetEmitting(true);
                lampDelay = fireflyDelay = 0;
            }
            // Do not mix fireflies with snow, underwater bubbles or embers.
            night = themeId == "dreamforest" ? 1f :
                themeId == "night" || themeId == "notebook" ? value.Light.Night : 0;
            if (isActiveAndEnabled) fireflies.SetEmitting(night > .05f);
            float glow = lightLevel = value.Glow;
            lampColor = value.Lantern;
            foreach (var lamp in lamps)
            {
                lamp.color = lampColor;
                lamp.intensity = 4.35f * glow;
                lamp.enabled = glow > .001f;
            }
            plazaGlow.enabled = glow > .001f;
            plazaGlow.sharedMaterial.SetFloat("_Strength", 1.13f*glow);
            fountainLight.color = themeId == "night" ? C(159,213,255) :
                Color.Lerp(C(126,205,228), lampColor, themeId == "hellgate" ? 1 : .22f);
            fountainLight.intensity = 2.5f * glow;
            fountainLight.enabled = glow > .001f;
        }

        internal void Tick(float dt,Vector2 player,Camera camera,bool canTalk)
        {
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

        private void OnDestroy() { festival?.Dispose(); foreach(var obj in owned) if(obj) Destroy(obj); }
    }
}
