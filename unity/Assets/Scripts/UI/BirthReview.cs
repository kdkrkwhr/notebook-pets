using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private void DrawPreview(Rect board)
        {
            Frame(board, DarkLine, Paper, 5);
            ink.Text(new Rect(board.x + 15, board.y + 12, board.width*.34f, 31), GameLanguage.Text("3D 미리보기", "3D Preview"), 17, Forest, true);
            ink.Text(new Rect(board.xMax - 137, board.y + 12, 124, 31),
                GameLanguage.Text("좌우로 끌어 회전", "Drag to rotate"), 12, Dim, anchor:TextAnchor.MiddleRight);
            if (Action("preview.compare",new Rect(board.center.x-55,board.y+9,110,33),
                GameLanguage.Text("원본 비교","Compare"),selected:compareSource)) compareSource=!compareSource;
            Rect stage = new Rect(board.x + 12, board.y + 50, board.width - 24, board.height - 62);
            if (!studioPaper) studioPaper = MakeStudioPaper();
            GUI.DrawTexture(stage, studioPaper, ScaleMode.StretchToFill, false);
            float thumb = Mathf.Min(112, board.width * 0.20f);
            float modelSize = Mathf.Min(stage.width - thumb * 0.58f, stage.height - 6);
            Rect pose = new Rect(stage.center.x - modelSize/2 + thumb*0.21f, stage.center.y - modelSize/2 - 6,
                modelSize, modelSize);
            if (compareSource)
            {
                thumb = Mathf.Min(stage.width*.46f,stage.height-44);
                modelSize = Mathf.Min(stage.width-thumb-12,stage.height-8);
                pose = new Rect(stage.xMax-modelSize,stage.center.y-modelSize*.5f,modelSize,modelSize);
            }
            if (model != null)
            {
                Register("preview.orbit", pose);
                var e = Event.current;
                int id = GUIUtility.GetControlID("preview.orbit".GetHashCode(), FocusType.Passive, pose);
                switch (e.GetTypeForControl(id))
                {
                    case EventType.MouseDown when GUI.enabled && e.button == 0 && pose.Contains(e.mousePosition):
                        GUIUtility.hotControl = previewDrag = id;
                        previewPointerX = e.mousePosition.x;
                        e.Use();
                        break;
                    case EventType.MouseDrag when GUIUtility.hotControl == id:
                        float dx = e.mousePosition.x - previewPointerX;
                        previewPointerX = e.mousePosition.x;
                        previewYaw = Mathf.Repeat(previewYaw + dx * 360f / Mathf.Max(1f, pose.width), 360f);
                        e.Use();
                        break;
                    case EventType.MouseUp when GUIUtility.hotControl == id:
                        GUIUtility.hotControl = previewDrag = 0;
                        e.Use();
                        break;
                    case EventType.Repaint:
                        RefreshPreview();
                        if (model != null) GUI.DrawTexture(pose, model, ScaleMode.ScaleToFit, true);
                        break;
                }
            }
            else
            {
                Rect retry = new Rect(stage.center.x - 109, stage.center.y - 20, 218, 40);
                if (Action("preview.retry", retry, IsBusy ? GameLanguage.Text("미리보기 여는 중…", "Opening preview…") : GameLanguage.Text("3D 미리보기 다시 열기", "Reopen 3D Preview"))) _ = RetryPreview();
                if (!string.IsNullOrEmpty(previewError))
                    ink.Text(new Rect(stage.x + 20, retry.yMax + 5, stage.width - 40, 48), previewError, 12, Dim,
                        anchor:TextAnchor.UpperCenter, wrap:true);
            }
            Rect card = new Rect(board.x + 18, board.yMax - thumb - 47, thumb + 12, thumb + 30);
            if (compareSource) card.center = new Vector2(stage.x+thumb*.5f+7,stage.center.y);
            Fill(new Rect(card.x + 2, card.y + 3, card.width, card.height), Line, 2);
            Frame(card, Line, Paper, 2);
            Rect src = new Rect(card.x + 6, card.y + 6, thumb, thumb);
            Fill(src, Color.white);
            if (original != null) GUI.DrawTexture(src, original, ScaleMode.ScaleToFit, true);
            ink.Text(new Rect(card.x, src.yMax, card.width, 23), GameLanguage.Text("원본 그림", "Original"), 12, Dim, true, anchor:TextAnchor.MiddleCenter);
            Tape(card.center.x - 17, card.y - 5, 34, 10, -7);
        }

        private static Texture2D MakeStudioPaper()
        {
            const int width = 96, height = 80;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false) {
                name = "Studio paper", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var colors = new Color32[width * height];
            var theme = NotebookTheme.Current;
            Color cream = theme.Surface, edge = theme.Page, floor = theme.Grid;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = x / (width - 1f), v = y / (height - 1f);
                float falloff = new Vector2((u - .48f) * 1.25f, (v - .61f) * .9f).sqrMagnitude;
                Color wall = Color.Lerp(cream, edge, Mathf.Clamp01(falloff * 2f));
                colors[y * width + x] = Color.Lerp(wall, floor, (1f - Mathf.SmoothStep(0f, 1f, v / .38f)) * .68f);
            }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            return texture;
        }

        private void DrawReview(Rect area)
        {
            Frame(area, Line, Paper, 12);
            float x = area.x + 22, w = area.width - 44;
            if (canFit && fittingOpen) { DrawFitting(area); return; }
            ink.Text(new Rect(x, area.y + 14, w, 32), GameLanguage.Text("동료 정보", "Buddy Details"), 20, Forest, true);
            if (canFit && Action("fit.open",new Rect(x,area.y+169,w,35),
                GameLanguage.Text(record.mapperVersion > 0 ? "기본 도안 다듬기" : "AI 도안 다듬기",
                                  record.mapperVersion > 0 ? "Adjust basic design" : "Adjust AI design")))
            {
                fittingOpen=true;
                GUI.FocusControl(null);
            }
            if (record.canRemap && (!BasicMode || record.mapperVersion==1) && Action("draft.redraw", new Rect(area.xMax-160,area.y+12,138,33),
                    BasicMode ? GameLanguage.Text("새 도안 적용","Refit drawing") : GameLanguage.Text("AI로 SD 만들기", "Create SD with AI"), !IsBusy))
                _ = Request(new GameRequest { op="refresh-design", draftId=record.draftId });
            ink.Text(new Rect(x, area.y + 61, w, 25), GameLanguage.Text("이름", "Name"), 14, Ink, true);
            Rect box = new Rect(x, area.y + 90, w, 46);
            bool focused = GUI.GetNameOfFocusedControl() == "name";
            Frame(box, focused ? Green : DarkLine, Snow, 5, focused ? 2f : 1f);
            var field = ink.Style(18);
            field.normal.textColor = Ink;
            field.focused.textColor = Ink;
            Register("name", box);
            GUI.SetNextControlName("name");
            Rect fieldArea = new Rect(box.x + 12, box.y + 1, box.width - 24, box.height - 2);
            chosenName = GUI.TextField(fieldArea, chosenName, 80, field);
            if (!focused && chosenName.Length == 0) ink.Text(fieldArea, GameLanguage.Text("동료의 이름", "Your buddy's name"), 16, Dim);
            Fill(new Rect(x, area.y + 159, w, 1), Line);
            if (!canFit) ink.Text(new Rect(x, area.y + 171, w, 30), record.mapperVersion > 0 ? GameLanguage.Text("기본 모드 도안","Basic mode design") :
                GameLanguage.Text("그림에서 읽은 특징", "Traits from Your Drawing"), 16, Ink, true);
            Rect submit = new Rect(x, area.yMax - 66, w, 46);
            Rect hint = new Rect(x, submit.y - 49, w, 41);
            bool showFooter = hint.y >= area.y + 340;
            bool hasName = !string.IsNullOrWhiteSpace(chosenName);
            string note = record.needsAiDesign
                ? (BasicMode ? GameLanguage.Text("저장된 원본으로 새 기본 도안을 만들 수 있어요.", "Make a basic design from your saved drawing.")
                    : GameLanguage.Text("저장된 원본 그림을 AI로 다시 그릴 수 있어요.", "Redraw your saved picture with AI."))
                : hasName ? GameLanguage.Text("확정한 동료와 함께 은신처로 이동해요.", "Confirm to visit your new buddy's hideout.")
                    : GameLanguage.Text("동료에게 이름을 지어 주세요.", "Give your buddy a name.");
            string selectorHint = GameLanguage.Text("화살표로 종족과 속성을 선택하세요.", "Use the arrows to change species and element.");
            ink.Text(new Rect(x, area.y + 202, w, 32), showFooter || (hasName && !record.needsAiDesign) ? selectorHint : note, 13, Dim, wrap:true);
            speciesIndex = Selector("species", GameLanguage.Text("종족", "Species"), SpeciesNames, speciesIndex, new Rect(x, area.y + 238, w, 44));
            elementIndex = Selector("element", GameLanguage.Text("속성", "Element"), ElementNames, elementIndex, new Rect(x, area.y + 292, w, 44));

            if (showFooter) ink.Text(hint, note, 13, Dim, wrap:true);
            if (record.needsAiDesign)
            {
                if (Action("draft.redraw", submit, BasicMode ? GameLanguage.Text("기본 도안으로 다시 그리기","Redraw in Basic Mode") : IsBusy ? GameLanguage.Text("AI가 그리는 중…", "AI is drawing…")
                        : GameLanguage.Text("AI로 다시 그리기", "Redraw with AI"), !IsBusy, primary:true))
                    _ = Request(new GameRequest { op = "refresh-design", draftId = record.draftId });
                return;
            }
            if (Action("confirm", submit, working == "birth" ? GameLanguage.Text("탄생 기록 저장 중…", "Saving birth record…") : GameLanguage.Text("탄생 확정하기", "Welcome My Buddy"), hasName, primary:true))
            {
                GUI.FocusControl(null);
                _ = Request(new GameRequest { op = "birth", draftId = record.draftId, name = chosenName.Trim(),
                    species = Species[speciesIndex], element = Elements[elementIndex], appearanceTuning = appearanceTuning });
            }
        }

        private int Selector(string id, string caption, string[] options, int selected, Rect area, int offset=0)
        {
            float labelWidth = GameLanguage.English ? 68 : 51;
            ink.Text(new Rect(area.x, area.y, labelWidth - 2, area.height), caption, 14, Ink, true);
            Rect control = new Rect(area.x + labelWidth, area.y, area.width - labelWidth, area.height);
            Frame(control, Line, Snow, 5);
            Rect prev = new Rect(control.x + 2, control.y + 2, 37, control.height - 4);
            Rect next = new Rect(control.xMax - 39, control.y + 2, 37, control.height - 4);
            if (prev.Contains(Event.current.mousePosition)) Fill(prev, Mint, 4);
            if (next.Contains(Event.current.mousePosition)) Fill(next, Mint, 4);
            using (motions.Button(id + ".prev", prev, true)) Arrow(prev.center.x, prev.center.y, -1, Green);
            using (motions.Button(id + ".next", next, true)) Arrow(next.center.x, next.center.y, 1, Green);
            if (id == "element") Dot(control.center.x - 37, control.center.y, 5, ElementColors[selected]);
            int count=options.Length-offset;
            ink.Text(control, options[selected+offset], 16, Ink, true, anchor:TextAnchor.MiddleCenter);
            Register(id + ".prev", prev);
            Register(id + ".next", next);
            if (BookButton(prev) || HudProbePressed(id + ".prev", GUI.enabled)) selected = (selected + count - 1) % count;
            if (BookButton(next) || HudProbePressed(id + ".next", GUI.enabled)) selected = (selected + 1) % count;
            return selected;
        }

        private void OpenReset()
        {
            GUI.FocusControl(null);
            resetOpen = true;
        }

        private void DrawResetDialog()
        {
            Fill(new Rect(0, 0, vw, vh), new Color(0.08f, 0.15f, 0.12f, 0.65f));
            float width = Mathf.Min(vw - 36, 510);
            Rect dialog = new Rect((vw - width) / 2, (vh - 280) / 2, width, 280);
            using var motion = motions.Panel("reset.panel", dialog);
            Frame(dialog, DarkLine, Paper, 5);
            float x = dialog.x + 24, w = width - 48;
            ink.Text(new Rect(x, dialog.y + 18, w, 36), GameLanguage.Text("공책을 초기화할까요?", "Start a fresh notebook?"), 23, Forest, true);
            ink.Text(new Rect(x, dialog.y + 65, w, 57),
                GameLanguage.Text("현재 버디는 백업에 보관되고 새 그림으로 시작합니다. 진행할까요?", "Your current buddy will be backed up and you’ll start a new drawing. Continue?"), 16, Ink, wrap:true);
            ink.Text(new Rect(x, dialog.y + 126, w, 75),
                GameLanguage.Text("최근 백업 3개를 보관하며, 네 번째부터 가장 오래된 자동 백업을 지웁니다. AI 설정은 유지되어 같은 그림으로도 다시 생성할 수 있어요.", "The three most recent backups are kept. Each new backup replaces the oldest. Your AI settings are kept, so you can use the same drawing again."),
                14, Dim, wrap:true);
            float half = (w - 10) / 2;
            bool previous = GUI.enabled;
            GUI.enabled = !IsBusy;
            if (Action("reset.cancel", new Rect(x, dialog.yMax - 64, half, 42), GameLanguage.Text("취소", "Cancel"))) resetOpen = false;
            if (Action("reset.confirm", new Rect(x + half + 10, dialog.yMax - 64, half, 42),
                IsBusy ? GameLanguage.Text("공책 백업 중…", "Backing up…") : GameLanguage.Text("백업하고 초기화", "Back Up and Reset"), primary:true))
                _ = Request(new GameRequest { op = "reset", draftId = record.draftId, expectedPhase = phase });
            if (!IsBusy && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                resetOpen = false;
                Event.current.Use();
            }
            GUI.enabled = previous;
        }

        private void DrawHome()
        {
            float pad = narrow ? 9 : 16;
            string door = world.Visiting ? GameLanguage.Text("돌아가기","Return") : world.Zone == "room" ? GameLanguage.Text("마당","Yard") : GameLanguage.Text("실내","Cabin");
            float journalWidth = DockWidth(GameLanguage.Text("수첩","Journal"));
            float desktopWidth = DockWidth(GameLanguage.Text("바탕화면","Desktop"));
            float doorWidth = DockWidth(door);
            float dockWidth = journalWidth + desktopWidth + doorWidth + 48;
            float infoWidth = Mathf.Min(232, vw-dockWidth-3*pad);
            homeInfo = new Rect(pad,pad,infoWidth,45);
            hudTooltip = null;
            HudPanel(homeInfo);
            var name = GameLanguage.Text($"{record.name}의 은신처", $"{record.name}’s hideout");
            var label = new Rect(pad+11, pad+1, infoWidth-79, 22);
            buttonCaption.text = name;
            float titleWidth = ink.Style(28, true, sansOnly:true).CalcSize(buttonCaption).x*.5f;
            if (titleWidth > label.width) HoverHint(label, name);
            ink.HudText(label, name, titleWidth > label.width ? 12 : 14, Hud.Text);
            float coinX = homeInfo.xMax-61;
            var coinBounds = new Rect(coinX-5, pad+9, 59, 25);
            coinBadge.Sync(coinTarget < 0 ? 0 : coinTarget);
            using (new AtelierMotion.Scope(coinBounds.center, coinBadge.Gained ? AtelierMotion.Bounce(coinBadge.Age, .16f) : 1f))
            {
                Frame(coinBounds, Hud.Inlay, Hud.Well, 12, 1);
                Icon(new Rect(coinX-2,pad+12,19,19),HudIcon.Coin);
                string amount = Mathf.RoundToInt(shownCoins).ToString();
                ink.HudText(new Rect(coinX+17,pad+9,35,24), amount, amount.Length > 4 ? 10 : 13,
                    Hud.Gold, anchor:TextAnchor.MiddleCenter);
                BadgeGlint(coinBounds, coinBadge);
            }
            HoverHint(coinBounds,CoinCaption());
            Gauge(pad+10,pad+23,HudIcon.Meal,record.care?.fullness ?? 0,Green,GameLanguage.Text("포만","Fullness"));
            Gauge(pad+80,pad+23,HudIcon.Heart,record.care?.bond ?? 0,Amber,GameLanguage.Text("친밀","Bond"));
            homeSaveError = Rect.zero;
            string saveError = GameBridge.PositionError;
            if (!string.IsNullOrWhiteSpace(saveError))
            {
                float warningWidth = Mathf.Min(vw - pad*2, 360);
                float textHeight = ink.Style(13, wrap:true).CalcHeight(new GUIContent(saveError), warningWidth - 26);
                homeSaveError = new Rect(pad, homeInfo.yMax + 7, warningWidth, textHeight + 42);
                Frame(homeSaveError, Amber, Paper, 8);
                ink.Text(new Rect(pad + 12, homeSaveError.y + 4, warningWidth - 24, 24), GameLanguage.Text("위치 저장 대기", "Position Save Pending"), 14, Forest, true);
                ink.Text(new Rect(pad + 12, homeSaveError.y + 29, warningWidth - 24, textHeight + 6), saveError,
                    13, Dim, wrap:true);
            }
            float dockX = vw-pad-dockWidth;
            adventureButton = new Rect(dockX,pad,journalWidth,36);
            desktopButton = new Rect(adventureButton.xMax+4,pad,desktopWidth,36);
            homeDoor = new Rect(desktopButton.xMax+4,pad,doorWidth,36);
            homeSettings = new Rect(homeDoor.xMax+4,pad,36,36);
            DrawAdventureButton();
            DrawDesktopButton();
            if (HudButton("door",homeDoor,HudIcon.Door,narrow ? "" : door,door,InteractionFree)) world.UseDoor();
            if (HudButton("settings.open",homeSettings,HudIcon.Settings,"",GameLanguage.Text("설정","Settings"),InteractionFree)) OpenSettings();
            DrawHousingButton();
            DrawCareDesk(pad);
            DrawLifeDock();
            DrawHudTooltip();
        }
    }
}
