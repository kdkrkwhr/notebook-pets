using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed partial class DungeonEnemyCatalog
    {
        private static readonly Color Pupil = BookInk.Hex("282036");
        private static readonly Color Cream = BookInk.Hex("FFF1D1");
        private static readonly Color Honey = BookInk.Hex("F5B550");

        private static void Eye(DungeonMesh g, Vector3 p, float r, Color iris)
        {
            g.Oval(p,P(r*2,r*2.16f,r),iris,10);
            g.Oval(p+P(0,.04f,-.4f)*r,P(1.35f,1.66f,.70f)*r,Pupil,10);
            g.Gem(p+P(.21f,.39f,-.75f)*r,.52f*r,.54f*r,.16f*r,Cream);
        }

        private void MossSnail(DungeonMesh g, DungeonMesh feelers)
        {
            var leaf=BookInk.Hex("93C970");
            var bark=BookInk.Hex("A56F4C");
            g.Oval(P(0,.19f,0),P(.76f,.36f,1.31f),leaf);
            g.Oval(P(0,.37f,-.40f),P(.68f,.53f,.55f),leaf);
            g.Oval(P(0,.60f,.16f),P(.84f,.96f,.93f),bark);
            for (int s=-1;s<=1;s+=2)
            {
                // Each coil is fitted to the convex shell so its last turn disappears into the moss.
                Vector3 previous = P(.426f*s,.60f,.16f);
                for (int i=1;i<=26;i++)
                {
                    float t=i/26f, a=t*9.8f;
                    var p=P(.426f*s*Mathf.Sqrt(1-.78f*t*t),.60f+.421f*t*Mathf.Sin(a),.16f+.409f*t*Mathf.Cos(a));
                    g.Limb(previous,p,.043f+.024f*t,1,theme.edge);
                    previous=p;
                }
                Vector3 tip=P(s*.196f,.336f,-.13f);
                feelers.Limb(P(s*.13f,0,0),tip,.073f,.75f,leaf);
                feelers.Oval(tip,Vector3.one*.229f,leaf,10);
                Eye(feelers,tip+P(0,0,-.103f),.076f,theme.wall);
                g.Gem(P(.177f*s,.37f,-.633f),.105f,.05f,.047f,BookInk.Hex("F29564"));
                g.Limb(P(0,.315f,-.666f),P(.052f*s,.343f,-.663f),.022f,.75f,Pupil);
                g.Leaf(P(0,1.005f,.14f),P(.38f*s,1.22f,.18f*s),P(0,.02f,.14f),P(0,.08f,0),leaf,theme.wall);
            }
            g.Oval(P(.03f,1.02f,.19f),P(.58f,.16f,.50f),theme.wall);
        }

        private void StoneOwl(DungeonMesh g, DungeonMesh wings)
        {
            var clay = BookInk.Hex("BA8451");
            var jade = BookInk.Hex("4F8975");
            var pale = BookInk.Hex("D4E7B4");
            g.Oval(P(0,.82f,.025f),P(1.27f,1.55f,1.00f),theme.wall,14,.06f);
            g.Oval(P(0,.75f,-.16f),P(1.09f,1.24f,.81f),theme.edge,14,.10f);
            g.Oval(P(0,1.48f,-.06f),P(1.60f,1.12f,1.04f),jade,16);
            for (int s=-1;s<=1;s+=2)
            {
                var head=P(s*.31f,1.48f,-.498f);
                g.Oval(head,P(.77f,.81f,.32f),Cream);
                g.Oval(head+P(0,.025f,-.09f),P(.60f,.62f,.28f),theme.wall);
                Eye(g,head+P(0,.03f,-.205f),.216f,Honey);
                var brow=P(s*.038f,1.67f,-.62f);
                g.Limb(brow,P(s*.53f,1.92f,-.47f),.12f,1.52f,theme.edge);
                g.Limb(P(s*.49f,1.90f,-.46f),P(s*.77f,2.13f,-.28f),.19f,0f,theme.edge);
                g.Leaf(P(s*.51f,1.82f,-.18f),P(s*.61f,2.33f,-.08f),P(.13f,0,0),P(0,0,-.08f),jade,pale);
                for (int i=-1;i<=1;i++)
                    g.Oval(P(s*.29f+i*.115f,.105f,-.25f),P(.14f,.20f,.41f),clay,8);
                for (int row=0;row<2;row++)
                    for (int k=0;k<2;k++)
                    {
                        var a=P(s*(.09f+k*.16f),.74f-.17f*row,-.57f+.05f*(k+row));
                        g.Limb(a,a+P(.064f*s,-.073f,0),.049f,.87f,clay);
                        g.Limb(a+P(.064f*s,-.073f,0),a+P(.13f*s,0,.02f),.04f,1,clay);
                    }
                var shoulder=P(s*.41f,.09f,.03f);
                Vector3 elbow=P(s*1.08f,.47f,.19f);
                wings.Limb(shoulder,elbow,.43f,.85f,theme.wall,8);
                for (int i=0;i<6;i++)
                {
                    float u=i/5f;
                    Vector3 root=Vector3.Lerp(shoulder,elbow,u);
                    var tip=P(s*(.86f+.93f*u),-.66f+1.61f*u,.13f+.24f*u);
                    wings.Leaf(root+P(-.14f*s,.12f,0),tip,P(s*.093f,-.215f,0),P(0,0,-.15f),
                        i%2==0 ? jade : theme.wall, i%2==0 ? pale : theme.edge);
                    wings.Limb(root,Vector3.Lerp(root,tip,.37f),.17f,.24f,theme.edge);
                }
            }
            g.Limb(P(0,1.44f,-.663f),P(0,1.20f,-.792f),.205f,0,Honey,5);
            g.Gem(P(0,1.82f,-.59f),.18f,.31f,.12f,Honey);
            g.Gem(P(0,.966f,-.575f),.39f,.41f,.16f,clay);
            g.Gem(P(0,.966f,-.66f),.25f,.295f,.12f,theme.accent);
        }

        private void CoilJelly(DungeonMesh g, DungeonMesh coils)
        {
            var glass=BookInk.Hex("58DDDF");
            g.Oval(P(0,.75f,0),P(.96f,.88f,.92f),glass,14);
            g.Prism(P(0,.59f,0),1.07f,.15f,1.07f,theme.wall,14,.87f);
            g.Prism(P(0,.515f,0),1.06f,.048f,1.06f,theme.accent,14);
            g.Limb(P(0,1.12f,0),P(.07f,1.33f,0),.038f,1,theme.wall);
            g.Gem(P(.07f,1.33f,0),.146f,.16f,.146f,Honey);
            for (int s=-1;s<=1;s+=2)
            {
                Eye(g,P(.17f*s,.814f,-.404f),.103f,theme.wall);
                g.Gem(P(s*.348f,.992f,-.15f),.12f,.11f,.15f,Cream);
            }
            for (int i=0;i<6;++i)
            {
                float a=i*Mathf.PI/3;
                var previous=P(Mathf.Sin(a)*.29f,0,Mathf.Cos(a)*.29f);
                for(int j=1;j<8;j++)
                {
                    var p=P(Mathf.Sin(a)*.29f+.054f*Mathf.Sin(a+j*1.5f),-j*(i%2==0 ? .069f : .053f),
                        Mathf.Cos(a)*.29f+.054f*Mathf.Cos(a+j*1.5f));
                    coils.Limb(previous,p,.036f,1,j%2==0 ? theme.edge : theme.wall);
                    previous=p;
                }
                coils.Oval(previous,Vector3.one*.109f,i%2==0 ? Honey : theme.accent,7);
            }
        }

        private void PrismWatcher(DungeonMesh g, DungeonMesh array)
        {
            var dark=BookInk.Hex("2D2354");
            var enamel=BookInk.Hex("DEE7FF");
            var purple=BookInk.Hex("996CDD");
            var front=Quaternion.Euler(90,0,0);
            var eye=P(0,1.15f,0);
            g.Gem(eye,1.65f,1.87f,1.28f,dark);
            g.Form(eye+P(0,0,-.34f),P(1.57f,.49f,1.57f),enamel,6,.87f,1,front);
            g.Form(eye+P(0,0,-.58f),P(1.23f,.105f,1.23f),purple,12,1,.91f,front);
            g.Oval(eye+P(0,0,-.588f),P(1.13f,1.13f,.48f),theme.wall,16);
            g.Oval(eye+P(0,0,-.696f),P(.84f,.84f,.38f),theme.accent,16);
            g.Oval(eye+P(0,0,-.801f),P(.56f,.56f,.23f),Pupil,16);
            g.Gem(eye+P(.093f,.124f,-.912f),.16f,.17f,.039f,Cream);
            g.Gem(eye+P(-.104f,-.143f,-.907f),.082f,.083f,.035f,theme.accent);
            for (int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/3;
                var radial=P(Mathf.Sin(a),Mathf.Cos(a),0);
                var tangent=P(radial.y,-radial.x,0);
                g.Limb(eye+radial*.59f+P(0,0,-.65f),eye+radial*.676f+P(0,0,-.65f),.067f,.37f,Honey,4);
                var hub=radial*.99f;
                for (int j=-2;j<2;++j)
                {
                    float first=a+j*.192f, next=first+.192f;
                    array.Limb(P(Mathf.Sin(first),Mathf.Cos(first),0),P(Mathf.Sin(next),Mathf.Cos(next),0),
                        .084f,1f,theme.edge,6);
                }
                array.Limb(hub-tangent*.22f,hub+tangent*.22f,.185f,1,theme.wall,6);
                array.Limb(hub,hub+radial*.36f,.29f,0,i%2==0 ? purple : enamel,4);
                array.Gem(hub+P(0,0,-.124f),.153f,.155f,.106f,theme.accent);
            }
        }

        private void Hatchling(DungeonMesh g, DungeonMesh shell)
        {
            var blue=BookInk.Hex("7184BD");
            g.Oval(P(0,.32f,0),P(.61f,.68f,.64f),blue);
            g.Oval(P(0,.32f,-.14f),P(.43f,.53f,.44f),Cream);
            g.Oval(P(0,.69f,-.115f),P(.9f,.70f,.73f),blue);
            g.Oval(P(0,.598f,-.409f),P(.52f,.26f,.28f),Cream);
            for (int s=-1;s<=1;s+=2)
            {
                g.Oval(P(.209f*s,.097f,-.073f),P(.265f,.187f,.39f),theme.floor,9);
                g.Limb(P(.22f*s,.41f,0),P(.39f*s,.275f,-.179f),.147f,.77f,blue);
                g.Limb(P(.32f*s,.78f,-.08f),P(.548f*s,.963f,.04f),.186f,.06f,Honey);
                g.Gem(P(.108f*s,.624f,-.538f),.044f,.031f,.03f,theme.wall);
                Eye(g,P(.229f*s,.704f,-.413f),.102f,Honey);
            }
            g.Limb(P(0,.259f,.18f),P(.148f,.146f,.544f),.205f,.64f,blue);
            g.Limb(P(.148f,.146f,.544f),P(.36f,.36f,.719f),.133f,.02f,blue);
            shell.Prism(P(0,.131f,0),.947f,.224f,.739f,Cream,12,.72f);
            shell.Prism(P(0,.288f,0),.691f,.103f,.54f,Cream,12,.36f);
            for(int i=0;i<12;i++)
            {
                Vector3 Rim(float a) => P(Mathf.Sin(a)*.474f,.02f,Mathf.Cos(a)*.37f);
                float angle=i*Mathf.PI/6;
                var a=Rim(angle);
                var b=Rim(angle+Mathf.PI/6);
                shell.Sheet(a,b,(a+b)*.5f-Vector3.up*(i%2==0 ? .135f : .073f),Cream);
            }
            shell.Gem(P(.12f,.141f,-.31f),.123f,.185f,.066f,Honey);
        }

        private void StarDragon(DungeonMesh g, DungeonMesh wings)
        {
            var scales=BookInk.Hex("506291");
            var pearl=BookInk.Hex("FFE3B5");
            var dusk=BookInk.Hex("9864B1");
            var azure=BookInk.Hex("67E1E5");
            g.Oval(P(0,.70f,.14f),P(1.17f,1.26f,1.38f),scales,14,.12f);
            g.Oval(P(0,.74f,-.229f),P(.87f,1.10f,.79f),pearl,14);
            g.Limb(P(0,.76f,-.19f),P(0,1.64f,-.50f),.84f,.72f,scales,10);
            for(int i=0;i<4;i++)
                g.Oval(P(0,.79f+i*.154f,-.46f-i*.069f),P(.69f-i*.076f,.294f,.401f),
                       i%2==0 ? pearl : Cream,10);
            var tail=new[]{P(0,.62f,.53f),P(-.2f,.40f,1.07f),P(.16f,.217f,1.49f),
                           P(.78f,.19f,1.41f),P(1.16f,.32f,1.02f),P(1.27f,.56f,.82f)};
            for(int i=1;i<tail.Length;i++)
            {
                g.Limb(tail[i-1],tail[i],.55f-.083f*i,.75f,scales,9);
                g.Gem(tail[i]+P(0,.245f-.036f*i,0),.15f,.281f,.18f,Honey);
            }
            g.Gem(tail[5]+P(.032f,.08f,-.033f),.225f,.419f,.251f,azure);
            g.Oval(P(0,1.60f,-.481f),P(1.27f,.98f,1.018f),scales,14);
            g.Oval(P(0,1.447f,-.865f),P(.778f,.423f,.671f),pearl,12);
            for(int s=-1;s<=1;s+=2)
            {
                g.Oval(P(.44f*s,.36f,.32f),P(.60f,.69f,.733f),theme.floor,10);
                g.Oval(P(.57f*s,.156f,.134f),P(.42f,.269f,.653f),scales,10);
                g.Limb(P(.384f*s,.896f,-.145f),P(.392f*s,.18f,-.532f),.373f,.69f,scales,9);
                g.Oval(P(.39f*s,.145f,-.59f),P(.364f,.271f,.46f),scales,10);
                for(int i=-1;i<=1;i++)
                    g.Oval(P(.39f*s+.096f*i,.098f,-.795f),P(.088f,.104f,.174f),Cream,7);
                var horn=P(.35f*s,1.894f,-.34f);
                g.Limb(horn,horn+P(.19f*s,.26f,.16f),.28f,.71f,Honey,8);
                g.Limb(horn+P(.19f*s,.26f,.16f),horn+P(.27f*s,.536f,.49f),.202f,.02f,pearl,8);
                g.Leaf(P(.38f*s,1.68f,-.34f),P(.928f*s,1.918f,-.13f),P(.01f,.181f,0),P(0,0,-.128f),dusk,theme.wall);
                g.Gem(P(.144f*s,1.52f,-1.153f),.072f,.052f,.072f,theme.wall);
                Eye(g,P(.369f*s,1.65f,-.868f),.148f,azure);
                g.Limb(P(.221f*s,1.81f,-.907f),P(.517f*s,1.883f,-.68f),.108f,.23f,theme.accent);
                g.Gem(P(.517f*s,1.528f,-.749f),.093f,.116f,.081f,Honey);
                wings.Wing(P(.286f*s,0,0),s,1.56f,theme.edge,theme.floor,dusk);
            }
            g.Gem(P(0,1.897f,-.891f),.199f,.319f,.126f,theme.accent);
            g.Gem(P(0,1.897f,-.948f),.101f,.172f,.074f,azure);
            g.Gem(P(0,1.045f,-.805f),.51f,.159f,.10f,Honey);
            g.Gem(P(0,1.045f,-.805f),.169f,.522f,.101f,Honey);
            g.Gem(P(0,1.045f,-.856f),.171f,.191f,.112f,azure);
        }
    }
}
