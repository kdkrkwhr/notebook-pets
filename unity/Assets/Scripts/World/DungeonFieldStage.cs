using UnityEngine;
using Random = System.Random;

namespace NoteBuddy.UnityGame
{
    public sealed partial class DungeonGenerator3D
    {
        private Transform closedGate, exitSigil, spring;
        private static readonly Color Honey = BookInk.Hex("FFC768");
        private static readonly Color MintLight = BookInk.Hex("8EFFE1");

        // The physics plane is flat. All playable coordinates are in the common engine's
        // room space, independent of the home and of the cinematic chain of auto rooms.
        internal void BuildField(string id, string seed, int layer, float height, bool boss, bool rest)
        {
            var rng = Initialize(id,seed,layer,height);
            var g = new DungeonMesh();
            var dark = Color.Lerp(theme.wall,theme.floor,.47f);
            g.Block(P(0,-.53f,0),17.85f,1f,14.95f,theme.wall);
            g.Block(P(0,-.22f,0),17.98f,.14f,15.02f,theme.edge);
            g.Block(P(0,-.055f,0),17.7f,.08f,14.7f,dark);
            bool natural = id=="forestruins" || id=="dreamforest";
            for (int row=0; row<14; ++row)
            {
                float z = (row-6.5f)*1.045f;
                float x = -8.8f;
                while (x < 8.79f)
                {
                    float size = natural ? 1.15f+(float)rng.NextDouble()*.94f : 1.6f;
                    if (x+size+.45f >= 8.8f) size = 8.8f-x;
                    var tint = Color.Lerp(theme.floor,theme.edge,(float)rng.NextDouble()*.19f);
                    if (Mathf.Abs(x+size*.5f)>6.6f || Mathf.Abs(z)>6.2f) tint = Color.Lerp(tint,theme.wall,.18f);
                    g.Block(P(x+size*.5f,-.027f,z),size-.024f,.056f,1.023f,tint);
                    x += size;
                }
            }

            // Brass inlays join entry, compass rose and exit. The edges are raised,
            // leaving a clear silhouette around the walkable part of the field.
            SunDial(g,boss ? 3.0f : 2.18f);
            for (int s=-1; s<=1; s+=2)
            {
                for (int i=0; i<14; ++i)
                {
                    float z = (i-6.5f)*1.06f;
                    float h = .27f+(float)rng.NextDouble()*.12f;
                    g.Block(P(s*8.75f,h*.5f,z),.55f,h,1.045f,dark);
                    g.Block(P(s*8.75f,h,z),.64f,.13f,1.04f,theme.edge);
                    if (i%3==1) BuildSmallProp(g,P(s*8.78f,h+.07f,z),s);
                }
                for (int end=-1; end<=1; end+=2)
                {
                    g.Block(P(s*5.26f,.12f,end*7.31f),7.15f,.36f,.46f,theme.wall);
                    g.Block(P(s*5.26f,.34f,end*7.31f),7.25f,.12f,.56f,theme.edge);
                    for (int i=0; i<5; ++i)
                    {
                        var point = P(s*(2.06f+1.58f*i),.41f,end*7.31f);
                        if (end>0 && i%2==1) FieldLandmark(g,point,s);
                        else g.Gem(point,.35f,.23f,.35f,i%2==0 ? theme.accent : theme.wall);
                    }
                    for (int k=0; k<5; ++k)
                    {
                        var p = P(1.2f*s,.008f,end*(3.3f+k*.71f));
                        g.Block(p,.045f,.01f,.62f,theme.edge);
                        g.Block(p+Vector3.forward*.35f,.12f,.014f,.12f,theme.accent,45f);
                    }
                }
                g.Block(P(s*7.97f,.01f,0),.055f,.01f,13.1f,theme.edge);
                g.Block(P(s*4.84f,.01f,-6.56f),6.3f,.01f,.055f,theme.edge);
                if (region == "forestruins") RuinedArcade(g,9.7f,s,boss);
                else if (region == "abandonedlab") ResearchBay(g,9.7f,s,boss);
                else FieldLandmark(g,P(s*8.88f,.38f,2.6f),s);
                // Floating ridges extend the regional scenery beyond the playable ledge.
                for (int i=0; i<12; ++i)
                {
                    float z = i*1.76f-9.5f;
                    float y = -3.55f+(float)rng.NextDouble()*2.25f;
                    var p = P(s*(10.7f+(float)rng.NextDouble()*2.95f),y,z);
                    g.Prism(p,2.95f,2.5f,2.78f,theme.wall,6,1.3f);
                    g.Prism(p+Vector3.up*1.25f,3.85f,.14f,3.6f,dark,6);
                    if (i%3==1) FieldLandmark(g,p+Vector3.up*1.34f,s);
                }
            }
            for (int i=0; i<7; ++i)
                g.Block(P(0,-.07f-i*.045f,-7.53f-i*.48f),3.39f,.14f,.45f,i%2==0 ? theme.floor : dark);
            GateArch(g,boss);
            Attach(Node("Inlaid floor", scene,Vector3.zero),g,paint);
            if (rest)
            {
                spring = BuildMarker(scene,0);
                spring.localPosition = Vector3.zero;
            }
            if (boss)
            {
                BuildChest(scene);
                chest.localPosition = P(0,.045f,DungeonField.Gate*.01f);
                chest.localScale = Vector3.one*1.42f;
            }
            exitSigil = FieldCircle("Open exit", MintLight, .15f, .06f);
            exitSigil.localPosition = P(0,.055f,DungeonField.Gate*.01f);
            exitSigil.localScale = Vector3.one*1.48f;
            exitSigil.gameObject.SetActive(false);
            AddAtmosphere(Node("North",scene,P(0,0,3.38f)),rng,.026f);
            AddAtmosphere(Node("South",scene,P(0,0,-3.38f)),rng,.026f);
        }

