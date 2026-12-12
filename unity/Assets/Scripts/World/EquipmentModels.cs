using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Authored in attachment-local units. The socket supplies the recipe's actual width,
    // height and depth. Vertex-painted surfaces keep every wearable to one draw call.
    internal static partial class EquipmentModels
    {
        private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        private static Color32 Ink(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        private static readonly Color Gold = Ink(0xeab562), Brass = Ink(0xa07849), Ivory = Ink(0xffedca),
            Mint = Ink(0xa5e3d4), Ice = Ink(0xaddef3), Lavender = Ink(0xc4a5db), Leaf = Ink(0x709567);

        internal static string Slot(string id)
        {
            switch (id)
            {
                case "traveler-hat": case "ember-horns": case "frost-crown": case "moonflower-crown":
                case "coral-tiara": case "gear-goggles":
                case "acorn-cap": case "prism-goggles": case "astral-diadem": return "head";
                case "red-scarf": case "sealstone-pendant": case "snowflake-scarf": case "dewdrop-necklace":
                case "pearl-pendant": case "clockwork-locket":
                case "sundial-pendant": case "sample-vial": case "moon-egg-locket": return "neck";
                case "traveler-cape": case "blazing-cape": case "aurora-cape": case "butterfly-cape":
                case "tide-cape": case "brass-cape":
                case "owl-mantle": case "circuit-coat": case "starwing-mantle": return "back";
                case "little-starlight": case "drifting-embers": case "snowfall": case "firefly-orbit":
                case "bubble-orbit": case "gear-orbit":
                case "ivy-orbit": case "ion-orbit": case "comet-orbit": return "aura";
                default: return null;
            }
        }

        internal static Mesh Build(string id, bool keepReadable = false)
        {
            var g = new DungeonMesh();
            switch (Slot(id))
            {
                case "head": Head(g, id); break;
                case "neck": Neck(g, id); break;
                case "back": Cape(g, id); break;
                case "aura": Aura(g, id); break;
                default: throw new System.ArgumentOutOfRangeException(nameof(id));
            }
            return g.Bake(id, keepReadable);
        }

        private static void Orb(DungeonMesh g, Vector3 p, Vector3 size, Color color, int sides = 12)
        {
            const int rings = 7;
            for (int i = 0; i < rings; i++)
            {
                float a = Mathf.PI * i / rings, b = Mathf.PI * (i + 1) / rings;
                float y1 = -.5f * Mathf.Cos(a), y2 = -.5f * Mathf.Cos(b);
                g.Form(p + Vector3.up * size.y * (y1+y2) * .5f, P(size.x, size.y * (y2-y1), size.z),
                    color, sides, Mathf.Sin(a), Mathf.Sin(b), Quaternion.identity);
            }
        }

        private static Vector3 LoopPoint(float angle, float rx, float rz, float drape) =>
            P(Mathf.Sin(angle) * rx, -drape * (.5f + .5f * Mathf.Cos(angle)), -Mathf.Cos(angle) * rz);

        private static void Loop(DungeonMesh g, float rx, float rz, float width, float drape, Color color)
        {
            const int count = 32;
            const int sides = 8;
            Vector3 Point(int arc, int section)
            {
                float a = arc * 2f * Mathf.PI/count, t = section * 2f * Mathf.PI/sides;
                var radial = P(Mathf.Sin(a), 0, -Mathf.Cos(a));
                return LoopPoint(a, rx, rz, drape) + width * .5f * (Mathf.Cos(t) * radial + Mathf.Sin(t) * Vector3.up);
            }
            for (int i = 0; i < count; i++)
                for (int j = 0; j < sides; j++)
                {
                    var a = Point(i,j); var b = Point(i,j+1);
                    var c = Point(i+1,j+1); var d = Point(i+1,j);
                    g.Face(a,b,c,color); g.Face(a,c,d,color);
                }
        }

        private static void Panel(DungeonMesh g, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color face, Color lining)
        {
            g.Face(a, b, c, face); g.Face(a, c, d, face);
            g.Face(c, b, a, lining); g.Face(d, c, a, lining);
        }

        private static Vector3 Radial(float angle) => P(Mathf.Sin(angle), Mathf.Cos(angle), 0);

        // Flat star with a raised centre; reversing the relief on the back preserves the silhouette on a turn.
        private static void Star(DungeonMesh g, Vector3 center, float r, int points, Color c)
        {
            for (int i = 0; i < 2 * points; i++)
            {
                var a = center + Radial(i * Mathf.PI / points) * (i % 2 == 0 ? r : r * .35f);
                var b = center + Radial((i+1) * Mathf.PI / points) * (i % 2 == 0 ? r * .35f : r);
                g.Face(center + Vector3.back * r * .26f, a, b, c);
                g.Face(center + Vector3.forward * r * .26f, b, a, c);
            }
        }

        private static void Gear(DungeonMesh g, Vector3 center, float radius, Color metal)
        {
            const int teeth = 8, steps = teeth * 4;
            for (int i = 0; i < steps; i++)
            {
                var a = Radial(2 * Mathf.PI * i / steps);
                var b = Radial(2 * Mathf.PI * (i+1) / steps);
                float r1 = i % 4 == 1 || i % 4 == 2 ? radius : radius * .78f;
                float r2 = (i+1) % 4 == 1 || (i+1) % 4 == 2 ? radius : radius * .78f;
                var front = center + Vector3.back * radius * .18f;
                var back = center + Vector3.forward * radius * .18f;
                var innerA = a * radius * .36f; var innerB = b * radius * .36f;
                Panel(g, front+innerA, front+a*r1, front+b*r2, front+innerB, metal, metal);
                Panel(g, back+innerB, back+b*r2, back+a*r1, back+innerA, metal, metal);
                Panel(g, front+a*r1, back+a*r1, back+b*r2, front+b*r2, Brass, Brass);
                Panel(g, front+innerA, front+innerB, back+innerB, back+innerA, Brass, Brass);
            }
        }

        private static void Disc(DungeonMesh g, Vector3 center, float diameter, float depth, Color c)
            => g.Form(center, P(diameter, depth, diameter), c, 20, 1, 1, Quaternion.Euler(90,0,0));

        private static void SnowCrystal(DungeonMesh g, Vector3 center, float r, Color c)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                var d = Radial(a);
                var fork = center + d * r * .58f;
                g.Limb(center, center + d * r, r * .18f, .6f, c);
                for (int sign = -1; sign <= 1; sign += 2)
                    g.Limb(fork, fork + Radial(a + sign*.68f)*r*.32f, r*.13f, .55f, c);
            }
        }

        private static void Flower(DungeonMesh g, Vector3 p, float r, Color c)
        {
            for (int i = 0; i < 5; i++)
                Orb(g, p + Radial(i * Mathf.PI * .4f) * r * .56f, P(r*.81f,r*.82f,r*.46f), c, 8);
            Orb(g, p + Vector3.back*r*.24f, Vector3.one*r*.53f, Gold, 8);
        }

        private static void Head(DungeonMesh g, string id)
        {
            if (id == "acorn-cap") { AcornCap(g); return; }
            if (id == "prism-goggles") { PrismGoggles(g); return; }
            if (id == "astral-diadem") { AstralDiadem(g); return; }
            if (id == "traveler-hat")
            {
                g.Prism(P(0,.02f,0),1.28f,.06f,1.19f,Ink(0xc4a16c),24,.96f);
                g.Prism(P(0,.105f,0),1.01f,.16f,.96f,Ink(0x617c4c),24,.86f);
                g.Prism(P(0,.256f,0),.87f,.15f,.83f,Ink(0x78975b),24,.53f);
                g.Prism(P(0,.355f,0),.465f,.06f,.442f,Ink(0x78975b),24,.26f);
                g.Prism(P(0,.092f,0),1.025f,.065f,.977f,Ink(0x796047),24,.95f);
                g.Limb(P(-.29f,.10f,-.36f), P(-.51f,.28f,-.34f),.08f,.17f,Ivory);
                g.Gem(P(-.39f,.20f,-.37f),.12f,.14f,.045f,Ivory);
                return;
            }
            if (id == "gear-goggles")
            {
                Loop(g,.51f,.51f,.09f,0,Ink(0x71523f));
                g.Limb(P(-.15f,.03f,-.52f), P(.15f,.03f,-.52f),.048f,1,Brass);
                for (int s=-1; s<=1; s+=2)
                {
                    var p=P(s*.23f,.045f,-.48f);
                    Disc(g,p,.39f,.10f,Brass);
                    Disc(g,p+Vector3.back*.06f,.32f,.035f,Gold);
                    Orb(g,p+Vector3.back*.086f,P(.263f,.263f,.082f),Ink(0xc1803d));
                    Orb(g,p+P(-.04f,.06f,-.122f),P(.095f,.038f,.018f),Ivory,8);
                    Gear(g,p+P(s*.18f,.03f,-.035f),.085f,Gold);
                }
                return;
            }
            if (id == "ember-horns")
            {
                Loop(g,.505f,.50f,.085f,0,Ink(0x514853));
                for (int s=-1;s<=1;s+=2)
                {
                    var a=P(.33f*s,.035f,-.16f); var b=P(.58f*s,.22f,-.14f);
                    var c=P(.59f*s,.35f,-.09f); var tip=P(.53f*s,.48f,-.06f);
                    g.Limb(a,b,.23f,.71f,Ink(0x514353));
                    g.Limb(b,c,.164f,.63f,Ink(0xbd5945));
                    g.Limb(c,tip,.108f,0,Ink(0xffaa55));
                    g.Limb(a+P(0,.002f,-.078f),b+P(0,.035f,-.052f),.025f,.32f,Gold);
                }
                return;
            }
            if (id == "frost-crown")
            {
                Loop(g,.51f,.51f,.08f,0,Ice);
                for (int i=0;i<8;i++)
                {
                    float a=i*Mathf.PI/4;
                    var p=LoopPoint(a,.49f,.49f,0);
                    float h=i==0 ? .38f : i%2==0 ? .31f : .20f;
                    g.Limb(p,p+Vector3.up*h*.50f,.16f,.82f,Ice,5);
                    g.Limb(p+Vector3.up*h*.5f,p+Vector3.up*h,.135f,0,Ivory,5);
                }
                g.Gem(P(0,.10f,-.53f),.22f,.28f,.095f,Ink(0x5ebce8));
                return;
            }
            if (id == "moonflower-crown")
            {
                Loop(g,.51f,.51f,.07f,.03f,Leaf);
                for (int i=-1;i<=1;i++)
                {
                    var p=LoopPoint(i*.87f,.50f,.50f,0);
                    Flower(g,p+P(0,.05f,-.026f),i==0?.145f:.11f,i==0?Ivory:Lavender);
                    g.Limb(p+P(.05f,-.015f,0),p+P(.19f,.11f,.035f),.083f,.03f,Leaf);
                }
                var moon=P(0,-.12f,-.53f);
                for (int i=0; i<9; i++)
                {
                    float a=(-.15f+i*.13f)*Mathf.PI, b=a+.13f*Mathf.PI;
                    g.Limb(moon+P(Mathf.Cos(a)*.056f,-Mathf.Sin(a)*.052f,0),
                        moon+P(Mathf.Cos(b)*.056f,-Mathf.Sin(b)*.052f,0),.024f,1,Ivory);
                }
                return;
            }
            Loop(g,.51f,.51f,.068f,0,Ink(0x78b8a6));
            for (int i=-1;i<=1;i++)
            {
                var p=LoopPoint(i*.86f,.48f,.48f,0); float s=i<0?-1:1;
                var mid=p+P(s*.025f,.16f,0);
                Color coral=Ink(0xe99386);
                g.Limb(p,mid,.080f,.75f,coral);
                g.Limb(mid,mid+P(-s*.04f,.14f,.025f),.061f,.36f,coral);
                g.Limb(mid-Vector3.up*.055f,mid+P(s*.09f,.012f,0),.055f,.7f,coral);
                g.Limb(mid+P(s*.09f,.012f,0),mid+P(s*.115f,.10f,0),.039f,.5f,coral);
            }
            Orb(g,P(0,.085f,-.54f),Vector3.one*.19f,Ivory);
        }

        private static void Neck(DungeonMesh g, string id)
        {
            if (id == "red-scarf" || id == "snowflake-scarf")
            {
                bool snow = id == "snowflake-scarf";
                Color main=snow?Ink(0x87bad8):Ink(0xb9444d), trim=snow?Ice:Ink(0xe77070);
                Loop(g,.505f,.505f,.138f,.018f,main);
                Loop(g,.518f,.518f,.052f,.004f,trim);
                for (int i=0;i<2;i++)
                {
                    var top=P(-.20f,-.015f,-.49f);
                    var knee=top+P(i==0?-.10f:.06f,-.14f,-.04f);
                    var tip=knee+P(i==0?-.03f:.08f,i==0?-.16f:-.09f,.015f);
                    var width=Vector3.right*.065f;
                    Panel(g,top-width,top+width,knee+width,knee-width,main,main);
                    Panel(g,knee-width,knee+width,tip+width,tip-width,main,main);
                    for(int j=-1;j<=1;j++)
                        g.Limb(tip+width*j*.72f, tip+width*j*.72f+P(-.008f,-.055f,0),.026f,.74f,trim);
                    if (snow) SnowCrystal(g,knee+Vector3.back*.012f,.043f,Ivory);
                }
                Orb(g,P(-.20f,-.038f,-.50f),P(.19f,.136f,.145f),trim);
                return;
            }
            Color chain = id=="dewdrop-necklace" ? Leaf : id=="pearl-pendant" ? Ink(0x589f9f) : Brass;
            Loop(g,.515f,.526f,.036f,.105f,chain);
            var p=P(0,-.221f,-.552f);
            g.Limb(p+Vector3.up*.133f,p+Vector3.up*.046f,.037f,1,chain);
            switch (id)
            {
                case "sundial-pendant": SunPendant(g,p); break;
                case "sample-vial": Vial(g,p); break;
                case "moon-egg-locket": EggLocket(g,p); break;
                case "sealstone-pendant":
                    g.Gem(p,.25f,.265f,.11f,Ink(0x534956));
                    var a=p+P(-.045f,.093f,-.051f); var b=p+P(.038f,.014f,-.070f);
                    var c=p+P(-.028f,-.024f,-.066f);
                    g.Limb(a,b,.027f,1,Ink(0xff914b)); g.Limb(b,c,.026f,1,Gold);
                    g.Limb(c,p+P(.008f,-.090f,-.050f),.026f,.50f,Ink(0xff914b)); break;
                case "dewdrop-necklace":
                    g.Limb(p+Vector3.up*.124f,p+P(.13f,.16f,0),.066f,.04f,Leaf);
                    var teal=Ink(0x55c6bd);
                    g.Form(p+Vector3.up*.035f,P(.20f,.16f,.14f),teal,10,1,.04f,Quaternion.identity);
                    Orb(g,p-Vector3.up*.05f,P(.20f,.16f,.14f),teal);
                    g.Gem(p+P(-.045f,-.023f,-.060f),.032f,.071f,.025f,Mint); break;
                case "pearl-pendant":
                    for (int i=-3;i<=3;i++)
                    {
                        float angle=i*.245f;
                        g.Limb(p+P(0,-.084f,.004f),p+P(Mathf.Sin(angle)*.205f,.116f-.087f*Mathf.Abs(i)/3f,0),
                            .047f,1.25f,i%2==0?Gold:Brass,8);
                    }
                    Orb(g,p+P(0,-.012f,-.045f),Vector3.one*.126f,Ivory); break;
                case "clockwork-locket":
                    Disc(g,p,.274f,.082f,Brass); Disc(g,p+Vector3.back*.051f,.207f,.027f,Ivory);
                    for(int i=0;i<12;i++)
                    {
                        var d=Radial(i*Mathf.PI/6); var front=p+Vector3.back*.071f;
                        g.Limb(front+d*.078f,front+d*.09f,.010f,1,Brass,4);
                    }
                    var hand=p+Vector3.back*.077f;
                    g.Limb(hand,hand+P(.042f,.030f,0),.014f,.72f,Ink(0x544757));
                    g.Limb(hand,hand+P(-.018f,.067f,0),.014f,.72f,Ink(0x544757));
                    g.Block(p+Vector3.up*.151f,.055f,.038f,.041f,Gold); break;
            }
        }

        // u traverses the shoulders around the back, v falls from collar to hem.
        // Six flutes in the cloth cast real shadows as the companion turns.
        private static Vector3 Cloth(float u, float v, string id)
        {
            float angle=u*1.89f;
            float fold=Mathf.Cos(u*Mathf.PI*3f);
            // Curve the embroidery and flame tips continuously across the fabric.
            if (id=="blazing-cape" || id=="tide-cape")
            {
                float stripe = id=="blazing-cape" ? .74f+.17f*Mathf.Cos(u*24) : .78f+.045f*Mathf.Cos(u*13);
                const float seam=10f/12f;
                v = v<=seam ? v*stripe/seam : Mathf.Lerp(stripe,1f,(v-seam)/(1f-seam));
            }
            float hem=.585f+.057f*fold-.065f*u*u;
            float r=.51f+.125f*v+.018f*fold*v;
            if (id=="butterfly-cape")
            {
                float lobe=Mathf.Sin(Mathf.Abs(u)*Mathf.PI);
                hem=.30f+.18f*lobe+.23f*Mathf.Sin(Mathf.Abs(u)*2f*Mathf.PI);
                r+=.21f*Mathf.Abs(u)*Mathf.Sin(v*Mathf.PI);
            }
            float collarDrop=.17f*(1f-Mathf.Cos(angle));
            return P(Mathf.Sin(angle)*r, -.018f-Mathf.Lerp(collarDrop,hem,v),
                Mathf.Cos(angle)*(.525f+.11f*v+.026f*fold*v)+.030f*v);
        }

        private static void Cape(DungeonMesh g, string id)
        {
            if (id == "starwing-mantle" || id == "owl-mantle" || id == "circuit-coat")
            {
                ExpeditionMantle(g,id);
                return;
            }
            Color outer, lining, band;
            bool butterfly=id=="butterfly-cape";
            switch(id)
            {
                case "blazing-cape": outer=Ink(0x81414a); lining=Ink(0x552e3c); band=Ink(0xf19a4e); break;
                case "aurora-cape": outer=Ink(0x77b9b6); lining=Ink(0x9287ba); band=Lavender; break;
                case "butterfly-cape": outer=Ink(0x9b82b1); lining=Ink(0x6c5c84); band=Ivory; break;
                case "tide-cape": outer=Ink(0x468b9a); lining=Ink(0x35586f); band=Mint; break;
                case "brass-cape": outer=Ink(0x475673); lining=Ink(0xad834f); band=Gold; break;
                default: outer=Ink(0x769065); lining=Ink(0xc1ac81); band=Ink(0xa8b886); break;
            }
            const int columns=28, rows=12;
            for(int i=0;i<columns;i++)
            {
                float u0=-1f+2f*i/columns, u1=-1f+2f*(i+1)/columns, u=(u0+u1)*.5f;
                for(int j=0;j<rows;j++)
                {
                    float v0=j/(float)rows, v1=(j+1)/(float)rows;
                    Color c=outer;
                    if (id=="aurora-cape") c=Color.Lerp(outer,lining,Mathf.Clamp01(.13f+.57f*v0+.23f*Mathf.Sin(u*4)));
                    if (id=="blazing-cape" && j>=10) c=band;
                    if (id=="tide-cape" && j==9) c=band;
                    if (butterfly && Mathf.Abs(Mathf.Sin(u*8f+v1*.9f))<.18f) c=lining;
                    if(j==rows-1) c=band;
                    Panel(g,Cloth(u0,v0,id),Cloth(u0,v1,id),
                        Cloth(u1,v1,id),Cloth(u1,v0,id),c,lining);
                }
            }
            Loop(g,.512f,.526f,.035f,.34f,butterfly?Leaf:lining);
            var clasp=LoopPoint(-.68f,.512f,.526f,.34f);
            if(id=="brass-cape") Gear(g,clasp,.087f,Gold);
            else if(id=="aurora-cape") Star(g,clasp,.085f,5,Ivory);
            else Orb(g,clasp,P(.127f,.119f,.055f),butterfly?Leaf:Gold);
            for(int i=-1;i<=1;i++)
            {
                var p=Cloth(i*.38f,.77f,id) + P(0,0,.038f);
                if(id=="brass-cape") Gear(g,p,.062f,Gold);
                if(butterfly && i!=0)
                {
                    Orb(g,p,P(.094f,.081f,.045f),Ivory,8);
                    Orb(g,p+P(i*.086f,.075f,-.026f),P(.055f,.053f,.045f),Ivory,8);
                }
            }
        }

        private static void Aura(DungeonMesh g, string id)
        {
            if (id == "ivy-orbit" || id == "ion-orbit" || id == "comet-orbit")
            {
                ExpeditionOrbit(g,id);
                return;
            }
            int count=id=="snowfall"?6 : id=="drifting-embers" || id=="bubble-orbit" ? 7 : 5;
            for(int i=0;i<count;i++)
            {
                float a=(i+.29f)*Mathf.PI*2/count;
                var p=P(.50f*Mathf.Cos(a),.31f*Mathf.Sin(2*a+.30f),.51f*Mathf.Sin(a));
                float r=i%3==0 ? .073f : i%3==1 ? .055f : .043f;
                switch(id)
                {
                    case "little-starlight":
                        Star(g,p,r,4,i%2==0?Gold:Ivory);
                        Star(g,p+P(.056f,.072f,.014f),r*.32f,4,Ivory); break;
                    case "drifting-embers":
                        g.Gem(p,r*1.2f,r*2.2f,r*.88f,Ink(0xec804a));
                        g.Limb(p+Vector3.up*r*.45f,p+P(r*.66f,r*1.53f,0),r*.66f,0,Gold);
                        g.Gem(p+P(-.037f,.065f,.010f),.025f,.036f,.019f,Gold); break;
                    case "snowfall":
                        SnowCrystal(g,p,r*1.31f,i%2==0?Ice:Ivory);
                        g.Gem(p+P(-.049f,.082f,.012f),.023f,.032f,.02f,Ivory); break;
                    case "firefly-orbit":
                        Orb(g,p,P(r*.74f,r*1.5f,r*.78f),Ink(0x71944f),8);
                        Orb(g,p+Vector3.down*r*.37f,Vector3.one*r*1.05f,Ink(0xf5da73),10);
                        for(int s=-1;s<=1;s+=2)
                            Orb(g,p+P(s*r*.59f,r*.28f,0),P(r*1.02f,r*.60f,r*.36f),Mint,10);
                        g.Gem(p+P(-.037f,-.057f,.021f),.018f,.025f,.016f,Gold); break;
                    case "bubble-orbit":
                        // Hollow intersecting arcs let the scenery show through, including on transparent desktop windows.
                        for(int j=0;j<20;j++)
                        {
                            var d=Radial(j*Mathf.PI/10f)*r; var e=Radial((j+1)*Mathf.PI/10f)*r;
                            g.Limb(p+d,p+e,r*.19f,1,j<9?Ice:Mint);
                            if(j<7 || j>13) g.Limb(p+P(d.x*.27f,d.y,d.x*.94f),p+P(e.x*.27f,e.y,e.x*.94f),r*.14f,1,Ice);
                        }
                        Orb(g,p+P(-r*.40f,r*.57f,-r*.43f),Vector3.one*r*.4f,Ivory,8); break;
                    case "gear-orbit":
                        Gear(g,p,r,i%2==0?Gold:Ink(0xc28b65));
                        Star(g,p+P(.046f,.071f,0),r*.32f,4,Ivory); break;
                }
            }
        }
    }
}
