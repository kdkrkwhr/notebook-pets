using UnityEngine;
using Random = System.Random;

namespace NoteBuddy.UnityGame
{
    public sealed partial class DungeonGenerator3D
    {
        // All floor inlays stay below the .03 m walking plane. Leave the path down the middle
        // and the near camera corner open. Each room still owns just one opaque scenery mesh.
        private void BuildExpeditionRoom(DungeonMesh g, float w, bool final, Random rng)
        {
            if (region == "dragonnest")
            {
                NestPlatform(g, w, final, rng);
                return;
            }
            bool ruins = region == "forestruins";
            g.Block(P(0,-.38f,0), w*2+.12f,.70f,6.82f,theme.wall);
            int rows = ruins ? 7 : 5;
            float step = 6.7f/rows;
            for (int j=0; j<rows; ++j)
            {
                float left = -w;
                while (left < w-.01f)
                {
                    float span = ruins ? .83f + (float)rng.NextDouble()*.76f : w/3;
                    float right = Mathf.Min(w, left + span);
                    if (w-right < .4f) right = w;
                    var center = P((left+right)*.5f,-.028f,-3.35f+(j+.5f)*step);
                    var tint = Color.Lerp(theme.floor, theme.edge, (float)rng.NextDouble()*(ruins ? .32f : .12f));
                    g.Block(center, right-left-.025f,.064f,step-.027f,tint);
                    if (!ruins)
                    {
                        g.Block(center+P(0,.034f,step*.39f),.33f,.008f,.024f,theme.wall);
                        g.Block(center+P(-.16f,.035f,step*.39f),.05f,.009f,.034f,theme.edge);
                    }
                    left = right;
                }
            }
            if (ruins) SunDial(g, final ? 1.75f : 1.38f);
            for (int s=-1; s<=1; s+=2)
            {
                if (ruins) RuinedArcade(g,w,s,final);
                else ResearchBay(g,w,s,final);
            }
        }

        private static Vector3 Polar(float angle, float radius) => P(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);

        private void SunDial(DungeonMesh g, float radius)
        {
            var stone = Color.Lerp(theme.edge,theme.floor,.54f);
            g.Prism(P(0,.005f,0),radius*2,.008f,radius*2,stone,32);
            g.Prism(P(0,.010f,0),radius*1.92f,.008f,radius*1.92f,theme.floor,32);
            for (int i=0; i<16; ++i)
            {
                float a = i*Mathf.PI/8;
                g.Block(Polar(a, radius*.87f)+Vector3.up*.015f,.065f,.012f,i%2==0 ? .22f : .10f,theme.edge,a*Mathf.Rad2Deg);
                if (i%2!=0) continue;
                var peak = Polar(a,radius*.72f);
                var half = Polar(a+Mathf.PI*.5f,.125f);
                var mid = Polar(a,radius*.34f);
                var y = Vector3.up*.017f;
                g.Face(y,mid-half+y,peak+y,stone);
                g.Face(y,peak+y,mid+half+y,theme.edge);
            }
        }

