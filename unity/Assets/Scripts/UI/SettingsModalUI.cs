using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private Vector2 settingsScroll;

        private void DrawSettingsModal()
        {
            Fill(new Rect(0,0,vw,vh),new Color(.085f,.14f,.115f,.56f));
            float width = Mathf.Min(vw-30,574), height = Mathf.Min(vh-32,650);
            var box = new Rect((vw-width)/2,(vh-height)/2,width,height);
            Frame(box,HudEdge,Paper,16);
            float margin = 20;
            ink.Text(new Rect(box.x+margin,box.y+9,width-114,42),GameLanguage.Text("아틀리에 설정","Atelier settings"),24,Forest,true,true);
            bool prev = GUI.enabled;
            GUI.enabled = !IsBusy;
            if (Action("settings.close",new Rect(box.xMax-82,box.y+13,62,30),GameLanguage.Text("닫기","Close")))
            { settingsOpen = false; GUI.enabled = prev; return; }
            var viewport = new Rect(box.x+margin,box.y+56,width-2*margin,height-67);
            float inner = viewport.width-17;
            bool savedNotebook = phase=="draft" || phase=="born";
            float notebookTop = string.IsNullOrWhiteSpace(settingsStatus) ? 482 : 517;
            float bottom = savedNotebook ? notebookTop + 93 : notebookTop;
            settingsScroll = GUI.BeginScrollView(viewport,settingsScroll,new Rect(0,0,inner,bottom));
            registrationOffset = viewport.position-settingsScroll;
            ink.Text(new Rect(0,0,inner,26),GameLanguage.Text("일반","General"),17,Forest,true);
            float start = inner*.37f, right = inner-start;
            ink.Text(new Rect(2,31,start-3,31),GameLanguage.Text("표시 언어","Language"),14,Ink,true);
            DrawLanguageToggle("settings.language",new Rect(start,31,right,30));
            ink.Text(new Rect(2,68,start-3,31),GameLanguage.Text("바탕화면 펫 크기","Desktop pet size"),14,Ink,true);
            float third = (right-8)/3;
            for(int i=0;i<3;i++)
            {
                string key = i==0 ? "small" : i==2 ? "large" : "medium";
                string label = i==0 ? GameLanguage.Text("작게","Small") : i==2 ? GameLanguage.Text("크게","Large") : GameLanguage.Text("기본","Medium");
                if (Action("settings.size."+key,new Rect(start+i*(third+4),68,third,30),label,selected:DesktopAppearance.Size==i))
                    DesktopAppearance.Size=i;
            }
            ink.Text(new Rect(2,105,start-3,31),GameLanguage.Text("바탕화면 배경","Desktop backdrop"),14,Ink,true);
            float half = (right-4)/2;
            if (Action("settings.background.clear",new Rect(start,105,half,30),GameLanguage.Text("투명","Transparent"),selected:!DesktopAppearance.Paper))
                DesktopAppearance.Paper=false;
            if (Action("settings.background.paper",new Rect(start+half+4,105,half,30),GameLanguage.Text("종이 배경","Paper oval"),selected:DesktopAppearance.Paper))
                DesktopAppearance.Paper=true;
            if (Action("settings.tutorial",new Rect(0,145,start-6,31),GameLanguage.Text("안내 다시 보기","Replay guide"))) ReplayTutorial();
            if (Action("settings.photo",new Rect(start,145,right,31),GameLanguage.Text("사진 모드 (H)","Photo mode (H)"),phase=="born" && world && world.CanEnterPhotoModeFromSettings))
                world.TryEnterPhotoModeFromSettings();
            string note = world && !string.IsNullOrEmpty(world.LastPhotoMessage) ? world.LastPhotoMessage :
                GameLanguage.Text("사진 모드 · 드래그 회전 · 휠 확대 · F9 저장 · H/Esc 나가기","Photo mode · Drag to orbit · Scroll to zoom · F9 to save · H/Esc to return");
            ink.Text(new Rect(1,180,inner-2,39),note,12,Dim,wrap:true);
            Fill(new Rect(0,224,inner,1),Line);
            ink.Text(new Rect(0,231,inner,27),GameLanguage.Text("AI 연결","AI connection"),17,Forest,true);
            float pair=(inner-6)/2;
            if (Action("settings.claude",new Rect(0,262,pair,32),"Claude Code",selected:settingsProvider=="claude") && settingsProvider!="claude") EditProfile("claude");
            if (Action("settings.codex",new Rect(pair+6,262,pair,32),"Codex",selected:settingsProvider=="codex") && settingsProvider!="codex") EditProfile("codex");
            ink.Text(new Rect(0,302,inner,22),GameLanguage.Text("모델 ID · 비워 두면 CLI 기본 모델","Model ID · Leave blank for the CLI default"),13,Dim);
            settingsModel=SettingField("settings.model",new Rect(0,326,inner,33),settingsModel,100);
            ink.Text(new Rect(0,364,inner,23),GameLanguage.Text("CLI 실행 경로 · 비워 두면 자동 탐지","CLI executable · Leave blank to detect automatically"),13,Dim);
            settingsPath=SettingField("settings.path",new Rect(0,389,inner,33),settingsPath,2000);
            if (Action("settings.check",new Rect(0,432,pair,34),GameLanguage.Text("연결 확인","Check connection"))) _=ApplySettings(true);
            if (Action("settings.save",new Rect(pair+6,432,pair,34),GameLanguage.Text("AI 설정 저장","Save AI settings"),primary:true)) _=ApplySettings(false);
            ink.Text(new Rect(0,469,inner,44),settingsStatus,13,Dim,wrap:true);
            if (savedNotebook)
            {
                Frame(new Rect(0,notebookTop,inner,88),Hex("D8B2A1"),Hex("FBEEE6"),9);
                ink.Text(new Rect(12,notebookTop+7,inner-24,24),GameLanguage.Text("공책 데이터 관리","Notebook data"),15,Hex("804C3F"),true);
                if (Action("settings.reset",new Rect(12,notebookTop+37,inner-24,37),GameLanguage.Text("새 버디 만들기 (공책 초기화)","New buddy (reset notebook)"))) OpenReset();
            }
            GUI.EndScrollView();
            registrationOffset=Vector2.zero;
            if (!resetOpen && !IsBusy && Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape)
            { settingsOpen=false; Event.current.Use(); }
            GUI.enabled=prev;
        }
    }
}