        private void FieldLandmark(DungeonMesh g, Vector3 p, int side)
        {
            if (region=="forestruins")
            {
                g.Prism(p+P(0,.42f,0),1.1f,.84f,1.1f,theme.edge,7,.86f);
                g.Prism(p+P(0,.86f,0),1.22f,.26f,1.22f,BookInk.Hex("79A458"));
                Mushroom(g,p+P(.07f,1,0),.6f);
                Mushroom(g,p+P(.42f,1,.12f),.35f);
            }
            else if (region=="abandonedlab")
            {
                g.Block(p+P(0,.25f,0),1.1f,.50f,1.16f,theme.wall);
                for (int k=-1; k<=1; ++k)
                {
                    var top=p+P(k*.29f,.51f,0);
                    float h = k==0 ? 1.12f : .67f;
                    g.Prism(top+P(0,h*.5f,0),.25f,h,.25f,k==0 ? theme.accent : theme.edge);
                    g.Prism(top+P(0,h,0),.29f,.11f,.29f,theme.wall);
                }
            }
            else if (region=="dragonnest")
            {
                g.Prism(p+P(0,.26f,0),1.45f,.52f,1.4f,theme.wall,6,.83f);
                for(int k=-1; k<=1; ++k)
                {
                    var a=p+P(k*.34f,.45f,0);
                    var b=a+P(.15f*k,k==0 ? 1.21f : .67f,.11f);
                    g.Limb(a,b,.37f,.63f,k==0 ? Honey : theme.edge);
                    g.Limb(b,b+P(-.13f*side,.39f,0),.23f,0,theme.light);
                }
            }
            else BuildLandmark(g,p,side);
        }

