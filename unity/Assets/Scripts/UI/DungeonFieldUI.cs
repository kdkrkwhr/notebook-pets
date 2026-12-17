using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;
using static NoteBuddy.UnityGame.GameLanguage;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private bool fieldHome, fieldNext, fieldQuit, fieldMouse, fieldEsc;
        private int fieldHeld, fieldPressed, fieldPointer=-1;
        private string fieldHint;
        private float fieldHintUntil;
        private bool FieldBlocked => AdventureBusy || !InteractionFree || IsBusy || failure!=null ||
                                     recoveryNotice!=null || settingsOpen || resetOpen || lifeBusy;

        private void OpenDungeonField(ExpeditionState ex)
        {
            autoDungeon=false;
            fieldNext=fieldHome=fieldMouse=fieldQuit=fieldEsc=false;
            fieldHeld=fieldPressed=0;
            fieldHint="";
            fieldPointer=-1;
            dungeonView=ex.field==null ? "route" : "field";
            if (ex.field != null && ex.field.tick>0) explorer.PauseField(true);
            Application.wantsToQuit+=SaveOnFieldQuit;
        }

        private void CloseDungeonField()
        {
            Application.wantsToQuit-=SaveOnFieldQuit;
            fieldHome=fieldNext=fieldQuit=false;
            ClearFieldInput();
        }

        private bool SaveOnFieldQuit()
        {
            if (!explorer || !explorer.Direct || fieldQuit || dungeonView!="field" ||
                explorer.Tape.Length==0 || retryAdventure!=null) return true;
            fieldQuit=true;
            if (!AdventureBusy) SaveField(true);
            return false;
        }

        private void ClearFieldInput()
        {
            fieldHeld=fieldPressed=0;
            fieldPointer=-1;
            fieldMouse=false;
            if (explorer) explorer.ClearFieldKeys();
        }

        private void PauseDungeonField()
        {
            explorer.PauseField(!explorer.Paused);
            ClearFieldInput();
        }

        private void ChooseFieldRoute(bool risk)
        {
            if (explorer.Paused || FieldBlocked || dungeonView!="route") return;
            var ex=record.adventure.expedition;
            RunAdventure(risk ? "field-risk" : "field-safe",ex.choiceId,dungeonId:ex.dungeonId);
        }

        private void SaveField(bool home)
        {
            if (FieldBlocked) return;
            if (dungeonView!="field" || explorer.Tape.Length==0)
            {
                if (home) CloseAdventure();
                return;
            }
            fieldHome=home;
            explorer.SavingField=true;
            ClearFieldInput();
            var ex=record.adventure.expedition;
            RunAdventure("field-step",ex.choiceId,dungeonId:ex.dungeonId,
                fieldTick:explorer.Field.tick-explorer.Tape.Length,fieldTrace:explorer.Tape.Encode());
        }

        private void ContinueField()
        {
            var ex=record.adventure.expedition;
            if (ex.phase!="next" || ex.id!=expeditionId) { CloseAdventure(); return; }
            RunAdventure("enter",ex.choiceId,dungeonId:ex.dungeonId);
        }

        private void HandleFieldReply(GameRequest request,GameReply reply)
        {
            var ex=reply.adventure.expedition;
            if (request.action=="enter")
            {
                dungeonView="next";
                return;
            }
            bool step=request.action=="field-step";
            if (!step && request.action!="field-safe" && request.action!="field-risk") return;
            if (!reply.accepted)
            {
                fieldQuit=false;
                if (!step && ex.id==expeditionId && ex.field==null) return;
                string message=adventureNotice;
                CloseDungeonScene();
                ShowAdventurePanel("dungeons");
                adventureNotice=message;
                return;
            }
            if (fieldHome || fieldQuit)
            {
                bool quit=fieldQuit;
                CloseAdventure();
                if (quit) Application.Quit();
                return;
            }
            if (ex.field!=null && ex.id==expeditionId && ex.choiceId==request.choiceId)
            {
                explorer.BindField(ex.field);
                dungeonView="field";
                return;
            }
            var result=reply.adventure.lastRun;
            if (!step || string.IsNullOrEmpty(result?.id) || result.dungeonId!=request.dungeonId)
            {
                CloseDungeonScene();
                ShowAdventurePanel("dungeons");
                return;
            }
            presentedRun=result;
            explorer.ShowFieldResult(result);
            fieldNext=HasNextRoom(ex);
            dungeonView=fieldNext ? "next" : "result";
        }

        private static int DirectionKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftArrow: case KeyCode.A: return DungeonField.Left;
                case KeyCode.RightArrow: case KeyCode.D: return DungeonField.Right;
                case KeyCode.DownArrow: case KeyCode.S: return DungeonField.Down;
                case KeyCode.UpArrow: case KeyCode.W: return DungeonField.Up;
                case KeyCode.Space: return DungeonField.Attack;
                default: return 0;
            }
        }

        private void FieldKeyEvent()
        {
            var e=Event.current;
            if (e.type!=EventType.KeyDown && e.type!=EventType.KeyUp) return;
            bool down=e.type==EventType.KeyDown;
            if (e.keyCode==KeyCode.Escape)
            {
                if (down && !fieldEsc && !FieldBlocked && retryAdventure==null && dungeonView!="result")
                    PauseDungeonField();
                fieldEsc=down;
                e.Use();
                return;
            }
            int bit=DirectionKey(e.keyCode);
            if (!down)
            {
                fieldHeld &= ~bit;
                return;
            }
            if (explorer.Paused || FieldBlocked || retryAdventure!=null || !GUI.enabled) return;
            if (dungeonView=="route")
            {
                if (bit!=0 || e.keyCode==KeyCode.F || e.keyCode==KeyCode.R)
                {
                    ChooseFieldRoute(e.keyCode==KeyCode.R);
                    e.Use();
                }
                return;
            }
            if (dungeonView!="field") return;
            fieldHeld |= bit;
            fieldPressed |= bit;
            if (e.keyCode==KeyCode.Q) fieldPressed|=DungeonField.Pulse;
            if (e.keyCode==KeyCode.F) fieldPressed|=DungeonField.Use;
            if (e.keyCode==KeyCode.LeftShift || e.keyCode==KeyCode.RightShift) fieldPressed|=DungeonField.Dash;
            if (bit!=0 || fieldPressed!=0) e.Use();
        }

        private void TickDungeonField()
        {
            if (FieldBlocked || retryAdventure!=null)
            {
                if (retryAdventure!=null || !AdventureBusy) explorer.PauseField(true);
                ClearFieldInput();
                return;
            }
            if (fieldNext)
            {
                fieldNext=false;
                ContinueField();
                return;
            }
            if (explorer.NeedsSave) { SaveField(false); return; }
            if (explorer.Paused) { ClearFieldInput(); return; }
            int keys=fieldHeld;
            if (Application.isFocused)
            {
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) keys|=DungeonField.Up;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) keys|=DungeonField.Down;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keys|=DungeonField.Left;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keys|=DungeonField.Right;
                if (Input.GetKey(KeyCode.Space)) keys|=DungeonField.Attack;
                if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
                    fieldPressed|=DungeonField.Dash;
            }
            if (dungeonView=="route" && keys!=0) { ChooseFieldRoute(false); return; }
            if (!explorer.FieldInputOpen) return;
            if (fieldMouse) keys|=DungeonField.Attack;
            var f=explorer.Field;
            if ((fieldPressed&DungeonField.Use)!=0 && !f.AtSpring && !f.AtGate)
            {
                fieldHint=f.Open ? Text("북쪽의 빛나는 원 가까이 이동하세요.","Move closer to the glowing circle in the north.") :
                    f.rest ? Text("중앙의 샘에 가까이 가세요.","Move closer to the spring in the center.") :
                    Text("몬스터를 모두 쓰러뜨리면 열려요.","Defeat all enemies to open the gate.");
                fieldHintUntil=Time.unscaledTime+1.6f;
            }
            explorer.SetFieldKeys(keys,fieldPressed,fieldPointer);
            fieldPressed=0;
            if (!fieldMouse) fieldPointer=-1;
        }

        private void DrawDungeonField()
        {
            var ex=record.adventure.expedition;
            var f=explorer.Field;
            var h=Hud;
            var result=presentedRun;
            string id=result?.dungeonId ?? ex.dungeonId;
            int index=(result?.roomIndex ?? ex.roomIndex)+1, total=result?.roomCount ?? ex.roomCount;
            string location=DungeonName(id)+$"   ·   {index} / {total}";
            if (dungeonView=="result" && result!=null) { DrawExpeditionResult(result,location); return; }
            FieldKeyEvent();
            bool ready=!FieldBlocked && retryAdventure==null;
            bool small=vw<726;
            float right=small ? 157 : 218;
            var left=new Rect(13,12,Mathf.Min(331,vw-right-36),71);
            HudPanel(left);
            ink.HudText(new Rect(left.x+14,17,left.width-26,26),location,small ? 13 : 17,h.Text);
            float hp=f==null ? ex.hp : f.hp*.01f, maximum=f==null ? ex.maxHp : f.maximum*.01f;
            Icon(new Rect(24,46,22,22),HudIcon.Heart);
            float barWidth=Mathf.Max(18,left.width-146);
            Fill(new Rect(52,52,barWidth,11),h.Track,5);
            Fill(new Rect(52,52,Mathf.Max(0,barWidth*Mathf.Clamp01(hp/Mathf.Max(.01f,maximum))),11),
                hp<maximum*.27f ? Hex("EB6649") : Hex("50BC88"),5);
            ink.HudText(new Rect(59+barWidth,44,87,26),$"{hp:0.#} / {maximum:0.#}",13,h.Text,anchor:TextAnchor.MiddleCenter);

            var buttons=new Rect(vw-right-13,12,right,48);
            HudPanel(buttons);
            float half=(right-18)*.5f;
            if (Action("dungeon.pause",new Rect(buttons.x+7,19,half,33),
                explorer.Paused ? Text("계속","Resume") : Text("일시정지","Pause"),ready))
                PauseDungeonField();
            if (Action("dungeon.home",new Rect(buttons.x+11+half,19,half,33),
                small ? Text("귀환","Home") : Text("저장·귀환","Save & exit"),ready))
            { SaveField(true); return; }

            if (retryAdventure!=null || AdventureBusy || dungeonView=="next")
            {
                bool retry=retryAdventure!=null;
                bool busy=AdventureBusy;
                var box=new Rect((vw-Mathf.Min(vw-32,508))*.5f,vh-142,Mathf.Min(vw-32,508),125);
                HudPanel(box);
                string line=busy ? Text("공책에 기록하고 있어요…","Updating your notebook…") :
                    !string.IsNullOrEmpty(adventureNotice) ? adventureNotice : Text("다음 방으로 이동해요.","Move to the next room.");
                ink.HudText(new Rect(box.x+15,box.y+6,box.width-30,55),line,15,h.Text,wrap:true);
                if (Action("dungeon.retry",new Rect(box.x+13,box.y+68,box.width*.5f-19,39),
                    retry ? Text("다시 시도","Try again") : Text("다음 방","Next room"),!busy,primary:true))
                {
                    if (retry) _=UpdateAdventure(retryAdventure);
                    else ContinueField();
                }
                if (Action("dungeon.leave",new Rect(box.center.x+6,box.y+68,box.width*.5f-19,39),
                    retry ? Text("마지막 저장으로 나가기","Exit to last save") : Text("마이홈","My Home"),!busy))
                {
                    retryAdventure=null;
                    CloseAdventure();
                }
                return;
            }
            if (explorer.Paused)
            {
                var pause=new Rect((vw-Mathf.Min(428,vw-36))*.5f,vh*.5f-91,Mathf.Min(428,vw-36),182);
                HudPanel(pause);
                ink.HudText(new Rect(pause.x+12,pause.y+11,pause.width-24,36),Text("잠깐 쉬는 중","Paused"),22,h.Text,anchor:TextAnchor.MiddleCenter);
                ink.HudText(new Rect(pause.x+18,pause.y+47,pause.width-36,64),
                    Text("WASD · 방향키 이동     Space · 클릭 공격\nShift 회피     Q 파동     F 상호작용",
                         "WASD / arrows to move    Space / click to attack\nShift to dodge    Q for pulse    F to interact"),
                    14,h.Hint,false,TextAnchor.MiddleCenter,true);
                if (Action("dungeon.resume",new Rect(pause.x+18,pause.yMax-56,pause.width-36,40),Text("계속하기    Esc","Resume    Esc"),ready,primary:true))
                    PauseDungeonField();
                return;
            }
            if (dungeonView=="route") { DrawFieldChoice(ex); return; }
            if (f==null) return;

            DrawFieldObjective(f,left,buttons);
            var map=new Rect(vw-(small?116:162),70,small?103:149,small?94:132);
            DrawFieldMap(map,f);
            Rect dock=DrawFieldDock(f);
            var e=Event.current;
            if (e.rawType==EventType.MouseUp && e.button==0) fieldMouse=false;
            if (e.type==EventType.MouseDown && e.button==0 && GUI.enabled && ready &&
                e.mousePosition.y>left.yMax && !dock.Contains(e.mousePosition) && !map.Contains(e.mousePosition))
            {
                Vector2 pixels=e.mousePosition*scale;
                pixels.y=Screen.height-pixels.y;
                fieldPointer=explorer.PickTarget(pixels);
                fieldMouse=true;
                fieldPressed|=DungeonField.Attack;
                e.Use();
            }
        }

        private void DrawFieldChoice(ExpeditionState ex)
        {
            bool spring=ex.eventName=="sanctuary";
            bool offer=!string.IsNullOrEmpty(ex.eventTitle);
            string title=spring ? Text("회복의 샘","Healing spring") : offer ? ex.eventTitle :
                ex.eventName=="trap" ? Text("숨은 함정","Hidden trap") : Text("두 갈래 길","A fork in the path");
            string detail=spring ? Text("샘에서 충분히 쉬면 체력 50%를, 짧게 쉬면 체력 20%와 2코인을 얻어요.",
                "Rest at the spring for 50% HP, or take a short break for 20% HP and 2 coins.") :
                offer ? ex.eventDetail : Text("지름길은 절반의 확률로 2코인을 얻거나 최대 체력 15%를 잃어요.",
                    "The shortcut has an even chance of 2 coins or a loss of 15% of max HP.");
            float width=Mathf.Min(605,vw-24);
            var card=new Rect((vw-width)/2,vh-190,width,175);
            HudPanel(card);
            ink.HudText(new Rect(card.x+16,card.y+9,width-32,27),title,19,Hud.Text);
            ink.HudText(new Rect(card.x+16,card.y+37,width-32,50),
                string.IsNullOrEmpty(adventureNotice) ? detail : adventureNotice,14,Hud.Hint,false,wrap:true);
            float half=(width-42)*.5f, y=card.y+89;
            if (Action("dungeon.safe",new Rect(card.x+16,y,half,39),
                spring ? Text("충분히 쉬기   F","Long rest   F") : Text("안전하게 출발   F","Safe path   F"),primary:true))
                ChooseFieldRoute(false);
            if (Action("dungeon.risk",new Rect(card.x+26+half,y,half,39),
                spring ? Text("짧게 쉬기   R","Short rest   R") : offer ? Text("제안 수락   R","Accept offer   R") : Text("지름길   R","Shortcut   R")))
                ChooseFieldRoute(true);
            ink.HudText(new Rect(card.x+12,y+46,width-24,28),
                Text("WASD · 방향키로 바로 출발   /   Space 또는 클릭으로 공격",
                     "Move with WASD or arrows to start  •  Space or click to attack"),13,Hud.Hint,false,TextAnchor.MiddleCenter);
        }

        private void DrawFieldObjective(DungeonField f,Rect left,Rect right)
        {
            string goal=f.Open ? f.boss ? Text("북쪽 보물상자 열기","Open the chest to the north") : Text("북쪽 출구로 이동","Head to the north gate") :
                f.rest ? Text("중앙의 샘에서 쉬기","Rest at the spring") :
                f.boss ? explorer.GuardianTitle :
                Text($"몬스터 처치   {f.foes.Length-f.Living} / {f.foes.Length}",$"Enemies defeated   {f.foes.Length-f.Living} / {f.foes.Length}");
            float span=right.x-left.xMax-28;
            bool compact=span<242;
            var panel=compact ? new Rect(13,left.yMax+8,Mathf.Min(vw-148,268),37) :
                new Rect(left.xMax+14+(span-Mathf.Min(span,300))*.5f,14,Mathf.Min(span,300),43);
            HudPanel(panel);
            bool boss=f.boss && !f.Open;
            ink.HudText(new Rect(panel.x+6,panel.y+1,panel.width-12,panel.height-(boss ? 11 : 3)),goal,compact?14:16,Hud.Gold,anchor:TextAnchor.MiddleCenter);
            if (boss)
            {
                var guardian=f.foes[0];
                var bar=new Rect(panel.x+14,panel.yMax-12,panel.width-28,5);
                Fill(bar,Hud.Track,2);
                bar.width*=guardian.hp/(float)guardian.maximum;
                Fill(bar,Hex("F27861"),2);
            }
        }

        private static void DrawFieldMap(Rect map,DungeonField f)
        {
            if (Event.current.type!=EventType.Repaint) return;
            Color brass=Hex("D5AD70"), night=Hex("202837");
            Fill(map,brass,12);
            Fill(Inset(map,1.7f),night,11);
            var inner=Inset(map,10);
            Fill(inner,Hex("3F4953"),5);
            Vector2 ToMap(int x,int z) => new Vector2(inner.center.x+inner.width*x/1750f,inner.center.y-inner.height*z/1470f);
            void Pin(Vector2 at,float radius,Color tint)
            {
                Dot(at.x,at.y,radius+1.35f,night);
                Dot(at.x,at.y,radius,tint);
            }
            var gate=ToMap(0,DungeonField.Gate);
            Color aqua=Hex("77F9D4");
            Fill(new Rect(gate.x-6,gate.y-4,12,8),f.Open ? aqua : brass,2);
            if (f.rest && !f.spring) Pin(ToMap(0,0),5,aqua);
            foreach (var p in f.blocks)
            {
                var a=ToMap(p.x,p.z);
                Fill(new Rect(a.x-5,a.y-5,10,10),night,2);
            }
            foreach (var e in f.foes)
            {
                if (e.hp==0) continue;
                var a=ToMap(e.x,e.z);
                Pin(a,f.boss ? 5 : 3.6f,e.role==1 ? Hex("FFB879") : Hex("FC7463"));
            }
            Pin(ToMap(f.x,f.z),4.6f,aqua);
        }

        private Rect DrawFieldDock(DungeonField f)
        {
            bool compact=vw<740;
            bool ready=f.AtSpring || f.AtGate;
            float width=Mathf.Min(vw-24,745);
            var bar=new Rect((vw-width)*.5f,vh-79,width,64);
            HudPanel(bar);
            float move=compact ? 0 : 134;
            if (!compact)
            {
                ink.HudText(new Rect(bar.x+8,bar.y+6,move,24),"W A S D",15,Hud.Gold,anchor:TextAnchor.MiddleCenter);
                ink.HudText(new Rect(bar.x+8,bar.y+30,move,22),Text("이동 · 방향키","Move / arrows"),13,Hud.Hint,false,TextAnchor.MiddleCenter);
            }
            float w=(width-36-move)*.25f;
            Rect Key(int i) => new Rect(bar.x+9+move+i*(w+6),bar.y+10,w,43);
            string attack=compact ? "Space" : Text("Space  공격","Space  Attack");
            if (Action("dungeon.attack",Key(0),attack,!f.Open && !f.rest,primary:explorer.FieldTarget>=0))
                fieldPressed|=DungeonField.Attack;
            string dodge=compact ? "Shift" : Text("Shift  회피","Shift  Dodge");
            if (Action("dungeon.dash",Key(1),f.dash>0 ? $"Shift  {f.dash*.05f:0.0}" : dodge,f.dash==0))
                fieldPressed|=DungeonField.Dash;
            string blast=Text("Q  파동","Q  Pulse");
            if (Action("dungeon.pulse",Key(2),f.pulse>0 ? $"Q  {f.pulse*.05f:0.0}" : blast,
                !f.Open && !f.rest && f.pulse==0)) fieldPressed|=DungeonField.Pulse;
            string use=f.rest && !f.spring ? Text("F  샘","F  Spring") :
                f.boss ? Text("F  상자","F  Chest") : Text("F  출구","F  Exit");
            if (Action("dungeon.use",Key(3),use,ready,primary:ready)) fieldPressed|=DungeonField.Use;
            float height=bar.y-34;
            if (f.dash>0) Fill(new Rect(Key(1).x,height+83,w*(1-f.dash/26f),3),Hud.Gold,2);
            if (f.pulse>0) Fill(new Rect(Key(2).x,height+83,w*(1-f.pulse/64f),3),Hud.Gold,2);
            bool danger=false;
            foreach (var e in f.foes)
                if (e.wind>0 && f.Distance(e.aimX,e.aimZ)<=e.radius*e.radius) danger=true;
            string hint=danger ? Text("위험!   빨간 원을 벗어나거나 Shift로 회피하세요.","Danger! Leave the red circle or dodge with Shift.") :
                ready ? Text("F를 누르거나 밝은 버튼을 클릭하세요.","Press F or click the highlighted button.") :
                fieldHintUntil>Time.unscaledTime && !string.IsNullOrEmpty(fieldHint) ? fieldHint :
                f.Open ? Text("미니맵 위쪽의 민트색 표식을 따라가세요.","Follow the mint marker at the top of the map.") :
                f.rest ? Text("중앙의 샘 가까이 다가가서 F를 누르세요.","Move to the spring in the center and press F.") :
                f.tick<136 ? Text("밝은 원 안에 적이 들어오면 Space를 길게 누르거나 클릭하세요.",
                                   "Hold Space or click when an enemy enters your circle.") : "";
            if (hint.Length>0)
            {
                var line=new Rect((vw-Mathf.Min(width,506))*.5f,height,Mathf.Min(width,506),28);
                Fill(line,danger ? Hex("8F342D") : new Color(.055f,.085f,.12f,.88f),12);
                ink.HudText(line,hint,compact?12:14,Color.white,anchor:TextAnchor.MiddleCenter);
            }
            return bar;
        }
    }
}