        private void RuinedArcade(DungeonMesh g, float w, int s, bool final)
        {
            var limestone = BookInk.Hex("C4B591");
            var moss = BookInk.Hex("78A451");
            var leaves = BookInk.Hex("A2C858");
            Vector3 p = P(s*(w-.42f),0,2.78f);
            float high = s < 0 ? 1.97f : 1.44f;
            g.Block(P(s*w,.12f,0),.48f,.45f,6.86f,theme.wall);
            for (int i=0; i<7; ++i)
            {
                float h = .33f + .09f*Mathf.Cos(i*3+s);
                var stone = P(s*w,h*.5f,-2.86f + i*.96f);
                g.Block(stone,.57f,h,.93f,limestone);
                g.Block(stone+Vector3.up*(h*.5f),.61f,.13f,.95f,moss,2*i-6);
                if ((i+s+1)%3 == 0)
                {
                    var grass = stone+P(-.33f*s,.24f,.24f);
                    for (int k=-1; k<=1; ++k)
                        g.Leaf(grass,grass+P(-.21f*s,.32f-.09f*k,k*.24f),P(.01f,.01f,.08f),P(-.05f*s,.02f,0),leaves,moss);
                    g.Gem(grass+P(-.04f*s,.25f,.12f),.17f,.14f,.17f,theme.accent);
                }
            }
            g.Block(p+P(0,.21f,0),1.03f,.42f,.99f,limestone);
            for (int i=0;i<4;i++)
                g.Block(p+P(0,.42f+high*(i+.5f)*.25f,0),.71f,high*.25f-.018f,.72f,
                    i%2==0 ? theme.edge : limestone, (i-2)*2*s);
            var cap = p+P(0,.46f+high,0);
            g.Block(cap,1.02f,.22f,.91f,theme.edge);
            g.Block(cap+P(0,.16f,0),.95f,.14f,.85f,moss);
            // Offset voussoirs outline a broken arch, leaving daylight over the exit.
            int blocks = s<0 ? (final ? 5 : 4) : 2;
            for (int i=0; i<blocks; ++i)
            {
                float angle = .19f + i*.365f;
                var arch = cap+P(-s*1.27f*(1-Mathf.Cos(angle)),.15f+1.28f*Mathf.Sin(angle),0);
                g.Form(arch,P(.5f,.45f,.62f),i%2==0 ? theme.edge : limestone,4,1,1,Quaternion.Euler(0,0,s*angle*Mathf.Rad2Deg));
                if (i==blocks-1) g.Gem(arch+P(0,.26f,0),.61f,.21f,.68f,moss);
            }
            for (int i=0; i<5; i++)
            {
                var vine=cap+P(-s*(.28f+.07f*Mathf.Sin(i*1.4f)),.14f-.29f*i,-.48f);
                g.Limb(vine,vine+P(-.02f*s,-.32f,0),.036f,1,theme.wall);
                g.Leaf(vine,vine+P((i%2==0 ? -.27f : .26f)*s,-.22f,-.08f),
                       P(.04f,.09f,.02f),P(0,.025f,-.08f),leaves,moss);
            }
            var step = P(s*(w-1.1f),.16f,2.75f);
            g.Block(step,.95f,.32f,1.3f,theme.edge,-s*9);
            g.Block(step+P(0,.21f,0),.87f,.12f,1.19f,moss,s*4);
        }

        private void ResearchBay(DungeonMesh g, float w, int s, bool final)
        {
            var pipe = BookInk.Hex("485675");
            var blue = BookInk.Hex("279DAF");
            var signal = BookInk.Hex("FFAC68");
            var upright = P(s*(w-.43f),0,2.58f);
            float h = (s<0 ? 2.3f : 1.62f) + (final ? .42f : 0);
            g.Block(P(s*w,.12f,0),.35f,.38f,6.83f,theme.wall);
            g.Block(P(s*w,.33f,0),.23f,.09f,6.79f,theme.accent);
            // Stepped conductors and hazard marks guide the eye toward the two specimen tanks.
            for (int i=0;i<3;i++)
            {
                float x = s*(1.78f+i*.19f);
                var a=P(x,.016f,-3.33f);
                var b=P(x,.016f,-.84f-i*.14f);
                var c=b+P(s*.89f,0,.89f);
                var color=i==1 ? theme.accent : theme.wall;
                g.Limb(a,b,.025f,1,color,4);
                g.Limb(b,c,.025f,1,color,4);
                g.Limb(c,P(c.x,.016f,2.38f),.025f,1,color,4);
                g.Prism(c,.105f,.021f,.105f,theme.edge,8);
            }
            for (int i=0;i<6;i++)
                g.Block(P(s*(w-.38f),.013f,-2.75f+i*.29f),.13f,.018f,.29f,signal,s*45);
            g.Prism(upright+P(0,.26f,0),1.61f,.54f,1.61f,theme.wall,10,.89f);
            g.Prism(upright+P(0,.51f,0),1.43f,.10f,1.43f,theme.edge,12);
            g.Prism(upright+P(0,.53f+h*.5f,0),1.14f,h,1.14f,blue,16);
            g.Prism(upright+P(0,.48f+h*.30f,0),1.15f,h*.6f,1.15f,BookInk.Hex("38CBC4"),16);
            g.Prism(upright+P(0,.52f+h*.6f,0),1.17f,.048f,1.17f,theme.accent,16);
            for (int i=0;i<6;i++)
            {
                var rail=upright+Polar(i*Mathf.PI/3,.58f);
                g.Block(rail+P(0,.53f+h*.5f,0),.08f,h,.08f,pipe);
                float y = .69f+.31f*i;
                var bubble = upright+Polar(2.52f+.26f*Mathf.Sin(i*4.2f),.58f);
                if (y < .47f+h) g.Oval(bubble+P(0,y,0),Vector3.one*(i%2==0 ? .11f : .06f),theme.light,7);
            }
            var lid=upright+P(0,.57f+h,0);
            g.Prism(lid,1.38f,.24f,1.38f,theme.wall,12);
            g.Prism(lid+P(0,.14f,0),1.33f,.07f,1.33f,theme.accent,12);
            g.Prism(lid+P(0,.25f,0),1.19f,.17f,1.19f,pipe,12,.7f);
            var elbow=lid+P(0,.53f,0);
            g.Limb(lid,elbow,.24f,1,pipe);
            g.Limb(elbow,elbow+P(s*.93f,0,0),.24f,1,pipe);
            g.Limb(elbow+P(s*.93f,0,0),upright+P(s*.93f,0,0),.24f,1,pipe);
            var console = upright+P(-s*.88f,0,-.71f);
            g.Block(console+P(0,.38f,0),.74f,.76f,.47f,theme.wall);
            g.Form(console+P(0,.86f,-.03f),P(.79f,.13f,.52f),theme.edge,4,1,1,Quaternion.Euler(-24,0,0));
            for(int j=0;j<4;j++)
                g.Block(console+P(-.24f+j*.16f,.93f,-.13f),.11f,.055f,.08f,j==1 ? signal : theme.accent);
        }

