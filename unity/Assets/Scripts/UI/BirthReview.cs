using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private void DrawPreview(Rect board)
        {
            Frame(board, DarkLine, Paper, 12);
            ink.Text(new Rect(board.x + 19, board.y + 12, board.width - 38, 31), GameLanguage.Text("3D 미리보기", "3D Preview"), 17, Forest, true);
            ink.Text(new Rect(board.xMax - 160, board.y + 12, 140, 31),
                GameLanguage.Text("좌우로 끌어 회전", "Drag to rotate"), 12, Dim, anchor:TextAnchor.MiddleRight);
            Rect stage = new Rect(board.x + 12, board.y + 50, board.width - 24, board.height - 62);
            if (!studioPaper) studioPaper = MakeStudioPaper();
            GUI.DrawTexture(stage, studioPaper, ScaleMode.StretchToFill, false);
            float thumb = Mathf.Min(112, board.width * 0.20f);
            float modelSize = Mathf.Min(stage.width - thumb * 0.58f, stage.height - 6);
            Rect pose = new Rect(stage.center.x - modelSize/2 + thumb*0.21f, stage.center.y - modelSize/2 - 6,
                modelSize, modelSize);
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
            Fill(new Rect(card.x + 2, card.y + 3, card.width, card.height), Hex("A9B6A0"), 2);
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
            Color cream = Hex("FFF4DB"), edge = Hex("E6CDAF"), floor = Hex("E5C5A9");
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
            ink.Text(new Rect(x, area.y + 14, w, 32), GameLanguage.Text("동료 정보", "Buddy Details"), 20, Forest, true);
            if (record.canRemap && Action("draft.redraw", new Rect(area.xMax-160,area.y+12,138,33),
                    GameLanguage.Text("AI로 SD 만들기", "Create SD with AI"), !IsBusy))
                _ = Request(new GameRequest { op="refresh-design", draftId=record.draftId });
            ink.Text(new Rect(x, area.y + 61, w, 25), GameLanguage.Text("이름", "Name"), 14, Ink, true);
            Rect box = new Rect(x, area.y + 90, w, 46);
            bool focused = GUI.GetNameOfFocusedControl() == "name";
            Frame(box, focused ? Green : DarkLine, Color.white, 6, focused ? 2f : 1f);
            var field = ink.Style(18);
            field.normal.textColor = Ink;
            field.focused.textColor = Ink;
            Register("name", box);
            GUI.SetNextControlName("name");
            Rect fieldArea = new Rect(box.x + 12, box.y + 1, box.width - 24, box.height - 2);
            chosenName = GUI.TextField(fieldArea, chosenName, 80, field);
            if (!focused && chosenName.Length == 0) ink.Text(fieldArea, GameLanguage.Text("동료의 이름", "Your buddy's name"), 16, Dim);
            Fill(new Rect(x, area.y + 159, w, 1), Line);
            ink.Text(new Rect(x, area.y + 171, w, 30), GameLanguage.Text("그림에서 읽은 특징", "Traits from Your Drawing"), 16, Ink, true);
            ink.Text(new Rect(x, area.y + 202, w, 24), GameLanguage.Text("화살표로 종족과 속성을 선택하세요.", "Use the arrows to change species and element."), 13, Dim);
            speciesIndex = Selector("species", GameLanguage.Text("종족", "Species"), SpeciesNames, speciesIndex, new Rect(x, area.y + 238, w, 44));
            elementIndex = Selector("element", GameLanguage.Text("속성", "Element"), ElementNames, elementIndex, new Rect(x, area.y + 292, w, 44));

            bool hasName = !string.IsNullOrWhiteSpace(chosenName);
            Rect submit = new Rect(x, area.yMax - 66, w, 46);
            if (record.needsAiDesign)
            {
                ink.Text(new Rect(x, submit.y - 51, w, 41), GameLanguage.Text(
                    "저장된 원본 그림을 활성 AI에 보내 새 3D 도안을 받으세요.",
                    "Send your saved original to your active AI for a new 3D design."), 13, Dim, wrap:true);
                if (Action("draft.redraw", submit, IsBusy ? GameLanguage.Text("AI가 그리는 중…", "AI is drawing…")
                        : GameLanguage.Text("AI로 다시 그리기", "Redraw with AI"), !IsBusy, primary:true))
                    _ = Request(new GameRequest { op = "refresh-design", draftId = record.draftId });
                return;
            }
            ink.Text(new Rect(x, submit.y - 51, w, 41), hasName ? GameLanguage.Text("확정한 동료와 함께 은신처로 이동해요.", "Confirm to visit your new buddy's hideout.") :
                GameLanguage.Text("동료에게 이름을 지어 주세요.", "Give your buddy a name."), 13, Dim, wrap:true);
            if (Action("confirm", submit, working == "birth" ? GameLanguage.Text("탄생 기록 저장 중…", "Saving birth record…") : GameLanguage.Text("탄생 확정하기", "Welcome My Buddy"), hasName, primary:true))
            {
                GUI.FocusControl(null);
                _ = Request(new GameRequest { op = "birth", draftId = record.draftId, name = chosenName.Trim(),
                    species = Species[speciesIndex], element = Elements[elementIndex] });
            }
        }

        private int Selector(string id, string caption, string[] options, int selected, Rect area)
        {
            float labelWidth = GameLanguage.English ? 68 : 51;
            ink.Text(new Rect(area.x, area.y, labelWidth - 2, area.height), caption, 14, Ink, true);
            Rect control = new Rect(area.x + labelWidth, area.y, area.width - labelWidth, area.height);
            Frame(control, Line, Color.white, 6);
            Rect prev = new Rect(control.x + 2, control.y + 2, 37, control.height - 4);
            Rect next = new Rect(control.xMax - 39, control.y + 2, 37, control.height - 4);
            if (prev.Contains(Event.current.mousePosition)) Fill(prev, Mint, 4);
            if (next.Contains(Event.current.mousePosition)) Fill(next, Mint, 4);
            Arrow(prev.center.x, prev.center.y, -1, Green);
            Arrow(next.center.x, next.center.y, 1, Green);
            if (id == "element") Dot(control.center.x - 37, control.center.y, 5, ElementColors[selected]);
            ink.Text(control, options[selected], 16, Ink, true, anchor:TextAnchor.MiddleCenter);
            Register(id + ".prev", prev);
            Register(id + ".next", next);
            if (BookButton(prev)) selected = (selected + options.Length - 1) % options.Length;
            if (BookButton(next)) selected = (selected + 1) % options.Length;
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
            Frame(dialog, DarkLine, Paper, 12);
            float x = dialog.x + 24, w = width - 48;
            ink.Text(new Rect(x, dialog.y + 18, w, 36), GameLanguage.Text("공책을 초기화할까요?", "Start a fresh notebook?"), 23, Forest, true);
            ink.Text(new Rect(x, dialog.y + 65, w, 57),
                GameLanguage.Text("현재 버디와 원본 그림, 3D 도안, 진행 상태를 이 PC에 백업한 뒤 빈 공책을 엽니다.", "Your buddy, original drawing, 3D design and progress will be backed up on this PC before a new notebook opens."), 16, Ink, wrap:true);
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
            float pad = narrow ? 12f : 22f;
            float infoWidth = Mathf.Min(vw - 175, GameLanguage.English ? 320 : 283);
            homeInfo = new Rect(pad, pad, infoWidth, 82);
            Fill(homeInfo, new Color(0.12f, 0.20f, 0.16f, 0.94f), 11);
            Mark(homeInfo.x + 14, homeInfo.y + 18, 1.6f, Amber);
            ink.Text(new Rect(homeInfo.x + 49, homeInfo.y + 5, infoWidth - 59, 30), GameLanguage.Text($"{record.name}의 은신처", $"{record.name}'s Hideout"),
                17, Paper, true);
            bool inside = world != null && world.Zone == "room";
            var state = record.care;
            string place = inside ? GameLanguage.Text("책 속의 방", "Book Room") : GameLanguage.Text("책마당", "Bookyard");
            if (world && world.InVillage) place=GameLanguage.Text("아틀리에 마을","Atelier Village");
            string status = state == null ? place : GameLanguage.Text($"{place}   ·   포만 {state.fullness}   친밀 {state.bond}", $"{place} · Fullness {state.fullness} · Bond {state.bond}");
            ink.Text(new Rect(homeInfo.x + 49, homeInfo.y + 33, infoWidth - 59, 20), status,
                13, Hex("D4DFCE"));
            ink.Text(new Rect(homeInfo.x + 49, homeInfo.y + 54, infoWidth - 59, 21), CoinCaption(), 14, Amber, true);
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
            homeDoor = new Rect(vw - pad - 139, pad, 139, 43);
            homeSettings = new Rect(homeDoor.x, homeDoor.yMax + 6, homeDoor.width, 33);
            if (Action("settings.open", homeSettings, GameLanguage.Text("활성 AI 설정", "AI Settings"), InteractionFree)) OpenSettings();
            homeReset = new Rect(homeSettings.x, homeSettings.yMax + 6, homeSettings.width, 33);
            if (Action("reset.open", homeReset, GameLanguage.Text("새 버디 만들기", "New Buddy"), InteractionFree)) OpenReset();
            if (Action("door", homeDoor, inside ? GameLanguage.Text("마당으로 나가기", "Go to the Yard") : GameLanguage.Text("현관으로 가기", "Go to the Door"), InteractionFree, primary:true) && world != null)
                world.UseDoor();
            DrawDesktopButton();
            DrawAdventureButton();
            homeLanguage = new Rect(adventureButton.x, adventureButton.yMax + 6, adventureButton.width, 31);
            DrawLanguageToggle("language.toggle", homeLanguage);
            DrawHousingButton();
            DrawWorkButton();
            DrawCareDesk(pad);
        }
    }
}