        private void GateArch(DungeonMesh g, bool boss)
        {
            for (int s=-1;s<=1;s+=2)
            {
                Vector3 p=P(1.62f*s,0,7.08f);
                g.Block(p+Vector3.up*1.2f,.6f,2.4f,.72f,theme.wall);
                for(int n=0;n<4;++n)
                    g.Block(p+Vector3.up*(n*.7f+.22f),.78f,.18f,.84f,theme.edge);
                g.Gem(p+P(0,1.36f,-.39f),.39f,.88f,.31f,boss ? Honey : theme.accent);
                g.Gem(p+P(0,2.74f,0),.53f,.91f,.53f,theme.accent);
            }
            for(int i=-5; i<=5; ++i)
            {
                float angle=i*.265f;
                g.Form(P(Mathf.Sin(angle)*1.46f,2.2f+Mathf.Cos(angle)*1.12f,7.13f),
                    P(.406f,.49f,.56f),i==0 ? Honey : theme.edge,4,1,1,
                    Quaternion.Euler(0,0,-angle*Mathf.Rad2Deg));
            }
            closedGate=Node("Gate seal",scene,P(0,.04f,7.08f));
            var bars=new DungeonMesh();
            for(int k=-4;k<=4;++k)
            {
                float h=3.22f-.044f*k*k;
                bars.Block(P(.29f*k,h*.5f,0),.103f,h,.145f,theme.wall);
            }
            bars.Block(P(0,1.35f,-.11f),2.72f,.17f,.16f,theme.edge);
            bars.Gem(P(0,1.35f,-.21f),.56f,.82f,.38f,Honey);
            Attach(closedGate,bars,paint);
        }

        internal DungeonEnemyActor[] PopulateField(DungeonField f)
        {
            var geometry = new DungeonMesh();
            foreach (var block in f.blocks)
            {
                var pos=P(block.x*.01f,.03f,block.z*.01f);
                var shade=FieldCircle("Pillar shade",new Color(.09f,.06f,.13f,.07f),.22f,.14f);
                shade.localPosition=pos+P(.12f,-.008f,.22f);
                shade.localScale=P(1.13f,1,1.26f);
                geometry.Block(pos+P(0,.09f,0),1.51f,.17f,1.51f,theme.wall);
                geometry.Block(pos+P(0,.20f,0),1.42f,.1f,1.42f,theme.edge);
                FieldLandmark(geometry,pos+P(0,.25f,0),block.x>0?1:-1);
            }
            var standingStones=Node("Field obstacles",scene,Vector3.zero);
            Attach(standingStones,geometry,paint);
            var actors=new DungeonEnemyActor[f.foes.Length];
            for (int i=0; i<actors.Length; ++i)
            {
                var e=f.foes[i];
                var t=BuildEnemy(scene, f.boss);
                if (f.boss) Guardian=t;
                t.localPosition=P(e.x*.01f,.035f,e.z*.01f);
                actors[i]=t.GetComponent<DungeonEnemyActor>();
                t.gameObject.SetActive(e.hp>0);
            }
            SetFieldExit(f.Open);
            return actors;
        }

        internal void SetFieldExit(bool open)
        {
            if (closedGate) closedGate.gameObject.SetActive(!open);
            if (exitSigil) exitSigil.gameObject.SetActive(open);
            if (spring) spring.gameObject.SetActive(!open);
            if (chest && open) OpenChest(0);
        }

        // Both rings and their fade are vertex-painted and owned by this room.
        internal Transform FieldCircle(string name, Color edge, float fill, float thickness)
        {
            var disk = new DungeonMesh();
            Color face = edge; face.a = fill;
            for (int i=0; i<48; ++i)
            {
                float a=i*Mathf.PI/24f, b=(i+1)*Mathf.PI/24f;
                Vector3 u=Polar(a,1), v=Polar(b,1), inner=u*(1-thickness), next=v*(1-thickness);
                if (fill>0) disk.Face(Vector3.zero,inner,next,face);
                disk.Face(inner,u,v,edge);
                disk.Face(inner,v,next,edge);
            }
            var ring = Node(name,scene,Vector3.zero);
            Attach(ring,disk,mistPaint);
            return ring;
        }
    }
}
