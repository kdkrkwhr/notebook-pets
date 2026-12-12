using UnityEngine;
using static NoteBuddy.UnityGame.DungeonGenerator3D;

namespace NoteBuddy.UnityGame
{
    // Each room shows the inhabitants of its own region. The service still owns the combatant and its stats.
    internal sealed partial class DungeonEnemyCatalog
    {
        private readonly string region;
        private readonly Theme theme;

        internal DungeonEnemyCatalog(string region, Theme theme)
        {
            this.region = region;
            this.theme = theme;
        }

        private static Vector3 P(float x, float y, float z) => new Vector3(x,y,z);

        internal string Draw(bool guardian, DungeonMesh body, DungeonMesh detail, out Vector3 pivot, out string part)
        {
            switch (region)
            {
                case "hellgate":
                    if (guardian)
                    {
                        Armored(body,detail,false); pivot = Vector3.zero; part = "Molten fissures";
                        return GameLanguage.Text("용암 거신","Lava Colossus");
                    }
                    EmberImp(body,detail); pivot = P(.38f,.62f,.28f); part = "Tail ember";
                    return GameLanguage.Text("잿불 임프","Ember Imp");
                case "icekingdom":
                    if (guardian)
                    {
                        Armored(body,detail,true); pivot = P(.65f,.84f,-.29f); part = "Crystal spear";
                        return GameLanguage.Text("빙결 기사","Ice Knight");
                    }
                    FrostCrystal(body,detail); pivot = P(0,.63f,0); part = "Orbiting ice";
                    return GameLanguage.Text("서리 결정체","Frost Crystal");
                case "dreamforest":
                    if (guardian)
                    {
                        Stag(body,detail); pivot = P(0,1.72f,-.48f); part = "Antler leaves";
                        return GameLanguage.Text("고대 숲의 정령왕","Ancient Forest King");
                    }
                    SporeMushroom(body,detail); pivot = P(0,.85f,0); part = "Spore halo";
                    return GameLanguage.Text("포자 버섯","Spore Mushroom");
                case "sunkenpalace":
                    if (guardian)
                    {
                        SeaSerpent(body); pivot = P(.36f,.82f,-.28f); part = "Reaching tentacle";
                        detail.Limb(Vector3.zero,P(.35f,-.19f,-.20f),.20f,.8f,theme.edge);
                        detail.Limb(P(.35f,-.19f,-.20f),P(.51f,-.09f,-.38f),.16f,.60f,theme.floor);
                        detail.Limb(P(.51f,-.09f,-.38f),P(.49f,.13f,-.42f),.10f,.12f,theme.accent);
                        return GameLanguage.Text("심해의 왕관지기","Deep Crown Keeper");
                    }
                    CoralCrab(body,detail); pivot = P(.32f,.29f,-.14f); part = "Coral pincer";
                    return GameLanguage.Text("산호 게","Coral Crab");
                case "forestruins":
                    if (guardian)
                    {
                        StoneOwl(body,detail); pivot=P(0,1.04f,.06f); part="Carved flight feathers";
                        return GameLanguage.Text("유적의 돌부엉이","Stone Owl");
                    }
                    MossSnail(body,detail); pivot=P(0,.49f,-.37f); part="Curious feelers";
                    return GameLanguage.Text("이끼달팽이","Moss Snail");
                case "abandonedlab":
                    if (guardian)
                    {
                        PrismWatcher(body,detail); pivot=P(0,1.15f,-.02f); part="Prism array";
                        return GameLanguage.Text("프리즘 관측자","Prism Watcher");
                    }
                    CoilJelly(body,detail); pivot=P(0,.56f,0); part="Hanging coils";
                    return GameLanguage.Text("코일해파리","Coil Jelly");
                case "dragonnest":
                    if (guardian)
                    {
                        StarDragon(body,detail); pivot=P(0,1.04f,.16f); part="Celestial wings";
                        return GameLanguage.Text("별을 품은 고룡","Ancient Star Dragon");
                    }
                    Hatchling(body,detail); pivot=P(0,.78f,-.09f); part="Cracked eggshell";
                    return GameLanguage.Text("껍질 쓴 새끼용","Shell Hatchling");
                default:
                    if (guardian)
                    {
                        Golem(body); pivot = P(0,1.04f,-.42f); part = "Great driving cog";
                        Wheel(detail,Vector3.zero,.37f,theme.edge,theme);
                        return GameLanguage.Text("거대 태엽 골렘","Great Clockwork Golem");
                    }
                    ClockworkBot(body); pivot = P(0,.50f,-.245f); part = "Clockwork cog";
                    Wheel(detail,Vector3.zero,.18f,theme.edge,theme);
                    return GameLanguage.Text("태엽 봇","Clockwork Bot");
            }
        }

