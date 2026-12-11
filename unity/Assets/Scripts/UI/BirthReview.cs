using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private void DrawPreview(Rect board)
        {
            Frame(board, DarkLine, Hex("D8E2CE"), 12);
            ink.Text(new Rect(board.x + 19, board.y + 12, board.width - 38, 31), "3D 미리보기", 17, Forest, true);
            Rect stage = new Rect(board.x + 12, board.y + 50, board.width - 24, board.height - 62);
            DrawGraphPaper(stage, Hex("CFDBC6"), 23);
            float thumb = Mathf.Min(112, board.width * 0.20f);
            float modelSize = Mathf.Min(stage.width - thumb * 0.58f, stage.height - 6);
            Rect pose = new Rect(stage.center.x - modelSize/2 + thumb*0.21f, stage.center.y - modelSize/2 - 6,
                modelSize, modelSize);
            if (model != null)
                GUI.DrawTexture(pose, model, ScaleMode.ScaleToFit, true);
            else
            {
                Rect retry = new Rect(stage.center.x - 109, stage.center.y - 20, 218, 40);
                if (Action("preview.retry", retry, IsBusy ? "미리보기 여는 중…" : "3D 미리보기 다시 열기")) _ = RetryPreview();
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
            ink.Text(new Rect(card.x, src.yMax, card.width, 23), "원본 그림", 12, Dim, true, anchor:TextAnchor.MiddleCenter);
            Tape(card.center.x - 17, card.y - 5, 34, 10, -7);
        }

        private void DrawReview(Rect area)
        {
            Frame(area, Line, Paper, 12);
            float x = area.x + 22, w = area.width - 44;
            ink.Text(new Rect(x, area.y + 14, w, 32), "동료 정보", 20, Forest, true);
            ink.Text(new Rect(x, area.y + 61, w, 25), "이름", 14, Ink, true);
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
            if (!focused && chosenName.Length == 0) ink.Text(fieldArea, "동료의 이름", 16, Dim);
            Fill(new Rect(x, area.y + 159, w, 1), Line);
            ink.Text(new Rect(x, area.y + 171, w, 30), "그림에서 읽은 특징", 16, Ink, true);
            ink.Text(new Rect(x, area.y + 202, w, 24), "화살표로 종족과 속성을 바꿀 수 있어요.", 13, Dim);
            speciesIndex = Selector("species", "종족", SpeciesKr, speciesIndex, new Rect(x, area.y + 238, w, 44));
            elementIndex = Selector("element", "속성", ElementsKr, elementIndex, new Rect(x, area.y + 292, w, 44));

            bool hasName = !string.IsNullOrWhiteSpace(chosenName);
            Rect submit = new Rect(x, area.yMax - 66, w, 46);
            ink.Text(new Rect(x, submit.y - 51, w, 41), hasName ? "확정한 동료와 함께 은신처로 이동해요." :
                "동료에게 이름을 지어 주세요.", 13, Dim, wrap:true);
            if (Action("confirm", submit, working == "birth" ? "탄생 기록 저장 중…" : "탄생 확정하기", hasName, primary:true))
            {
                GUI.FocusControl(null);
                _ = Request(new GameRequest { op = "birth", draftId = record.draftId, name = chosenName.Trim(),
                    species = Species[speciesIndex], element = Elements[elementIndex] });
            }
        }

        private int Selector(string id, string caption, string[] options, int selected, Rect area)
        {
            ink.Text(new Rect(area.x, area.y, 49, area.height), caption, 14, Ink, true);
            Rect control = new Rect(area.x + 51, area.y, area.width - 51, area.height);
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
            if (GUI.Button(prev, GUIContent.none, GUIStyle.none)) selected = (selected + options.Length - 1) % options.Length;
            if (GUI.Button(next, GUIContent.none, GUIStyle.none)) selected = (selected + 1) % options.Length;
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
            ink.Text(new Rect(x, dialog.y + 18, w, 36), "공책을 초기화할까요?", 23, Forest, true);
            ink.Text(new Rect(x, dialog.y + 65, w, 57),
                "현재 버디와 원본 그림, 3D 도안, 진행 상태를 이 PC에 백업한 뒤 빈 공책을 엽니다.", 16, Ink, wrap:true);
            ink.Text(new Rect(x, dialog.y + 126, w, 75),
                "최근 백업 3개를 보관하며, 네 번째부터 가장 오래된 자동 백업을 지웁니다. AI 설정은 유지되어 같은 그림으로도 다시 생성할 수 있어요.",
                14, Dim, wrap:true);
            float half = (w - 10) / 2;
            bool previous = GUI.enabled;
            GUI.enabled = !IsBusy;
            if (Action("reset.cancel", new Rect(x, dialog.yMax - 64, half, 42), "취소")) resetOpen = false;
            if (Action("reset.confirm", new Rect(x + half + 10, dialog.yMax - 64, half, 42),
                IsBusy ? "공책 백업 중…" : "백업하고 초기화", primary:true))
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
            float infoWidth = Mathf.Min(vw - 175, 283);
            homeInfo = new Rect(pad, pad, infoWidth, 61);
            Fill(homeInfo, new Color(0.12f, 0.20f, 0.16f, 0.94f), 11);
            Mark(homeInfo.x + 14, homeInfo.y + 18, 1.6f, Amber);
            ink.Text(new Rect(homeInfo.x + 49, homeInfo.y + 5, infoWidth - 59, 30), record.name + "의 은신처",
                17, Paper, true);
            bool inside = world != null && world.Zone == "room";
            var state = record.care;
            string place = inside ? "책 속의 방" : "책마당";
            string status = state == null ? place : $"{place}   ·   포만 {state.fullness}   친밀 {state.bond}";
            ink.Text(new Rect(homeInfo.x + 49, homeInfo.y + 33, infoWidth - 59, 20), status,
                13, Hex("D4DFCE"));
            homeSaveError = Rect.zero;
            string saveError = GameBridge.PositionError;
            if (!string.IsNullOrWhiteSpace(saveError))
            {
                float warningWidth = Mathf.Min(vw - pad*2, 360);
                float textHeight = ink.Style(13, wrap:true).CalcHeight(new GUIContent(saveError), warningWidth - 26);
                homeSaveError = new Rect(pad, homeInfo.yMax + 7, warningWidth, textHeight + 42);
                Frame(homeSaveError, Amber, Paper, 8);
                ink.Text(new Rect(pad + 12, homeSaveError.y + 4, warningWidth - 24, 24), "위치 저장 대기", 14, Forest, true);
                ink.Text(new Rect(pad + 12, homeSaveError.y + 29, warningWidth - 24, textHeight + 6), saveError,
                    13, Dim, wrap:true);
            }
            homeDoor = new Rect(vw - pad - 139, pad, 139, 43);
            homeSettings = new Rect(homeDoor.x, homeDoor.yMax + 6, homeDoor.width, 33);
            if (Action("settings.open", homeSettings, "활성 AI 설정", InteractionFree)) OpenSettings();
            homeReset = new Rect(homeSettings.x, homeSettings.yMax + 6, homeSettings.width, 33);
            if (Action("reset.open", homeReset, "새 버디 만들기", InteractionFree)) OpenReset();
            if (Action("door", homeDoor, inside ? "마당으로 나가기" : "현관으로 가기", InteractionFree, primary:true) && world != null)
                world.UseDoor();
            DrawDesktopButton();
            DrawAdventureButton();
            DrawCareDesk(pad);
        }
    }
}
