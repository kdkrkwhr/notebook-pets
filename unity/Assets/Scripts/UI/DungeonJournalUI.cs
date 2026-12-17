using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private DungeonAutoExplorer explorer;
        private string expeditionId, dungeonView = "";
        private DungeonRun presentedRun;
        private Vector2 dungeonScroll;
        private bool restoreCamera;
        private bool autoDungeon;

        // Keep small reward and status lines legible against both paper and selected cards.
        private static Color JournalNote => Color.Lerp(Dim, Ink, .45f);
        private static Color JournalReward => Color.Lerp(Green, Ink, .36f);
        private const float CompactResultWidth = 680f;
        internal static float ResultBand(float width) => width < CompactResultWidth ? 160f : 135f;

        private static string DungeonName(string key)
        {
            switch (key)
            {
                case "hellgate": return GameLanguage.Text("지옥문", "Hellgate");
                case "icekingdom": return GameLanguage.Text("얼음왕국", "Ice Kingdom");
                case "dreamforest": return GameLanguage.Text("몽환의 숲", "Dream Forest");
                case "sunkenpalace": return GameLanguage.Text("침몰한 왕궁", "Sunken Palace");
                case "clockworkcity": return GameLanguage.Text("잊혀진 태엽도시", "Forgotten Clockwork City");
                case "forestruins": return GameLanguage.Text("숲의 유적", "Forest Ruins");
                case "abandonedlab": return GameLanguage.Text("버려진 연구소", "Abandoned Lab");
                case "dragonnest": return GameLanguage.Text("고대 용의 둥지", "Ancient Dragon’s Nest");
                default: return GameLanguage.Text("던전", "Dungeon");
            }
        }

        private static string DungeonDifficulty(string key)
        {
            switch (key)
            {
                case "forestruins": return GameLanguage.Text("입문", "Beginner");
                case "abandonedlab": return GameLanguage.Text("중급", "Intermediate");
                case "dragonnest": return GameLanguage.Text("희귀 · 고난도", "Rare · Hard");
                default: return "";
            }
        }

        private void DrawDungeonMap()
        {
            Rect area = GrowthPage(GameLanguage.Text("던전 지도", "Dungeon Map"), "dungeon.back");
            if (adventurePanel != "dungeons" || record.adventure == null) return;
            var state = record.adventure;
            var active = state.expedition;
            bool underway = !string.IsNullOrEmpty(active?.id);
            var entries = state.dungeons ?? Array.Empty<DungeonEntry>();
            float w = area.width - 19;
            int columns = w >= 866 ? 2 : 1;
            float cardWidth = (w - (columns - 1) * 10) / columns;
            float height = 144 + Mathf.CeilToInt(entries.Length / (float)columns) * 104;
            dungeonScroll = GUI.BeginScrollView(area, dungeonScroll, new Rect(0, 0, w, height));
            registrationOffset = area.position - dungeonScroll;
            float modeWidth = Mathf.Min(117,(w-146)/2);
            bool savedField = active?.field != null;
            if (savedField) autoDungeon=false;
            ink.Text(new Rect(1, 0, w-modeWidth*2-10, 32), GameLanguage.Text(
                $"에너지 {record.care?.energy ?? 0}/{record.care?.energyMax ?? 5}  ·  {state.coins} 코인",
                $"Energy {record.care?.energy ?? 0}/{record.care?.energyMax ?? 5}  ·  {state.coins} coins"), w<470 ? 12 : 16, Forest, true);
            if (Action("dungeon.direct",new Rect(w-2*modeWidth-5,0,modeWidth,32),
                GameLanguage.Text("직접 조작","Direct play"),!AdventureBusy,primary:!autoDungeon)) autoDungeon=false;
            if (Action("dungeon.auto",new Rect(w-modeWidth,0,modeWidth,32),
                GameLanguage.Text("자동 탐험","Auto play"),!AdventureBusy && !savedField,primary:autoDungeon)) autoDungeon=true;
            string mode = autoDungeon ? GameLanguage.Text("경로를 고르면 버디가 자동으로 싸워요.", "Choose a route and watch your buddy fight.") :
                savedField ? GameLanguage.Text("저장된 전투를 직접 이어가요.", "Resume your saved fight with direct controls.") :
                GameLanguage.Text("WASD로 이동하고 Space로 공격해요.", "Move with WASD and attack with Space.");
            ink.Text(new Rect(1, 34, w, 34), mode + (GameBridge.Laboratory ?
                GameLanguage.Text("  모든 던전 반복 입장 가능", "  •  Unlimited lab entries") :
                GameLanguage.Text("  방마다 에너지 1 사용", "  •  1 energy per room")), 13, JournalNote, wrap:true);
            var items = state.wardrobe?.items ?? Array.Empty<CatalogItem>();
            for (int i = 0; i < entries.Length; ++i)
            {
                var entry = entries[i];
                bool current = underway && active.dungeonId == entry.id;
                var row = new Rect(i % columns * (cardWidth + 10), 69 + i / columns * 104, cardWidth, 95);
                Frame(row, current || entry.discovered ? Green : Line, current ? Mint : Paper, 8);
                var next = Array.Find(items, item => item != null && item.id == entry.nextRewardId);
                if (next != null) DrawCatalogIcon(new Rect(row.x + 8, row.y + 18, 58, 58), next.id);
                else Mark(row.x + 26, row.y + 35, 1.5f, Green);
                float left = row.x + 75, width = row.width - 194;
                ink.Text(new Rect(left, row.y + 5, width, 28), DungeonName(entry.id), 17, Forest, true);
                string status = current ? GameLanguage.Text($"{active.roomIndex+1} / {active.roomCount}번째 방 · 탐험 중", $"Exploring room {active.roomIndex+1} of {active.roomCount}") :
                    entry.cleared ? GameLanguage.Text("오늘 탐험 완료", "Cleared today") :
                    entry.discovered ? GameLanguage.Text($"입구 발견 · 방 {entry.roomCount}개 · {GrowthElementName(entry.bossElement)} 수호자",
                        $"Found · {entry.roomCount} rooms · {GrowthElementName(entry.bossElement)} guardian") :
                    entry.roomCount > 0 ? GameLanguage.Text($"미발견 · 방 {entry.roomCount}개", $"Undiscovered · {entry.roomCount} rooms") :
                    GameLanguage.Text("아직 발견하지 않은 입구", "Undiscovered entrance");
                ink.Text(new Rect(left, row.y + 34, width, 23), status, 13, JournalNote);
                string reward = next != null ? GameLanguage.Text("다음 장비 · ", "Next · ") + next.name :
                    GameLanguage.Text("장비 모두 수집", "Set complete");
                ink.Text(new Rect(left, row.y + 59, width, 25), reward, 14, JournalReward, true);
                string difficulty = DungeonDifficulty(entry.id);
                float buttonX = row.xMax - 113;
                if (difficulty.Length > 0)
                    ink.Text(new Rect(buttonX, row.y + 8, 103, 24), difficulty, 13, Forest, true, anchor:TextAnchor.MiddleCenter);
                bool lab = GameBridge.Laboratory;
                bool enabled = !AdventureBusy && (current || lab || (entry.discovered && !underway));
                if (Action("dungeon.enter."+entry.id, new Rect(buttonX, row.y + (difficulty.Length > 0 ? 40 : 29), 103, 37),
                    current ? GameLanguage.Text("탐험 계속", "Resume") : lab ? GameLanguage.Text("테스트 입장", "Test entry") : GameLanguage.Text("들어가기", "Enter"), enabled, primary:current || entry.discovered))
                {
                    if (current && active.phase == "choice") BeginRoom(active);
                    else RunAdventure(current || !lab ? "enter" : "debug-enter", current ? active.choiceId : null, dungeonId:entry.id);
                }
            }
            var last = state.lastRun;
            string note = !string.IsNullOrEmpty(adventureNotice) ? adventureNotice :
                !string.IsNullOrEmpty(last?.id) ? GameLanguage.Text("최근 기록   ", "Last run   ·   ") + DungeonName(last.dungeonId) + " · " + RunSummary(last) : "";
            ink.Text(new Rect(2, height - 71, w - 4, 67), note, 15, Forest, wrap:true);
            GUI.EndScrollView();
            registrationOffset = Vector2.zero;
        }

        private void BeginRoom(ExpeditionState ex)
        {
            if (ex == null || string.IsNullOrEmpty(ex.id) || ex.phase != "choice") return;
            bool direct = !autoDungeon || ex.field != null;
            if (!explorer || expeditionId != ex.id || direct || explorer.Direct)
            {
                CloseDungeonScene();
                var scene = new GameObject(direct ? "Dungeon field" : "자동 탐험");
                scene.transform.SetParent(transform, false);
                explorer = scene.AddComponent<DungeonAutoExplorer>();
                try
                {
                    explorer.Open(record.recipeJson, record.species, record.adventure.stage, record.element,
                        ex.dungeonId, ex.roomCount, ex.id, ex.roomIndex, record.adventure.wardrobe?.equippedIds,
                        direct ? ex : null);
                    restoreCamera = world.ViewCamera.enabled;
                    world.ViewCamera.enabled = false;
                    expeditionId = ex.id;
                }
                catch
                {
                    CloseDungeonScene();
                    throw;
                }
            }
            adventurePanel = "explore";
            adventureNotice = "";
            presentedRun = null;
            if (direct)
            {
                OpenDungeonField(ex);
                return;
            }
            dungeonView = "travel";
            explorer.Travel(ex.roomIndex, () => { if (explorer) dungeonView = "choice"; }, ex.eventName);
        }

        private void CloseDungeonScene()
        {
            if (!explorer) return;
            CloseDungeonField();
            explorer.gameObject.SetActive(false);
            Destroy(explorer.gameObject);
            explorer = null;
            if (restoreCamera && world && world.ViewCamera) world.ViewCamera.enabled = true;
            restoreCamera = false;
            dungeonView = expeditionId = "";
            presentedRun = null;
        }

        private bool HasNextRoom(ExpeditionState next) => next != null && next.phase == "next" && next.id == expeditionId;

        private void HandleDungeonReply(GameRequest request, GameReply reply)
        {
            bool entered = request.action == "enter" || request.action == "debug-enter";
            if (entered && reply.accepted) { BeginRoom(reply.adventure.expedition); return; }
            if (!explorer) return;
            if (explorer.Direct) { HandleFieldReply(request,reply); return; }
            if (entered && !reply.accepted) dungeonView = "next";
            if ((request.action != "safe" && request.action != "risk") || !reply.accepted) return;
            var run = reply.adventure.lastRun;
            if (string.IsNullOrEmpty(run?.id)) return;
            presentedRun = run;
            dungeonView = "combat";
            explorer.Resolve(run, () => {
                if (!explorer) return;
                var next = record.adventure.expedition;
                if (HasNextRoom(next))
                {
                    dungeonView = "next";
                    RunAdventure("enter", next.choiceId, dungeonId:next.dungeonId);
                }
                else dungeonView = "result";
            }, hasNextRoom: HasNextRoom(reply.adventure.expedition));
        }

        private static string RunPayout(DungeonRun run)
        {
            string reward = run.coins > 0 ? run.coins + GameLanguage.Text(" 코인", " coins") : "";
            if (run.feedDelta != 0) reward += GameLanguage.Text($"  사료 {run.feedDelta:+0;-0}", $"  Feed {run.feedDelta:+0;-0}");
            if (run.rareFeed > 0) reward += GameLanguage.Text($"  맛있는 사료 +{run.rareFeed}", $"  Rare feed +{run.rareFeed}");
            return reward.TrimStart();
        }

        private static string RunSummary(DungeonRun run)
        {
            string reward = RunPayout(run);
            if (!string.IsNullOrEmpty(run.itemName))
                reward += (reward.Length > 0 ? "  ·  " : "") + run.itemRarity + " " + run.itemName;
            if (run.complete) return reward.Length > 0 ? reward : GameLanguage.Text("수호자를 물리쳤어요.", "Your buddy defeated the guardian.");
            if (run.outcome == "lose") return GameLanguage.Text("버디가 힘을 다 써서 탐험을 마쳤어요.", "Your buddy ran out of energy and ended the expedition.") + (reward.Length > 0 ? "  " + reward : "");
            if (run.outcome == "draw") return GameLanguage.Text("무승부로 탐험을 마쳤어요.", "The expedition ended in a draw.") + (reward.Length > 0 ? "  " + reward : "");
            return reward.Length > 0 ? reward : GameLanguage.Text("방 탐험을 마쳤어요.", "Room cleared.");
        }

        private static string EncounterHealth(DungeonRun run, float hp, float enemyHp)
        {
            string health = GameLanguage.Text("버디 체력", "Buddy HP") + $"  {Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(run.maxHp)}";
            if (run.maxEnemyHp > 0)
                health += GameLanguage.Text("     상대 체력", "     Enemy HP") + $"  {Mathf.CeilToInt(enemyHp)} / {Mathf.CeilToInt(run.maxEnemyHp)}";
            return health;
        }

        internal static string ResultTitle(DungeonRun run)
        {
            if (run.complete) return GameLanguage.Text("승리", "Victory");
            // The entrance can expire while a choice is pending. A room win still counts.
            if (run.outcome == "win") return GameLanguage.Text("방 클리어", "Room cleared");
            if (run.outcome == "draw") return GameLanguage.Text("무승부", "Draw");
            return GameLanguage.Text("패배", "Defeat");
        }

        private void DrawExpeditionResult(DungeonRun run, string location)
        {
            bool compact = vw < CompactResultWidth;
            bool dropped = run.complete && !string.IsNullOrEmpty(run.itemId);
            float width = Mathf.Min(vw - 22, 752);
            var card = new Rect((vw - width) / 2, vh - ResultBand(vw), width, compact ? 148 : 118);
            HudPanel(card);
            var h = Hud;
            float actionWidth = compact ? (width - 34) * .5f : 202;
            float left = card.x + (compact ? 102 : 124);
            float right = card.xMax - (compact ? 14 : actionWidth + 46);
            float mid = card.y + (compact ? 48 : 58);
            if (!compact) Stroke(right + 14, card.y + 17, right + 14, card.yMax - 19, h.Lip, 1f);

            // Set the collected piece into the same brass setting as the journal seal.
            float cx = card.x + (compact ? 53 : 64), radius = compact ? 37 : 45;
            var seal = new Rect(cx - radius, mid - radius, radius * 2, radius * 2);
            using (motions.Panel("dungeon.seal", seal, .08f))
            {
                Dot(cx, mid + 2, radius + 1, h.Edge);
                Dot(cx, mid, radius, h.Lip);
                Dot(cx, mid, radius - 2, h.Gold);
                Dot(cx, mid, radius - 4, h.Well);
                if (dropped) DrawCatalogIcon(Inset(seal, 6), run.itemId);
                else Icon(Inset(seal, 11), HudIcon.Book);
            }

            string title = ResultTitle(run);
            string detail = RunPayout(run);
            if (dropped)
            {
                title += "  ·  " + run.itemName;
                detail = run.itemRarity + (detail.Length > 0 ? "   ·   " + detail : "");
            }
            if (detail.Length == 0) detail = EncounterHealth(run, run.hp, run.enemyHp);
            if (retryAdventure != null && !string.IsNullOrEmpty(adventureNotice)) detail = adventureNotice;
            int size = compact ? 22 : 25;
            buttonCaption.text = title;
            while (size > 15 && ink.Style(size * 2, true, sansOnly:true).CalcSize(buttonCaption).x > (right - left) * 2)
                size--;
            ink.HudText(new Rect(left, mid - 42, right - left, 24), location, 14, h.Gold);
            ink.HudText(new Rect(left, mid - 20, right - left, 38), title, size, h.Text);
            ink.HudText(new Rect(left, mid + 15, right - left, 28), detail, 15, Color.Lerp(h.Text, h.Hint, .45f));

            float x = compact ? card.x + 13 : card.xMax - actionWidth - 15;
            float y = compact ? card.yMax - 54 : mid - (dropped ? 44 : 20);
            if (dropped && Action("dungeon.item", new Rect(x, y, actionWidth, 40),
                GameLanguage.Text("획득 장비 보기", "View new item"), primary:true))
            {
                CloseDungeonScene();
                ShowAdventurePanel("catalog");
                catalogRegion = run.dungeonId;
                catalogSmallDetail = true;
                SelectCatalogItem(run.itemId);
                return;
            }
            if (dropped && compact) x += actionWidth + 8;
            if (dropped && !compact) y += 48;
            if (Action("dungeon.finish", new Rect(x, y, compact && !dropped ? width - 26 : actionWidth, 40),
                GameLanguage.Text("마이홈으로 돌아가기", "Return to My Home"), primary:!dropped)) CloseAdventure();
        }

        private void DrawExpedition()
        {
            if (!explorer) { adventurePanel = "dungeons"; return; }
            if (explorer.Direct) { DrawDungeonField(); return; }
            var ex = record.adventure.expedition;
            var run = presentedRun;
            string key = run?.dungeonId ?? ex.dungeonId;
            int room = (run?.roomIndex ?? ex.roomIndex) + 1, count = run?.roomCount ?? ex.roomCount;
            float w = Mathf.Min(vw-22, 780), x = (vw-w)/2;
            bool small = w < 620;
            explorer.HeaderInset = (small ? 106f : 70f) / vh;
            explorer.ResultInset = ResultBand(vw) / vh;
            if (dungeonView == "result" && run != null)
            {
                DrawExpeditionResult(run, DungeonName(key) + $"   ·   {room} / {count}");
                return;
            }
            Frame(new Rect(x, 10, w, small ? 90 : 54), DarkLine, Paper, 9);
            ink.Text(new Rect(x+12, 16, small ? w-24 : w-386, 33), DungeonName(key) + $"    {room} / {count}", 17, Forest, true);
            float bw = Mathf.Min(84, (w-32)/4), bx = small ? x+9 : x+w-4*(bw+5)-4, by = small ? 53 : 19;
            if (Action("dungeon.pause", new Rect(bx, by, bw, 32), explorer.Paused ? GameLanguage.Text("계속", "Resume") : GameLanguage.Text("일시정지", "Pause"))) explorer.Paused = !explorer.Paused;
            if (Action("dungeon.speed", new Rect(bx+bw+5, by, bw, 32), explorer.PlaybackSpeed == 3 ? GameLanguage.Text("3× 속도", "3× speed") : GameLanguage.Text("1× 속도", "1× speed")))
                explorer.PlaybackSpeed = explorer.PlaybackSpeed == 3 ? 1 : 3;
            if (Action("dungeon.skip", new Rect(bx+2*(bw+5), by, bw, 32), GameLanguage.Text("건너뛰기", "Skip"),
                !AdventureBusy && !explorer.Paused && (dungeonView=="travel" || dungeonView=="combat")))
            {
                explorer.Skip();
                return;
            }
            if (Action("dungeon.home", new Rect(bx+3*(bw+5), by, bw, 32), GameLanguage.Text("마이홈", "My Home"), !AdventureBusy)) { CloseAdventure(); return; }
            if (dungeonView=="travel" || dungeonView=="combat")
            {
                if (dungeonView == "combat" && run != null)
                {
                    string health = EncounterHealth(run, explorer.PlayerHp, explorer.EnemyHp);
                    float panel = Mathf.Min(w, 419);
                    Fill(new Rect((vw-panel)/2, vh-51, panel, 36), Forest, 9);
                    ink.Text(new Rect((vw-panel)/2, vh-51, panel, 36), health, 14, Paper, true, anchor:TextAnchor.MiddleCenter);
                }
                return;
            }
            float cw = Mathf.Min(w, 532);
            var card = new Rect((vw-cw)/2, vh-170, cw, 156);
            Frame(card, DarkLine, Paper, 10);
            float left = card.x+14, inside = cw-28;
            bool choosing = dungeonView=="choice";
            bool spring = choosing && ex.eventName=="sanctuary";
            bool trap = choosing && ex.eventName=="trap";
            string title = choosing ? spring ? GameLanguage.Text("회복의 샘", "Healing Spring") : trap ? GameLanguage.Text("바닥에 숨은 함정", "Hidden Floor Trap") : GameLanguage.Text("두 갈래 길", "A Fork in the Path") :
                GameLanguage.Text("다음 방", "Next Room");
            string detail = choosing ? spring ? GameLanguage.Text("편히 쉬면 체력을 더 많이 회복하고, 짧게 쉬면 코인을 챙겨요.", "Take a long rest to recover more health, or rest briefly and collect coins.") :
                GameLanguage.Text("안전한 길로 나아가거나 위험을 감수하고 코인을 찾아볼 수 있어요.", "Follow the safe path, or take a risk and look for coins.") : GameLanguage.Text("다음 방으로 이어지는 길이에요.", "The path leads to the next room.");
            bool offer = choosing && !string.IsNullOrEmpty(ex.eventTitle);
            if (offer) { title = ex.eventTitle; detail = ex.eventDetail; }
            if (!string.IsNullOrEmpty(adventureNotice) && (dungeonView=="next" || choosing || retryAdventure != null))
                detail = adventureNotice;
            ink.Text(new Rect(left, card.y + 8, inside, 31), title, 20, Forest, true);
            ink.HudText(new Rect(left, card.y + 39, inside, 53), detail, 15, JournalNote, false, wrap:true);
            float y = card.yMax-52, half = (inside-8)/2;
            if (choosing)
            {
                if (Action("dungeon.safe",new Rect(left,y,half,39),offer ? GameLanguage.Text("지나가기", "Pass by") : spring ? GameLanguage.Text("충분히 쉬기", "Take a long rest") : GameLanguage.Text("안전한 길", "Take the safe path"),!AdventureBusy && !explorer.Paused))
                    RunAdventure("safe",ex.choiceId,dungeonId:ex.dungeonId);
                if (Action("dungeon.risk",new Rect(left+half+8,y,half,39),offer ? GameLanguage.Text("제안 수락", "Accept offer") : spring ? GameLanguage.Text("짧게 쉬고 탐색", "Rest and explore") : GameLanguage.Text("위험한 지름길", "Risk the shortcut"),!AdventureBusy && !explorer.Paused))
                    RunAdventure("risk",ex.choiceId,dungeonId:ex.dungeonId);
            }
            else if (Action("dungeon.next",new Rect(left,y,inside,39),AdventureBusy ? GameLanguage.Text("입장 중…", "Entering…") : GameLanguage.Text("다음 방 입장", "Enter next room"),!AdventureBusy && !explorer.Paused))
                RunAdventure("enter",ex.choiceId,dungeonId:ex.dungeonId);
        }
    }
}