        private void NestPlatform(DungeonMesh g, float w, bool final, Random rng)
        {
            var basalt = BookInk.Hex("473663");
            var bone = BookInk.Hex("ECD4B2");
            var night = BookInk.Hex("423458");
            float span = w*2+.48f;
            g.Prism(P(0,-.54f,0),span*.84f,1.03f,6.2f,theme.wall,16,1.22f);
            g.Prism(P(0,-.20f,0),span,.30f,7.42f,theme.edge,16,.995f);
            g.Prism(P(0,-.07f,0),span,.15f,7.45f,theme.floor,16);
            g.Prism(P(0,.006f,0),5.78f,.005f,5.78f,basalt,32);
            g.Prism(P(0,.009f,0),5.69f,.005f,5.69f,theme.floor,32);
            var previous = Vector3.zero;
            for (int i=0; i<20; ++i)
            {
                float angle = i * Mathf.PI / 10f;
                var node = Polar(angle,1.65f+(float)rng.NextDouble()*.93f)+Vector3.up*.017f;
                if(i%5!=0) g.Limb(previous,node,.018f,1,theme.edge,4);
                g.Prism(node,i%5==2 ? .17f : .08f,.011f,i%5==2 ? .17f : .08f,theme.accent,6);
                if(i%5==2)
                    g.Block(node,.044f,.014f,.34f,theme.accent,angle*Mathf.Rad2Deg);
                previous=node;
            }
            for (int s=-1;s<=1;s+=2)
            {
                for (int i=0;i<8;i++)
                {
                    var edge = Polar(.55f+i*.28f,1);
                    var p = P(edge.x*w*s,0,edge.z*3.42f);
                    float h = (i<3 ? 1.04f : .21f) + (float)rng.NextDouble()*.38f;
                    g.Prism(p+P(0,h*.5f-.31f,0),.98f,h+.6f,1.05f,i%2==0 ? night : basalt,6,.76f);
                    g.Prism(p+P(0,h-.02f,0),.72f,.08f,.79f,theme.edge,6);
                    if (i>2) continue;
                    Vector3 a=p+P(0,h,0);
                    Vector3 b=a+P(.21f*s,.80f,0);
                    Vector3 c=b+P(-.25f*s,.79f,.15f);
                    Vector3 tip=c+P(-.66f*s,final ? .69f : .38f,.24f);
                    g.Limb(a,b,.49f,.73f,theme.edge,7);
                    g.Limb(b,c,.36f,.65f,bone,7);
                    g.Limb(c,tip,.24f,.02f,bone,7);
                    g.Limb(b,b+(c-b)*.13f,.38f,.95f,theme.accent,7);
                }
                var nest=P(s*(w-.97f),.16f,1.52f);
                g.Prism(nest,1.52f,.31f,1.51f,theme.wall,10,1.08f);
                for (int i=0;i<9;i++)
                {
                    var a=nest+Polar(i*.698132f,.67f);
                    var b=nest+Polar((i+1)*.698132f,.67f);
                    g.Limb(a+P(0,.12f,0),b+P(0,.28f,0),.17f,.62f,i%2==0 ? theme.edge : night);
                }
                for (int i=-1;i<=1;i++)
                {
                    float h=i==0 ? 1.09f : .64f;
                    var center=nest+P(.42f*i,h*.45f+.13f,i==0 ? .18f : -.22f);
                    g.Oval(center,P(h*.76f,h,h*.76f),i==0 ? bone : theme.haze,10,.18f);
                    g.Gem(center+P(0,.06f,-h*.352f),.155f,.25f,.07f,theme.edge);
                    g.Gem(center+P(0,.06f,-h*.376f),.09f,.17f,.06f,theme.accent);
                }
            }
        }
    }
}
