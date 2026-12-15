using System;
using UnityEngine;
using static NoteBuddy.UnityGame.LifeModels;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        // An annex has its own floor and navigation mask. Only the original two home coordinates persist.
        internal string Annex { get; private set; }
        internal bool Visiting => Annex != null;
        internal event Action<string> StationRequested;
        private string homeBeforeAnnex;
        private Vector2 returnPoint, returnOrbit;
        private float returnZoom, returnFacing;
        private HideoutPaths annexPaths;
        private LifeModels extension, gardenPlants;
        private Transform constellation, turnPage, cropCluster;
        private bool headingToDesk;
        private float lifeResponse;
        private string cropStage, cropKind;
        private static readonly Vector2 DeskStop = new Vector2(0,.31f);
        private float AnnexFloor(Vector2 at)
        {
            if (Mathf.Abs(at.x+.25f)<.9f && at.y>2.55f) return .10f;
            if (Annex=="garden") return 0;
            float x=at.x/2.56f,z=(at.y-.02f)/1.9f;
            return .043f*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.92f,1.07f,x*x+z*z));
        }

        internal bool AtDesk => Visiting && (location-DeskStop).sqrMagnitude < .85f;
        internal bool NearExit => Visiting && (location-Paths.Door).sqrMagnitude < .35f;
        internal bool CanTravel => pet && !desktop && !HousingEditing && !InteractionBusy && !PhotoActive &&
            !VillageConversationBusy && WorkPose.Length == 0 && evolution == null;

        internal bool TravelTo(string destination, AtelierLifeState state)
        {
            if (!CanTravel || ActivityBlocked || (destination != "library" && destination != "attic" && destination != "garden"))
                return false;
            EndTrail();
            StopWalking();
            if (!Visiting)
            {
                homeBeforeAnnex = Zone;
                returnPoint = location;
                returnOrbit = orbitTarget;
                returnFacing = pet.Animator.FacingYaw;
                returnZoom = zoom;
            }
            ClearAnnex();
            Annex = destination;
            var obstacles = new[] {
                new Vector4(-4.1f,4.1f,-3f,-1.92f),
                new Vector4(-1.63f,1.63f,-2f,-.48f),
                new Vector4(-4.1f,-3.02f,-2.3f,1.08f),
                new Vector4(2.8f,4.1f,-2.3f,1.12f)
            };
            annexPaths = new HideoutPaths(obstacles,Annex=="garden");
            Enter("room",annexPaths.Spawn,false);
            extension = new LifeModels(transform,"Day trip · "+destination);
            BuildAnnex(state);
            ApplyGarden(state?.garden);
            return true;
        }

        internal void ReturnFromAnnex()
        {
            if (!Visiting || !CanTravel || ActivityBlocked) return;
            StopWalking();
            ClearAnnex();
            Enter(homeBeforeAnnex,returnPoint,false);
            orbitTarget = returnOrbit;
            yaw = orbitTarget.x;
            elevation = orbitTarget.y;
            zoom = returnZoom;
            hasCameraPose = false;
            pet.Animator.ResetFacing(returnFacing);
            pet.Pose(0,Vector3.zero);
            CameraPose();
        }

        private void ClearAnnex()
        {
            if (Visiting) dirty=false;
            extension?.Dispose();
            gardenPlants?.Dispose();
            extension = gardenPlants = null;
            cropCluster = constellation = turnPage = null;
            cropStage = cropKind = Annex = null;
            headingToDesk = false;
            lifeResponse = 0;
            annexPaths = null;
        }

        internal void ApproachStation()
        {
            if (!Visiting || !CanTravel || ActivityBlocked || CanUseMovementKeys?.Invoke() == false) return;
            StopWalking();
            if (AtDesk) { UseStation(); return; }
            Go(DeskStop,false);
            headingToDesk = route.Count != 0;
        }

        private void UseStation()
        {
            headingToDesk = false;
            if (!AtDesk || !CanTravel || ActivityBlocked || CanUseMovementKeys?.Invoke() == false) return;
            pet.Animator.Face(new Vector3(-location.x,0,1.18f+location.y),.25f);
            StationRequested?.Invoke(Annex);
        }

        private bool AnnexHit(Ray ray)
        {
            if (!Visiting) return false;
            if (new Bounds(P(0,.74f,1.4f),P(2.7f,2f,1.66f)).IntersectRay(ray))
            {
                ApproachStation();
                return true;
            }
            if (new Bounds(Place(Paths.Door,.1f),P(1.62f,.3f,.98f)).IntersectRay(ray))
            {
                UseDoor();
                return true;
            }
            return false;
        }

        internal void EnjoyLife(string action)
        {
            if (!pet || desktop || InteractionBusy || ActivityBlocked) return;
            lifeResponse = 1.35f;
            if (action == "read") pet.Animator.Nod();
            else pet.Animator.PlayHappyBounce();
            var symbol = action == "read" ? PetCareEffects.Symbol.Note : action == "gaze" ?
                PetCareEffects.Symbol.Star : PetCareEffects.Symbol.Spark;
            for (int i=0;i<4;i++) effects.Emit(symbol,BubbleAnchorPosition,view,.25f,i*.13f);
            AtelierAudio.Current?.Dialogue(true);
        }

        private void TickAnnex(float dt, bool available)
        {
            if (!Visiting || !available) return;
            if (Application.isFocused && Input.GetKeyDown(KeyCode.F))
            {
                if (NearExit) UseDoor(); else ApproachStation();
            }
            if (headingToDesk && route.Count == 0) UseStation();
            lifeResponse = Mathf.Max(0,lifeResponse-dt);
            float pulse = Mathf.Sin(lifeResponse*Mathf.PI/1.35f);
            if (turnPage) turnPage.localRotation = Quaternion.Euler(0,0,-12f-156f*pulse);
            if (constellation)
            {
                constellation.localRotation = Quaternion.Euler(0,0,Mathf.Sin(Time.time*.22f)*4f+23*pulse);
                constellation.localScale = Vector3.one*(.98f+.02f*Mathf.Sin(Time.time*1.6f)+.16f*pulse);
            }
            if (cropCluster) cropCluster.localScale = P(1,1+.25f*pulse+.012f*Mathf.Sin(Time.time*2),1);
        }

        private void BuildAnnex(AtelierLifeState state)
        {
            var baseModel = new DungeonMesh();
            bool garden = Annex == "garden", loft = Annex == "attic";
            Color trim = garden ? Pine : loft ? Marine : Walnut;
            baseModel.Block(P(0,-.49f,0),8.95f,.34f,6.74f,Ink);
            baseModel.Block(P(0,-.345f,0),9.24f,.14f,6.91f,Honey);
            baseModel.Block(P(0,-.19f,0),9.30f,.23f,7.06f,trim);
            if (garden)
                baseModel.Block(P(0,-.07f,0),9.39f,.14f,7.13f,C(0x7fbc6d));
            else
            {
                for (int i=0;i<14;i++)
                {
                    float z=-3.25f+i*.5f;
                    float cut=2.0f+.69f*((i*5)%8);
                    Color floor=Color.Lerp(loft?Walnut:Oak,Honey,.17f+.055f*(i%4));
                    baseModel.Block(P(-4.62f+cut*.5f,-.051f,z),cut-.013f,.1f,.49f,floor);
                    baseModel.Block(P(cut*.5f,-.051f,z),9.24f-cut-.013f,.1f,.49f,floor*.95f);
                    for (int stud=-1;stud<=1;stud+=2)
                        baseModel.Prism(P(-4.62f+cut+.08f*stud,.001f,z),.032f,.008f,.032f,Walnut,6);
                }
                baseModel.Prism(P(0,.012f,-.02f),5.2f,.021f,3.92f,trim,28);
                baseModel.Prism(P(0,.026f,-.02f),5.07f,.012f,3.8f,Honey,28);
                baseModel.Prism(P(0,.034f,-.02f),4.92f,.012f,3.64f,loft?C(0x554584):Pine,28);
                for (int i=0;i<24;i++)
                {
                    float angle=i*Mathf.PI/12;
                    baseModel.Block(P(2.23f*Mathf.Cos(angle),.044f,1.58f*Mathf.Sin(angle)),.092f,.009f,.092f,Ivory,45);
                }
            }
            // A bright two-step runner and downward chevron mark the return threshold.
            var exit = Place(Paths.Door,0);
            baseModel.Block(exit+P(0,.03f,-.25f),1.82f,.062f,.99f,Ink);
            baseModel.Block(exit+P(0,.072f,-.26f),1.62f,.037f,.95f,loft?Marine:Rose);
            for (int i=-1;i<=1;i+=2)
            {
                baseModel.Block(exit+P(i*.72f,.097f,-.24f),.043f,.016f,.94f,Brass);
                baseModel.Limb(exit+P(i*.25f,.11f,-.04f),exit+P(0,.11f,-.33f),.094f,1,Ivory);
                Lantern(baseModel,exit+P(i*1.18f,0,-.30f),.81f,Flame);
            }
            if (garden) BuildGarden(baseModel);
            else BuildStudy(baseModel,loft,state);
            extension.Piece("Handcrafted floor and fixtures",baseModel,Vector3.zero);
            extension.ContactShadows((P(0,.054f,1.25f),2.32f,1.32f),(P(0,.054f,1.28f),1.79f,.84f),
                (P(-3.33f,.045f,2.07f),1.34f,1.64f),(P(3.33f,.045f,2.07f),1.34f,1.64f),
                (P(-3.7f,.052f,-.1f),.98f,1.34f),(P(3.46f,.052f,-.1f),.87f,1.10f),
                (exit+P(-1.18f,.038f,-.3f),.38f,.38f),(exit+P(1.18f,.038f,-.3f),.38f,.38f));
        }

        private static void SideTable(DungeonMesh g,int side,bool loft)
        {
            var p=P(side*3.64f,0,.02f);
            if (side<0 && !loft)
            {
                // Cushioned reading nook beneath the bookcase.
                g.Prism(p+P(0,.16f,0),1.15f,.32f,1.24f,Walnut,14);
                g.Oval(p+P(0,.36f,0),P(1.24f,.43f,1.28f),Rose);
                Ring(g,p+P(0,.377f,0),.616f,.039f,Honey);
                g.Oval(p+P(-.36f,.66f,0),P(.37f,.87f,1.26f),Rose);
                g.Oval(p+P(-.18f,.72f,-.14f),P(.29f,.5f,.65f),Ivory);
                for(int i=0;i<3;i++)
                {
                    var offset=P(.24f,.074f+i*.15f,-1.02f);
                    g.Block(p+offset,.48f,.142f,.69f,Tints[2+i],10*i);
                    g.Block(p+offset+P(0,.014f,-.008f),.453f,.071f,.703f,Ivory,10*i);
                }
                return;
            }
            for(int i=0;i<3;i++)
            {
                var root=p+P(.35f*Mathf.Cos(i*2.094f),0,.35f*Mathf.Sin(i*2.094f));
                g.Limb(root,Vector3.Lerp(root,p,.33f)+Vector3.up*.72f,.08f,1.48f,Oak);
            }
            g.Prism(p+P(0,.72f,0),1.06f,.11f,1.06f,Oak,14);
            g.Prism(p+P(0,.796f,0),1.11f,.062f,1.11f,Honey,14);
            if (loft && side>0)
            {
                var center=p+P(0,1.53f,0);
                g.Prism(p+P(0,1.02f,0),.51f,.39f,.51f,Walnut,9,.29f);
                g.Oval(center,P(.94f,.94f,.94f),Marine,16);
                Ring(g,center,.531f,.048f,Brass,24,true);
                Ring(g,center,.47f,.021f,Mint);
                for (int j=0;j<3;j++)
                {
                    var lat=center+P(0,(j-1)*.215f,0);
                    if (j!=1) Ring(g,lat,.419f,.018f,Ice);
                    for(int i=0;i<5;i++)
                    {
                        float angle=i*1.28f+j*.39f;
                        var at=lat+P(Mathf.Cos(angle),0,Mathf.Sin(angle))*(j==1?.446f:.398f);
                        g.Gem(at,.217f,.18f,.142f,Mint);
                    }
                }
                g.Limb(center+P(-.16f,-.56f,0),center+P(.16f,.56f,0),.048f,1,Brass);
            }
            else if (loft)
            {
                g.Prism(p+P(0,1.01f,0),.63f,.42f,.63f,Pine,10,1.21f);
                g.Prism(p+P(0,1.227f,0),.8f,.081f,.8f,Honey,10);
                for(int i=-1;i<=1;i++)
                {
                    var a=p+P(i*.156f,1.13f,.015f);
                    var dir=P(i*.128f,.58f+.18f*(i+1),i*-.13f);
                    g.Limb(a,a+dir,.205f,1,Ivory,9);
                    g.Limb(a+dir*.47f,a+dir*.55f,.226f,1,Rose,9);
                    g.Limb(a+dir,a+dir*1.01f,.133f,1,Oak,9);
                }
            }
            else
            {
                g.Prism(p+P(0,1.075f,0),.51f,.49f,.51f,Rose,11,1.36f);
                g.Prism(p+P(0,1.30f,0),.72f,.12f,.72f,Ivory,11);
                g.Prism(p+P(0,1.37f,0),.61f,.04f,.61f,Walnut,11);
                for (int i=0;i<11;i++)
                {
                    float a=i*2.4f, h=.52f+.13f*(i%4);
                    var axis=P(Mathf.Cos(a),0,Mathf.Sin(a));
                    var root=p+P(0,1.37f,0);
                    var end=root+axis*(1.06f-h*.7f)+P(0,h,0);
                    g.Leaf(root,end,Vector3.Cross(axis,Vector3.up)*.206f,P(0,.143f,0),i%2==0?Mint:Leaf,Pine);
                }
            }
        }

        private void BuildStudy(DungeonMesh g, bool loft, AtelierLifeState state)
        {
            Color frame=loft ? Ink : Walnut;
            g.Block(P(0,1.87f,3.39f),9.19f,3.8f,.25f,loft?C(0x504775):C(0xe9be80));
            for (int s=-1;s<=1;s+=2)
            {
                g.Block(P(s*4.48f,1.55f,1.32f),.26f,3.13f,4.32f,frame);
                for (int i=0;i<4;i++)
                    g.Block(P(s*4.32f,1.54f,3.23f-i*1.3f),.21f,3.16f,.18f,Oak);
                g.Block(P(s*4.42f,3.15f,1.3f),.39f,.17f,4.39f,Honey);
                g.Block(P(s*4.45f,.3f,-2.08f),.15f,.60f,2.70f,frame);
                g.Block(P(s*4.45f,.61f,-2.1f),.23f,.08f,2.72f,Honey);
                SideTable(g,s,loft);
                // One bank of books on each side of the arched window.
                var root = P(3.02f*s,0,2.77f);
                g.Block(root+P(0,1.56f,0),2.61f,3.12f,.59f,frame);
                for(int shelf=0;shelf<4;shelf++)
                {
                    float y=.245f+shelf*.67f;
                    g.Block(root+P(0,y,-.2f),2.71f,.084f,.76f,Honey);
                    for(int i=0;i<11;i++)
                    {
                        int index = (i*5+shelf*3+s+1)%Tints.Length;
                        float h=.29f+.047f*((i*11+shelf*7)%6);
                        var at=root+P(-1.12f+i*.22f,y+.043f+h/2,-.371f+i%3*.022f);
                        g.Block(at,.194f,h,.31f,Tints[index]);
                        g.Block(at+P(0,h*.28f,-.158f),.172f,.036f,.022f,Flame);
                    }
                }
                g.Block(root+P(0,3.15f,-.13f),2.79f,.16f,.95f,Oak);
                g.Block(root+P(0,3.227f,-.14f),2.70f,.065f,.81f,Honey);
                for (int rail=0;rail<2;rail++) g.Block(root+P(rail==0?1.275f:-1.275f,1.57f,-.45f),.125f,3.12f,.33f,Oak);
                Lantern(g,root+P(-s*.82f,3.25f,-.24f),.93f,Flame);
            }
            g.Block(P(0,3.8f,3.39f),9.38f,.22f,.43f,frame);
            if (loft)
            {
                g.Sheet(P(-4.6f,3.82f,3.41f),P(4.6f,3.82f,3.41f),P(0,5.48f,3.41f),C(0x4b426e));
                for(int s=-1;s<=1;s+=2)
                {
                    g.Limb(P(4.6f*s,3.7f,3.23f),P(0,5.58f,3.23f),.25f,1,Oak,4);
                    g.Limb(P(4.42f*s,2.1f,3.19f),P(2.58f*s,4.32f,3.19f),.16f,1,Oak,4);
                }
            }
            var window = P(0,loft ? 2.58f : 2.12f,3.08f);
            g.Form(window, P(3.12f,.14f,3.12f),frame,36,1,1,Quaternion.Euler(90,0,0));
            var pane = new DungeonMesh();
            pane.Form(Vector3.zero,P(2.90f,.12f,2.90f),loft ? C(0x23386f) : C(0x9fd9d3),36,1,1,Quaternion.Euler(90,0,0));
            var stars = new DungeonMesh();
            if (loft)
            {
                for (int i=0;i<28;i++)
                {
                    float a=i*2.4f, r=.3f+.97f*i/28;
                    pane.Gem(P(r*Mathf.Cos(a),r*Mathf.Sin(a),-.09f),.028f,.065f,.028f,Snow);
                }
                // The constellation fills one gold star per permanent notebook stamp.
                var constellationPoints = new[] { P(-1.02f,-.21f,0),P(-.64f,.42f,0),P(-.29f,-.06f,0),P(.08f,.42f,0),
                    P(.53f,.61f,0),P(.91f,.14f,0),P(.43f,-.19f,0) };
                for (int i=0;i<constellationPoints.Length;i++)
                {
                    var at=constellationPoints[i];
                    if (i>0) stars.Limb(constellationPoints[i-1],at,.018f,1,Ice);
                    bool unlocked = state?.progress != null && i < state.progress.Length && state.HasSeal(state.progress[i].id);
                    Star(stars,at,unlocked?.184f:.11f,unlocked?Brass:Snow);
                }
                constellation = extension.Piece("Seven seals",stars,window+P(0,0,-.24f),true);
            }
            else
            {
                pane.Oval(P(.5f,.69f,-.071f),P(.65f,.65f,.035f),Flame);
                for(int i=0;i<6;i++)
                    pane.Oval(P(-.79f+.28f*i,.49f+.073f*(i%3),-.12f),P(.53f,.17f+i%2*.1f,.08f),Ivory,8);
                g.Block(window+P(0,0,-.32f),.084f,2.91f,.09f,Oak);
                g.Block(window+P(0,0,-.32f),2.91f,.096f,.09f,Oak);
            }
            extension.Piece("Round skylight",pane,window+P(0,0,-.11f),true);
            Ring(g,window+P(0,0,-.19f),1.45f,.111f,Brass,36,true);
            if (loft)
            {
                Vector3 tilt = P(.62f,.61f,.47f).normalized, pivot = P(0,1.48f,1.24f);
                for(int i=0;i<3;i++)
                    g.Limb(P(Mathf.Cos(2.094f*i)*.69f,0,1.21f+Mathf.Sin(2.094f*i)*.63f),pivot,.11f,1.4f,Honey);
                g.Prism(pivot-Vector3.up*.14f,.48f,.25f,.48f,Brass);
                g.Limb(pivot-tilt*.92f,pivot+tilt*.93f,.29f,1.6f,Marine,12);
                foreach(float offset in new[] { -.85f,-.41f,.38f,.89f })
                    g.Limb(pivot+tilt*(offset-.07f),pivot+tilt*(offset+.07f),.43f+offset*.12f,1,Brass,12);
                g.Limb(pivot-tilt*1.17f,pivot-tilt*.88f,.22f,1,Ink,12);
                g.Limb(pivot+tilt*.93f,pivot+tilt*.98f,.41f,1,Ice,12);
            }
            else
            {
                var desk = P(0,0,1.36f);
                for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
                    g.Block(desk+P(x*1.02f,.4f,z*.46f),.17f,.8f,.17f,Walnut);
                g.Block(desk+P(0,.78f,0),2.58f,.19f,1.22f,Oak);
                g.Block(desk+P(0,.867f,0),2.63f,.065f,1.27f,Honey);
                g.Block(desk+P(0,.905f,0),1.52f,.018f,.98f,Pine);
                Lantern(g,desk+P(-.98f,.91f,.12f),.91f,Flame);
                Book(g,desk+P(0,.955f,-.08f),1.15f);
                for(int i=0;i<3;i++)
                    g.Block(desk+P(.93f,.98f+.124f*i,-.03f),.4f,.12f,.55f,Tints[i],5*i);
                var leaf = new DungeonMesh();
                leaf.Block(P(-.226f,0,0),.445f,.014f,.59f,Ivory);
                turnPage=extension.Piece("Turning page",leaf,desk+P(0,1.119f,-.07f));
            }
        }

        private static void BuildGarden(DungeonMesh g)
        {
            for(int i=0;i<15;i++)
            {
                float x=-4.2f+i*.6f;
                g.Block(P(x,.53f,3.21f),.24f,1.06f,.18f,Honey);
                g.Prism(P(x,1.105f,3.21f),.31f,.17f,.24f,Ivory,4,.25f);
                g.Gem(P(x,.46f,2.82f),.94f,.83f,.73f,i%2==0?Pine:Leaf);
                Bloom(g,P(x,.82f+(i%2)*.06f,2.63f),.21f,Tints[i%Tints.Length]);
            }
            for (int j=0;j<2;j++) g.Block(P(0,.38f+j*.42f,3.25f),8.9f,.1f,.15f,Oak);
            for(int i=0;i<5;i++)
            {
                float a=i*.27f;
                g.Prism(P(-.29f+.26f*Mathf.Sin(a*5),.009f,-2.08f+i*.53f),1.11f,.028f,.49f,
                    Color.Lerp(Ivory,Honey,.2f*(i%3)),8);
            }
            for(int s=-1;s<=1;s+=2)
            {
                var p = P(3.46f*s,0,2.07f);
                g.Limb(p,p+P(-s*.1f,2.12f,0),.58f,.63f,Walnut,7);
                for(int i=0;i<5;i++)
                {
                    float a=i*2.40f;
                    var crown=p+P(.76f*Mathf.Cos(a),2.1f+.15f*i,.64f*Mathf.Sin(a));
                    g.Limb(p+P(0,.75f,0),crown,.25f,.67f,Oak);
                    Color bloom=s<0?Color.Lerp(C(0xf08c86),C(0xffcad1),.22f*i):Color.Lerp(Pine,Leaf,.2f*i);
                    g.Oval(crown,P(1.92f,1.61f,1.79f),bloom,8);
                    g.Gem(crown+P(.24f,-.32f,-.73f),.24f,.27f,.23f,s<0?Ivory:Rose);
                }
                g.Block(P(4.44f*s,.54f,0),.18f,.1f,6.41f,Oak);
                for(int i=0;i<6;i++)
                {
                    var post=P(4.4f*s,.39f,-3.04f+i*1.19f);
                    g.Block(post,.22f,.78f,.22f,Honey);
                    g.Prism(post+Vector3.up*.42f,.33f,.18f,.33f,Ivory,4,.4f);
                }
                for(int i=0;i<13;i++)
                {
                    var p0=P(s*(3.71f+.21f*Mathf.Sin(i*.91f)),0,-2.77f+i*.42f);
                    var tip=p0+P(.09f,.36f+.08f*(i%3),0);
                    g.Limb(p0,tip,.053f,.82f,Pine);
                    g.Gem(p0+P(.08f,.17f,.08f),.32f,.28f,.19f,Leaf);
                    Bloom(g,tip,.17f,i%3==0?Rose:i%2==0?Ivory:Brass);
                }
            }
            // Raised soil bed. The changing plants have their own disposable mesh.
            g.Block(P(0,.157f,1.31f),2.76f,.32f,1.38f,Walnut);
            for(int side=-1;side<=1;side+=2)
            {
                g.Block(P(side*1.34f,.208f,1.31f),.12f,.416f,1.5f,Oak);
                g.Block(P(0,.21f,1.31f+side*.71f),2.84f,.42f,.12f,Honey);
                for(int i=-1;i<=1;i+=2)
                {
                    g.Block(P(side*1.35f,.235f,1.31f+i*.68f),.17f,.47f,.19f,Oak);
                    g.Prism(P(side*1.35f,.495f,1.31f+i*.68f),.145f,.063f,.145f,Brass);
                }
            }
            for(int i=-1;i<=1;i++)
                g.Gem(P(i*.865f,.346f,1.31f),.867f,.22f,1.21f,C(0x865133));
            var can=P(3.24f,0,-.1f);
            g.Prism(can+P(0,.38f,0),.86f,.76f,.68f,Marine,12,.88f);
            g.Prism(can+P(0,.75f,0),.8f,.13f,.71f,Ice,12);
            g.Limb(can+P(-.23f,.2f,0),can+P(-.8f,.85f,0),.21f,.6f,Marine);
            g.Limb(can+P(-.8f,.85f,0),can+P(-.87f,.93f,0),.19f,1.8f,Honey);
            Ring(g,can+P(.34f,.63f,0),.38f,.10f,Marine,12,true);
        }

        internal void ApplyGarden(LifeGarden bed)
        {
            if (Annex != "garden" || bed == null || (bed.stage == cropStage && bed.crop == cropKind)) return;
            gardenPlants?.Dispose();
            gardenPlants = null;
            cropCluster = null;
            cropStage = bed.stage;
            cropKind = bed.crop;
            if (bed.stage == "empty" || bed.stage == "rest") return;
            gardenPlants = new LifeModels(extension.Root,"Kitchen garden");
            var g=new DungeonMesh();
            bool grown = bed.stage == "ripe";
            for(int i=-1;i<=1;i++)
            {
                var p=P(i*.86f,0,0);
                if (bed.stage == "seed") { g.Gem(p,.22f,.163f,.15f,Flame); continue; }
                float h=grown ? (bed.crop=="sunflower"?1.13f:.55f) : .26f;
                g.Limb(p,p+P(0,h,0),.07f,.88f,Pine);
                for(int s=-1;s<=1;s+=2)
                    g.Leaf(p+P(0,h*.43f,0),p+P(.30f*s,h*.88f,.06f),P(0,.02f,.155f),P(0,.068f,0),Leaf,Pine);
                if (!grown) continue;
                if (bed.crop=="sunflower")
                {
                    var head=p+P(0,h,0);
                    for(int j=0;j<10;j++)
                    {
                        float a=j*Mathf.PI*.2f;
                        g.Gem(head+P(Mathf.Cos(a),Mathf.Sin(a),0)*.269f,.218f,.22f,.21f,j%2==0?Brass:Flame);
                    }
                    g.Oval(head+P(0,0,-.041f),P(.373f,.369f,.237f),C(0x7e3d26),10);
                    for (int j=0;j<7;j++) g.Gem(head+P(.10f*Mathf.Cos(j*.9f),.10f*Mathf.Sin(j*.9f),-.143f),.047f,.047f,.042f,Honey);
                }
                else if (bed.crop=="carrot")
                    g.Prism(p+P(0,.16f,0),.23f,.41f,.245f,C(0xff712d),9,1.62f);
                else for(int j=0;j<3;j++)
                    g.Oval(p+P((j-1)*.18f,.285f+(j%2)*.21f,-.12f),P(.242f,.29f,.25f),j==1?Rose:C(0xc43258),8,-.2f);
            }
            cropCluster=gardenPlants.Piece("Crop · "+bed.stage,g,P(0,.452f,1.31f));
        }
    }
}
