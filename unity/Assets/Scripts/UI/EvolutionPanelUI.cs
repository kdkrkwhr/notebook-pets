using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private string selectedChoice, selectedRoute;
        private Vector2 evolutionScroll;

        private static string GrowthStageName(AdventureState state, int stage)
        {
            var entry = Array.Find(state.album ?? Array.Empty<GrowthEntry>(), e => e != null && e.stage == stage);
            return string.IsNullOrWhiteSpace(entry?.label) ? GameLanguage.Text($"{stage}단계", $"Stage {stage}") : entry.label;
        }

        private static string GrowthElementName(string element)
        {
            int index = Array.IndexOf(Elements, element);
            return index < 0 ? element ?? "" : ElementNames[index];
        }

        private static string GrowthCounterName(string key)
        {
            switch (key)
            {
                case "level": return GameLanguage.Text("레벨", "Level");
                case "care": return GameLanguage.Text("돌봄", "Care");
                case "train": return GameLanguage.Text("훈련", "Training");
                case "walk": return GameLanguage.Text("산책", "Walks");
                case "stories": return GameLanguage.Text("이야기", "Stories");
                default: return key;
            }
        }

        private void DrawGrowthSummary(Rect area)
        {
            Frame(area, Line, Paper, 10);
            var state = record?.adventure;
            if (state == null)
            {
                ink.Text(Inset(area, 16), GameLanguage.Text("성장 기록을 불러오는 중…", "Loading growth records…"), 16, Dim);
                return;
            }
            float x = area.x + 14, w = area.width - 28;
            var next = Array.Find(state.album ?? Array.Empty<GrowthEntry>(),
                e => e != null && e.stage == state.stage + 1);
            bool last = next == null;
            string heading = GrowthStageName(state, state.stage) + (last ? GameLanguage.Text("  ·  최종 단계", "  ·  Final stage") : "   →   " + next.label);
            ink.Text(new Rect(x, area.y + 8, w, 30), heading, 20, Forest, true, true);

            var counters = state.requirements ?? Array.Empty<GrowthRequirement>();
            float cell = w / Mathf.Max(1, counters.Length);
            for (int i = 0; i < counters.Length; ++i)
            {
                var requirement = counters[i];
                if (requirement == null) continue;
                float left = x + i * cell;
                float y = area.y + 45;
                if (i != 0) Fill(new Rect(left, y + 2, 1, 54), Line);
                ink.Text(new Rect(left, y, cell, 18), GrowthCounterName(requirement.key), 13, Dim,
                    anchor:TextAnchor.MiddleCenter);
                ink.Text(new Rect(left, y + 18, cell, 25), requirement.current.ToString(), 17, Ink, true,
                    anchor:TextAnchor.MiddleCenter);
                string target = requirement.target > 0 ? GameLanguage.Text("목표 ", "Goal ") + requirement.target : "";
                ink.Text(new Rect(left, y + 42, cell, 17), target, 12, requirement.complete ? Green : Dim,
                    anchor:TextAnchor.MiddleCenter);
                if (requirement.target <= 0) continue;
                Rect meter = new Rect(left + 5, y + 62, cell - 10, 4);
                Fill(meter, Sage, 2);
                meter.width *= Mathf.Clamp01((float)requirement.current / requirement.target);
                Fill(meter, requirement.complete ? Green : Amber, 2);
            }
            string status = last ? GameLanguage.Text("마지막 성장 단계에 도달했어요.", "Your buddy has reached the final stage.") :
                state.blocked ? GameLanguage.Text("진행 중인 만남을 먼저 마쳐 주세요.", "Finish the current encounter first.") :
                state.ready ? GameLanguage.Text("모든 진화 조건을 달성했어요.", "Your buddy is ready to evolve.") : GameLanguage.Text("표시된 목표를 모두 채우면 진화해요.", "Meet all the goals to evolve.");
            Rect submit = new Rect(area.xMax - 115, area.yMax - 54, 101, 40);
            ink.Text(new Rect(x, submit.y - 3, submit.x - x - 10, 46), status, 13, Dim, wrap:true);
            if (Action("growth.evolve", submit, GameLanguage.Text("진화하기", "Evolve"), !last && state.ready && !state.blocked && !AdventureBusy, primary:true))
            {
                selectedChoice = selectedRoute = null;
                evolutionScroll = Vector2.zero;
                OpenEvolution();
            }
        }

        // Common paper and navigation for the two full-page growth views.
        private Rect GrowthPage(string title, string backId)
        {
            Fill(new Rect(0, 0, vw, vh), Sage);
            Fill(new Rect(0, 0, vw, 64), Paper);
            Fill(new Rect(0, 62, vw, 2), Line);
            float width = Mathf.Min(vw - (narrow ? 28 : 64), 1000);
            float left = (vw - width) * .5f;
            Mark(left, 20, 1.6f, Green);
            ink.Text(new Rect(left + 36, 8, width - 162, 46), title, 24, Ink, true, true);
            bool exitShop = journalHost == VillageRole.Tailor && adventurePanel == "catalog";
            string back = exitShop ? GameLanguage.Text("상점 닫기", "Leave shop") : GameLanguage.Text("성장 수첩으로", "Growth Journal");
            if (Action(backId, new Rect(left + width - 108, 13, 108, 36), back, !AdventureBusy))
            {
                if (exitShop) CloseAdventure();
                else ShowAdventurePanel("growth");
            }
            return new Rect(left, 82, width, Mathf.Max(60, vh - 98));
        }

        private float GrowthTextHeight(string value, float width, int size, bool bold = false)
            => string.IsNullOrWhiteSpace(value) ? 0 : Mathf.Ceil(ink.Style(size, bold, wrap:true)
                .CalcHeight(new GUIContent(value), Mathf.Max(1, width))) + 4;

        private void DrawEvolutionPanel()
        {
            Rect body = GrowthPage(GameLanguage.Text("진화 방향", "Evolution Paths"), "evolution.back");
            if (adventurePanel != "evolution") return;
            var state = record?.adventure;
            if (state == null) return;
            if (state.choiceId != selectedChoice)
            {
                selectedChoice = state.choiceId;
                selectedRoute = null;
                evolutionScroll = Vector2.zero;
            }
            var options = state.options ?? Array.Empty<GrowthOption>();
            bool prepared = !string.IsNullOrEmpty(state.choiceId) && options.Length >= 3;
            var selected = Array.Find(options, o => o != null && o.id == selectedRoute);
            bool enabled = prepared && state.ready && !state.blocked && !AdventureBusy;
            bool stacked = body.width < 730;
            float width = body.width - 18;
            float cardWidth = stacked ? width : (width - 20) / 3;
            float height = 0;
            if (prepared)
                foreach (var option in options)
                    if (option != null) height = Mathf.Max(height, 102 + GrowthTextHeight(option.title, cardWidth - 36, 20, true)
                        + GrowthTextHeight(option.description, cardWidth - 36, 15));
            string nextStage = GrowthStageName(state, state.stage + 1);
            string prompt = prepared ? GameLanguage.Text($"{nextStage}에 간직할 모습을 골라 주세요.", $"Choose a look for the {nextStage} stage.") :
                AdventureBusy ? GameLanguage.Text("진화 방향을 펼치는 중…", "Loading evolution paths…") : GameLanguage.Text("진화 방향을 아직 불러오지 못했어요.", "Couldn't load the evolution paths.");
            float promptHeight = Mathf.Max(38, GrowthTextHeight(prompt, width, 19, true));
            float noticeHeight = GrowthTextHeight(adventureNotice, width, 14);
            float cardsTop = promptHeight + noticeHeight + 12;
            int columns = stacked ? 1 : 3;
            int rows = (options.Length + columns - 1) / columns;
            float cardsHeight = prepared ? rows * (height + 10) - 10 : 0;
            Rect viewport = new Rect(body.x, body.y, body.width, Mathf.Max(30, body.height - 59));
            var previousOffset = registrationOffset;
            evolutionScroll = GUI.BeginScrollView(viewport, evolutionScroll,
                new Rect(0, 0, width, Mathf.Max(viewport.height, cardsTop + cardsHeight + 12)), false, false);
            registrationOffset = previousOffset + viewport.position - evolutionScroll;
            ink.Text(new Rect(0, 0, width, promptHeight), prompt, 19, Forest, true, wrap:true);
            if (noticeHeight > 0)
                ink.Text(new Rect(0, promptHeight, width, noticeHeight), adventureNotice, 14, Dim, wrap:true);
            if (prepared)
                for (int i = 0; i < options.Length; ++i)
                {
                    var option = options[i];
                    if (option == null) continue;
                    Rect card = new Rect((i % columns) * (cardWidth + 10),
                        cardsTop + (i / columns) * (height + 10), cardWidth, height);
                    if (DrawEvolutionOption(card, option, enabled)) selectedRoute = option.id;
                }
            GUI.EndScrollView();
            registrationOffset = previousOffset;
            var button = new Rect(body.x, body.yMax - 46, body.width, 46);
            if (!prepared)
            {
                if (Action("evolution.prepare", button, AdventureBusy ? GameLanguage.Text("방향 준비 중…", "Preparing paths…") : GameLanguage.Text("진화 방향 다시 열기", "Reload evolution paths"),
                    !AdventureBusy && state.ready && !state.blocked, primary:true)) OpenEvolution();
            }
            else if (Action("evolution.confirm", button, AdventureBusy ? GameLanguage.Text("진화 기록 저장 중…", "Saving your buddy's evolution…") :
                selected == null ? GameLanguage.Text("진화 방향을 선택해 주세요", "Choose an evolution path") : GameLanguage.Text("선택한 방향으로 진화하기", "Evolve along this path"), enabled && selected != null, primary:true))
                RunAdventure("evolve", state.choiceId, selected.id);
        }

        private bool DrawEvolutionOption(Rect card, GrowthOption option, bool enabled)
        {
            string id = "evolution.route." + option.id;
            using var motion = motions.Button(id, card, enabled);
            bool chosen = option.id == selectedRoute;
            Frame(card, chosen ? Green : DarkLine, chosen ? Mint : Paper, 10, chosen ? 2 : 1);
            float left = card.x + 18, w = card.width - 36;
            int index = Array.IndexOf(Elements, option.element);
            Dot(left + 5, card.y + 25, 5, index >= 0 ? ElementColors[index] : DarkLine);
            string element = GrowthElementName(option.element);
            string elementLabel = option.id == "keep"
                ? GameLanguage.Text($"{element} 속성 유지", $"Keep {element}")
                : GameLanguage.Text($"{element} 속성", $"{element} element");
            ink.Text(new Rect(left + 16, card.y + 12, w - 16, 26), elementLabel, 14, Dim, true);
            float titleHeight = GrowthTextHeight(option.title, w, 20, true);
            ink.Text(new Rect(left, card.y + 46, w, titleHeight), option.title, 20, Forest, true,
                anchor:TextAnchor.UpperLeft, wrap:true);
            float textY = card.y + 52 + titleHeight;
            ink.Text(new Rect(left, textY, w, card.yMax - textY - 42), option.description, 15, Dim,
                anchor:TextAnchor.UpperLeft, wrap:true);
            ink.Text(new Rect(left, card.yMax - 37, w, 24), chosen ? GameLanguage.Text("선택됨", "Selected") : GameLanguage.Text("이 방향 선택", "Choose this path"), 14, Green, true,
                anchor:TextAnchor.MiddleRight);
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            Register(id, card);
            GUI.SetNextControlName(id);
            bool pressed = BookButton(card);
            GUI.enabled = previous;
            return pressed;
        }
    }
}
