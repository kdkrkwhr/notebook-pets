using System;
using UnityEngine;
using static NoteBuddy.UnityGame.LifeModels;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        private LifeModels trail;
        private Vector2 trailPoint;
        private Transform trinket, rightWing, leftWing, trailHalo, trailTwinkle, movingHand;
        private float trailAge, trailDelay;
        private string trailTheme;
        private bool finding;
        internal bool OnTrail => trail != null;
        internal int TrailStep { get; private set; }
        internal bool Practicing { get; private set; }
        internal Vector2 TrailScreenPoint => view.WorldToScreenPoint(transform.TransformPoint(Place(trailPoint,Paths.Height(trailPoint)+.56f)));
        internal event Action<string,int> TrailFound;

        internal bool BeginTrail(AtelierLifeState book)
        {
            if (book == null || !CanTravel || ActivityBlocked || Visiting || InVillage) return false;
            StopWalking();
            EndTrail();
            trailTheme = NotebookTheme.Current.Id;
            TrailStep = book.Steps(trailTheme);
            Practicing = TrailStep >= 3;
            if (Practicing) TrailStep = 0;
            return PlaceTrinket();
        }

        private bool PlaceTrinket()
        {
            // Try the camera-facing semicircle first. Stay off the doorway, river, houses and furniture.
            bool found = false;
            Vector2 best = default;
            float bestScore = float.MinValue;
            for (int i=0;i<40;i++)
            {
                float angle = i*2.39996f+2.19f*TrailStep;
                float distance = (Zone=="room" ? 1.35f : 1.8f)*(1+.17f*(i%5));
                var p = location+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*distance;
                if (p.x > 6.9f || (p-Paths.Door).sqrMagnitude < 1 || !Paths.Visible(location,p)) continue;
                var ndc = view.WorldToViewportPoint(transform.TransformPoint(Place(p,Paths.Height(p)+.62f)));
                float score = -Mathf.Abs(ndc.x-.5f)-Mathf.Abs(ndc.y-.53f)
                    +.055f*distance+.095f*Mathf.Cos(angle-2.3f*TrailStep)-.002f*i;
                if (score > bestScore) { bestScore=score; best=p; found=true; }
            }
            if (!found) { EndTrail(); return false; }
            trailPoint = best;
            BuildTrinket(false);
            return true;
        }

        internal void FollowTrail()
        {
            if (!OnTrail || finding || TrailStep >= 3 || trailDelay > 0 || !CanTravel || ActivityBlocked ||
                CanUseMovementKeys?.Invoke()==false) return;
            Go(trailPoint,false);
        }

        private bool TrailHit(Ray ray)
        {
            if (!OnTrail || finding || TrailStep >= 3 || trailDelay > 0) return false;
            if (!new Bounds(trail.Root.position+Vector3.up*.7f,P(1.35f,1.64f,1.35f)).IntersectRay(ray)) return false;
            FollowTrail();
            return true;
        }

        internal void ResolveFind(string theme,int step,bool accepted)
        {
            if (!OnTrail || theme!=trailTheme || !finding || step!=TrailStep+1) return;
            if (!accepted) { EndTrail(); return; }
            finding = false;
            TrailStep = step;
            trailDelay = step == 3 ? 9f : 1.08f;
            // Display the assembled souvenir beside the buddy rather than overlapping its feet.
            for (int i=0;i<12;i++)
            {
                var right = view.transform.right;
                float a = Mathf.Atan2(right.x,-right.z)+i*2.4f;
                var p = location+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*1.44f;
                if (!Paths.Visible(location,p)) continue;
                trailPoint = p;
                break;
            }
            BuildTrinket(true);
            if (!InteractionBusy && !ActivityBlocked)
            {
                if (step == 3) pet.Animator.PlayHappyBounce(); else pet.Animator.Nod();
                for(int i=0;i<5;i++) effects.Emit(step==3?PetCareEffects.Symbol.Star:PetCareEffects.Symbol.Spark,
                    trail.Root.position+Vector3.up,view,.36f,.065f*i);
                AtelierAudio.Current?.Babble(step==2);
            }
        }

        internal void EndTrail()
        {
            if (OnTrail && route.Count>0 && !entering && !InteractionBusy && !destinationSite && route[route.Count-1]==trailPoint)
            {
                route.Clear();
                if (marker) marker.SetActive(false);
                SavePosition();
            }
            trail?.Dispose();
            trail = null;
            trinket = rightWing = leftWing = trailHalo = trailTwinkle = movingHand = null;
            trailTheme = null;
            finding = Practicing = false;
            trailAge = trailDelay = 0;
            TrailStep = 0;
        }

        private void TickTrail(float dt,bool available)
        {
            if (!OnTrail) return;
            if (trailTheme!=NotebookTheme.Current.Id || desktop || InVillage) { EndTrail(); return; }
            if (!available || finding) return;
            trailAge += dt;
            if (trailDelay > 0)
            {
                trailDelay -= dt;
                if (trailDelay <= 0)
                {
                    if (TrailStep==3) EndTrail();
                    else if (!PlaceTrinket()) Thought?.Invoke(GameLanguage.Text("조금 더 넓은 곳에서 해 볼까?", "Let’s try a more open spot."));
                    return;
                }
            }
            else if (!entering && (location-trailPoint).sqrMagnitude <= .55f*.55f)
            {
                StopWalking();
                finding = true;
                if (Practicing) ResolveFind(trailTheme,TrailStep+1,true);
                else TrailFound?.Invoke(trailTheme,TrailStep+1);
                return;
            }
            float time = trailAge;
            trailHalo.localRotation = Quaternion.Euler(0,time*61,0);
            float pulse = .98f+.085f*Mathf.Sin(time*4.3f);
            trailTwinkle.localScale = Vector3.one*pulse;
            trinket.localScale = Vector3.one*(1-Mathf.Exp(-time*8)*Mathf.Cos(time*14));
            bool fly = trailDelay <= 0 && trailTheme == "dreamforest";
            float bob = .084f*Mathf.Sin(time*3.6f);
            float lift = trailDelay > 0 || trailTheme=="icekingdom" || trailTheme=="sunkenpalace" ? 0 : .16f+bob;
            trinket.localPosition = P(fly?.36f*Mathf.Sin(time*2):0,lift+.04f,fly?.21f*Mathf.Cos(time*2):0);
            trinket.localRotation=Quaternion.Euler(0,-yaw*Mathf.Rad2Deg+11*Mathf.Sin(time*2),0);
            if (movingHand) movingHand.localRotation = Quaternion.Euler(0,0,-time*(TrailStep==3?52:10));
            if (leftWing && rightWing)
            {
                float flutter=33+32*Mathf.Sin(time*12);
                leftWing.localRotation=Quaternion.Euler(0,0,-flutter);
                rightWing.localRotation=Quaternion.Euler(0,0,flutter);
            }
        }

        private void BuildTrinket(bool assembled)
        {
            trail?.Dispose();
            leftWing = rightWing = movingHand = null;
            trailAge = 0;
            trail = new LifeModels(transform,"Notebook pastime · "+trailTheme);
            trail.Root.localPosition = Place(trailPoint,Paths.Height(trailPoint)+.05f);
            trail.ContactShadows((Vector3.zero,.79f,.64f));
            var ring = new DungeonMesh();
            Ring(ring,P(0,.015f,0),.64f,.031f,Flame);
            for(int i=0;i<4;i++)
                ring.Gem(P(.65f*Mathf.Cos(i*1.571f),.04f,.65f*Mathf.Sin(i*1.571f)),.14f,.14f,.14f,Brass);
            trailHalo = trail.Piece("Trail light",ring,Vector3.zero,true);
            var twinkle = new DungeonMesh();
            for(int i=0;i<3;i++)
                twinkle.Gem(P(.26f*(i-1),1.58f-.074f*Mathf.Abs(i-1),0),.146f,.242f,.15f,i<TrailStep?Flame:Snow);
            trailTwinkle = trail.Piece("Three glints",twinkle,Vector3.zero,true);
            var prop = new DungeonMesh();
            int level = assembled ? TrailStep : 0;
            switch(trailTheme)
            {
                case "night": FallingStar(prop,level); break;
                case "icekingdom": Snowman(prop,level); break;
                case "dreamforest": Butterfly(prop,level); break;
                case "hellgate": FireflyLantern(prop,level); break;
                case "sunkenpalace": Pearl(prop,level); break;
                case "clockworkcity": Watch(prop,level); break;
                default: PaperBoat(prop,level); break;
            }
            trinket=trail.Piece("Keepsake",prop,P(0,.04f,0));
            if (leftWing) { leftWing.SetParent(trinket,false); rightWing.SetParent(trinket,false); }
            if (movingHand) movingHand.SetParent(trinket,false);
        }

        private static void PaperBoat(DungeonMesh m,int level)
        {
            if (level==0)
            {
                m.Block(P(0,.34f,0),.80f,.056f,.72f,Ivory,15);
                m.Block(P(0,.38f,0),.67f,.025f,.59f,Rose,15);
                m.Gem(P(0,.435f,0),.21f,.061f,.21f,Flame);
                return;
            }
            m.Form(P(0,.26f,0),P(1.35f,.43f,.61f),Ivory,4,.53f,1,Quaternion.identity);
            for(int s=-1;s<=1;s+=2)
                m.Sheet(P(-.68f,.45f,.3f*s),P(.68f,.45f,.3f*s),P(0,.037f,.16f*s),s==1?Brass:Rose);
            if (level>1)
            {
                m.Limb(P(.01f,.41f,0),P(.01f,1.24f,0),.05f,1,Oak);
                m.Sheet(P(.04f,.51f,0),P(.61f,.51f,0),P(.04f,1.16f,0),Snow);
                m.Sheet(P(-.03f,.51f,0),P(-.52f,.51f,0),P(-.03f,1.1f,0),Mint);
            }
            if(level==3) m.Sheet(P(.02f,1.26f,0),P(.48f,1.18f,0),P(.02f,1.06f,0),Rose);
        }

        private static void Snowman(DungeonMesh m,int level)
        {
            m.Oval(P(0,.38f,0),P(.91f,.81f,.88f),Snow);
            if(level==0) { Star(m,P(0,.43f,-.44f),.18f,Ice); return; }
            if(level<2) return;
            m.Oval(P(0,.94f,0),P(.72f,.67f,.7f),Snow);
            for(int s=-1;s<=1;s+=2)
            {
                m.Gem(P(s*.138f,.985f,-.31f),.079f,.086f,.07f,Ink);
                m.Gem(P(s*.201f,.878f,-.268f),.105f,.064f,.058f,Rose);
                m.Limb(P(s*.37f,.45f,0),P(s*.75f,.81f,-.032f),.073f,.6f,Walnut);
            }
            m.Limb(P(0,.927f,-.3f),P(.06f,.917f,-.62f),.131f,.05f,C(0xf27a22));
            if(level!=3) return;
            m.Prism(P(0,.721f,0),.73f,.16f,.69f,Rose,14);
            m.Block(P(.2f,.546f,-.346f),.148f,.46f,.13f,Rose);
            m.Prism(P(0,1.208f,0),.7f,.057f,.66f,Marine,12);
            m.Prism(P(0,1.341f,0),.47f,.23f,.47f,Marine,12,.66f);
            for(int i=0;i<2;i++) m.Gem(P(0,.31f+i*.18f,-.43f),.09f,.09f,.09f,Ink);
        }

        private static void FallingStar(DungeonMesh m,int level)
        {
            if (level==0)
            {
                Star(m,P(-.19f,.47f,0),.46f,Flame);
                for(int j=0;j<3;j++) m.Limb(P(-.09f,.51f+.094f*j,0),P(.79f,.99f+.12f*j,0),.084f,.08f,j%2==0?Brass:Ice);
                return;
            }
            m.Prism(P(0,.16f,0),1.05f,.22f,.9f,Marine,12,.82f);
            for(int i=0;i<level;i++)
            {
                var p=P(i==0?0:i==1?-.51f:.51f,i==0?.97f:.56f,0);
                m.Limb(P(0,.24f,0),p,.028f,1,Honey);
                Star(m,p,i==0?.44f:.25f,i==0?Brass:Flame);
            }
        }

        private void Butterfly(DungeonMesh m,int level)
        {
            for(int i=0;i<level;i++)
            {
                var p = P((i-1)*.42f,.42f+(i%2)*.12f,0);
                m.Limb(P(0,0,0),p,.055f,.61f,Pine);
                Bloom(m,p,.28f,Tints[(i*3)%Tints.Length]);
            }
            var start=P(0,.62f+.119f*level,0);
            m.Oval(start,P(.127f,.47f,.135f),Ink,7);
            for(int side=-1;side<=1;side+=2)
            {
                m.Limb(start+P(0,.18f,0),start+P(.14f*side,.35f,0),.024f,.5f,Ink);
                var wing = new DungeonMesh();
                wing.Oval(P(side*.279f,.106f,0),P(.61f,.47f,.117f),Lilac,8);
                wing.Oval(P(side*.207f,-.176f,0),P(.42f,.33f,.096f),Mint,8);
                wing.Gem(P(side*.38f,.131f,-.05f),.168f,.183f,.08f,Flame);
                if (side<0) leftWing = trail.Piece("Left wing",wing,start);
                else rightWing = trail.Piece("Right wing",wing,start);
            }
        }

        private static void FireflyLantern(DungeonMesh m,int level)
        {
            if (level==0)
            {
                m.Oval(P(0,.52f,0),P(.61f,.92f,.58f),Rose,10,.42f);
                m.Oval(P(.016f,.419f,-.205f),P(.41f,.64f,.223f),Brass,9,.51f);
                m.Gem(P(.03f,.37f,-.311f),.216f,.37f,.126f,Flame);
                return;
            }
            Lantern(m,P(0,.02f,0),1.64f,level==1?Rose:level==2?Brass:Flame);
            if(level==3) Ring(m,P(0,1.31f,0),.176f,.05f,Brass,12,true);
        }

        private static void Pearl(DungeonMesh m,int level)
        {
            m.Prism(P(0,.17f,0),1.21f,.27f,.87f,Lilac,12,1.16f);
            for(int i=0;i<7;i++)
            {
                float a=(i-3)*.32f;
                var tip=P(.81f*Mathf.Sin(a),.34f+.79f*Mathf.Cos(a),.315f);
                m.Limb(P(0,.21f,.263f),tip,.142f,2.28f,i%2==0?Ivory:Rose);
            }
            for(int i=0;i<Mathf.Max(level,1);i++)
                m.Oval(P(i==0?0:i==1?-.408f:.408f,i==0?.595f:.477f,-.12f),
                    Vector3.one*(i==0?.545f:.323f),i==0?Snow:i==1?Ice:Flame);
        }

        private void Watch(DungeonMesh m,int level)
        {
            float r=level==0?.37f:.542f;
            var p = P(0,r+.159f,0);
            for(int i=0;i<12;i++)
            {
                float a=30*i;
                var rot=Quaternion.Euler(0,0,a);
                m.Form(p+rot*P(0,r,0),P(.14f,.22f,.22f),Honey,4,1,1,rot);
            }
            Ring(m,p,r,.129f,Brass,24,true);
            m.Gem(p,.22f,.22f,.23f,Marine);
            if (level==0) return;
            m.Form(p,P(.98f,.19f,.98f),Ivory,24,1,1,Quaternion.Euler(90,0,0));
            for(int i=0;i<level*4;i++)
                m.Gem(p+Quaternion.Euler(0,0,i*30)*P(0,.427f,-.102f),.062f,.078f,.071f,Ink);
            m.Limb(p+P(0,0,-.124f),p+P(-.21f,.16f,-.127f),.071f,.69f,Ink);
            var hand=new DungeonMesh();
            hand.Block(P(0,.171f,0),.041f,.393f,.043f,Rose);
            hand.Gem(Vector3.zero,.115f,.115f,.11f,Brass);
            movingHand=trail.Piece("Clock hand",hand,p+P(0,0,-.158f));
        }
    }
}
