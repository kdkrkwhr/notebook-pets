using System.Collections.Generic;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private string storyPageToken;
        private Vector2 storyScroll;
        private string storyFeedbackId;
        private float storyFeedbackStart;

        private void PlayStoryOutcomeFeedback(string choiceId)
        {
            storyFeedbackId = choiceId;
            storyFeedbackStart = Time.unscaledTime;
        }

        private static string StoryArcName(string key)
        {
            switch (key)
            {
                case "trail": return GameLanguage.Text("산길", "Mountain Trail");
                case "garden": return GameLanguage.Text("정원", "Garden");
                case "shelter": return GameLanguage.Text("쉼터", "Rest Stop");
                case "river": return GameLanguage.Text("강가", "Riverbank");
                case "workshop": return GameLanguage.Text("공방", "Workshop");
                case "market": return GameLanguage.Text("시장", "Market");
                default: return GameLanguage.Text("산책", "Walk");
            }
        }

        private string StoryEnergyText(WalkEnergy energy)
        {
            if (energy == null) return "";
            string text = GameLanguage.Text($"산책 에너지 {energy.charges} / {energy.capacity}", $"Walk energy {energy.charges} / {energy.capacity}");
            if (energy.charges < energy.capacity)
            {
                int seconds = EnergyWaitSeconds;
                text += seconds > 0 ? GameLanguage.Text($"    ·    다음 충전 {seconds / 60}분 {seconds % 60}초", $"    ·    Next charge in {seconds / 60}m {seconds % 60}s") : GameLanguage.Text("    ·    충전 확인 중", "    ·    Checking recharge…");
            }
            return text;
        }

        private static string StoryRewards(StoryOutcome result)
        {
            var changes = new List<string>();
            if (result.xp > 0) changes.Add(GameLanguage.Text($"경험치 +{result.xp}", $"XP +{result.xp}"));
            if (result.bond > 0) changes.Add(GameLanguage.Text($"친밀도 +{result.bond}", $"Bond +{result.bond}"));
            if (result.coins > 0) changes.Add(GameLanguage.Text($"코인 +{result.coins}", $"Coins +{result.coins}"));
            return string.Join("   ·   ", changes);
        }

        private void DrawStoryTrait(Rect cell, string label, int currentValue, int change)
        {
            string value = currentValue.ToString();
            if (change != 0) value += " (" + change.ToString("+0;-0;0") + ")";
            ink.Text(new Rect(cell.x, cell.y, cell.width, 19), label, 12, Dim, anchor:TextAnchor.MiddleCenter);
            ink.Text(new Rect(cell.x, cell.y + 18, cell.width, 23), value, 15, change != 0 ? Green : Ink,
                true, anchor:TextAnchor.MiddleCenter);
        }

        private void DrawStoryTraits(float y, float width, PersonalityScores scores, PersonalityScores delta)
        {
            ink.Text(new Rect(0, y, width, 24), GameLanguage.Text("현재 성격 · 괄호는 이 선택으로 바뀐 값", "Personality · Change shown in parentheses"), 14, Green, true);
            float w = width / 4f;
            Fill(new Rect(0, y + 25, width, 45), Mint, 5);
            DrawStoryTrait(new Rect(0, y + 27, w, 41), GameLanguage.Text("호기심", "Curiosity"), scores.curiosity, delta?.curiosity ?? 0);
            DrawStoryTrait(new Rect(w, y + 27, w, 41), GameLanguage.Text("친화성", "Warmth"), scores.warmth, delta?.warmth ?? 0);
            DrawStoryTrait(new Rect(2 * w, y + 27, w, 41), GameLanguage.Text("활동성", "Energy"), scores.energy, delta?.energy ?? 0);
            DrawStoryTrait(new Rect(3 * w, y + 27, w, 41), GameLanguage.Text("신중함", "Caution"), scores.caution, delta?.caution ?? 0);
        }

        private void DrawWalkStoryModal()
        {
            var state = record?.adventure;
            var walk = state?.walk;
            var past = state?.lastStory;
            bool pending = walk?.kind == "story", finished = !pending && !string.IsNullOrEmpty(past?.choiceId);
            string token = pending ? walk.choiceId : finished ? past.choiceId + "-done" : "";
            if (token != storyPageToken) { storyPageToken = token; storyScroll = Vector2.zero; }
            string title = pending ? walk.title : finished ? past.title : GameLanguage.Text("함께 걸을 준비가 됐나요?", "Ready for a walk together?");
            string scene = pending ? walk.description : finished ? past.description : GameLanguage.Text("산책길에서 새로운 이야기와 만날 수 있어요.", "A new story may be waiting along the way.");
            string influence = pending ? walk.influence : finished ? past.influence : "";
            string ending = finished ? past.ending : "";
            string gains = finished ? StoryRewards(past) : "";
            string notice = AdventureBusy ? GameLanguage.Text("산책 기록을 확인하는 중…", "Checking your walk journal…") : adventureNotice;
            if (finished && !string.IsNullOrEmpty(notice) &&
                notice.StartsWith(past.chosenLabel + " · ", System.StringComparison.Ordinal)) notice = "";

            Fill(new Rect(0, 0, vw, vh), new Color(.07f, .13f, .11f, .72f));
            float width = Mathf.Min(vw - 28, 680), inner = width - 55;
            int chapter = pending ? walk.chapter : finished ? past.chapter : 0;
            string setting = pending ? walk.setting : finished ? past.setting : "";
            string heading = chapter > 0 ? StoryArcName(pending ? walk.arc : past.arc)
                + GameLanguage.Text($" 이야기  ·  {chapter} / 3장", $"  ·  Chapter {chapter} of 3")
                : GameLanguage.Text("오늘의 산책길", "Today's walk");
            if (!string.IsNullOrEmpty(setting) && !(title ?? "").Contains(setting)) heading += "  ·  " + setting;
            float headingH = Mathf.Max(27, GrowthTextHeight(heading, inner, 14, true));
            float titleH = Mathf.Max(38, GrowthTextHeight(title, inner, 24, true));
            float sceneH = GrowthTextHeight(scene, inner, 17);
            float influenceH = GrowthTextHeight(influence, inner - 24, 14);
            float endingH = GrowthTextHeight(ending, inner, 17);
            float gainsH = GrowthTextHeight(gains, inner - 20, 14, true);
            string chosen = finished ? GameLanguage.Text("선택 · ", "Your choice · ") + past.chosenLabel : "";
            float chosenH = GrowthTextHeight(chosen, inner, 15, true);
            float noticeH = GrowthTextHeight(notice, inner, 14);
            float contentH = headingH + 5 + titleH + sceneH + 22;
            if (influenceH > 0) contentH += influenceH + 28;
            if (finished) contentH += 43 + chosenH + endingH + gainsH + (state.personality != null ? 75 : 0);
            if (noticeH > 0) contentH += noticeH + 10;
            float footerH = pending ? 112 : 74;
            float height = Mathf.Min(vh - 28, 66 + contentH + footerH);
            var card = new Rect((vw - width) / 2, (vh - height) / 2, width, height);
            Frame(card, DarkLine, Paper, 12);
            float left = card.x + 18, y = card.y + 12;
            Mark(left, y + 6, 1.45f, Green);
            ink.Text(new Rect(left + 33, y, width - 173, 32), GameLanguage.Text("산책 이야기", "Walk Stories"), 19, Forest, true);
            if (Action("story.back", new Rect(card.xMax - 112, y, 94, 32), GameLanguage.Text("수첩으로", "Journal"), !AdventureBusy))
            {
                storyFeedbackId = null;
                ShowAdventurePanel("growth");
                return;
            }
            Fill(new Rect(left, y + 43, width - 36, 1), Line);
            var body = new Rect(left, y + 50, width - 36, Mathf.Max(28, height - footerH - 62));
            var previousOffset = registrationOffset;
            storyScroll = GUI.BeginScrollView(body, storyScroll, new Rect(0, 0, inner, contentH), false, false);
            registrationOffset = previousOffset + body.position - storyScroll;
            ink.Text(new Rect(0, 0, inner, headingH), heading, 14, Green, true, wrap:true);
            float row = headingH + 6;
            ink.Text(new Rect(0, row, inner, titleH), title, 24, Forest, true, true, wrap:true);
            row += titleH + 7;
            ink.Text(new Rect(0, row, inner, sceneH), scene, 17, Ink, wrap:true);
            row += sceneH + 12;
            if (influenceH > 0)
            {
                Frame(new Rect(0, row, inner, influenceH + 16), Line, Mint, 6);
                ink.Text(new Rect(12, row + 8, inner - 24, influenceH), influence, 14, Green, wrap:true);
                row += influenceH + 28;
            }
            if (finished)
            {
                Fill(new Rect(0, row + 1, inner, 1), Line);
                row += 9;
                ink.Text(new Rect(0, row, inner, chosenH), chosen, 15, Green, true, wrap:true);
                row += chosenH + 4;
                ink.Text(new Rect(0, row, inner, endingH), ending, 17, Ink, wrap:true);
                row += endingH + 7;
                if (gainsH > 0)
                {
                    float glow = past.choiceId == storyFeedbackId
                        ? Mathf.Clamp01(1f - (Time.unscaledTime - storyFeedbackStart) / 1.5f) : 0;
                    float offset = glow * glow * 5;
                    Fill(new Rect(0, row + offset, inner, gainsH + 12), Color.Lerp(Mint, Amber, glow), 5);
                    ink.Text(new Rect(10, row + 6 + offset, inner - 20, gainsH), gains, 14, Forest, true, wrap:true);
                    row += gainsH + 19;
                }
                if (state.personality != null)
                {
                    DrawStoryTraits(row, inner, state.personality, past.traitDelta);
                    row += 75;
                }
            }
            if (noticeH > 0)
                ink.Text(new Rect(0, row, inner, noticeH), notice, 14, Dim, wrap:true);
            GUI.EndScrollView();
            registrationOffset = previousOffset;
            y = card.yMax - footerH;
            Fill(new Rect(left, y, width - 36, 1), Line);
            ink.Text(new Rect(left, y + 2, width - 36, 22), StoryEnergyText(state?.energy), 13, Dim);
            y += 25;
            if (pending)
            {
                if (Action("story.first", new Rect(left, y, width - 36, 34), walk.firstLabel, !AdventureBusy))
                    RunAdventure("collect", walk.choiceId);
                if (Action("story.second", new Rect(left, y + 39, width - 36, 34), walk.secondLabel, !AdventureBusy))
                    RunAdventure("leave", walk.choiceId);
            }
            else
            {
                bool otherEncounter = !string.IsNullOrEmpty(walk?.kind) && walk.kind != "none";
                string label = otherEncounter ? GameLanguage.Text("진행 중인 만남으로", "Return to encounter") : chapter == 3 ? GameLanguage.Text("새 산책 떠나기", "Start a new walk") : GameLanguage.Text("산책 이어가기", "Continue walking");
                if (Action("story.walk", new Rect(left, y, width - 36, 36), label,
                    !AdventureBusy && (otherEncounter || (state?.energy?.charges ?? 0) > 0), primary:true))
                {
                    if (walk?.kind == "wild") OpenWildEncounter(walk, "story");
                    else if (otherEncounter) ShowAdventurePanel("growth");
                    else RunAdventure("walk");
                }
            }
        }

        private WalkEncounterPresenter walkEncounter;
        private WalkEvent shownWild;
        private string wildReturnPanel = "growth";

        private void OpenWildEncounter(WalkEvent walk, string source)
        {
            if (walk?.kind != "wild" || !world || (walkEncounter && walkEncounter.ChoiceId == walk.choiceId)) return;
            CloseWildEncounter();
            wildReturnPanel = source == "story" ? "story" : "growth";
            try
            {
                walkEncounter = WalkEncounterPresenter.Open(transform,world.ViewCamera,record,walk);
                shownWild = walk;
                ShowAdventurePanel("wild");
            }
            catch (System.Exception ex)
            {
                ShowAdventurePanel("growth");
                adventureNotice = ex.Message;
                Debug.LogException(ex);
            }
        }

        private void CloseWildEncounter()
        {
            if (walkEncounter) walkEncounter.Close();
            walkEncounter = null;
            shownWild = null;
        }

        private void HandleWildReply(GameReply reply)
        {
            if (!walkEncounter || adventurePanel != "wild") return;
            var result = reply.adventure.lastWild;
            if (result != null && result.choiceId == walkEncounter.ChoiceId)
                walkEncounter.Resolve(result);
            else if (reply.adventure.walk?.choiceId != walkEncounter.ChoiceId)
            {
                ShowAdventurePanel(wildReturnPanel);
                adventureNotice = reply.line;
            }
        }

        private static string WildSummary(WildOutcome result)
        {
            switch (result.outcome)
            {
                case "win": return GameLanguage.Text("우리 버디가 이겼어요!", "Your buddy won!");
                case "lose": return GameLanguage.Text("이번 대결은 야생 친구가 이겼어요.", "The wild buddy won this battle.");
                case "draw": return GameLanguage.Text("무승부로 대결을 마쳤어요.", "The battle ended in a draw.");
                case "greet": return GameLanguage.Text("서로 인사를 나누고 헤어졌어요.", "You exchanged greetings and went your separate ways.");
                default: return GameLanguage.Text("대결을 피해 산책길로 돌아왔어요.", "You left the encounter and returned to the trail.");
            }
        }

        private void DrawWildEncounter()
        {
            if (!walkEncounter || shownWild == null) { ShowAdventurePanel("growth"); return; }
            var result = walkEncounter.Result;
            bool choosing = result == null;
            float w = Mathf.Min(696,vw-28), x=(vw-w)/2f;
            Frame(new Rect(x,12,w,54),DarkLine,Paper,9);
            ink.Text(new Rect(x+13,16,w-144,43),GameLanguage.Text("산책길의 만남", "Trail Encounter"),21,Forest,true);
            if (Action("wild.journal",new Rect(x+w-119,21,106,36),GameLanguage.Text("수첩으로", "Journal"),!AdventureBusy))
            {
                ShowAdventurePanel("growth");
                return;
            }
            if (walkEncounter.Playing)
            {
                string progress = result.turns != null && result.turns.Length > 0
                    ? GameLanguage.Text("대결 중…", "Battling…") : GameLanguage.Text("헤어지는 중…", "Parting ways…");
                Fill(new Rect(vw/2-79,vh-51,158,34),Forest,8);
                ink.Text(new Rect(vw/2-79,vh-51,158,34),progress,15,Paper,true,anchor:TextAnchor.MiddleCenter);
                return;
            }
            var card = new Rect(x,vh-151,w,138);
            Frame(card,DarkLine,Paper,10);
            float left=x+14, inside=w-28;
            string name=WildMonsterCatalog.NameOf(WildMonsterCatalog.FormFor(shownWild.species));
            string title=choosing ? name+" · "+shownWild.description : WildSummary(result);
            ink.Text(new Rect(left,card.y+7,inside,34),title,19,Forest,true,wrap:true);
            string detail;
            if(choosing)
            {
                string attack = shownWild.attackMultiplier.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
                string incoming = shownWild.enemyMultiplier.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
                detail = GameLanguage.Text($"속성 상성   우리 버디의 공격 ×{attack}   ·   상대 공격 ×{incoming}",
                    $"Element matchup    Your attack ×{attack}   ·   Their attack ×{incoming}");
                if (!string.IsNullOrWhiteSpace(adventureNotice)) detail += "\n"+adventureNotice;
            }
            else
            {
                detail=WalkEncounterPresenter.Rewards(result);
            }
            ink.Text(new Rect(left,card.y+40,inside,47),detail,15,Dim,wrap:true);
            float by=card.yMax-47;
            if(choosing)
            {
                bool ready = walkEncounter.Ready && !AdventureBusy;
                float b=(inside-14)/3f;
                if(Action("walk.first",new Rect(left,by,b,36),GameLanguage.Text("대결하기","Battle"),ready,primary:true))
                    RunAdventure("battle",shownWild.choiceId);
                if(Action("wild.greet",new Rect(left+b+7,by,b,36),GameLanguage.Text("인사하기","Say hello"),ready))
                    RunAdventure("greet",shownWild.choiceId);
                if(Action("walk.second",new Rect(left+2*(b+7),by,b,36),GameLanguage.Text("도망치기","Flee"),ready))
                    RunAdventure("flee",shownWild.choiceId);
            }
            else if(Action("wild.return",new Rect(left,by,inside,36),wildReturnPanel=="story" ?
                    GameLanguage.Text("산책 이야기로","Walk stories") : GameLanguage.Text("수첩으로 돌아가기","Return to journal"),primary:true))
                ShowAdventurePanel(wildReturnPanel);
        }
    }
}
