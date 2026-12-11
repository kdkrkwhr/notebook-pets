using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Shapes are authored in socket space and are independent of species and source images.
    internal static class ModularOrnaments
    {
        internal struct Part
        {
            internal string Name, Shape;
            internal Color Color;
            internal Vector3 Center, Size;
            internal float Roll, Yaw, Pitch;
            internal Mesh Mesh;
        }

        private static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        private static Part Oval(string name, Color paint, Vector3 p, Vector3 size, float roll=0,
                                 float pitch=0, float yaw=0, string shape="Chibi oval")
            => new Part { Name=name,Color=paint,Center=p,Size=size,Roll=roll,Pitch=pitch,Yaw=yaw,Shape=shape };

        private static Part Sweep(string name,Color c,Vector3[] path,params float[] widths)
            => new Part {Name=name,Color=c,Mesh=BuddyGeometry.Stroke(path,widths[0],32,true,widths)};

        // Cushion a rounded outline on both faces. The two faces share a curved edge, so the
        // ear or wing has thickness when the player turns the figure around.
        private static Mesh Cushion(string name, Vector2[] corners, float depth, int side=1, float sweep=0)
        {
            var path = new List<Vector2>(corners);
            for (int k=0;k<2;k++)
            {
                var rounded = new List<Vector2>(2*path.Count);
                for (int i=0;i<path.Count;i++)
                {
                    var p=path[i]; var next=path[(i+1)%path.Count];
                    rounded.Add(Vector2.Lerp(p,next,.15f)); rounded.Add(Vector2.Lerp(p,next,.85f));
                }
                path=rounded;
            }
            var mid=Vector2.zero;
            foreach (var p in path) mid+=p;
            mid/=path.Count;
            float area=0;
            for (int i=0;i<path.Count;i++)
            {
                var a=path[i]; var b=path[(i+1)%path.Count]; area+=a.x*b.y-b.x*a.y;
            }
            if (area*side<0) path.Reverse();
            var vertices=new List<Vector3>(); var faces=new List<int>();
            const int bands=12;
            for (int r=0;r<=bands;r++)
            {
                float angle=r*Mathf.PI/bands;
                float radius=Mathf.Sin(angle);
                for (int j=0;j<path.Count;j++)
                {
                    var p=Vector2.Lerp(mid,path[j],radius);
                    vertices.Add(V(side*p.x,p.y,p.x*sweep-depth*Mathf.Cos(angle)));
                    if (r==bands) continue;
                    int a=r*path.Count+j, b=r*path.Count+(j+1)%path.Count;
                    faces.AddRange(new[]{a,b,a+path.Count,b,b+path.Count,a+path.Count});
                }
            }
            var mesh=new Mesh {name=name};
            mesh.SetVertices(vertices); mesh.SetTriangles(faces,0); mesh.RecalculateNormals();
            return mesh;
        }

        private static Vector2[] Path(params float[] xy)
        {
            var points=new Vector2[xy.Length/2];
            for (int i=0;i<points.Length;i++) points[i]=new Vector2(xy[i*2],xy[i*2+1]);
            return points;
        }

        internal static IEnumerable<Part> Pieces(string id,Color main,Color accent)
        {
            var pearl = new Color32(255,240,213,255);
            var inner = Color.Lerp(accent,pearl,.30f);
            switch (id)
            {
                case "None": yield break;
                case "SproutLeaf":
                    yield return Sweep("stem",accent,new[]{V(0,-.055f,0),V(.008f,.064f,0),V(.04f,.155f,0)},.031f,.026f,.018f);
                    yield return Oval("large leaf",accent,V(.107f,.158f,.008f),V(.146f,.28f,.071f),-50,shape:"Chibi petal");
                    yield return Oval("small leaf",inner,V(-.076f,.118f,-.002f),V(.115f,.22f,.059f),58,shape:"Chibi petal");
                    yield break;
                case "Shell":
                    yield return Oval("dome",accent,V(0,-.06f,.10f),V(.69f,.60f,.36f),pitch:14);
                    yield return Oval("central plate",inner,V(0,.015f,.235f),V(.32f,.32f,.118f),pitch:14);
                    yield break;
                case "BackSpines":
                case "CrestFin":
                    for (int i=0;i<3;i++)
                    {
                        bool crest=id=="CrestFin";
                        float h=.28f-i*.046f;
                        yield return Oval("ridge "+i,i==1?inner:accent,
                            crest ? V(0,.036f-i*.035f,-.064f+i*.113f) : V(0,.02f-i*.118f,.046f+i*.024f),
                            V(.12f,h,.16f),pitch:crest?24:59,shape:"Chibi petal");
                    }
                    yield break;
                case "DragonTail":
                    yield return Sweep("curl",main,new[]{V(0,0,-.07f),V(.06f,-.035f,.13f),V(.20f,-.014f,.30f),
                        V(.33f,.065f,.35f),V(.38f,.15f,.33f)},.14f,.14f,.096f,.047f,.008f);
                    yield return Oval("tip fin",accent,V(.34f,.09f,.33f),V(.07f,.155f,.07f),-28,shape:"Chibi petal");
                    yield break;
                case "FluffyTail":
                    yield return Sweep("brush",main,new[]{V(0,0,-.06f),V(.12f,.025f,.15f),V(.25f,.12f,.31f),
                        V(.33f,.25f,.36f),V(.32f,.39f,.32f)},.08f,.14f,.163f,.12f,.012f);
                    yield return Sweep("brush tip",inner,new[]{V(.30f,.23f,.345f),V(.33f,.30f,.35f),V(.32f,.39f,.32f)},.105f,.084f,.013f);
                    yield break;
                case "CatTail":
                    yield return Sweep("hook",main,new[]{V(0,0,-.04f),V(.08f,.015f,.16f),V(.23f,.13f,.30f),
                        V(.25f,.33f,.31f),V(.17f,.43f,.29f),V(.10f,.41f,.26f)},.064f,.067f,.06f,.05f,.04f,.032f);
                    yield break;
                case "BunnyTail":
                    yield return Oval("pom",inner,V(0,.045f,.12f),V(.265f,.28f,.265f));
                    yield break;
            }
            foreach (int s in new[]{-1,1})
            {
                Vector3 E(float x,float y,float z) => V(s*x,y,z);
                switch (id)
                {
                    case "CatEars":
                        var ear=Path(-.125f,-.045f,.114f,.245f,.142f,-.063f);
                        var lining=Path(-.072f,-.021f,.072f,.148f,.096f,-.037f);
                        yield return new Part{Name="ear "+s,Color=main,Center=E(.287f,-.082f,0),Mesh=Cushion("soft ear",ear,.084f,s)};
                        yield return new Part{Name="lining "+s,Color=inner,Center=E(.295f,-.064f,-.060f),Mesh=Cushion("ear lining",lining,.031f,s)};
                        break;
                    case "RabbitEars":
                    case "BearEars":
                        bool longEar=id=="RabbitEars";
                        var p=E(longEar?.235f:.32f,longEar?.118f:-.035f,0);
                        var size=longEar?V(.174f,.53f,.145f):V(.251f,.246f,.161f);
                        yield return Oval("ear "+s,main,p,size,-s*(longEar?11:23));
                        yield return Oval("lining "+s,inner,p+V(0,.01f,-.056f),Vector3.Scale(size,V(.59f,.74f,.38f)),-s*(longEar?11:23));
                        break;
                    case "BabyHorns":
                    case "Antlers":
                        bool fork=id=="Antlers";
                        yield return Sweep("horn "+s,inner,new[]{E(.24f,-.10f,.024f),E(.27f,.035f,.026f),
                            E(.345f,.15f,.045f),E(fork?.38f:.355f,fork?.33f:.215f,.09f)},
                            fork?.06f:.094f,.056f,.038f,.006f);
                        if (fork)
                            yield return Sweep("tine "+s,inner,new[]{E(.326f,.117f,.045f),E(.425f,.155f,.058f),
                                E(.47f,.238f,.066f)},.035f,.027f,.005f);
                        break;
                    case "DragonWings":
                    case "AngelWings":
                        bool bat=id=="DragonWings";
                        var outline=bat?Path(0,-.04f,.01f,.14f,.23f,.38f,.48f,.39f,.37f,.25f,.42f,.13f,.28f,.17f,.23f,.05f,.11f,.09f):
                            Path(0,-.045f,.02f,.14f,.18f,.27f,.48f,.38f,.44f,.25f,.36f,.19f,.42f,.20f,.35f,.11f,.25f,.07f,.29f,.07f,.21f,0,.09f,-.03f);
                        var root=E(.226f,0,0);
                        yield return new Part{Name="wing "+s,Color=bat?accent:inner,Center=root,Mesh=Cushion("wing",outline,.063f,s,.24f)};
                        yield return Sweep("wing ridge "+s,bat?main:accent,new[]{root+E(.014f,.01f,-.014f),
                            root+E(.09f,.135f,-.025f),root+E(.20f,.25f,.008f),root+E(.43f,.35f,.082f)},.034f,.035f,.023f,.006f);
                        break;
                    default: throw new FormatException("Unknown figurine module: "+id);
                }
            }
        }

        internal static Mesh ElementBadge(string element)
        {
            Vector2[] outline;
            switch (element)
            {
                case "water": outline=Path(0,.075f,.045f,.005f,.046f,-.035f,0,-.06f,-.045f,-.034f,-.043f,.005f); break;
                case "nature": outline=Path(-.046f,-.044f,-.04f,.024f,.008f,.058f,.063f,.061f,.042f,-.012f); break;
                case "thunder": outline=Path(.02f,.08f,-.05f,0,-.008f,-.002f,-.028f,-.064f,.055f,.018f,.01f,.018f); break;
                case "wind": outline=Path(-.065f,-.035f,-.045f,.028f,.01f,.045f,.071f,.02f,.01f,.006f,-.01f,-.018f); break;
                case "earth": outline=Path(-.062f,-.034f,-.047f,.025f,0,.057f,.055f,.032f,.066f,-.038f); break;
                case "dark": outline=Path(-.03f,.058f,.012f,.039f,.006f,.006f,.035f,-.015f,.058f,-.006f,.035f,-.048f,-.02f,-.057f,-.058f,-.013f); break;
                case "fire": outline=Path(.012f,.077f,.018f,.023f,.044f,.04f,.055f,-.018f,.012f,-.061f,-.036f,-.044f,-.055f,-.005f); break;
                default: outline=Path(0,.073f,.02f,.023f,.066f,0,.022f,-.02f,0,-.063f,-.02f,-.02f,-.062f,0,-.02f,.02f); break;
            }
            return Cushion("Enamel badge",outline,.018f);
        }
    }
}
