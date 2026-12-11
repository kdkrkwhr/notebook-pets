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
                    Coral(g,p+P(.33f*side,0,-.25f),side,.80f,theme.accent);
                    break;
                default:
                    g.Block(p+P(0,.25f,0),1.14f,.50f,1,theme.wall);
                    g.Block(p+P(0,1.04f,0),.84f,1.18f,.67f,theme.floor);
                    Wheel(g,p+P(0,1.53f,-.36f),.57f,theme.edge,theme);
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
                    Coral(g,p,side,1.13f,theme.accent);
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

        internal static void Crystal(DungeonMesh g, Vector3 p, float w, float h, float lean, Color color)
        {
            Vector3 knee = p+P(lean*.75f,h*.72f,0);
            g.Limb(p,knee,w,.90f,color);
            g.Limb(knee,p+P(lean,h,0),w*.90f,0,color);
        }

        internal static void Coral(DungeonMesh g, Vector3 p, int side, float h, Color coral)
        {
            Vector3 mid = p+P(0,.42f*h,0);
            g.Limb(p,mid,.14f,.84f,coral);
            g.Limb(mid,p+P(.14f*side,h,.04f),.12f,.39f,coral);
            g.Limb(mid,p+P(-.28f*side,.64f*h,-.02f),.11f,.55f,coral);
            g.Limb(p+P(-.28f*side,.64f*h,-.02f),p+P(-.31f*side,.82f*h,-.02f),.07f,.63f,coral);
        }

        internal static void Wheel(DungeonMesh g, Vector3 p, float radius, Color brass, DungeonGenerator3D.Theme theme)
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

    }
}
