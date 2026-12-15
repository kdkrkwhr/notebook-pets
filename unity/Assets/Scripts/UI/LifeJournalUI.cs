using System;
using System.Collections.Generic;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;
using static NoteBuddy.UnityGame.GameLanguage;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly string[] Neighbors = {"oliver","luna","tori","bram"};
        private static readonly string[] Rooms = {"library","attic","garden"};
        private static readonly string[] Seeds = {"carrot","berry","sunflower"};
        private Vector2 lifeScroll;
        private float lifeTurn;
        private static string PlaceName(string id) => id switch {
            "library" => Text("2층 서재","Upstairs library"), "attic" => Text("다락 천문대","Attic observatory"),
            "garden" => Text("작은 정원","Kitchen garden"), _ => Text("마이홈","Home")
        };

        private static string SeedName(string id) => id switch {
            "carrot" => Text("당근","Carrot"), "berry" => Text("딸기","Strawberry"), _ => Text("해바라기","Sunflower")
        };

        private static string Pastime(string id) => id switch {
            "night" => Text("별똥별에 소원 빌기","Wish on shooting stars"),
            "hellgate" => Text("불씨로 등불 밝히기","Light an ember lantern"),
            "icekingdom" => Text("눈사람 만들기","Build a snowman"),
            "dreamforest" => Text("나비와 꽃길 걷기","Follow the butterflies"),
            "sunkenpalace" => Text("조개 속 진주 찾기","Discover hidden pearls"),
            "clockworkcity" => Text("시계에 톱니 맞추기","Mend the clock"),
            _ => Text("종이배 접기","Fold a paper boat")
        };

        private string DeskLabel() => world.Annex switch {
            "attic" => Text("별 관측","Stargaze"), "library" => Text("책 읽기","Read a book"),
            _ => Book?.garden?.stage switch {
                "seed" => Text("물 주기","Water"), "sprout" => Text($"성장 중  {RemainingGrowth}초",$"Growing  {RemainingGrowth}s"),
                "ripe" => Text("수확하기","Harvest"), "rest" => Text("내일 다시","Resting today"), _ => Text("씨앗 심기","Sow seeds")
            }
        };

        private void DrawLifeDock()
        {
            bool right = housingButton.width>0;
            lifeButton = new Rect(right ? housingButton.xMax+5 : homeInfo.x,
                Mathf.Max(homeInfo.yMax,homeSaveError.yMax)+5,114,29);
            if (HudButton("life.open",lifeButton,HudIcon.Heart,Text("일상  [L]","Daily  [L]"),Text("생활 수첩","Daily journal"),
                LifeFree && world.CanTravel)) OpenLife();
            if (NewVersionAvailable)
            {
                Dot(homeSettings.xMax-4,homeSettings.y+4,6,Hud.Gold);
                HoverHint(homeSettings,Text("새 버전이 있어요","Update available"));
            }
            if (Book!=null && Book.visited && Book.taskDone && !Book.claimed)
                Dot(lifeButton.xMax-3,lifeButton.y+3,5,Hud.Gold);
            lifeHint=Rect.zero;
            if (!world.OnTrail && !world.Visiting) return;
            bool hunt=world.OnTrail;
            float width=Mathf.Min(410,vw-24);
            float top=homeHint.y-56;
            if (pendingInteraction?.op=="chat" || !string.IsNullOrEmpty(interactionError)) top-=42;
            lifeHint=new Rect((vw-width)*.5f,top,width,43);
            HudPanel(lifeHint);
            float buttonWidth=hunt?98:158;
            var rightBox = new Rect(lifeHint.xMax-buttonWidth-6,top+5,buttonWidth,32);
            var title = new Rect(lifeHint.x+16,top+1,width-buttonWidth-29,40);
            if (hunt)
            {
                ink.HudText(title,Pastime(NotebookTheme.Current.Id)+$"   {world.TrailStep}/3",13,Hud.Text);
                if (Action("life.stop",rightBox,Text("마치기","Finish"),LifeFree)) world.EndTrail();
            }
            else
            {
                ink.HudText(title,PlaceName(world.Annex),14,Hud.Text);
                if (Action("life.station",rightBox,"[F]  "+DeskLabel(),LifeFree && world.CanTravel,true)) world.ApproachStation();
            }
        }

        private readonly Dictionary<string,Texture2D> stampInk = new Dictionary<string,Texture2D>();

        private void PlacedSeal(Rect square,string id,bool stamped)
        {
            if (Event.current.type!=EventType.Repaint) return;
            if (!stampInk.TryGetValue(id,out var stamp)) stampInk[id]=stamp=StampTexture(id);
            float diameter=Mathf.Min(square.width,square.height)*.90f;
            Dot(square.center.x,square.center.y,diameter*.5f,stamped ? Mint : Paper);
            Color old=GUI.color;
            GUI.color=stamped ? Green : Color.Lerp(Dim,Line,.4f);
            GUI.DrawTexture(new Rect(square.center.x-diameter/2,square.center.y-diameter/2,diameter,diameter),stamp);
            GUI.color=old;
        }

        // Rasterize the seal once in its own coordinates. Rotating GUI.matrix in a nested
        // scroll view would rotate the parent's offset too, scattering the individual strokes.
        private static Texture2D StampTexture(string id)
        {
            const int size=144;
            const float r=71;
            var mask=new Color32[size*size];
            const bool c=true, bg=false;
            void Path(float x0,float y0,float x1,float y1,float radius,bool color)
            {
                float a=(x0+1)*r,b=(y0+1)*r,dx=(x1-x0)*r,dy=(y1-y0)*r;
                float w=radius*r;
                int left=Mathf.Max(0,Mathf.FloorToInt(a+Mathf.Min(0,dx)-w-1));
                int right=Mathf.Min(size-1,Mathf.CeilToInt(a+Mathf.Max(0,dx)+w+1));
                int top=Mathf.Max(0,Mathf.FloorToInt(b+Mathf.Min(0,dy)-w-1));
                int bottom=Mathf.Min(size-1,Mathf.CeilToInt(b+Mathf.Max(0,dy)+w+1));
                for(int y=top;y<=bottom;y++) for(int x=left;x<=right;x++)
                {
                    float u=x-a,v=y-b;
                    float t=Mathf.Clamp01((u*dx+v*dy)/Mathf.Max(.001f,dx*dx+dy*dy));
                    u-=dx*t;
                    v-=dy*t;
                    float edge=Mathf.Clamp01(w+.5f-Mathf.Sqrt(u*u+v*v));
                    int index=(size-1-y)*size+x;
                    byte alpha=(byte)Mathf.RoundToInt(Mathf.Lerp(mask[index].a,color?255:0,edge));
                    mask[index]=new Color32(255,255,255,alpha);
                }
            }
            void D(float x,float y,float radius,bool color) => Path(x,y,x,y,radius,color);
            void S(float x1,float y1,float x2,float y2) => Path(x1,y1,x2,y2,.047f,c);
            D(0,0,.99f,c);
            D(0,0,.93f,bg);
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6;
                D(.82f*Mathf.Cos(a),.82f*Mathf.Sin(a),.033f,c);
            }
            switch(id)
            {
                case "carrot":
                    for(int i=0;i<8;i++) D(.16f-i*.073f,-.14f+i*.088f,.237f-.027f*i,c);
                    S(.28f,-.23f,.48f,-.5f); S(.26f,-.22f,.2f,-.58f); S(.22f,-.18f,.59f,-.24f);
                    D(.1f,-.15f,.043f,bg); D(-.07f,.14f,.037f,bg);
                    break;
                case "berry":
                    D(-.16f,-.04f,.317f,c); D(.16f,-.04f,.317f,c); D(0,.162f,.328f,c); D(0,.365f,.189f,c);
                    for(int i=-1;i<=1;i++) S(0,-.22f,i*.27f,-.55f+.08f*Mathf.Abs(i));
                    for(int i=0;i<5;i++) D((i-2)*.131f,i%2==0?-.06f:.17f,.052f,bg);
                    break;
                case "sunflower":
                    for(int i=0;i<9;i++) D(.424f*Mathf.Cos(i*.6981f),.424f*Mathf.Sin(i*.6981f),.166f,c);
                    D(0,0,.27f,c); D(0,0,.16f,bg);
                    break;
                case "library":
                    S(-.53f,-.42f,0,-.28f); S(.53f,-.42f,0,-.28f); S(0,-.28f,0,.46f);
                    for(int side=-1;side<=1;side+=2)
                    {
                        S(.53f*side,-.42f,.53f*side,.29f);
                        S(.53f*side,.29f,0,.46f);
                        S(.35f*side,-.13f,.15f*side,-.056f);
                    }
                    break;
                case "night":
                    for(int i=0;i<5;i++)
                    {
                        float a=i*Mathf.PI*.4f, b=a+Mathf.PI*.8f;
                        S(.61f*Mathf.Sin(a),-.61f*Mathf.Cos(a),.61f*Mathf.Sin(b),-.61f*Mathf.Cos(b));
                    }
                    break;
                case "hellgate":
                    S(-.45f,-.29f,.45f,-.29f); S(-.35f,.44f,.35f,.44f); S(-.36f,-.28f,-.28f,.44f);
                    S(.36f,-.28f,.28f,.44f); S(-.33f,-.29f,0,-.56f); S(0,-.56f,.33f,-.29f); D(0,.11f,.14f,c); break;
                case "icekingdom":
                    D(0,.21f,.36f,c); D(0,-.3f,.275f,c); D(.1f,-.32f,.049f,bg); D(-.1f,-.32f,.049f,bg);
                    S(-.41f,-.51f,.41f,-.51f); D(0,.21f,.063f,bg); break;
                case "dreamforest":
                    for(int s=-1;s<=1;s+=2) {D(.3f*s,-.21f,.273f,c); D(.22f*s,.22f,.205f,c); S(0,-.2f,.15f*s,-.56f);}
                    S(0,-.25f,0,.48f); break;
                case "sunkenpalace":
                    for(int i=0;i<5;i++) S(0,.46f,(i-2)*.25f,-.49f+.116f*Mathf.Abs(i-2));
                    D(0,.1f,.253f,bg); D(0,.1f,.165f,c); break;
                case "clockworkcity":
                    D(0,0,.43f,c); D(0,0,.34f,bg); S(0,-.23f,0,0); S(0,0,.18f,.07f);
                    for(int i=0;i<8;i++) D(.48f*Mathf.Cos(i*.7854f),.48f*Mathf.Sin(i*.7854f),.117f,c);
                    break;
                default:
                    S(-.57f,.12f,.57f,.12f); S(-.57f,.12f,-.3f,.43f); S(-.3f,.43f,.3f,.43f); S(.3f,.43f,.57f,.12f);
                    S(-.21f,.12f,.01f,-.57f); S(.01f,-.57f,.3f,.12f); break;
            }
            var image = new Texture2D(size,size,TextureFormat.RGBA32,true) {
                name="Journal stamp · "+id,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            image.SetPixels32(mask);
            image.Apply(true,true);
            return image;
        }

        private void DrawLifeJournal()
        {
            Fill(new Rect(0,0,vw,vh),new Color(.045f,.078f,.094f,.61f));
            float w=Mathf.Min(750,vw-30), h=Mathf.Min(604,vh-26);
            var card=new Rect((vw-w)*.5f,(vh-h)*.5f,w,h);
            float x=card.x+28,y=card.y+15,inner=w-52;
            Frame(new Rect(card.x-3,card.y+5,w+6,h+2),DarkLine,Green,14,2);
            Frame(card,DarkLine,Paper,13,1.5f);
            Fill(new Rect(card.x+11,card.y+11,1,h-22),Line);
            for(int i=0;i<6;i++)
            {
                float row=card.y+43+i*(h-86)/5;
                Dot(card.x+11,row,4,DarkLine);
                Stroke(card.x-7,row-.4f,card.x+11,row-.4f,Amber,3);
            }
            ink.Text(new Rect(x,y,inner-94,42),Text("생활 수첩","Daily journal"),25,Forest,true,true);
            if (!narrow) ink.Text(new Rect(x+220,y,inner-320,42),Book?.day ?? "",14,Dim,true,anchor:TextAnchor.MiddleRight);
            if (Action("life.close",new Rect(x+inner-80,y+4,80,33),Text("닫기","Close"),!lifeBusy))
            {
                CloseAdventure();
                return;
            }
            float tab=(inner-15)/4;
            for(int i=0;i<4;i++)
            {
                string label=i switch {
                    0=>Text("오늘","Today"),1=>Text("공간","Places"),2=>Text("일기","Diary"),_=>Text("마을","Village")
                };
                if (Action("life.tab."+i,new Rect(x+i*(tab+5),y+52,tab,36),label,!lifeBusy,journalSection==i))
                {
                    lifeScroll=Vector2.zero;
                    lifeTurn=Time.unscaledTime;
                    SelectLifePage(i);
                }
            }
            var window=new Rect(x,y+101,inner,h-166);
            float height=Mathf.Max(415,window.height);
            float bodyWidth=inner-(height>window.height?18:0);
            float turn=1-Mathf.Clamp01((Time.unscaledTime-lifeTurn)/.23f);
            lifeScroll=GUI.BeginScrollView(window,lifeScroll,new Rect(0,0,bodyWidth,height));
            registrationOffset=window.position-lifeScroll;
            var body=new Rect(1,turn*turn*7,bodyWidth-2,height-2);
            if(Book==null) ink.Text(body,Text("수첩을 펼치고 있어요…","Opening your journal…"),16,Dim,anchor:TextAnchor.MiddleCenter);
            else switch(journalSection)
            {
                case 0: TodayCard(body); break;
                case 1: PlacesCard(body); break;
                case 2: DiaryCard(body); break;
                case 3: FestivalCard(body); break;
                case 4: PlantCard(body); break;
            }
            GUI.EndScrollView();
            registrationOffset=Vector2.zero;
            string hint = lifeRefreshing || lifeBusy ? Text("공책을 확인하고 있어요…","Checking your notebook…") : !string.IsNullOrEmpty(lifeMessage) ? lifeMessage :
                journalSection==2 ? Text("사진 모드 H에서 F9를 누르면 오늘 사진을 바꿔요.","Press F9 in photo mode (H) to replace today’s picture.") :
                journalSection==3 ? Text("한국 표준시 기준 · 매일 자정에 축제 교대","Times in KST · New festival at midnight") :
                Text("L  생활 수첩    ·    Esc  닫기","L  Daily journal    ·    Esc  Close");
            ink.Text(new Rect(x,card.yMax-44,inner,34),hint,13,Dim,true,wrap:true,anchor:TextAnchor.MiddleCenter);
        }

        private void TodayCard(Rect box)
        {
            var theme=NotebookTheme.Current;
            float x=box.x,y=box.y,w=box.width;
            bool small=w<550;
            int steps=Book.Steps(theme.Id);
            Frame(new Rect(x,y,w,147),Line,Snow,9);
            if (!small) PlacedSeal(new Rect(x+17,y+11,78,78),theme.Id,true);
            float titleX=x+(small?16:109);
            ink.Text(new Rect(titleX,y+8,w-(titleX-x)-66,26),theme.Name,14,Dim,true);
            ink.Text(new Rect(titleX,y+34,w-(titleX-x)-66,40),Pastime(theme.Id),small?18:23,Forest,true,true,wrap:true);
            ink.Text(new Rect(x+w-64,y+17,50,48),steps+"/3",19,Green,true,anchor:TextAnchor.MiddleCenter);
            var start=new Rect(x+w-(small?136:174),y+93,small?121:158,39);
            var explanation = world.Visiting ? Text("마이홈에 돌아가서 시작해요.","Return home to play.") :
                world.InVillage ? Text("마당에서 시작해요.","Start from the yard.") :
                Book.paid ? Text("도장은 계속 모을 수 있어요.","Keep collecting stamps.") :
                Text("빛나는 물건 세 개를 눌러요. 하루 한 번 5코인","Tap three glowing finds. Earn 5 coins once a day.");
            ink.Text(new Rect(x+17,y+80,start.x-x-30,59),explanation,14,Ink,wrap:true);
            string verb = world.OnTrail ? Text("놀이로 돌아가기","Resume") : steps==3 ? Text("다시 놀기","Play again") :
                steps>0 ? Text("이어 놀기","Continue") : Text("놀이 시작","Start playing");
            if (Action("life.play",start,verb,LifeFree && !lifeRefreshing && !world.Visiting && !world.InVillage,primary:true))
            {
                CloseAdventure();
                if (!world.OnTrail && !world.BeginTrail(Book)) LifeFeedback(Text("주변이 넓은 곳에서 시작해 줘.", "Try a more open spot."));
            }
            float row=y+157;
            ink.Text(new Rect(x+3,row,w,31),Text("나의 도장","My stamps")+$"   {Book.seals?.Length ?? 0} / 7",17,Forest,true);
            float slot=w/7;
            for (int i=0;i<Book.progress.Length && i<7;i++)
            {
                var p=Book.progress[i];
                float px=x+i*slot;
                var stamp=new Rect(px+2,row+39,slot-4,Mathf.Min(slot-4,74f));
                PlacedSeal(stamp,p.id,Book.HasSeal(p.id));
                if (stamp.Contains(Event.current.mousePosition))
                    ink.Text(new Rect(x+w*.37f,row,w*.62f,31),Pastime(p.id),14,Green,true,anchor:TextAnchor.MiddleRight);
                if (p.id==theme.Id) Fill(new Rect(px+slot*.31f,stamp.yMax+5,slot*.38f,3),Amber,1.5f);
            }
            float toggleY=box.yMax-87;
            ink.Text(new Rect(x+2,toggleY-33,w-4,29),Text("설정에서 공책 테마를 바꾸면 새 놀이가 열려요.","Change themes in Settings to discover a different pastime."),13,Dim,wrap:true);
            float half=(w-8)*.5f;
            string Toggle(string title,bool on) => title+(on?Text("  ·  켬","  ·  On"):Text("  ·  끔","  ·  Off"));
            if (Action("life.motion",new Rect(x,toggleY+9,half,37),Toggle(Text("자율 생활","Idle routines"),world.SelfDirected),true,world.SelfDirected))
            {
                world.SelfDirected=!world.SelfDirected;
                if (!world.SelfDirected) world.StopRoutine();
                PlayerPrefs.SetInt(lifePreference+".motion",world.SelfDirected?1:0);
                PlayerPrefs.Save();
            }
            if (Action("life.autoPhoto",new Rect(x+half+8,toggleY+9,half,37),Toggle(Text("일기 자동 사진","Daily snapshot"),dailyPhoto),true,dailyPhoto))
            {
                dailyPhoto=!dailyPhoto;
                PlayerPrefs.SetInt(lifePreference+".picture",dailyPhoto?1:0);
                PlayerPrefs.Save();
            }
            ink.Text(new Rect(x,toggleY+48,w,39),Text("자동 사진은 하루 한 번, 게임 장면만 공책에 저장해요.",
                "One game-only snapshot per day, saved in this notebook."),13,Dim,wrap:true);
        }

        private string CropStatus()
        {
            var garden=Book.garden;
            if (garden==null) return "";
            return garden.stage switch {
                "seed" => SeedName(garden.crop)+Text("에 물을 주세요."," · Ready for water"),
                "sprout" => SeedName(garden.crop)+Text($" · {RemainingGrowth}초 뒤 수확",$" · Harvest in {RemainingGrowth}s"),
                "ripe" => SeedName(garden.crop)+Text(" 수확하기 · 3코인"," · Ready to harvest for 3 coins"),
                "rest" => Text("오늘 수확 완료 · 내일 다시 심어요.","Harvested. Plant again tomorrow."),
                _ => Text("씨앗을 심고 물을 줘요. 45초 후 수확해요.","Sow, water and harvest after 45 seconds.")
            };
        }

        private void PlacesCard(Rect box)
        {
            float h=(box.height-76)/3, w=box.width, x=box.x;
            bool small=w<540;
            for (int i=0;i<Rooms.Length;i++)
            {
                string id=Rooms[i];
                float y=box.y+i*(h+8);
                bool here=world.Annex==id;
                Frame(new Rect(x,y,w,h),here?Green:Line,here?Mint:Snow,8);
                if (!small) PlacedSeal(new Rect(x+13,y+(h-70)*.5f,70,70),i==0?"library":i==1?"night":"sunflower",true);
                float left=x+(small?15:100);
                float width=x+w-left-(small?120:155);
                ink.Text(new Rect(left,y+10,width,31),PlaceName(id),small?17:20,Forest,true);
                ink.Text(new Rect(left,y+40,width,h-46),i==0 ?
                    Text("창가에 앉아 책을 읽고 오늘의 한 줄을 남겨요.","Read by the window and leave a line in your diary.") :
                    i==1 ? Text("망원경으로 모은 도장의 별자리를 봐요.","See your stamp collection come to life among the stars.") :
                    CropStatus(),14,Ink,wrap:true);
                float size=small?96:126;
                if (Action("life.go."+id,new Rect(x+w-size-13,y+(h-37)*.5f,size,37),here?Text("이곳에 있음","Here"):Text("방문하기","Visit"),
                    LifeFree && !lifeRefreshing && !here,here,primary:!here))
                {
                    CloseAdventure();
                    world.TravelTo(id,Book);
                    return;
                }
            }
            float end=box.yMax-41;
            ink.Text(new Rect(x+2,end,w-148,41),Text("방문 중의 이동은 마이홈 위치를 바꾸지 않아요.",
                "Your home position is kept while you visit."),13,Dim,wrap:true);
            if (world.Visiting && Action("life.return",new Rect(x+w-138,end,138,37),Text("마이홈 복귀","Return home"),LifeFree))
            {
                CloseAdventure();
                world.ReturnFromAnnex();
            }
        }

        private void PlantCard(Rect box)
        {
            ink.Text(new Rect(box.x,box.y,box.width,47),Text("오늘은 무엇을 심을까요?","What shall we grow?"),21,Forest,true);
            ink.Text(new Rect(box.x,box.y+49,box.width,53),Text("물은 한 번만 주세요. 45초 뒤에 수확하면 3코인을 받아요.",
                "Water once, then harvest in 45 seconds to earn 3 coins."),14,Ink,wrap:true);
            float width=(box.width-16)/3;
            for(int i=0;i<3;i++)
            {
                float x=box.x+(width+8)*i;
                string id=Seeds[i];
                var square=new Rect(x,box.y+119,width,190);
                Frame(square,Line,Snow,8);
                PlacedSeal(new Rect(square.center.x-45,square.y+17,90,90),id,true);
                if (Action("life.sow."+id,new Rect(x+9,square.yMax-57,width-18,39),SeedName(id),LifeFree &&
                    !lifeRefreshing && Book.garden?.stage=="empty" && world.Annex=="garden" && world.AtDesk,primary:true))
                    _ = SubmitLife("sow",crop:id);
            }
            ink.Text(new Rect(box.x,box.yMax-72,box.width,58),Text("수확은 하루에 한 번이에요. 내일 다른 씨앗을 골라도 좋아요.",
                "Harvest once a day. Try another seed tomorrow."),14,Dim,wrap:true);
        }

        private void DiaryCard(Rect box)
        {
            float x=box.x,y=box.y,w=box.width;
            if (Book.pages==null || Book.pages.Length==0)
            {
                PlacedSeal(new Rect(box.center.x-44,y+54,88,88),"notebook",true);
                ink.Text(new Rect(x+24,y+156,w-48,91),
                    Text("아직 비어 있는 첫 장이에요.\n버디를 쓰다듬거나 함께 책을 읽어 보세요.",
                         "The first page is waiting.\nPet your buddy or read together to start your diary."),
                    17,Forest,true,anchor:TextAnchor.MiddleCenter,wrap:true);
                return;
            }
            float strip=w<550 ? 112 : 162;
            var list=new Rect(x,y,strip,box.height);
            float listWidth=strip-(Book.pages.Length*44>box.height?19:0);
            var before=registrationOffset;
            diaryScroll=GUI.BeginScrollView(list,diaryScroll,new Rect(0,0,listWidth,Book.pages.Length*44));
            registrationOffset+=list.position-diaryScroll;
            for (int i=0;i<Book.pages.Length;i++)
            {
                var page=Book.pages[i];
                if(Action("life.entry."+i,new Rect(0,i*44,listWidth,37),page.day,true,page.day==diaryDay)) ShowEntry(page.day);
            }
            GUI.EndScrollView();
            registrationOffset=before;
            var currentPage=Array.Find(Book.pages,p=>p.day==diaryDay) ?? Book.pages[0];
            float l=x+strip+17, area=w-strip-17;
            float pictureWidth=Mathf.Min(343,area-18);
            var picture=new Rect(l+(area-pictureWidth)*.5f,y+13,pictureWidth,pictureWidth*9/16);
            Frame(new Rect(picture.x-6,picture.y-5,picture.width+12,picture.height+12),Line,Snow,4);
            if (diaryPicture) GUI.DrawTexture(picture,diaryPicture,ScaleMode.ScaleToFit);
            else
            {
                Fill(picture,Mint,5);
                PlacedSeal(new Rect(picture.center.x-33,picture.center.y-53,66,66),"notebook",true);
                ink.Text(new Rect(picture.x,picture.center.y+13,picture.width,36),currentPage.hasPhoto?
                    Text("사진을 불러올 수 없어요.","Photo unavailable."):Text("글로 남긴 하루","A day in words"),14,Dim,true,anchor:TextAnchor.MiddleCenter);
            }
            Fill(new Rect(picture.center.x-31,picture.y-10,62,14),Color.Lerp(Amber,Paper,.45f),2);
            var heading=new Rect(l,picture.yMax+15,area,33);
            ink.Text(heading,currentPage.day,17,Forest,true);
            ink.Text(heading,Text($"추억 {currentPage.count}개",currentPage.count==1?"1 memory":$"{currentPage.count} memories"),13,Dim,anchor:TextAnchor.MiddleRight);
            var textBox=new Rect(l,heading.yMax+4,area,box.yMax-heading.yMax-5);
            float inner=area-18;
            float fullHeight=ink.Style(16,wrap:true).CalcHeight(new GUIContent(currentPage.line),inner)+12;
            journalText=GUI.BeginScrollView(textBox,journalText,new Rect(0,0,inner,fullHeight));
            ink.Text(new Rect(0,0,inner,fullHeight),currentPage.line,16,Ink,wrap:true,anchor:TextAnchor.UpperLeft);
            GUI.EndScrollView();
        }

        private static string FestivalName(string host) => host switch {
            "oliver" => Text("책갈피 축제","Bookmark festival"),
            "luna" => Text("일곱 빛깔 축제","Seven colors festival"),
            "tori" => Text("정원 축제","Garden festival"),
            _ => Text("별빛 축제","Starlight festival")
        };

        private void FestivalCard(Rect box)
        {
            float x=box.x,y=box.y,w=box.width;
            bool small=w<510;
            string host=VillageHours.Name(Book.host);
            string errand=Book.task switch {
                "read"=>Text("2층 서재에서 책 읽기","Read in the upstairs library"),
                "pastime"=>Text("테마 놀이 하나 완성하기","Finish a theme pastime"),
                "garden"=>Text("심기, 물 주기 또는 수확","Sow, water or harvest"),
                _=>Text("다락에서 별 관측하기","Stargaze in the attic")
            };
            Frame(new Rect(x,y,w,172),Line,Snow,8);
            ink.Text(new Rect(x+16,y+8,w-32,36),host+"  ·  "+FestivalName(Book.host),small?18:21,Forest,true);
            void Job(float top,bool done,string line)
            {
                Dot(x+24,top+13,7,done?Green:Line);
                Dot(x+24,top+13,done?2.3f:5,Paper);
                ink.Text(new Rect(x+40,top,w-54,26),line,14,done?Forest:Ink,done);
            }
            Job(y+51,Book.visited,Text($"마을에서 {host} 만나기",$"Visit {host} in the village"));
            Job(y+80,Book.taskDone,errand);
            ink.Text(new Rect(x+18,y+119,w-196,40),Text("8코인  ·  호감도 +2","8 coins  ·  +2 friendship"),14,Forest,true,wrap:true);
            if (Action("life.claim",new Rect(x+w-165,y+119,148,37),
                Book.claimed?Text("수령 완료","Claimed"):Text("보상 받기","Claim reward"),
                LifeFree && !lifeRefreshing && !Book.claimed && Book.visited && Book.taskDone,Book.claimed,true)) _ = SubmitLife("festival");
            float row=y+184;
            ink.Text(new Rect(x+2,row,w,31),Text("주민들의 하루","Around town"),17,Forest,true);
            for(int i=0;i<Neighbors.Length;i++)
            {
                string id=Neighbors[i];
                float top=row+37+i*43;
                float left=small?69:112;
                if (id==Book.host) Fill(new Rect(x,top,w,40),Mint,5);
                ink.Text(new Rect(x+10,top,left,40),VillageHours.Name(id),14,Forest,true);
                ink.Text(new Rect(x+left+7,top,134,40),id=="luna"?"10:00 – 21:00":id=="tori"?"07:00 – 19:00":
                    Text("항상 만남","All day"),13,Dim);
                ink.Text(new Rect(x+left+122,top,w-left-132,40),VillageHours.Now(id,Book.minute/60),14,Ink,true,
                    anchor:TextAnchor.MiddleRight,wrap:true);
            }
        }
    }
}
