using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class DungeonGenerator3D
    {
        private static Vector3 P(float x, float y, float z) => new Vector3(x,y,z);

        private void BuildLandmark(DungeonMesh g, Vector3 p, int side)
        {
            switch (region)
            {
                case "hellgate":
                    g.Prism(p+P(0,.20f,0),1.48f,.40f,1.31f,theme.wall,6,.86f);
                    g.Limb(p+P(0,.37f,0),p+P(.10f*side,1.82f,0),.95f,.7f,theme.wall,6);
                    g.Block(p+P(0,1.59f,-.25f),.68f,.11f,.38f,theme.accent);
                    g.Limb(p+P(0,1.55f,0),p+P(.48f*side,2.35f,0),.41f,0,theme.edge);
                    g.Limb(p+P(-.18f*side,1.65f,0),p+P(-.55f*side,2.15f,-.03f),.31f,0,theme.edge);
                    break;
                case "icekingdom":
                    g.Prism(p+P(0,.14f,0),1.42f,.28f,1.3f,theme.edge,6,.75f);
                    Crystal(g,p,.53f,2.55f,.20f*side,theme.light);
                    Crystal(g,p+P(-.37f,.02f,.05f),.43f,1.58f,-.38f,theme.edge);
                    Crystal(g,p+P(.39f,0,-.15f),.40f,1.20f,.38f,theme.accent);
                    break;
                case "dreamforest":
                    g.Limb(p,p+P(.14f*side,1.50f,0),.65f,.60f,theme.wall,7);
                    g.Limb(p+P(.06f*side,.65f,0),p+P(-.50f*side,1.45f,0),.31f,.58f,theme.edge);
                    g.Gem(p+P(.13f*side,2.05f,0),1.62f,1.52f,1.55f,theme.floor);
                    g.Gem(p+P(-.52f*side,1.70f,-.08f),.98f,1.05f,1.05f,theme.edge);
                    g.Limb(p+P(-.49f*side,1.58f,0),p+P(-.68f*side,.96f,0),.07f,.55f,theme.edge);
                    g.Gem(p+P(-.68f*side,.91f,0),.19f,.27f,.17f,theme.accent);
                    break;
                case "sunkenpalace":
                    g.Prism(p+P(0,.15f,0),1.14f,.30f,1.14f,theme.edge,6);
                    g.Prism(p+P(0,.95f,0),.68f,1.35f,.68f,theme.floor,8,.83f);
                    g.Prism(p+P(0,1.68f,0),.94f,.22f,.94f,theme.edge,8);
                    g.Gem(p+P(0,1.94f,0),.42f,.42f,.42f,theme.accent);
                    Coral(g,p+P(.33f*side,0,-.25f),side,.80f);
                    break;
                default:
                    g.Block(p+P(0,.25f,0),1.14f,.50f,1,theme.wall);
                    g.Block(p+P(0,1.04f,0),.84f,1.18f,.67f,theme.floor);
                    Wheel(g,p+P(0,1.53f,-.36f),.57f,theme.edge);
                    g.Limb(p+P(-.43f*side,0,.05f),p+P(-.43f*side,1.78f,.05f),.23f,1,theme.edge);
                    g.Limb(p+P(-.43f*side,1.78f,.05f),p+P(-.20f*side,1.78f,.05f),.21f,1,theme.edge);
                    break;
            }
        }

        private void BuildSmallProp(DungeonMesh g, Vector3 p, int side)
        {
            switch (region)
            {
                case "hellgate":
                    g.Prism(p+P(0,.21f,0),.90f,.42f,.90f,theme.wall,7,.76f);
                    g.Prism(p+P(0,.46f,0),.81f,.13f,.81f,theme.edge,7);
                    g.Gem(p+P(0,.66f,0),.54f,.61f,.49f,theme.accent);
                    g.Limb(p+P(.08f,.65f,0),p+P(.16f,1.04f,.04f),.24f,0,theme.light);
                    break;
                case "icekingdom":
                    g.Gem(p+P(0,.20f,0),1.06f,.48f,.85f,theme.edge);
                    Crystal(g,p+P(.13f*side,0,0),.26f,.88f,.25f*side,theme.accent);
                    break;
                case "dreamforest":
                    Mushroom(g,p,.74f); Mushroom(g,p+P(.38f*side,0,.25f),.49f);
                    break;
                case "sunkenpalace":
                    g.Gem(p+P(0,.16f,0),.96f,.38f,.80f,theme.wall);
                    Coral(g,p,side,1.13f);
                    break;
                default:
                    g.Block(p+P(0,.16f,0),1.05f,.32f,.84f,theme.wall);
                    for(int i=-1;i<=1;i++)
                    {
                        float h = .62f+.14f*i;
                        g.Prism(p+P(i*.24f,h*.5f+.15f,0),.23f,h,.23f,theme.edge);
                        g.Prism(p+P(i*.24f,h+.16f,0),.27f,.07f,.27f,theme.wall);
                    }
                    break;
            }
        }

        private void Mushroom(DungeonMesh g, Vector3 p, float h)
        {
            g.Limb(p,p+P(0,h*.72f,0),h*.23f,.8f,theme.edge);
            g.Gem(p+P(0,h*.76f,0),h*.98f,h*.53f,h*.88f,theme.accent);
        }

        private static void Crystal(DungeonMesh g, Vector3 p, float w, float h, float lean, Color color)
        {
            Vector3 knee = p+P(lean*.75f,h*.72f,0);
            g.Limb(p,knee,w,.90f,color);
            g.Limb(knee,p+P(lean,h,0),w*.90f,0,color);
        }

        private void Coral(DungeonMesh g, Vector3 p, int side, float h)
        {
            Vector3 mid = p+P(0,.42f*h,0);
            g.Limb(p,mid,.14f,.84f,theme.accent);
            g.Limb(mid,p+P(.14f*side,h,.04f),.12f,.39f,theme.accent);
            g.Limb(mid,p+P(-.28f*side,.64f*h,-.02f),.11f,.55f,theme.accent);
            g.Limb(p+P(-.28f*side,.64f*h,-.02f),p+P(-.31f*side,.82f*h,-.02f),.07f,.63f,theme.accent);
        }

        private void Wheel(DungeonMesh g, Vector3 p, float radius, Color brass)
        {
            var front = Quaternion.Euler(90,0,0);
            g.Form(p,P(radius*1.75f,.15f,radius*1.75f),brass,12,1,1,front);
            for (int i=0; i<10; i++)
            {
                var rotation = Quaternion.Euler(0,0,i*36);
                g.Form(p+rotation*P(0,radius*.88f,0),P(radius*.32f,radius*.30f,.20f),brass,4,1,1,rotation);
            }
            g.Form(p+P(0,0,-.078f),P(radius*1.27f,.02f,radius*1.27f),theme.wall,12,1,1,front);
            for (int i=0; i<3; i++)
                g.Form(p+P(0,0,-.096f),P(.07f,radius*1.25f,.028f),brass,4,1,1,Quaternion.Euler(0,0,i*60));
            g.Gem(p+P(0,0,-.10f),radius*.41f,radius*.41f,.15f,theme.accent);
        }

        private Transform BuildEnemy(Transform room, string kind)
        {
            var g = new DungeonMesh();
            bool guardian = kind == "guardian";
            string name = guardian ? theme.guardian : kind;
            var actor = Node(name,room,P(0,0,1.45f));
            if (guardian)
            {
                switch(region)
                {
                    case "hellgate": Armored(g,false); break;
                    case "icekingdom": Armored(g,true); break;
                    case "dreamforest": Stag(g); break;
                    case "sunkenpalace": SeaSerpent(g); break;
                    case "clockworkcity": Golem(g); break;
                }
            }
            else SmallEnemy(g,kind);
            Attach(actor,g,paint);
            actor.gameObject.SetActive(false);
            return actor;
        }

        private void Eyes(DungeonMesh g, Vector3 center, float separation, float size, Color color)
        {
            for(int side=-1;side<=1;side+=2)
                g.Gem(center+P(side*separation/2,0,0),size,size*.86f,size*.52f,color);
        }

        private void Armored(DungeonMesh g, bool frost)
        {
            Color armor = frost ? theme.edge : theme.wall;
            Color dark = frost ? theme.wall : Color.Lerp(theme.wall,Color.black,.3f);
            for(int s=-1;s<=1;s+=2)
            {
                g.Block(P(s*.28f,.17f,-.09f),.37f,.32f,.60f,dark);
                g.Limb(P(s*.27f,.27f,0),P(s*.22f,.82f,0),.35f,.9f,armor);
                g.Gem(P(s*.48f,1.29f,0),.57f,.46f,.59f,armor);
                g.Limb(P(s*.53f,1.22f,0),P(s*.64f,.84f,-.12f),.28f,1,dark);
                g.Gem(P(s*.65f,.80f,-.13f),.27f,.27f,.29f,armor);
            }
            g.Prism(P(0,1.03f,0),.92f,.74f,.66f,armor,6,1.25f);
            g.Gem(P(0,1.19f,-.33f),.31f,.40f,.15f,theme.accent);
            g.Gem(P(0,1.66f,-.01f),.67f,.64f,.63f,armor);
            g.Block(P(0,1.68f,-.29f),.46f,.15f,.08f,dark);
            Eyes(g,P(0,1.68f,-.34f),.24f,.08f,theme.accent);
            if (frost)
            {
                g.Form(P(0,.94f,.33f),P(1.02f,1.27f,.24f),theme.floor,4,1,.63f,Quaternion.Euler(-10,0,0));
                for(int i=-1;i<=1;i++)
                    Crystal(g,P(i*.21f,1.85f,-.06f),.18f,.41f-.09f*Mathf.Abs(i),.08f*i,theme.light);
                g.Limb(P(.65f,.05f,-.29f),P(.65f,2.10f,-.29f),.07f,1,theme.edge);
                Crystal(g,P(.65f,2.05f,-.29f),.29f,.55f,0,theme.accent);
            }
            else
            {
                for(int s=-1;s<=1;s+=2)
                    g.Limb(P(s*.24f,1.83f,0),P(s*.40f,2.12f,.03f),.17f,0,theme.edge);
                g.Block(P(.67f,.85f,-.22f),.12f,.42f,.14f,theme.edge);
                g.Block(P(.67f,1.05f,-.22f),.49f,.11f,.17f,theme.edge);
                g.Prism(P(.67f,1.53f,-.22f),.28f,.88f,.14f,theme.edge,4);
                g.Prism(P(.67f,2.08f,-.22f),.28f,.23f,.14f,theme.accent,4,0);
            }
        }

        private void Stag(DungeonMesh g)
        {
            for(int s=-1;s<=1;s+=2)
                for(int f=-1;f<=1;f+=2)
                {
                    Vector3 hoof = P(s*.29f,.03f,f*.38f);
                    g.Limb(hoof,hoof+P(0,.76f,-f*.10f),.15f,1.42f,theme.wall);
                }
            g.Gem(P(0,.87f,0),.77f,.74f,1.27f,theme.floor);
            g.Limb(P(0,1.03f,-.26f),P(0,1.55f,-.56f),.45f,.68f,theme.edge);
            g.Gem(P(0,1.56f,-.64f),.52f,.44f,.57f,theme.edge);
            g.Gem(P(0,1.46f,-.87f),.34f,.25f,.45f,theme.wall);
            Eyes(g,P(0,1.60f,-.865f),.34f,.08f,theme.accent);
            for(int s=-1;s<=1;s+=2)
            {
                var root = P(s*.13f,1.69f,-.52f);
                var fork = P(s*.44f,2.01f,-.43f);
                g.Limb(root,fork,.13f,.74f,theme.edge);
                g.Limb(fork,P(s*.68f,2.38f,-.28f),.10f,.23f,theme.edge);
                g.Limb(fork,P(s*.41f,2.33f,-.59f),.095f,.16f,theme.edge);
                g.Limb(P(s*.55f,2.17f,-.36f),P(s*.83f,2.26f,-.35f),.065f,.08f,theme.accent);
                g.Limb(P(s*.13f,1.63f,-.62f),P(s*.39f,1.78f,-.51f),.20f,.05f,theme.floor);
            }
            g.Gem(P(0,1.10f,-.49f),.22f,.29f,.17f,theme.accent);
        }

        private void SeaSerpent(DungeonMesh g)
        {
            Vector3[] spine = {P(.66f,.15f,.23f),P(.34f,.19f,.57f),P(-.33f,.25f,.49f),
                P(-.56f,.40f,.03f),P(-.30f,.77f,-.17f),P(.10f,1.04f,-.06f),P(.12f,1.42f,-.22f)};
            for(int i=0;i<spine.Length-1;i++)
            {
                float w = i==0 ? .24f : .46f;
                g.Limb(spine[i],spine[i+1],w,i==0 ? 1.8f : 1,theme.floor,8);
                g.Gem(spine[i+1],.46f,.47f,.46f,theme.floor);
            }
            g.Gem(P(.09f,1.44f,-.36f),.70f,.54f,.76f,theme.edge);
            Eyes(g,P(.09f,1.48f,-.67f),.34f,.11f,theme.wall);
            g.Prism(P(.09f,1.67f,-.29f),.58f,.13f,.54f,theme.accent,7,.94f);
            for (int i=-1;i<=1;i++)
            {
                Vector3 basePoint = P(.09f+i*.20f,1.72f,-.28f);
                Vector3 crown = basePoint+P(i*.07f,.30f-.08f*Mathf.Abs(i),.02f);
                g.Limb(basePoint,crown,.09f,.75f,theme.accent);
                g.Gem(crown,.14f,.14f,.14f,theme.light);
            }
            g.Limb(P(-.10f,1.44f,-.48f),P(-.52f,1.60f,-.48f),.065f,.70f,theme.accent);
            g.Limb(P(-.52f,1.60f,-.48f),P(-.52f,1.29f,-.48f),.045f,.85f,theme.accent);
            g.Gem(P(-.52f,1.22f,-.48f),.22f,.30f,.22f,theme.accent);
        }

        private void Golem(DungeonMesh g)
        {
            for(int s=-1;s<=1;s+=2)
            {
                g.Block(P(s*.33f,.17f,-.12f),.45f,.34f,.69f,theme.wall);
                g.Prism(P(s*.32f,.42f,0),.34f,.38f,.34f,theme.edge,8);
                g.Gem(P(s*.68f,1.19f,0),.52f,.51f,.55f,theme.edge);
                g.Limb(P(s*.68f,1.17f,0),P(s*.79f,.73f,-.13f),.29f,1,theme.wall,8);
                g.Block(P(s*.79f,.66f,-.14f),.44f,.41f,.50f,theme.edge);
            }
            g.Block(P(0,.96f,0),1.04f,.88f,.75f,theme.floor);
            Wheel(g,P(0,1.04f,-.40f),.35f,theme.edge);
            g.Gem(P(0,1.04f,-.52f),.29f,.29f,.10f,theme.accent);
            g.Block(P(0,1.58f,0),.62f,.42f,.53f,theme.edge);
            g.Block(P(0,1.60f,-.28f),.49f,.13f,.07f,theme.wall);
            Eyes(g,P(0,1.60f,-.32f),.24f,.09f,theme.accent);
            g.Limb(P(0,1.10f,.33f),P(0,1.83f,.63f),.105f,1,theme.edge);
            for(int s=-1;s<=1;s+=2) Wheel(g,P(s*.17f,1.85f,.61f),.18f,theme.edge);
        }

        private void SmallEnemy(DungeonMesh g, string kind)
        {
            switch(kind)
            {
                case "bat":
                    g.Gem(P(0,.82f,0),.53f,.57f,.46f,theme.wall);
                    for(int s=-1;s<=1;s+=2)
                    {
                        g.Limb(P(s*.14f,.87f,0),P(s*.50f,1.04f,.04f),.21f,.82f,theme.edge);
                        g.Limb(P(s*.50f,1.04f,.04f),P(s*.82f,.70f,.06f),.24f,.05f,theme.floor);
                        g.Limb(P(s*.11f,1.01f,0),P(s*.21f,1.25f,0),.16f,0,theme.wall);
                    }
                    Eyes(g,P(0,.86f,-.21f),.23f,.09f,theme.accent);
                    break;
                case "beetle":
                    g.Gem(P(0,.33f,0),.77f,.58f,.97f,theme.floor);
                    g.Gem(P(0,.31f,-.46f),.46f,.39f,.45f,theme.wall);
                    for(int s=-1;s<=1;s+=2)
                        for(int i=-1;i<=1;i++) g.Limb(P(s*.23f,.27f,i*.25f),P(s*.49f,.02f,i*.27f),.095f,.46f,theme.edge);
                    Eyes(g,P(0,.35f,-.64f),.23f,.08f,theme.accent);
                    break;
                case "sentinel":
                    g.Prism(P(0,.20f,0),.54f,.40f,.60f,theme.wall,6,.74f);
                    g.Gem(P(0,.67f,0),.76f,.75f,.65f,theme.edge);
                    g.Gem(P(0,.72f,-.31f),.24f,.18f,.12f,theme.accent);
                    break;
                default:
                    g.Gem(P(0,.37f,0),.95f,.73f,.85f,theme.edge);
                    Eyes(g,P(0,.42f,-.36f),.29f,.12f,theme.wall);
                    break;
            }
        }
    }
}