        private void Eyes(DungeonMesh g, Vector3 center, float separation, float size, Color color)
        {
            for(int side=-1;side<=1;side+=2)
                g.Gem(center+P(side*separation/2,0,0),size,size*.86f,size*.52f,color);
        }

        private void Armored(DungeonMesh g, DungeonMesh detail, bool frost)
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
                // Pointed ice escutcheon on the left arm; spear pivots around the right hand.
                g.Gem(P(-.66f,.91f,-.32f),.65f,.95f,.21f,theme.edge);
                g.Gem(P(-.66f,.94f,-.43f),.45f,.66f,.08f,theme.wall);
                Crystal(g,P(-.66f,.75f,-.48f),.16f,.37f,0,theme.accent);
                detail.Limb(P(0,-.79f,0),P(0,1.26f,0),.07f,1,theme.edge);
                Crystal(detail,P(0,1.21f,0),.29f,.55f,0,theme.accent);
            }
            else
            {
                for(int s=-1;s<=1;s+=2)
                    g.Limb(P(s*.24f,1.83f,0),P(s*.40f,2.12f,.03f),.17f,0,theme.edge);
                var coal = BookInk.Hex("513A43");
                for (int s=-1;s<=1;s+=2)
                {
                    g.Gem(P(s*.69f,.78f,-.14f),.54f,.58f,.56f,coal);
                    g.Gem(P(s*.51f,1.39f,-.02f),.61f,.45f,.64f,theme.wall);
                    var start = P(s*.78f,.95f,-.39f);
                    var elbow = P(s*.64f,.79f,-.445f);
                    Fissure(detail,start,elbow,P(s*.74f,.63f,-.425f));
                }
                Fissure(detail,P(-.23f,1.35f,-.345f),P(-.08f,1.22f,-.404f),P(-.19f,1.04f,-.39f));
                Fissure(detail,P(.31f,1.39f,-.323f),P(.15f,1.25f,-.41f),P(.22f,1.11f,-.394f));
                Fissure(detail,P(.15f,1.25f,-.41f),P(.014f,1.08f,-.403f),P(.09f,.86f,-.368f));
            }
        }

        private void Stag(DungeonMesh g, DungeonMesh leaves)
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
            for (int s=-1;s<=1;s+=2)
                for (int i=0;i<4;i++)
                {
                    var sprig = P(s*(.35f+.10f*i), .26f+i*.085f, .055f*i);
                    leaves.Form(sprig,P(.14f,.32f,.07f),i%2==0 ? BookInk.Hex("6EBE78") : BookInk.Hex("C4DD76"),
                        6,.12f,1f,Quaternion.Euler(-8,0,s*(-52+i*12)));
                    leaves.Gem(sprig+P(0,.12f,-.02f),.16f,.14f,.068f,theme.edge);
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
            for (int s=-1;s<=1;s+=2)
            {
                Coral(g,P(s*.24f,1.52f,-.28f),s,.56f,BookInk.Hex("F39A87"));
                for (int i=0;i<3;i++)
                {
                    var basePoint = P(s*(.10f+.10f*i),.66f,.13f);
                    var elbow = P(s*(.48f+.15f*i),.31f,.05f-i*.15f);
                    var curl = P(s*(.74f+.10f*i),.13f,i*.18f-.38f);
                    g.Limb(basePoint,elbow,.22f,.86f,theme.edge);
                    g.Limb(elbow,curl,.18f,.55f,theme.floor);
                    g.Limb(curl,curl+P(s*.075f,.22f,.13f),.10f,.08f,theme.accent);
                }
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
                g.Block(P(s*.79f,.66f,-.14f),.55f,.50f,.58f,theme.edge);
                for (int i=-1;i<=1;i++)
                    g.Block(P(s*.79f+i*.145f,.65f,-.45f),.12f,.23f,.09f,theme.light);
            }
            g.Block(P(0,.96f,0),1.04f,.88f,.75f,theme.floor);
            g.Block(P(0,1.58f,0),.62f,.42f,.53f,theme.edge);
            g.Block(P(0,1.60f,-.28f),.49f,.13f,.07f,theme.wall);
            Eyes(g,P(0,1.60f,-.32f),.24f,.09f,theme.accent);
            g.Limb(P(0,1.10f,.33f),P(0,1.83f,.63f),.105f,1,theme.edge);
            for(int s=-1;s<=1;s+=2) Wheel(g,P(s*.17f,1.85f,.61f),.18f,theme.edge,theme);
        }

        private static void Fissure(DungeonMesh g, Vector3 a, Vector3 b, Vector3 c)
        {
            var rim = new Color(1,.24f,.045f,.80f);
            var core = new Color(1,.84f,.39f,.97f);
            g.Limb(a,b,.073f,.8f,rim); g.Limb(b,c,.058f,.2f,rim);
            var front = Vector3.back*.024f;
            g.Limb(a+front,b+front,.032f,.8f,core); g.Limb(b+front,c+front,.026f,.12f,core);
        }

        private void EmberImp(DungeonMesh g, DungeonMesh flame)
        {
            var skin = BookInk.Hex("B65143");
            g.Gem(P(0,.39f,0),.50f,.55f,.40f,skin);
            g.Gem(P(0,.77f,-.05f),.65f,.53f,.50f,skin);
            for (int s=-1;s<=1;s+=2)
            {
                g.Gem(P(s*.16f,.08f,-.075f),.22f,.16f,.30f,theme.wall);
                g.Limb(P(s*.22f,.48f,0),P(s*.36f,.25f,-.10f),.15f,.64f,skin);
                g.Limb(P(s*.20f,.91f,0),P(s*.34f,1.18f,.05f),.16f,.03f,theme.wall);
                g.Limb(P(s*.18f,.57f,.15f),P(s*.54f,.81f,.18f),.16f,.84f,theme.wall);
                g.Face(P(s*.54f,.81f,.18f),P(s*.18f,.57f,.15f),P(s*.47f,.38f,.22f),skin);
                g.Face(P(s*.47f,.38f,.22f),P(s*.18f,.57f,.15f),P(s*.54f,.81f,.18f),skin);
            }
            Eyes(g,P(0,.80f,-.278f),.29f,.122f,theme.accent);
            g.Limb(P(0,.29f,.17f),P(.34f,.38f,.30f),.095f,.8f,skin);
            g.Limb(P(.34f,.38f,.30f),P(.38f,.62f,.28f),.075f,.4f,skin);
            flame.Gem(P(0,.09f,0),.21f,.25f,.17f,theme.accent);
            flame.Limb(P(0,.16f,0),P(.07f,.33f,.015f),.14f,0,theme.light);
        }

        private void FrostCrystal(DungeonMesh g, DungeonMesh shards)
        {
            var glacier = BookInk.Hex("78CDE7");
            Crystal(g,P(0,.08f,0),.56f,.99f,-.06f,glacier);
            Crystal(g,P(-.15f,.08f,.03f),.24f,.55f,-.31f,theme.edge);
            Crystal(g,P(.14f,.08f,.01f),.26f,.67f,.29f,theme.light);
            g.Gem(P(0,.48f,-.24f),.38f,.18f,.08f,theme.wall);
            Eyes(g,P(0,.48f,-.284f),.19f,.07f,theme.accent);
            for(int i=0;i<3;i++)
            {
                float angle=i*Mathf.PI*2f/3f;
                shards.Gem(P(.47f*Mathf.Cos(angle),i*.08f-.16f,.32f*Mathf.Sin(angle)),.14f,.28f,.13f,theme.accent);
            }
        }

        private void SporeMushroom(DungeonMesh g, DungeonMesh spores)
        {
            var stem = BookInk.Hex("F6DDB2");
            var cap = BookInk.Hex("A7639A");
            g.Gem(P(0,.35f,0),.48f,.68f,.44f,stem);
            g.Gem(P(0,.69f,0),1.03f,.43f,.95f,cap);
            g.Prism(P(0,.59f,0),.98f,.055f,.88f,BookInk.Hex("EBBFA9"),10,.94f);
            for(int s=-1;s<=1;s+=2)
            {
                g.Gem(P(s*.165f,.07f,-.08f),.23f,.14f,.30f,theme.floor);
                g.Gem(P(s*.26f,.39f,0),.20f,.21f,.22f,stem);
                g.Gem(P(s*.25f,.79f,-.21f),.17f,.064f,.12f,theme.light);
            }
            Eyes(g,P(0,.38f,-.206f),.21f,.092f,theme.wall);
            for (int i=0;i<5;i++)
            {
                float a=i*2.4f;
                spores.Gem(P(.42f*Mathf.Cos(a),.08f+.06f*(i%3),.33f*Mathf.Sin(a)),.07f,.08f,.07f,theme.accent);
            }
        }

        private void CoralCrab(DungeonMesh g, DungeonMesh pincer)
        {
            var shell=BookInk.Hex("DC8B76");
            g.Gem(P(0,.30f,0),.81f,.46f,.62f,shell);
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<3;i++)
                {
                    var knee=P(s*(.47f+.04f*i),.23f,.14f*i-.13f);
                    g.Limb(P(s*.28f,.25f,.11f*i-.13f),knee,.11f,.81f,theme.edge);
                    g.Limb(knee,knee+P(s*.13f,-.20f,-.03f),.088f,.24f,theme.edge);
                }
                g.Limb(P(s*.15f,.42f,-.16f),P(s*.18f,.56f,-.23f),.095f,.75f,shell);
                g.Gem(P(s*.18f,.57f,-.235f),.115f,.125f,.11f,theme.wall);
                Coral(g,P(s*.19f,.41f,.08f),s,.32f,theme.accent);
            }
            Claw(g,P(-.32f,.29f,-.14f),-1,shell);
            Claw(pincer,Vector3.zero,1,shell);
        }

        private static void Claw(DungeonMesh g, Vector3 origin, int s, Color shell)
        {
            var claw=origin+P(s*.21f,.065f,-.19f);
            g.Limb(origin,claw,.135f,1.1f,shell);
            g.Gem(claw,.29f,.23f,.28f,shell);
            for (int t=-1;t<=1;t+=2)
                g.Limb(claw+P(t*.07f,0,-.04f),claw+P(t*.10f,.03f,-.25f),.115f,.12f,shell);
        }

        private void ClockworkBot(DungeonMesh g)
        {
            g.Block(P(0,.47f,0),.57f,.44f,.43f,theme.floor);
            g.Gem(P(0,.82f,0),.63f,.30f,.50f,theme.edge);
            g.Block(P(0,.81f,-.22f),.47f,.12f,.08f,theme.wall);
            Eyes(g,P(0,.815f,-.27f),.25f,.089f,theme.accent);
            g.Limb(P(.12f,.90f,0),P(.21f,1.09f,0),.048f,.8f,theme.wall);
            g.Gem(P(.21f,1.10f,0),.095f,.095f,.095f,theme.light);
            for(int s=-1;s<=1;s+=2)
            {
                g.Block(P(s*.16f,.22f,0),.15f,.18f,.20f,theme.wall);
                g.Block(P(s*.17f,.085f,-.05f),.23f,.16f,.33f,theme.edge);
                g.Limb(P(s*.28f,.57f,0),P(s*.39f,.33f,-.02f),.13f,.88f,theme.wall);
                g.Gem(P(s*.40f,.31f,-.04f),.20f,.22f,.21f,theme.edge);
            }
        }
    }

    // The actor root stays on the floor. Only its figure leans, recoils and falls.
    internal sealed class DungeonEnemyActor : MonoBehaviour
    {
        internal Transform Model { get; private set; }
        internal EncounterHud Hud { get; private set; }
        internal float Height { get; private set; }
        internal bool Guardian { get; private set; }
        private Transform detail;
        private PetVisualEnhancer contact;
        private string region;
        private Vector3 rest, detailRest, scale;
        private float clock, facing;

        internal void Bind(Transform model, Transform moving, bool guardian, string dungeonId,
                           float buddyHeight, string title, int layer)
        {
            Model=model; detail=moving; Guardian=guardian; region=dungeonId;
            facing = region == "forestruins" || region == "abandonedlab" || region == "dragonnest" ? -14f : 0f;
            detailRest=detail.localPosition;
            var bounds=model.GetComponent<MeshRenderer>().bounds;
            bounds.Encapsulate(detail.GetComponent<MeshRenderer>().bounds);
            Height=buddyHeight*(guardian ? 2f : .83f);
            float factor=Height/bounds.size.y;
            model.localScale=scale=Vector3.one*factor;
            model.localPosition=rest=Vector3.up*((transform.position.y-bounds.min.y)*factor);
            contact=gameObject.AddComponent<PetVisualEnhancer>();
            contact.Bind(bounds.size.x*factor*.80f,bounds.size.z*factor*.87f,layer,true);
            Hud=EncounterStyle.Hud(transform, layer, Height+.33f, title);
        }

        internal void Step(float dt)
        {
            clock+=dt;
            Pose(0f,0f,0f);
        }

        internal void Pose(float strike, float recoil, float dodge)
        {
            float wave=Mathf.Sin(clock*(Guardian ? 2.35f : 3.55f));
            float breath=.018f*wave;
            float lift=Height*(.048f*strike+.08f*dodge);
            if(region=="icekingdom" && !Guardian) lift+=Height*(.045f+.027f*wave);
            if(region=="abandonedlab") lift+=Height*(.096f+.038f*wave);
            Model.localPosition=rest+Vector3.up*lift;
            Model.localScale=Vector3.Scale(scale,new Vector3(1f-breath*.4f,1f+breath,1f-breath*.4f));
            Model.localRotation=Quaternion.Euler(wave*2f+strike*18f-recoil*14f,facing+wave*4f-strike*9f,dodge*10f);
            contact.SetHeight(lift);
            detail.localPosition=detailRest;
            switch(region)
            {
                case "clockworkcity":
                    detail.localRotation=Quaternion.Euler(0,0,-clock*(Guardian ? 44f : 67f)-strike*24f);
                    break;
                case "icekingdom":
                    detail.localRotation=Guardian ? Quaternion.Euler(-strike*70f+3f*wave,0,3f*wave) :
                        Quaternion.Euler(0,clock*53f,0);
                    break;
                case "dreamforest":
                    detail.localRotation=Guardian ? Quaternion.Euler(wave*5f,0,wave*3f) : Quaternion.Euler(0,clock*32f,0);
                    if(!Guardian) detail.localPosition+=Vector3.up*(wave*.055f+strike*.12f);
                    break;
                case "sunkenpalace":
                    detail.localRotation=Quaternion.Euler(-wave*7f-strike*33f,-strike*20f,wave*6f+strike*16f);
                    break;
                case "hellgate":
                    if(!Guardian) detail.localRotation=Quaternion.Euler(wave*8f,0,wave*14f-strike*24f);
                    break;
                case "forestruins":
                    detail.localRotation = Guardian ? Quaternion.Euler(wave*9f-strike*32f,0,0)
                                                    : Quaternion.Euler(-wave*11f+strike*19f,0,wave*8f);
                    break;
                case "abandonedlab":
                    detail.localRotation = Guardian ? Quaternion.Euler(0,0,clock*27f+strike*33f)
                                                    : Quaternion.Euler(wave*13f-strike*26f,clock*44f,wave*6f);
                    break;
                case "dragonnest":
                    detail.localRotation = Guardian ? Quaternion.Euler(wave*10f-strike*28f,0,0)
                                                    : Quaternion.Euler(0,0,wave*6f);
                    if (!Guardian) detail.localPosition+=Vector3.up*(.026f*wave+.09f*strike);
                    break;
            }
        }

        internal void Fall(float t)
        {
            float fall=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t/.48f));
            float vanish=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.40f,.69f,t));
            Model.localPosition=rest+Vector3.up*Height*.07f*fall;
            Model.localRotation=Quaternion.Euler(-12f*fall,facing,-76f*fall);
            Model.localScale=scale*(1f-vanish);
            Hud.gameObject.SetActive(t<.22f);
            if(t>=.69f) gameObject.SetActive(false);
        }

        internal void ResetPose()
        {
            EncounterStyle.Flash(Model,0f);
            Hud.gameObject.SetActive(true);
            Hud.SetHealth(-1);
            Pose(0f,0f,0f);
        }
    }
}
