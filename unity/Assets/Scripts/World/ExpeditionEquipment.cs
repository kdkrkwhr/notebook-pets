using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal static partial class EquipmentModels
    {
        // Row order in the four-column ExpeditionItems atlas, rendered from these same meshes.
        internal static readonly string[] ExpeditionItems = {
            "acorn-cap", "sundial-pendant", "ivy-orbit", "owl-mantle",
            "ion-orbit", "sample-vial", "circuit-coat", "prism-goggles",
            "starwing-mantle", "moon-egg-locket", "comet-orbit", "astral-diadem"
        };

        private static readonly Color Jade=Ink(0x42856d), Lime=Ink(0xb0d666), Chestnut=Ink(0x895138),
            Porcelain=Ink(0xe0e7fa), Carbon=Ink(0x333657), Aqua=Ink(0x4be7dc), Indigo=Ink(0x494497),
            Mauve=Ink(0x9462b4), Honey=Ink(0xffcf64);

        private static void AcornCap(DungeonMesh g)
        {
            g.Prism(P(0,.018f,0),1.16f,.074f,1.14f,Chestnut,24,1.02f);
            g.Prism(P(0,.086f,0),1.172f,.10f,1.15f,Brass,24,.91f);
            g.Prism(P(0,.191f,0),1.076f,.138f,1.06f,Chestnut,24,.73f);
            g.Prism(P(0,.30f,0),.798f,.09f,.79f,Brass,24,.50f);
            g.Prism(P(0,.364f,0),.419f,.055f,.398f,Chestnut,18,.59f);
            for (int band=0;band<2;band++)
            {
                float y=.10f+band*.113f;
                for (int i=0;i<16;i++)
                {
                    float a=(i+.5f*band)*Mathf.PI/8;
                    var point=P(Mathf.Sin(a),0,Mathf.Cos(a))*(.532f-.103f*band);
                    var axis=P(Mathf.Cos(a),0,-Mathf.Sin(a));
                    var top=point+P(0,y+.104f,0)-point*.14f;
                    g.Leaf(top,point*1.085f+P(0,y-.028f,0),axis*(.10f-.02f*band),point*.12f,
                           Ink(0xc88a50),Ink(0xa6673c));
                }
            }
            var stem=P(-.10f,.343f,-.048f);
            var branch=stem+P(-.097f,.183f,0);
            g.Limb(stem,branch,.121f,.61f,Chestnut,8);
            g.Leaf(branch,branch+P(-.47f,.109f,-.24f),P(.042f,.119f,-.094f),P(0,.035f,-.09f),Lime,Jade);
            g.Limb(branch,branch+P(-.373f,.1f,-.245f),.025f,.31f,Leaf);
            g.Leaf(P(.24f,.07f,-.52f),P(.63f,.321f,-.241f),P(-.041f,.12f,.03f),P(.059f,0,-.125f),Lime,Jade);
            Disc(g,P(.253f,.094f,-.529f),.14f,.064f,Gold);
        }

        private static void PrismGoggles(DungeonMesh g)
        {
            Loop(g,.512f,.511f,.114f,0,Carbon);
            Loop(g,.548f,.548f,.025f,0,Aqua);
            g.Block(P(0,.062f,-.491f),.42f,.116f,.072f,Porcelain);
            for (int s=-1;s<=1;s+=2)
            {
                var lens=P(s*.231f,.079f,-.494f);
                var rot=Quaternion.Euler(90,-s*11,0);
                var axis=rot*Vector3.down;
                g.Form(lens,P(.496f,.151f,.357f),Carbon,8,1,.96f,rot);
                g.Form(lens+axis*.070f,P(.446f,.062f,.305f),Porcelain,8,1,1,rot);
                g.Form(lens+axis*.108f,P(.381f,.039f,.245f),s<0 ? Mauve : Aqua,8,1,.83f,rot);
                g.Limb(lens+P(.02f,-.065f,-.135f),lens+P(.11f,.073f,-.135f),.026f,1,Ivory,4);
                var dial=P(s*.503f,.079f,-.279f);
                g.Limb(dial,dial+P(.105f*s,0,0),.193f,1,Brass,10);
                g.Limb(dial+P(.095f*s,0,0),dial+P(.137f*s,0,0),.133f,1,Honey,10);
            }
        }

        private static void AstralDiadem(DungeonMesh g)
        {
            Loop(g,.509f,.507f,.094f,0,Indigo);
            Loop(g,.52f,.517f,.038f,-.053f,Gold);
            for (int s=-1;s<=1;s+=2)
            {
                var root=P(.377f*s,.03f,-.205f);
                var bend=P(.62f*s,.229f,-.099f);
                var tip=P(.57f*s,.50f,.26f);
                g.Limb(root,bend,.182f,.78f,Gold,8);
                g.Limb(bend,tip,.147f,.51f,Honey,8);
                g.Limb(tip,tip+P(-.105f*s,.178f,.238f),.076f,.03f,Ivory,7);
                g.Limb(bend,bend+P(.17f*s,.15f,.109f),.098f,.04f,Gold);
                g.Leaf(P(.062f*s,.016f,-.521f),P(.448f*s,.288f,-.352f),
                       P(-.048f*s,.052f,0),P(.016f*s,.02f,-.066f),Honey,Gold);
            }
            Star(g,P(0,.12f,-.57f),.221f,5,Honey);
            g.Gem(P(0,.12f,-.636f),.126f,.174f,.066f,Aqua);
        }

        private static void SunPendant(DungeonMesh g, Vector3 p)
        {
            Disc(g,p,.37f,.085f,Chestnut);
            Disc(g,p+P(0,0,-.046f),.342f,.03f,Gold);
            Disc(g,p+P(0,0,-.065f),.28f,.022f,Ivory);
            for(int i=0;i<12;i++)
            {
                var d = Radial(i*Mathf.PI/6);
                g.Limb(p+d*.10f+P(0,0,-.078f),p+d*.141f+P(0,0,-.079f),.016f,.86f,Chestnut,4);
            }
            var a=p+P(-.019f,-.061f,-.087f);
            var b=p+P(.047f,.121f,-.088f);
            var tip=p+P(.005f,-.059f,-.183f);
            g.Sheet(a,b,tip,Jade);
            g.Limb(tip,b,.019f,.32f,Gold);
        }

        private static void Vial(DungeonMesh g, Vector3 p)
        {
            g.Prism(p+P(0,.112f,0),.16f,.064f,.16f,Carbon,10);
            g.Prism(p+P(0,.087f,0),.197f,.03f,.197f,Gold,10);
            g.Prism(p+P(0,.033f,0),.177f,.083f,.177f,Porcelain,12,.75f);
            g.Prism(p+P(0,-.032f,0),.184f,.121f,.184f,Jade,12);
            g.Prism(p+P(0,-.072f,0),.189f,.098f,.189f,Aqua,12);
            g.Prism(p+P(0,-.132f,0),.203f,.047f,.203f,Carbon,10);
            g.Block(p+P(.036f,-.019f,-.087f),.016f,.126f,.011f,Ivory);
            for(int i=0;i<3;i++) g.Block(p+P(-.038f,-.014f-i*.03f,-.088f),.036f,.009f,.011f,Ivory);
        }

        private static void EggLocket(DungeonMesh g, Vector3 p)
        {
            var last=Vector3.zero;
            for (int i=0;i<=14;i++)
            {
                float t=i/14f;
                var edge=p+Radial((.32f+1.36f*t)*Mathf.PI)*.147f;
                if(i>0) g.Limb(last,edge,.027f+.052f*Mathf.Sin(t*Mathf.PI),1,Porcelain);
                last=edge;
            }
            g.Oval(p+P(0,.023f,0),P(.206f,.276f,.189f),Indigo,10,.22f);
            Star(g,p+P(0,.021f,-.098f),.082f,4,Honey);
        }

        private static void ExpeditionMantle(DungeonMesh g, string id)
        {
            bool owl=id=="owl-mantle", wings=id=="starwing-mantle";
            Loop(g,.507f,.535f,.047f,.345f,owl ? Jade : Carbon);
            var clasp=LoopPoint(-.49f,.53f,.542f,.332f);
            if (wings) Star(g,clasp,.108f,4,Honey);
            else g.Gem(clasp,.117f,.145f,.067f,owl ? Honey : Aqua);

            for (int s=-1;s<=1;s+=2)
            {
                if (wings)
                {
                    var basePoint=P(.223f*s,-.15f,.427f);
                    g.Wing(basePoint,s,.738f,Gold,Indigo,Mauve);
                    g.Gem(basePoint,.209f,.238f,.188f,Honey);
                    Star(g,basePoint+P(.364f*s,.398f,.148f),.079f,4,Ivory);
                    continue;
                }
                // The coat parts at the center seam. The owl feathers overlap it.
                Vector3 At(float u, float v)
                {
                    float seam = owl ? 0 : .113f*v*v;
                    return Cloth(s*(seam+u*(1-seam)),v,id);
                }
                for (int i=0;i<14;i++)
                {
                    float u=i/14f, next=(i+1)/14f;
                    for (int j=0;j<7;j++)
                    {
                        float a=j/7f, b=(j+1)/7f;
                        var col=owl ? Jade : j==6 || i==0 ? Carbon : Porcelain;
                        Panel(g,At(u,a),At(u,b),At(next,b),At(next,a),col,col);
                    }
                }
                if (owl)
                {
                    for(int row=0;row<2;row++)
                        for(int i=0;i<6;i++)
                        {
                            float u=(i+.47f)/6;
                            var normal=P(s*Mathf.Sin(u*1.88f),0,Mathf.Cos(u*1.88f));
                            var across=P(normal.z,0,-normal.x)*.132f;
                            var start=At(u,row*.34f)+normal*.023f;
                            var tip=At(u,.75f+row*.25f)+normal*.115f+P(0,-.117f,0);
                            g.Leaf(start,tip,across,normal*.083f,(i+row)%2==0 ? Lime : Mint,Leaf);
                        }
                    var spot=P(s*.247f,-.222f,.651f);
                    Disc(g,spot,.239f,.056f,Chestnut);
                    Disc(g,spot+P(0,0,.03f),.178f,.043f,Honey);
                    Disc(g,spot+P(0,0,.061f),.102f,.027f,Carbon);
                }
                else
                {
                    for(int i=0;i<3;i++)
                    {
                        float u=i*.24f+.215f;
                        var normal=P(s*Mathf.Sin(u*1.88f),0,Mathf.Cos(u*1.88f));
                        var a=At(u,.81f)+normal*.045f;
                        var b=At(u,.43f)+normal*.054f;
                        var end=At(u+.104f,.25f)+normal*.045f;
                        g.Limb(a,b,.026f,1,Carbon,5);
                        g.Limb(b,end,.025f,1,Carbon,5);
                        g.Gem(end,.088f,.085f,.085f,Aqua);
                        g.Gem(a,.063f,.066f,.061f,Indigo);
                    }
                }
            }
        }

        private static void ExpeditionOrbit(DungeonMesh g, string id)
        {
            bool ion=id=="ion-orbit", ivy=id=="ivy-orbit";
            int count=ion ? 3 : ivy ? 5 : 4;
            Vector3 Point(float a) => P(.52f*Mathf.Cos(a), (ion ? .249f*Mathf.Cos(a) : .149f*Mathf.Sin(a*2))-.12f,
                                        .51f*Mathf.Sin(a));
            for (int i=0;i<count;i++)
            {
                float a=(i+.29f)*Mathf.PI*2/count;
                var p=Point(a);
                if (ivy)
                {
                    var tip=Point(a+.50f)+P(0,.117f,0);
                    var bud=Point(a+.25f);
                    g.Limb(p,bud,.017f,1,Leaf);
                    g.Limb(bud,tip,.015f,.41f,Leaf);
                    var across=P(Mathf.Cos(a),.022f,Mathf.Sin(a))*.069f;
                    g.Leaf(bud,tip+P(0,.069f,0),across,P(0,.056f,0),Lime,Jade);
                    g.Leaf(bud,p-P(0,.12f,0),across,P(0,-.038f,0),Mint,Leaf);
                    g.Oval(bud,Vector3.one*.051f,Honey,7);
                }
                else if (ion)
                {
                    for (int j=0;j<11;j++)
                        g.Limb(Point(a-j*.165f),Point(a-(j+1)*.165f),.018f-.0008f*j,.95f,j<5 ? Aqua : Indigo,5);
                    g.Oval(p,Vector3.one*.132f,Indigo,9);
                    g.Oval(p+P(.008f,.018f,0),Vector3.one*.114f,Aqua,9);
                    g.Oval(p+P(.034f,.061f,-.024f),Vector3.one*.033f,Ivory,7);
                    g.Gem(Point(a+.23f),.063f,.077f,.063f,Honey);
                }
                else
                {
                    for (int j=0;j<5;j++)
                        g.Limb(Point(a-j*.131f),Point(a-(j+1)*.131f),.067f-j*.013f,.78f,j<2 ? Honey : Mauve,6);
                    Star(g,p,.097f,5,Honey);
                    g.Gem(p,.085f,.085f,.083f,Ivory);
                    Star(g,Point(a-.88f),.037f,4,Aqua);
                }
            }
        }
    }
}
