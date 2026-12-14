using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private Vector2 settingsScroll;
        private bool themePickerOpen;
        private Vector2 themeScroll;
        private bool projectSettingsOpen;
        private string projectPath = "", specPath = "", projectNotice = "";

        private void DrawSettingsModal()
        {
            Fill(new Rect(0,0,vw,vh),new Color(.085f,.14f,.115f,.56f));
            float width = Mathf.Min(vw-30,574), height = Mathf.Min(vh-32,650);
            var box = new Rect((vw-width)/2,(vh-height)/2,width,height);
            using var motion = motions.Panel(themePickerOpen ? "theme.panel" : "settings.panel", box);
            if (updatesOpen)
            {
                DrawUpdateCenter(box);
                return;
            }
            if (themePickerOpen)
            {
                DrawThemePicker(box);
                return;
            }
            if (projectSettingsOpen)
            {
                DrawProjectSettings(box);
                return;
            }
            Frame(box,DarkLine,Paper,6,2);
            float margin = 20;
            ink.Text(new Rect(box.x+margin,box.y+9,width-322,42),GameLanguage.Text("아틀리에 설정","Atelier settings"),width<520 ? 14 : 20,Forest,true,true);
            bool prev = GUI.enabled;
            GUI.enabled = !IsBusy;
            if (Action("settings.updates",new Rect(box.xMax-298,box.y+13,90,30),
                GameLanguage.Text("업데이트","Updates"), primary:NewVersionAvailable))
            {
                updatesOpen = true;
                GUI.FocusControl(null);
            }
            if (Action("settings.project",new Rect(box.xMax-202,box.y+13,114,30),GameLanguage.Text("개발 폴더","Project files")))
                EditProject();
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
            int desktopLabelSize = GameLanguage.English && start < 162f ? 12 : 14;
            ink.Text(new Rect(2,68,start-6,31),GameLanguage.Text("바탕화면 펫 크기","Desktop pet size"),desktopLabelSize,Ink,true);
            float third = (right-8)/3;
            for(int i=0;i<3;i++)
            {
                string key = i==0 ? "small" : i==2 ? "large" : "medium";
                string label = i==0 ? GameLanguage.Text("작게","Small") : i==2 ? GameLanguage.Text("크게","Large") : GameLanguage.Text("기본","Medium");
                if (Action("settings.size."+key,new Rect(start+i*(third+4),68,third,30),label,selected:DesktopAppearance.Size==i))
                    DesktopAppearance.Size=i;
            }
            ink.Text(new Rect(2,105,start-6,31),GameLanguage.Text("바탕화면 배경","Desktop backdrop"),desktopLabelSize,Ink,true);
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
            DrawConnectionSettings(inner);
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

        private void EditProject()
        {
            GUI.FocusControl(null);
            projectPath = settings.workspacePath ?? "";
            specPath = settings.defaultSpecFolder ? "" : settings.specSavePath ?? "";
            projectNotice = "";
            projectSettingsOpen = true;
        }

        private void DrawProjectSettings(Rect box)
        {
            float height = Mathf.Min(458, box.height);
            box = new Rect(box.x, box.center.y-height/2, box.width, height);
            Frame(box, DarkLine, Paper, 10, 2);
            var saved = GUI.enabled;
            GUI.enabled = !IsBusy;
            float x = box.x+24, y = box.y+18, width = box.width-48;
            Mark(x, y+8, 1.55f, Green);
            ink.Text(new Rect(x+34,y,width-112,33), GameLanguage.Text("개발 폴더", "Project folders"), 22, Ink, true, true);
            bool back = Action("settings.projectBack",new Rect(box.xMax-94,y,70,30),GameLanguage.Text("뒤로","Back"));
            if (!IsBusy && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            { back = true; Event.current.Use(); }
            if (back) { projectSettingsOpen = false; GUI.FocusControl(null); }
            ink.Text(new Rect(x,y+45,width,44),GameLanguage.Text(
                "지시서를 쓸 때 파일 이름과 코드 심볼을 선택한 AI에 보내요. 프로젝트 수정에는 별도 승인이 필요해요.",
                "Drafting sends file names and code symbols to your AI. Project edits need separate approval."),14,Dim,wrap:true);
            ink.Text(new Rect(x,y+102,width,24),GameLanguage.Text("대상 프로젝트 폴더","Target project folder"),16,Ink,true);
            var root = new Rect(x,y+130,width,38);
            projectPath = SettingField("settings.workspace",root,projectPath,1600);
            EmptyHint("settings.workspace",root,projectPath,GameLanguage.Text("기존 폴더의 전체 경로","Full path to an existing folder"));
            ink.Text(new Rect(x,y+188,width,24),GameLanguage.Text("지시서 저장 폴더","Spec save folder"),16,Ink,true);
            var save = new Rect(x,y+216,width,38);
            specPath = SettingField("settings.specPath",save,specPath,1600);
            EmptyHint("settings.specPath",save,specPath,GameLanguage.Text("기본값 · 프로젝트 안의 .specs","Default · .specs inside the project"));
            ink.Text(new Rect(x,y+263,width,50),GameLanguage.Text(
                "저장을 누를 때만 폴더를 만들어요. 이름이 겹치면 번호를 붙여요.",
                "Save creates missing folders. If a name is taken, a number is added."),14,Dim,wrap:true);
            ink.Text(new Rect(x,box.yMax-116,width,47),projectNotice,14,Forest,wrap:true);
            if (Action("settings.applyProject",new Rect(x,box.yMax-61,width,40),
                GameLanguage.Text("이 폴더 사용하기","Use these folders"),!string.IsNullOrWhiteSpace(projectPath),primary:true))
                _ = ApplyProjectSettings();
            GUI.enabled = saved;
        }

        private async System.Threading.Tasks.Task ApplyProjectSettings()
        {
            if (IsBusy) return;
            working = "set-spec-folders";
            projectNotice = GameLanguage.Text("폴더 확인 중…","Checking folders…");
            try
            {
                var response = await GameBridge.CallAsync(new GameRequest { op=working, notebookId=notebookId,
                    workspacePath=projectPath, specSavePath=specPath });
                if (!this) return;
                if (!response.ok || response.settings == null) { projectNotice = response.error; return; }
                settings.workspacePath = projectPath = response.settings.workspacePath;
                settings.specSavePath = response.settings.specSavePath;
                settings.defaultSpecFolder = response.settings.defaultSpecFolder;
                projectNotice = GameLanguage.Text("이 공책에 폴더를 저장했어요.","Project folders saved for this notebook.");
            }
            catch (System.Exception ex) { if (this) projectNotice = ex.Message; }
            finally { working = null; }
        }

        private void DrawConnectionSettings(float width)
        {
            Fill(new Rect(0, 218, width, 1), Line);
            ink.Text(new Rect(0, 220, width*.45f, 27), GameLanguage.Text("AI 연결", "AI connection"), 17, Forest, true);
            bool activeReady = !BasicMode && settings.Profile(settings.active).connectionStatus == "ready";
            var mode = BasicMode ? GameLanguage.Text("기본 모드 이용 중", "Basic Mode active") :
                AiLabel(settings.active) + (activeReady ? GameLanguage.Text(" 연결됨", " connected") :
                    GameLanguage.Text(" 선택됨", " selected"));
            var state = new Rect(width-171, 222, 171, 22);
            var accent = BasicMode || activeReady ? Green : Amber;
            Fill(state, Color.Lerp(Paper, accent, .14f), 11);
            Dot(state.x+13, state.center.y, 3, accent);
            ink.Text(new Rect(state.x+17, state.y, state.width-22, state.height), mode, 13, Ink,
                bold:true, anchor:TextAnchor.MiddleCenter, sansOnly:true);

            float pair = (width - 6) / 2;
            ConnectionCard("claude", new Rect(0, 249, pair, 39));
            ConnectionCard("codex", new Rect(pair+6, 249, pair, 39));
            float guideWidth = Mathf.Min(165, width*.36f);
            var basic = new Rect(0, 295, width-guideWidth-6, 34);
            var guide = new Rect(width-guideWidth, 295, guideWidth, 34);
            if (Action("settings.basic", basic, GameLanguage.Text("기본 모드로 바로 시작하기", "Start in Basic Mode"), primary:true))
                _ = ApplySettings(false, true);
            if (Action("settings.basic.help", guide, GameLanguage.Text("기본 모드 안내", "About Basic Mode"), selected:basicGuideOpen))
                basicGuideOpen = !basicGuideOpen;
            bool showTip = basicGuideOpen || guide.Contains(Event.current.mousePosition) || basic.Contains(Event.current.mousePosition);
            var hint = new Rect(0, 331, width, 33);
            if (showTip)
            {
                Fill(hint, Color.Lerp(Paper, Green, .13f), 6);
                ink.Text(new Rect(9,331,width-18,16),GameLanguage.Text(
                    "그림 분석과 대화는 이 PC에서 처리해요.", "Picture analysis and chat run on this PC."), 12, Ink, false);
                ink.Text(new Rect(9,347,width-18,16),GameLanguage.Text(
                    "기존 버디와 저장한 AI 설정은 그대로예요.", "Your buddy and saved AI settings stay intact."), 12, Ink, false);
            }
            else
            {
                ink.Text(Inset(hint, 2), GameLanguage.Text(
                    "AI 설치나 로그인 없이 버디를 만들고 대화하고 모험할 수 있어요.",
                    "Create a buddy, chat and explore without AI tools or sign-in."), 12, Ink, false, wrap:true);
            }

            float left = Mathf.Min(135, width*.34f);
            ink.Text(new Rect(1, 366, left-3, 30), GameLanguage.Text("모델 ID", "Model ID"), 13, Ink, true);
            var model = new Rect(left, 366, width-left, 30);
            settingsModel = SettingField("settings.model", model, settingsModel, 100);
            EmptyHint("settings.model", model, settingsModel, GameLanguage.Text("CLI 기본 모델", "CLI default model"));
            ink.Text(new Rect(1, 400, left-3, 30), GameLanguage.Text("CLI 실행 경로", "CLI executable"), 13, Ink, true);
            var path = new Rect(left, 400, width-left, 30);
            settingsPath = SettingField("settings.path", path, settingsPath, 2000);
            EmptyHint("settings.path", path, settingsPath, GameLanguage.Text("자동 탐지", "Detect automatically"));
            if (Action("settings.check", new Rect(0, 436, pair, 34), GameLanguage.Text("연결 확인", "Check connection")))
                _ = ApplySettings(true);
            if (Action("settings.save", new Rect(pair+6, 436, pair, 34), GameLanguage.Text("이 AI 사용하기", "Use this AI"),
                primary:ProfileStatus(settingsProvider) == "ready")) _ = ApplySettings(false);
            ink.Text(new Rect(0, 472, width, 43), settingsStatus, 13, Dim, wrap:true);
        }

        private void EmptyHint(string id, Rect field, string value, string hint)
        {
            if (string.IsNullOrEmpty(value) && GUI.GetNameOfFocusedControl() != id)
                ink.Text(new Rect(field.x+9, field.y, field.width-18, field.height), hint, 13, Dim);
        }

        private void ConnectionCard(string key, Rect card)
        {
            string id = "settings." + key;
            string state = ProfileStatus(key);
            string label = ConnectionStatusText(state);
            Register(id, card);
            var provider = key == "codex" ? "Codex CLI" : AiLabel(key);
            ObserveButtonLabel(id, provider + " · " + label);
            bool selected = settingsProvider == key;
            bool hover = card.Contains(Event.current.mousePosition) && GUI.enabled;
            using var motion = motions.Button(id, card, GUI.enabled);
            Frame(card, selected || hover ? Green : Line, hover ? NotebookTheme.Current.Hover : selected ? Mint : Snow, 7,
                selected ? 1.8f : 1);
            Color accent = state == "ready" ? Green : state == "signed-out" || state == "error" ? Amber : Dim;
            bool compact = card.width < 211;
            var title = compact ? new Rect(card.x+8,card.y+1,card.width-16,18) :
                new Rect(card.x+10,card.y,card.width*.48f,card.height);
            ink.Text(title, provider, compact ? 12 : 14, Ink, bold:true, sansOnly:true);
            float badgeWidth = compact ? card.width-16 : Mathf.Min(card.width*.5f, 125);
            var badge = new Rect(card.xMax-badgeWidth-8, compact ? card.y+19 : card.y+8, badgeWidth, compact ? 17 : 23);
            Fill(badge, Color.Lerp(Paper, accent, .14f), badge.height*.5f);
            Dot(badge.x+9, badge.center.y, 3f, accent);
            ink.Text(new Rect(badge.x+13, badge.y, badge.width-16, badge.height), label, compact ? 11 : 12,
                Ink, bold:true, anchor:TextAnchor.MiddleCenter, sansOnly:true);
            GUI.SetNextControlName(id);
            if ((BookButton(card) || HudProbePressed(id, GUI.enabled)) && !selected) EditProfile(key);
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
