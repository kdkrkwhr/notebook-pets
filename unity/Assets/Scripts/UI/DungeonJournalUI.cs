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
                case "hellgate": return "지옥문";
                case "icekingdom": return "얼음왕국";
                case "dreamforest": return "몽환의 숲";
                case "sunkenpalace": return "침몰한 왕궁";
                case "clockworkcity": return "잊혀진 태엽도시";
                default: return "던전";
            }
        }

        private void DrawDungeonMap()
        {
            Rect area = GrowthPage("던전 지도", "dungeon.back");
            if (adventurePanel != "dungeons" || record.adventure == null) return;
            var state = record.adventure;
            var active = state.expedition;
            bool underway = !string.IsNullOrEmpty(active?.id);
            var entries = state.dungeons ?? Array.Empty<DungeonEntry>();
            float w = area.width - 19, height = 190 + entries.Length * 68;
            dungeonScroll = GUI.BeginScrollView(area, dungeonScroll, new Rect(0, 0, w, height));
            registrationOffset = area.position - dungeonScroll;
            ink.Text(new Rect(1, 0, w, 28), $"산책 에너지 {record.care?.energy ?? 0} / {record.care?.energyMax ?? 5}    ·    {state.coins} 코인", 18, Forest, true);
            ink.Text(new Rect(1, 31, w, 41), GameBridge.Laboratory ? "테스트 입장을 누르면 이 공책으로 원하는 던전을 바로 탐험해요." :
                "산책에서 발견한 입구를 선택하세요. 방에 들어갈 때마다 산책 에너지 1회를 사용해요.", 14, Dim, wrap:true);
            float y = 78;
            foreach (var entry in entries)
            {
                bool current = underway && active.dungeonId == entry.id;
                var row = new Rect(0, y, w, 60);
                Frame(row, current ? Green : Line, Paper, 8);
                ink.Text(new Rect(13, y + 4, w - 136, 28), DungeonName(entry.id), 17, Forest, true);
                string status = current ? $"{active.roomIndex+1} / {active.roomCount}번째 방 · 탐험 중" :
                    entry.cleared ? "오늘 탐험 완료" : entry.discovered ? $"입구 발견  ·  {entry.roomCount}개의 방  ·  {GrowthElementName(entry.bossElement)} 수호자" : "아직 발견하지 않은 입구";
                ink.Text(new Rect(13, y + 33, w - 136, 22), status, 13, Dim);
                bool lab = GameBridge.Laboratory;
                bool enabled = !AdventureBusy && (current || lab || (entry.discovered && !underway));
                if (Action("dungeon.enter."+entry.id, new Rect(w - 113, y + 11, 103, 37),
                    current ? "탐험 계속" : lab ? "테스트 입장" : "들어가기", enabled, primary:current || entry.discovered))
                {
                    if (current && active.phase == "choice") BeginRoom(active);
                    else RunAdventure(current || !lab ? "enter" : "debug-enter", current ? active.choiceId : null, dungeonId:entry.id);
                }
                y += 68;
            }
            var last = state.lastRun;
            string note = !string.IsNullOrEmpty(adventureNotice) ? adventureNotice :
                !string.IsNullOrEmpty(last?.id) ? "최근 기록   " + DungeonName(last.dungeonId) + " · " + RunSummary(last) : "";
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
            string reward = run.coins > 0 ? run.coins + " 코인" : "";
            if (!string.IsNullOrEmpty(run.itemName))
                reward += (reward.Length > 0 ? "  ·  " : "") + run.itemRarity + " " + run.itemName;
            if (run.complete) return reward.Length > 0 ? reward : "수호자를 물리쳤어요.";
            if (run.outcome == "lose") return "버디가 힘을 다 써서 탐험을 마쳤어요." + (reward.Length > 0 ? "  " + reward : "");
            if (run.outcome == "draw") return "무승부로 탐험을 마쳤어요." + (reward.Length > 0 ? "  " + reward : "");
            return reward.Length > 0 ? reward : "방 탐험을 마쳤어요.";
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
            if (Action("dungeon.pause", new Rect(bx, by, bw, 32), explorer.Paused ? "계속" : "일시정지")) explorer.Paused = !explorer.Paused;
            if (Action("dungeon.speed", new Rect(bx+bw+5, by, bw, 32), explorer.PlaybackSpeed == 3 ? "3× 속도" : "1× 속도"))
                explorer.PlaybackSpeed = explorer.PlaybackSpeed == 3 ? 1 : 3;
            if (Action("dungeon.skip", new Rect(bx+2*(bw+5), by, bw, 32), "건너뛰기",
                !AdventureBusy && !explorer.Paused && (dungeonView=="travel" || dungeonView=="combat"))) explorer.Skip();
            if (Action("dungeon.home", new Rect(bx+3*(bw+5), by, bw, 32), "마이홈", !AdventureBusy)) { CloseAdventure(); return; }
            if (dungeonView=="travel" || dungeonView=="combat")
            {
                if (dungeonView == "combat" && run != null)
                {
                    string health = $"버디 체력  {Mathf.CeilToInt(explorer.PlayerHp)} / {Mathf.CeilToInt(run.maxHp)}";
                    if (run.maxEnemyHp > 0) health += $"     상대 체력  {Mathf.CeilToInt(explorer.EnemyHp)} / {Mathf.CeilToInt(run.maxEnemyHp)}";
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
            string title = choosing ? spring ? "회복의 샘" : trap ? "바닥에 숨은 함정" : "두 갈래 길" :
                dungeonView=="result" ? run.complete ? "수호자의 보물상자" : "탐험 기록" : "다음 방";
            string detail = choosing ? spring ? "편히 쉬면 체력을 더 많이 회복하고, 짧게 쉬면 코인을 챙겨요." :
                "안전한 길로 나아가거나 위험을 감수하고 코인을 찾아볼 수 있어요." : dungeonView=="result" ? RunSummary(run) : "다음 방으로 이어지는 길이에요.";
            if (!string.IsNullOrEmpty(adventureNotice) && (dungeonView=="next" || choosing || retryAdventure != null))
                detail = adventureNotice;
            ink.Text(new Rect(left, card.y+8, inside, 31), title, 20, Forest, true);
            ink.Text(new Rect(left, card.y+39, inside, 53), detail, 15, Dim, wrap:true);
            float y = card.yMax-52, half = (inside-8)/2;
            if (choosing)
            {
                if (Action("dungeon.safe",new Rect(left,y,half,39),spring ? "충분히 쉬기" : "안전한 길",!AdventureBusy && !explorer.Paused))
                    RunAdventure("safe",ex.choiceId,dungeonId:ex.dungeonId);
                if (Action("dungeon.risk",new Rect(left+half+8,y,half,39),spring ? "짧게 쉬고 탐색" : "위험한 지름길",!AdventureBusy && !explorer.Paused))
                    RunAdventure("risk",ex.choiceId,dungeonId:ex.dungeonId);
            }
            else if (dungeonView=="result")
            {
                if (Action("dungeon.finish",new Rect(left,y,inside,39),"마이홈으로 돌아가기",primary:true)) CloseAdventure();
            }
            else if (Action("dungeon.next",new Rect(left,y,inside,39),AdventureBusy ? "입장 중…" : "다음 방 입장",!AdventureBusy && !explorer.Paused))
                RunAdventure("enter",ex.choiceId,dungeonId:ex.dungeonId);
        }
    }
}
