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

        private static string DungeonName(string key)
        {
            switch (key)
            {
                case "hellgate": return GameLanguage.Text("지옥문", "Hellgate");
                case "icekingdom": return GameLanguage.Text("얼음왕국", "Ice Kingdom");
                case "dreamforest": return GameLanguage.Text("몽환의 숲", "Dream Forest");
                case "sunkenpalace": return GameLanguage.Text("침몰한 왕궁", "Sunken Palace");
                case "clockworkcity": return GameLanguage.Text("잊혀진 태엽도시", "Forgotten Clockwork City");
                default: return GameLanguage.Text("던전", "Dungeon");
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
            float w = area.width - 19, height = 190 + entries.Length * 68;
            dungeonScroll = GUI.BeginScrollView(area, dungeonScroll, new Rect(0, 0, w, height));
            registrationOffset = area.position - dungeonScroll;
            ink.Text(new Rect(1, 0, w, 28), GameLanguage.Text($"산책 에너지 {record.care?.energy ?? 0} / {record.care?.energyMax ?? 5}    ·    {state.coins} 코인", $"Walk energy {record.care?.energy ?? 0} / {record.care?.energyMax ?? 5}    ·    {state.coins} coins"), 18, Forest, true);
            ink.Text(new Rect(1, 31, w, 41), GameBridge.Laboratory ? GameLanguage.Text("테스트 입장을 누르면 이 공책으로 원하는 던전을 바로 탐험해요.", "Select Test entry to explore any dungeon in this notebook.") :
                GameLanguage.Text("산책에서 발견한 입구를 선택하세요. 방에 들어갈 때마다 산책 에너지 1회를 사용해요.", "Choose an entrance you found on a walk. Each room costs 1 walk energy."), 14, Dim, wrap:true);
            float y = 78;
            foreach (var entry in entries)
            {
                bool current = underway && active.dungeonId == entry.id;
                var row = new Rect(0, y, w, 60);
                Frame(row, current ? Green : Line, Paper, 8);
                ink.Text(new Rect(13, y + 4, w - 136, 28), DungeonName(entry.id), 17, Forest, true);
                string status = current ? GameLanguage.Text($"{active.roomIndex+1} / {active.roomCount}번째 방 · 탐험 중", $"Exploring room {active.roomIndex+1} of {active.roomCount}") :
                    entry.cleared ? GameLanguage.Text("오늘 탐험 완료", "Cleared today") : entry.discovered ? GameLanguage.Text($"입구 발견  ·  {entry.roomCount}개의 방  ·  {GrowthElementName(entry.bossElement)} 수호자", $"Discovered  ·  {entry.roomCount} rooms  ·  {GrowthElementName(entry.bossElement)} guardian") : GameLanguage.Text("아직 발견하지 않은 입구", "Undiscovered entrance");
                ink.Text(new Rect(13, y + 33, w - 136, 22), status, 13, Dim);
                bool lab = GameBridge.Laboratory;
                bool enabled = !AdventureBusy && (current || lab || (entry.discovered && !underway));
                if (Action("dungeon.enter."+entry.id, new Rect(w - 113, y + 11, 103, 37),
                    current ? GameLanguage.Text("탐험 계속", "Resume") : lab ? GameLanguage.Text("테스트 입장", "Test entry") : GameLanguage.Text("들어가기", "Enter"), enabled, primary:current || entry.discovered))
                {
                    if (current && active.phase == "choice") BeginRoom(active);
                    else RunAdventure(current || !lab ? "enter" : "debug-enter", current ? active.choiceId : null, dungeonId:entry.id);
                }
                y += 68;
            }
            var last = state.lastRun;
            string note = !string.IsNullOrEmpty(adventureNotice) ? adventureNotice :
                !string.IsNullOrEmpty(last?.id) ? GameLanguage.Text("최근 기록   ", "Last run   ·   ") + DungeonName(last.dungeonId) + " · " + RunSummary(last) : "";
            ink.Text(new Rect(2, y+4, w-4, 67), note, 15, Forest, wrap:true);
            GUI.EndScrollView();
            registrationOffset = Vector2.zero;
        }

        private void BeginRoom(ExpeditionState ex)
        {
            if (ex == null || string.IsNullOrEmpty(ex.id) || ex.phase != "choice") return;
            if (!explorer || expeditionId != ex.id)
            {
                CloseDungeonScene();
                var scene = new GameObject("자동 탐험");
                scene.transform.SetParent(transform, false);
                explorer = scene.AddComponent<DungeonAutoExplorer>();
                try
                {
                    explorer.Open(record.recipeJson, record.species, record.adventure.stage, record.element,
                        ex.dungeonId, ex.roomCount, ex.id, ex.roomIndex, record.adventure.wardrobe?.equippedIds);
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
            dungeonView = "travel";
            explorer.Travel(ex.roomIndex, () => { if (explorer) dungeonView = "choice"; }, ex.eventName);
        }

        private void CloseDungeonScene()
        {
            if (!explorer) return;
            explorer.gameObject.SetActive(false);
            Destroy(explorer.gameObject);
            explorer = null;
            if (restoreCamera && world && world.ViewCamera) world.ViewCamera.enabled = true;
            restoreCamera = false;
            dungeonView = expeditionId = "";
            presentedRun = null;
        }

        private void HandleDungeonReply(GameRequest request, GameReply reply)
        {
            bool entered = request.action == "enter" || request.action == "debug-enter";
            if (entered && reply.accepted) { BeginRoom(reply.adventure.expedition); return; }
            if (!explorer) return;
            if (entered && !reply.accepted) dungeonView = "next";
            if ((request.action != "safe" && request.action != "risk") || !reply.accepted) return;
            var run = reply.adventure.lastRun;
            if (string.IsNullOrEmpty(run?.id)) return;
            presentedRun = run;
            dungeonView = "combat";
            explorer.Resolve(run, () => {
                if (!explorer) return;
                var next = record.adventure.expedition;
                if (next != null && next.phase == "next" && next.id == expeditionId)
                {
                    dungeonView = "next";
                    RunAdventure("enter", next.choiceId, dungeonId:next.dungeonId);
                }
                else dungeonView = "result";
            });
        }

        private static string RunSummary(DungeonRun run)
        {
            string reward = run.coins > 0 ? run.coins + GameLanguage.Text(" 코인", " coins") : "";
            if (run.feedDelta != 0) reward += GameLanguage.Text($"  사료 {run.feedDelta:+0;-0}", $"  Feed {run.feedDelta:+0;-0}");
            if (run.rareFeed > 0) reward += GameLanguage.Text("  맛있는 사료 +1", "  Rare feed +1");
            if (!string.IsNullOrEmpty(run.itemName))
                reward += (reward.Length > 0 ? "  ·  " : "") + run.itemRarity + " " + run.itemName;
            if (run.complete) return reward.Length > 0 ? reward : GameLanguage.Text("수호자를 물리쳤어요.", "Your buddy defeated the guardian.");
            if (run.outcome == "lose") return GameLanguage.Text("버디가 힘을 다 써서 탐험을 마쳤어요.", "Your buddy ran out of energy and ended the expedition.") + (reward.Length > 0 ? "  " + reward : "");
            if (run.outcome == "draw") return GameLanguage.Text("무승부로 탐험을 마쳤어요.", "The expedition ended in a draw.") + (reward.Length > 0 ? "  " + reward : "");
            return reward.Length > 0 ? reward : GameLanguage.Text("방 탐험을 마쳤어요.", "Room cleared.");
        }

        private void DrawExpedition()
        {
            if (!explorer) { adventurePanel = "dungeons"; return; }
            var ex = record.adventure.expedition;
            var run = presentedRun;
            string key = run?.dungeonId ?? ex.dungeonId;
            int room = (run?.roomIndex ?? ex.roomIndex) + 1, count = run?.roomCount ?? ex.roomCount;
            float w = Mathf.Min(vw-22, 780), x = (vw-w)/2;
            bool small = w < 620;
            Frame(new Rect(x, 10, w, small ? 90 : 54), DarkLine, Paper, 9);
            ink.Text(new Rect(x+12, 16, small ? w-24 : w-386, 33), DungeonName(key) + $"    {room} / {count}", 17, Forest, true);
            float bw = Mathf.Min(84, (w-32)/4), bx = small ? x+9 : x+w-4*(bw+5)-4, by = small ? 53 : 19;
            if (Action("dungeon.pause", new Rect(bx, by, bw, 32), explorer.Paused ? GameLanguage.Text("계속", "Resume") : GameLanguage.Text("일시정지", "Pause"))) explorer.Paused = !explorer.Paused;
            if (Action("dungeon.speed", new Rect(bx+bw+5, by, bw, 32), explorer.PlaybackSpeed == 3 ? GameLanguage.Text("3× 속도", "3× speed") : GameLanguage.Text("1× 속도", "1× speed")))
                explorer.PlaybackSpeed = explorer.PlaybackSpeed == 3 ? 1 : 3;
            if (Action("dungeon.skip", new Rect(bx+2*(bw+5), by, bw, 32), GameLanguage.Text("건너뛰기", "Skip"),
                !AdventureBusy && !explorer.Paused && (dungeonView=="travel" || dungeonView=="combat"))) explorer.Skip();
            if (Action("dungeon.home", new Rect(bx+3*(bw+5), by, bw, 32), GameLanguage.Text("마이홈", "My Home"), !AdventureBusy)) { CloseAdventure(); return; }
            if (dungeonView=="travel" || dungeonView=="combat")
            {
                if (dungeonView == "combat" && run != null)
                {
                    string health = GameLanguage.Text($"버디 체력  {Mathf.CeilToInt(explorer.PlayerHp)} / {Mathf.CeilToInt(run.maxHp)}", $"Buddy HP  {Mathf.CeilToInt(explorer.PlayerHp)} / {Mathf.CeilToInt(run.maxHp)}");
                    if (run.maxEnemyHp > 0) health += GameLanguage.Text($"     상대 체력  {Mathf.CeilToInt(explorer.EnemyHp)} / {Mathf.CeilToInt(run.maxEnemyHp)}", $"     Enemy HP  {Mathf.CeilToInt(explorer.EnemyHp)} / {Mathf.CeilToInt(run.maxEnemyHp)}");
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
                dungeonView=="result" ? run.complete ? GameLanguage.Text("수호자의 보물상자", "Guardian's Treasure Chest") : GameLanguage.Text("탐험 기록", "Expedition Journal") : GameLanguage.Text("다음 방", "Next Room");
            string detail = choosing ? spring ? GameLanguage.Text("편히 쉬면 체력을 더 많이 회복하고, 짧게 쉬면 코인을 챙겨요.", "Take a long rest to recover more health, or rest briefly and collect coins.") :
                GameLanguage.Text("안전한 길로 나아가거나 위험을 감수하고 코인을 찾아볼 수 있어요.", "Follow the safe path, or take a risk and look for coins.") : dungeonView=="result" ? RunSummary(run) : GameLanguage.Text("다음 방으로 이어지는 길이에요.", "The path leads to the next room.");
            bool offer = choosing && !string.IsNullOrEmpty(ex.eventTitle);
            if (offer) { title = ex.eventTitle; detail = ex.eventDetail; }
            if (!string.IsNullOrEmpty(adventureNotice) && (dungeonView=="next" || choosing || retryAdventure != null))
                detail = adventureNotice;
            ink.Text(new Rect(left, card.y+8, inside, 31), title, 20, Forest, true);
            ink.Text(new Rect(left, card.y+39, inside, 53), detail, 15, Dim, wrap:true);
            float y = card.yMax-52, half = (inside-8)/2;
            if (choosing)
            {
                if (Action("dungeon.safe",new Rect(left,y,half,39),offer ? GameLanguage.Text("지나가기", "Pass by") : spring ? GameLanguage.Text("충분히 쉬기", "Take a long rest") : GameLanguage.Text("안전한 길", "Take the safe path"),!AdventureBusy && !explorer.Paused))
                    RunAdventure("safe",ex.choiceId,dungeonId:ex.dungeonId);
                if (Action("dungeon.risk",new Rect(left+half+8,y,half,39),offer ? GameLanguage.Text("제안 수락", "Accept offer") : spring ? GameLanguage.Text("짧게 쉬고 탐색", "Rest and explore") : GameLanguage.Text("위험한 지름길", "Risk the shortcut"),!AdventureBusy && !explorer.Paused))
                    RunAdventure("risk",ex.choiceId,dungeonId:ex.dungeonId);
            }
            else if (dungeonView=="result")
            {
                if (Action("dungeon.finish",new Rect(left,y,inside,39),GameLanguage.Text("마이홈으로 돌아가기", "Return to My Home"),primary:true)) CloseAdventure();
            }
            else if (Action("dungeon.next",new Rect(left,y,inside,39),AdventureBusy ? GameLanguage.Text("입장 중…", "Entering…") : GameLanguage.Text("다음 방 입장", "Enter next room"),!AdventureBusy && !explorer.Paused))
                RunAdventure("enter",ex.choiceId,dungeonId:ex.dungeonId);
        }
    }
}
