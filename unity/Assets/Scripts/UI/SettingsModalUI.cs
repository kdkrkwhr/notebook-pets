using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private Vector2 settingsScroll;
        private bool themePickerOpen;
        private Vector2 themeScroll;

        private void DrawSettingsModal()
        {
            Fill(new Rect(0,0,vw,vh),new Color(.085f,.14f,.115f,.56f));
            float width = Mathf.Min(vw-30,574), height = Mathf.Min(vh-32,650);
            var box = new Rect((vw-width)/2,(vh-height)/2,width,height);
            using var motion = motions.Panel(themePickerOpen ? "theme.panel" : "settings.panel", box);
            if (themePickerOpen)
            {
                DrawThemePicker(box);
                return;
            }
            Frame(box,DarkLine,Paper,6,2);
            float margin = 20;
            ink.Text(new Rect(box.x+margin,box.y+9,width-114,42),GameLanguage.Text("아틀리에 설정","Atelier settings"),24,Forest,true,true);
            bool prev = GUI.enabled;
            GUI.enabled = !IsBusy;
            if (Action("settings.close",new Rect(box.xMax-82,box.y+13,62,30),GameLanguage.Text("닫기","Close")))
            { settingsOpen = false; GUI.enabled = prev; return; }
            var viewport = new Rect(box.x+margin,box.y+56,width-2*margin,height-67);
            float inner = viewport.width-17;
            bool savedNotebook = phase=="draft" || phase=="born";
            float soundTop = string.IsNullOrWhiteSpace(settingsStatus) ? 482 : 517;
            float notebookTop = soundTop + 105;
            float bottom = savedNotebook ? notebookTop + 93 : notebookTop;
            settingsScroll = GUI.BeginScrollView(viewport,settingsScroll,new Rect(0,0,inner,bottom));
            registrationOffset = viewport.position-settingsScroll;
            float start = inner*.37f, right = inner-start;
            ink.Text(new Rect(0,0,start,26),GameLanguage.Text("일반","General"),17,Forest,true);
            if (Action("settings.themes",new Rect(start,0,right,27),
                GameLanguage.Text("테마 · ","Theme · ") + NotebookTheme.Current.Name))
            {
                GUI.FocusControl(null);
                themeScroll = Vector2.zero;
                themePickerOpen = true;
            }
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
                GameLanguage.Text("드래그 회전 · 휠 확대 · Q/E 기울기 · R 수평 · F9 저장 · H/Esc 복귀","Drag · Scroll · Q/E tilt · R level · F9 save · H/Esc exit");
            ink.Text(new Rect(1,180,inner-2,39),note,12,Dim,wrap:true);
            Fill(new Rect(0,224,inner,1),Line);
            ink.Text(new Rect(0,231,start-4,27),GameLanguage.Text("AI 연결","AI connection"),17,Forest,true);
            if (Action("settings.basic",new Rect(start,228,right,29),GameLanguage.Text("기본 모드로 바로 시작하기","Start in Basic Mode"),selected:BasicMode))
                _=ApplySettings(false,true);
            float pair=(inner-6)/2;
            if (Action("settings.claude",new Rect(0,262,pair,32),ConnectionLabel("claude"),selected:settingsProvider=="claude") && settingsProvider!="claude") EditProfile("claude");
            if (Action("settings.codex",new Rect(pair+6,262,pair,32),ConnectionLabel("codex"),selected:settingsProvider=="codex") && settingsProvider!="codex") EditProfile("codex");
            ink.Text(new Rect(0,302,inner,22),GameLanguage.Text("모델 ID · 비워 두면 CLI 기본 모델","Model ID · Leave blank for the CLI default"),13,Dim);
            settingsModel=SettingField("settings.model",new Rect(0,326,inner,33),settingsModel,100);
            ink.Text(new Rect(0,364,inner,23),GameLanguage.Text("CLI 실행 경로 · 비워 두면 자동 탐지","CLI executable · Leave blank to detect automatically"),13,Dim);
            settingsPath=SettingField("settings.path",new Rect(0,389,inner,33),settingsPath,2000);
            if (Action("settings.check",new Rect(0,432,pair,34),GameLanguage.Text("연결 확인","Check connection"))) _=ApplySettings(true);
            if (Action("settings.save",new Rect(pair+6,432,pair,34),GameLanguage.Text("이 AI 사용하기","Use this AI"),primary:true)) _=ApplySettings(false);
            ink.Text(new Rect(0,469,inner,44),settingsStatus,13,Dim,wrap:true);
            var audio = AtelierAudio.Current;
            if (audio)
            {
                ink.Text(new Rect(0,soundTop,inner,24), GameLanguage.Text("소리","Audio"), 17,Forest,true);
                float music = VolumeSlider("settings.music",GameLanguage.Text("배경 음악","Music"),audio.MusicVolume,soundTop+29,start,right);
                float sfx = VolumeSlider("settings.effects",GameLanguage.Text("효과음","Sound effects"),audio.EffectsVolume,soundTop+62,start,right);
                audio.SetVolumes(music, sfx);
            }
            if (savedNotebook)
            {
                Frame(new Rect(0,notebookTop,inner,88),Line,NotebookTheme.Current.DangerSurface,5);
                ink.Text(new Rect(12,notebookTop+7,inner-24,24),GameLanguage.Text("공책 데이터 관리","Notebook data"),15,NotebookTheme.Current.DangerInk,true);
                if (Action("settings.reset",new Rect(12,notebookTop+37,inner-24,37),GameLanguage.Text("새 버디 만들기 (공책 초기화)","New buddy (reset notebook)"))) OpenReset();
            }
            GUI.EndScrollView();
            registrationOffset=Vector2.zero;
            if (!resetOpen && !IsBusy && Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape)
            { settingsOpen=false; Event.current.Use(); }
            GUI.enabled=prev;
        }

        private float VolumeSlider(string id, string label, float value, float y, float start, float width)
        {
            ink.Text(new Rect(2,y,start-4,28), label, 14,Ink,true);
            var slider = new Rect(start,y+8,width-48,18);
            Register(id,slider);
            GUI.SetNextControlName(id);
            float next = GUI.HorizontalSlider(slider,value,0f,1f);
            ink.Text(new Rect(slider.xMax+3,y,45,27),Mathf.RoundToInt(next*100)+"%",13,Dim,anchor:TextAnchor.MiddleRight);
            return next;
        }

        private void DrawThemePicker(Rect bounds)
        {
            const float rowHeight = 64, gap = 8;
            var themes = NotebookTheme.All;
            float contentHeight = Mathf.Ceil(themes.Length / 2f) * (rowHeight + gap);
            float height = Mathf.Min(bounds.height, contentHeight + 78);
            var box = new Rect(bounds.x, bounds.center.y - height/2, bounds.width, height);
            Frame(box, DarkLine, Paper, 6, 2);
            ink.Text(new Rect(box.x+18,box.y+9,box.width-120,38),
                GameLanguage.Text("공책 테마","Notebook theme"),22,Ink,true,true);
            if (Action("settings.themes.done", new Rect(box.xMax-85,box.y+13,68,30),
                GameLanguage.Text("완료","Done")))
                themePickerOpen = false;

            var viewport = new Rect(box.x+16,box.y+56,box.width-32,box.height-64);
            float inner = viewport.width - (contentHeight > viewport.height ? 17 : 0);
            themeScroll = GUI.BeginScrollView(viewport,themeScroll,new Rect(0,0,inner,contentHeight));
            registrationOffset = viewport.position-themeScroll;
            float cardWidth = (inner-gap)/2;
            for (int i=0; i<themes.Length; i++)
            {
                var palette = themes[i];
                var card = new Rect(i%2*(cardWidth+gap),i/2*(rowHeight+gap),cardWidth,rowHeight);
                string id = "settings.theme." + palette.Id;
                using var motion = motions.Button(id, card, true);
                bool selected = palette == NotebookTheme.Current;
                bool hover = card.Contains(Event.current.mousePosition);
                Frame(card,selected || hover ? palette.Accent : palette.Frame,hover ? palette.Hover : palette.Paper,
                    4,selected ? 2.5f : 1);
                var swatch = new Rect(card.x+9,card.center.y-18,48,36);
                Fill(swatch,palette.Page);
                DrawGraphPaper(swatch,palette.Grid,7);
                Frame(Inset(swatch,7),palette.Frame,palette.Surface,2);
                Fill(new Rect(swatch.x+13,swatch.y+12,19,2),palette.Ink);
                Fill(new Rect(swatch.x+13,swatch.y+19,12,3),palette.Accent);
                if (selected)
                {
                    var check = new Rect(swatch.xMax-13,swatch.yMax-13,14,14);
                    Fill(check,palette.Action,2);
                    Stroke(check.x+3,check.y+7,check.x+6,check.y+10,palette.ActionInk);
                    Stroke(check.x+6,check.y+10,check.x+11,check.y+4,palette.ActionInk);
                }
                ink.Text(new Rect(swatch.xMax+8,card.y+4,card.xMax-swatch.xMax-15,card.height-8),
                    palette.Name,14,palette.Ink,selected,wrap:true);
                Register(id,card);
                ObserveButtonLabel(id,palette.Name);
                GUI.SetNextControlName(id);
                if ((BookButton(card) || HudProbePressed(id,GUI.enabled)) && !selected)
                {
                    palette.Select();
                    if (studioPaper) { Destroy(studioPaper); studioPaper = null; }
                    if (world) world.RefreshNotebookBackdrop();
                    if (bubble) bubble.RefreshTheme();
                }
            }
            GUI.EndScrollView();
            registrationOffset = Vector2.zero;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                themePickerOpen = false;
                Event.current.Use();
            }
        }
    }
}
