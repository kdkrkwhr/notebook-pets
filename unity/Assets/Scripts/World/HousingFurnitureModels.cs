using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Each catalog piece is one vertex-painted mesh, drawn with the same light as the baked set.
    // X and Z span one footprint. The world scales them to the actual number of purchased tiles.
    internal static class HousingFurnitureModels
    {
        private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        private static Color32 C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        private static readonly Color Wood = C(0x9a704e), Dark = C(0x674c40), Straw = C(0xd6ad76),
            Cream = C(0xf1e1bd), Leaf = C(0x699263), Moss = C(0x426f56), Blue = C(0x77b5bd),
            Rose = C(0xc97b76), Mint = C(0x9ebfaf), Clay = C(0xb57b5d), Stone = C(0xacb3aa);

        internal static Mesh Build(HousingItem item)
        {
            var g = new DungeonMesh();
            if (item.zone == "yard")
            {
                if (!ColorUtility.TryParseHtmlString(item.color, out var tint)) tint = Leaf;
                Garden(g, item.kind, item.variant, item.id, tint);
            }
            else Indoor(g, item.id);
            return g.Bake(item.id);
        }

        private static void Legs(DungeonMesh g, float dx, float dz, float height)
        {
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    g.Block(P(x * dx, height / 2, z * dz), .07f, height, .08f, Dark);
        }

        private static void Table(DungeonMesh g, bool round)
        {
            Legs(g, .31f, .28f, .48f);
            if (round) g.Prism(P(0,.50f,0), .92f,.08f,.90f, Wood, 14);
            else g.Block(P(0,.50f,0), .96f,.08f,.88f, Wood);
        }

        private static void Plants(DungeonMesh g, Vector3 p, float h, Color tint, int variation)
        {
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.40f, sway = .13f + (variation == 2 ? .10f : 0);
                var tip = p + P(Mathf.Cos(a)*sway, h*(.65f + .12f*(i%3)), Mathf.Sin(a)*sway);
                g.Limb(p, tip, .035f, .60f, Moss);
                var mid = Vector3.Lerp(p,tip,.73f) + P(.04f*Mathf.Cos(a),0,.04f*Mathf.Sin(a));
                g.Gem(mid, .13f, h*(variation == 1 ? .43f : .61f), .14f, i%2 == 0 ? tint : Color.Lerp(tint,Cream,.22f));
            }
        }

        private static void Indoor(DungeonMesh g, string id)
        {
            switch (id)
            {
                case "oliver-writing-table":
                    Table(g,false);
                    g.Block(P(-.12f,.56f,0),.40f,.025f,.32f,Cream,-12);
                    g.Prism(P(.23f,.59f,.13f),.12f,.10f,.12f,Dark);
                    g.Limb(P(.23f,.63f,.13f),P(.32f,.88f,.18f),.026f,.4f,Cream);
                    break;
                case "luna-quilt":
                    g.Block(P(0,.06f,0),.96f,.11f,.94f,Blue);
                    for (int i=0;i<3;i++) for (int j=0;j<3;j++)
                        g.Block(P((i-1)*.30f,.12f,(j-1)*.29f),.265f,.035f,.26f,(i+j)%2==0 ? Cream : Mint);
                    break;
                case "tori-tool-rack":
                    Legs(g,.32f,.19f,.40f);
                    g.Block(P(0,.57f,.12f),.88f,.65f,.09f,Wood);
                    for (int i=0;i<3;i++)
                    {
                        float x=(i-1)*.26f;
                        g.Block(P(x,.54f,.03f),.05f,.34f,.07f,Straw);
                        g.Block(P(x,.72f,.03f),.16f,.10f,.08f,Stone);
                    }
                    break;
                case "bram-lantern":
                    g.Prism(P(0,.08f,0),.62f,.16f,.62f,Dark,6);
                    g.Prism(P(0,.40f,0),.40f,.52f,.40f,Straw,6);
                    for (int i=0;i<4;i++)
                        g.Block(P(i%2==0 ? -.17f:.17f,.4f,i<2 ? -.17f:.17f),.05f,.56f,.05f,Dark);
                    g.Prism(P(0,.73f,0),.58f,.18f,.58f,Moss,6,.42f);
                    break;
                case "nest":
                    g.Prism(P(0,.095f,0),.89f,.19f,.88f,Wood,14,1.07f);
                    g.Prism(P(0,.19f,0),.91f,.06f,.88f,Straw,14);
                    g.Gem(P(0,.255f,0),.80f,.13f,.74f,Cream);
                    g.Gem(P(.04f,.32f,.22f),.54f,.11f,.22f,Mint);
                    break;
                case "bookshelf":
                    for (int x=-1; x<=1; x+=2) g.Block(P(x*.45f,.51f,0),.07f,1.02f,.80f,Wood);
                    g.Block(P(0,.52f,.34f),.85f,.95f,.06f,Dark);
                    for (int j=0; j<3; j++) g.Block(P(0,.06f+j*.46f,0),.96f,.06f,.83f,Straw);
                    for (int j=0;j<2;j++) for (int i=0;i<6;i++)
                    {
                        float height = .26f + .045f*((i+j)%3);
                        g.Block(P(-.32f+i*.12f,.09f+j*.46f+height/2,-.03f),.09f,height,.43f,
                            i%3==0 ? Rose : i%3==1 ? Mint : Cream);
                    }
                    break;
                case "desk":
                    Table(g,false);
                    g.Block(P(.22f,.40f,-.34f),.35f,.13f,.16f,Straw);
                    g.Block(P(.22f,.40f,-.44f),.09f,.035f,.025f,Dark);
                    g.Block(P(-.20f,.56f,.03f),.30f,.035f,.43f,Mint,-10);
                    break;
                case "lamp":
                    g.Prism(P(0,.035f,0),.51f,.07f,.50f,Wood);
                    g.Limb(P(0,.06f,0),P(0,.55f,0),.07f,1,Straw);
                    g.Prism(P(0,.66f,0),.60f,.30f,.60f,Cream,12,.54f);
                    break;
                case "side-table": Table(g,true); break;
                case "rug":
                    g.Block(P(0,.017f,0),.98f,.034f,.98f,Cream);
                    g.Block(P(0,.038f,0),.91f,.012f,.88f,Mint);
                    g.Block(P(0,.049f,0),.33f,.01f,.33f,Cream,45);
                    g.Block(P(0,.056f,0),.15f,.008f,.15f,Straw,45);
                    break;
                case "cushion":
                    g.Gem(P(0,.12f,0),.94f,.23f,.88f,Rose);
                    g.Gem(P(0,.17f,0),.82f,.12f,.76f,Cream);
                    g.Prism(P(0,.229f,0),.08f,.015f,.08f,Rose);
                    break;
                case "plant":
                    g.Prism(P(0,.19f,0),.48f,.36f,.48f,Clay,10,1.43f);
                    g.Prism(P(0,.37f,0),.73f,.07f,.73f,Straw,10);
                    Plants(g,P(0,.40f,0),.47f,Leaf,2);
                    break;
                case "wall-art":
                    g.Block(P(0,.05f,0),.70f,.10f,.40f,Wood);
                    g.Block(P(0,.43f,0),.88f,.72f,.10f,Straw);
                    g.Block(P(0,.44f,-.059f),.75f,.60f,.025f,C(0x596c85));
                    var prev = P(-.25f,.32f,-.078f);
                    for (int i=0; i<5; i++)
                    {
                        var next=P(-.25f+i*.125f,.38f+.13f*Mathf.Sin(i*1.55f),-.079f);
                        g.Limb(prev,next,.012f,1,Cream);
                        g.Gem(next,.06f,.06f,.025f,Cream);
                        prev=next;
                    }
                    break;
                case "curtain":
                    for(int s=-1; s<=1; s+=2)
                    {
                        g.Block(P(s*.40f,.04f,0),.14f,.08f,.48f,Wood);
                        g.Block(P(s*.40f,.56f,0),.035f,1.10f,.05f,Wood);
                        for (int i=0;i<4;i++)
                            g.Block(P(s*(.20f+i*.062f),.64f,-.01f*(i%2)),.066f,.86f,.045f,i%2==0 ? Cream : Straw);
                    }
                    g.Limb(P(-.48f,1.11f,0),P(.48f,1.11f,0),.055f,1,Dark);
                    break;
                case "tea":
                    g.Prism(P(0,.025f,0),.93f,.05f,.76f,Wood,12);
                    g.Prism(P(.07f,.16f,.04f),.38f,.24f,.36f,Mint,12,.83f);
                    g.Prism(P(.07f,.29f,.04f),.30f,.04f,.28f,Cream);
                    g.Limb(P(-.04f,.17f,.04f),P(-.23f,.28f,.04f),.12f,.55f,Mint);
                    for(int i=-1;i<=1;i+=2) g.Prism(P(i*.27f,.093f,-.17f),.14f,.12f,.14f,Cream,10,1.15f);
                    break;
                case "basket":
                    g.Prism(P(0,.19f,0),.71f,.36f,.64f,Wood,10,1.17f);
                    for(int j=0;j<3;j++) g.Prism(P(0,.12f+.115f*j,0),.75f+.035f*j,.035f,.69f+.035f*j,Straw,10);
                    for(int j=0;j<12;j++)
                    {
                        float a=j*Mathf.PI/12,b=(j+1)*Mathf.PI/12;
                        g.Limb(P(.38f*Mathf.Cos(a),.36f+.30f*Mathf.Sin(a),0),
                            P(.38f*Mathf.Cos(b),.36f+.30f*Mathf.Sin(b),0),.05f,1,Wood);
                    }
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(id), id, GameLanguage.Text("가구 도안이 없습니다.", "Furniture design unavailable."));
            }
        }

        private static void Garden(DungeonMesh g, string kind, int variant, string id, Color tint)
        {
            switch (kind)
            {
                case "flower":
                    g.Prism(P(0,.04f,0),.94f,.08f,.88f,Wood,10);
                    for (int i=0; i<8; i++)
                    {
                        float a=i*2.40f, radius=.105f*Mathf.Sqrt(i);
                        var foot=P(Mathf.Cos(a)*radius,.07f,Mathf.Sin(a)*radius);
                        var flower=foot+P(.017f,.23f+.04f*(i%3)+(variant==3 ? .15f : 0),0);
                        g.Limb(foot,flower,.028f,1,Moss);
                        g.Gem(foot+P(.04f,.09f,0),.12f,.06f,.07f,Leaf);
                        int petals=variant==1 || variant==3 ? 7 : 4;
                        for(int j=0;j<petals;j++)
                        {
                            float angle=2*Mathf.PI*j/petals;
                            g.Gem(flower+P(.052f*Mathf.Cos(angle),.02f,.052f*Mathf.Sin(angle)),
                                .095f,variant==2 ? .16f : .09f,.095f,tint);
                        }
                        g.Gem(flower+P(0,.045f,0),.07f,.055f,.07f,variant==3 ? Dark : Straw);
                    }
                    break;
                case "tree":
                    g.Limb(P(0,0,0),P(.02f,.96f,.02f),.15f,.70f,Wood);
                    if (variant==2)
                    {
                        for(int j=0;j<3;j++) g.Prism(P(0,.68f+j*.28f,0),.91f-j*.19f,.55f,.89f-j*.19f,tint,9,0);
                    }
                    else
                    {
                        for(int i=0;i<5;i++)
                        {
                            float a=i*2.40f;
                            var b=P(.23f*Mathf.Cos(a),.75f+.07f*i,.20f*Mathf.Sin(a));
                            g.Limb(P(0,.48f,0),b,.085f,.5f,Wood);
                            g.Gem(b,.48f,variant==4 ? .65f : .48f,.49f,i%2==0 ? tint : Color.Lerp(tint,Cream,.14f));
                            if (variant==3) g.Gem(b+P(0,-.09f,-.19f),.105f,.10f,.10f,Straw);
                        }
                        g.Gem(P(0,1.18f,0),.46f,.44f,.45f,tint);
                    }
                    break;
                case "bench":
                    Legs(g,.35f,.24f,.28f);
                    for(int i=0;i<3;i++) g.Block(P(0,.30f,-.26f+i*.23f),.96f,.07f,.19f,tint);
                    for(int i=-1;i<=1;i+=2) g.Block(P(i*.36f,.44f,.27f),.07f,.44f,.08f,Dark);
                    for(int j=0;j<2;j++) g.Block(P(0,.47f+j*.13f,.27f),.94f,.10f,.07f,tint);
                    break;
                case "picnic":
                    g.Block(P(0,.02f,0),.97f,.04f,.95f,tint);
                    for(int i=-2;i<=2;i++) g.Block(P(i*.18f,.045f,0),.045f,.01f,.93f,Cream);
                    g.Prism(P(.21f,.14f,.19f),.32f,.19f,.26f,Straw,8,1.1f);
                    break;
                case "table": Table(g,true); g.Prism(P(0,.61f,0),.15f,.14f,.15f,Cream); break;
                case "parasol":
                    g.Prism(P(0,.04f,0),.49f,.08f,.49f,Stone);
                    g.Limb(P(0,.07f,0),P(0,1.16f,0),.053f,1,Wood);
                    for (int i=0;i<10;i++)
                    {
                        float a=i*Mathf.PI/5,b=(i+1)*Mathf.PI/5;
                        var left=P(.48f*Mathf.Cos(a),.97f,.48f*Mathf.Sin(a));
                        var right=P(.48f*Mathf.Cos(b),.97f,.48f*Mathf.Sin(b));
                        Color c=i%2==0 ? tint : Cream;
                        g.Face(P(0,1.16f,0),right,left,c);
                        g.Face(P(0,1.16f,0),left,right,c);
                    }
                    break;
                case "hammock":
                    for(int s=-1;s<=1;s+=2)
                    {
                        g.Limb(P(s*.37f,0,0),P(s*.43f,.72f,0),.09f,.75f,Wood);
                        g.Block(P(s*.37f,.035f,0),.18f,.07f,.63f,Wood);
                    }
                    for(int j=0;j<12;j++)
                    {
                        float a=j/12f,b=(j+1)/12f;
                        Vector3 Line(float t, float side) => P((t-.5f)*.86f,.69f-.42f*Mathf.Sin(t*Mathf.PI),side*.32f*Mathf.Sin(t*Mathf.PI));
                        g.Face(Line(a,-1),Line(a,1),Line(b,-1),tint);
                        g.Face(Line(a,1),Line(b,1),Line(b,-1),tint);
                        g.Face(Line(a,-1),Line(b,-1),Line(a,1),tint);
                        g.Face(Line(a,1),Line(b,-1),Line(b,1),tint);
                    }
                    break;
                case "pond":
                    g.Prism(P(0,.040f,0),.96f,.08f,.88f,Stone,12);
                    g.Prism(P(0,.083f,0),.83f,.015f,.76f,Blue,12);
                    for(int i=0;i<4;i++)
                    {
                        var at=P(-.28f+.11f*(i%2),.10f,-.13f+.12f*i);
                        g.Prism(at,.15f,.013f,.14f,Moss,8);
                        if (variant==1) g.Gem(at+Vector3.up*.03f,.09f,.06f,.09f,Rose);
                    }
                    break;
                case "fountain": case "birdbath":
                    bool low = id=="yard-water-bowl";
                    g.Prism(P(0,.05f,0),.71f,.10f,.70f,tint,12,.82f);
                    float y=low ? .13f : .48f;
                    g.Prism(P(0,y/2,0),.36f,y,.36f,Stone,10,.65f);
                    g.Prism(P(0,y,0),.58f,.14f,.58f,tint,12,1.49f);
                    g.Prism(P(0,y+.075f,0),.72f,.014f,.71f,Blue,12);
                    if(kind=="fountain")
                    {
                        g.Prism(P(0,y+.21f,0),.18f,.28f,.18f,Stone);
                        g.Prism(P(0,y+.37f,0),.28f,.08f,.28f,tint,10,1.7f);
                        g.Gem(P(0,y+.51f,0),.12f,.20f,.12f,Blue);
                    }
                    break;
                case "well":
                    g.Prism(P(0,.20f,0),.82f,.40f,.76f,Stone,10);
                    g.Prism(P(0,.41f,0),.61f,.02f,.55f,Dark,10);
                    for(int s=-1;s<=1;s+=2) g.Block(P(s*.36f,.60f,0),.07f,.46f,.08f,Wood);
                    Roof(g,.91f,tint);
                    break;
                case "lantern":
                    g.Prism(P(0,.045f,0),.49f,.09f,.48f,Stone);
                    g.Block(P(0,.32f,0),.07f,.56f,.07f,Dark);
                    g.Block(P(0,.72f,0),.31f,.31f,.29f,tint);
                    g.Prism(P(0,.90f,0),.47f,.13f,.43f,Dark,4,.17f);
                    break;
                case "mushroom":
                    for(int i=0;i<3;i++)
                    {
                        var p=P(-.22f+i*.22f,.10f,.12f*(i%2));
                        g.Prism(p,.12f,.20f,.12f,Cream);
                        g.Gem(p+P(0,.13f,0),.34f,.18f,.31f,tint);
                        g.Gem(p+P(0,.21f,0),.08f,.024f,.08f,Cream);
                    }
                    break;
                case "statue":
                    g.Prism(P(0,.05f,0),.76f,.10f,.71f,Dark);
                    g.Gem(P(0,.33f,0),.49f,.54f,.55f,tint);
                    g.Gem(P(0,.65f,-.08f),.48f,.39f,.39f,tint);
                    for(int s=-1;s<=1;s+=2)
                    {
                        g.Prism(P(s*.16f,.83f,-.08f),.17f,.20f,.15f,tint,4,0);
                        g.Gem(P(s*.093f,.67f,-.25f),.034f,.052f,.024f,Dark);
                    }
                    break;
                case "windmill":
                    g.Prism(P(0,.37f,0),.66f,.73f,.60f,tint,8,.54f);
                    g.Prism(P(0,.80f,0),.53f,.25f,.53f,Rose,8,0);
                    var axis=P(0,.62f,-.27f);
                    for(int i=0;i<4;i++)
                    {
                        float a=.45f+i*Mathf.PI/2;
                        var tip=P(Mathf.Cos(a)*.43f,Mathf.Sin(a)*.43f,0);
                        g.Limb(axis,axis+tip,.063f,1.55f,Cream);
                    }
                    break;
                case "chime":
                    g.Block(P(-.25f,.41f,0),.07f,.82f,.07f,Wood);
                    g.Block(P(0,.83f,0),.58f,.06f,.10f,Wood);
                    for(int i=0;i<4;i++)
                    {
                        float x=-.13f+i*.12f, bellHeight=.49f+.04f*i;
                        g.Limb(P(x,.81f,0),P(x,bellHeight+.09f,0),.015f,1,Dark);
                        g.Prism(P(x,bellHeight,0),.06f,.20f,.06f,tint);
                    }
                    break;
                case "mailbox":
                    g.Block(P(0,.28f,0),.13f,.56f,.13f,Wood);
                    g.Block(P(0,.65f,0),.55f,.34f,.69f,tint);
                    g.Block(P(0,.68f,-.35f),.33f,.04f,.019f,Dark);
                    g.Block(P(.30f,.82f,.03f),.045f,.25f,.05f,Cream);
                    g.Block(P(.31f,.93f,0),.06f,.09f,.16f,Rose);
                    break;
                case "planter":
                    g.Block(P(0,.14f,0),.88f,.28f,.74f,Clay);
                    g.Block(P(0,.27f,0),.92f,.065f,.78f,Straw);
                    for(int i=-1;i<=1;i++) Plants(g,P(i*.23f,.28f,0),variant==1 ? .24f : .40f,tint,variant);
                    break;
                case "rocks":
                    g.Prism(P(0,.035f,0),.95f,.07f,.87f,Straw,12);
                    g.Gem(P(-.14f,.19f,.04f),.42f,.33f,.38f,tint);
                    g.Gem(P(.18f,.14f,-.10f),.30f,.22f,.31f,Stone);
                    Plants(g,P(.17f,.09f,.20f),.21f,Leaf,1);
                    break;
                case "log":
                    g.Prism(P(0,.21f,0),.68f,.42f,.64f,Wood,11,.88f);
                    g.Prism(P(0,.425f,0),.58f,.018f,.56f,Straw,11);
                    g.Prism(P(0,.438f,0),.25f,.01f,.24f,Wood,11);
                    break;
                case "shelter":
                    g.Block(P(0,.19f,0),.10f,.38f,.10f,Wood);
                    g.Block(P(0,.49f,0),.53f,.47f,.39f,tint);
                    for(int i=-1;i<=1;i++) g.Block(P(i*.13f,.51f,-.20f),.046f,.21f,.022f,Dark);
                    Roof(g,.76f,Rose);
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(kind), kind, GameLanguage.Text("정원 도안이 없습니다.", "Garden design unavailable."));
            }
        }

        private static void Roof(DungeonMesh g, float y, Color tint)
        {
            for(int s=-1;s<=1;s+=2)
                g.Form(P(s*.20f,y,0),P(.49f,.07f,.73f),tint,4,1,1,Quaternion.Euler(0,0,-s*24));
        }
    }
}
