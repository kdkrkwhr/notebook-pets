using System;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private string adventurePanel = "", adventureNotice = "";
        private bool adventureLoading;
        private GameRequest retryAdventure;
        private Rect adventureButton;
        private Vector2 journalScroll;
        private DateTime nextEnergyUtc, nextDayUtc, nextClockCheckUtc;
        private int EnergyWaitSeconds => (int)Math.Max(0, Math.Ceiling((nextEnergyUtc - DateTime.UtcNow).TotalSeconds));
        private bool AdventureOpen => !string.IsNullOrEmpty(adventurePanel);
        private bool AdventureBusy => adventureLoading || adventurePanel == "transform";

        private void SyncAdventureView(AdventureState state)
        {
            if (state == null || record == null) return;
            record.adventure = state;
            SyncWallet(state.coins);
            if (world) world.SetEquipment(state.wardrobe?.equippedIds);
            var now = DateTime.UtcNow;
            nextEnergyUtc = now.AddSeconds(state.energy?.nextInSeconds ?? 0);
            nextDayUtc = now.AddHours(9).Date.AddDays(1).AddHours(-9);
            if (state.daily != null && state.daily.date != now.AddHours(9).ToString("yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture)) nextDayUtc = now;
            nextClockCheckUtc = now.AddSeconds(1);
            if (phase != "born" && world && state.walk?.kind == "wild")
                OpenWildEncounter(state.walk, "growth");
        }

        private bool dungeonLabOpened;

        private void Update()
        {
            AnimateWallet();
            TickOfficeReminder();
            UpdateLife();
            if (GameBridge.DungeonLab && !dungeonLabOpened && HomeKeysAvailable && world && record?.adventure!=null)
            {
                dungeonLabOpened=true;
                ShowAdventurePanel("dungeons");
            }
            if (adventurePanel == "explore" && explorer && explorer.Direct)
            {
                TickDungeonField();
                return;
            }
            if (adventurePanel != "growth" && adventurePanel != "story" && adventurePanel != "routine") return;
            if (AdventureBusy || IsBusy || !InteractionFree || retryAdventure != null) return;
            var now = DateTime.UtcNow;
            if (now < nextClockCheckUtc || record?.adventure?.energy == null) return;
            var energy = record.adventure.energy;
            if (now < nextDayUtc && (energy.charges >= energy.capacity || now < nextEnergyUtc)) return;
            nextClockCheckUtc = now.AddSeconds(30);
            RunAdventure("status");
        }

        private bool villageVisitPending;

        private static string ResidentId(VillageRole role) => VillageHours.Key(role);

        private static string FriendshipLine(ResidentProgress entry) => entry.points >= entry.target
            ? GameLanguage.Text($"해금한 도안 · {entry.blueprint}", $"Unlocked · {entry.blueprint}")
            : GameLanguage.Text($"호감도 {entry.points}/{entry.target} · {entry.blueprint}", $"Friendship {entry.points}/{entry.target} · {entry.blueprint}");

        private async void OpenVillageService(VillageRole role)
        {
            if (!HomeKeysAvailable || record?.adventure == null || villageVisitPending) return;
            string resident = ResidentId(role);
            if (resident != null)
            {
                var owner = record;
                var request = Interaction("adventure");
                request.action = "visit";
                request.resident = resident;
                villageVisitPending = true;
                try
                {
                    var reply = await GameBridge.CallAsync(request);
                    if (!this || record != owner || !HomeKeysAvailable) return;
                    if (!reply.ok) throw new InvalidOperationException(reply.error);
                    SyncAdventureView(reply.adventure);
                }
                catch (Exception error)
                {
                    if (this && record == owner && bubble) bubble.Say(error.Message);
                    return;
                }
                finally { villageVisitPending = false; }
            }
            if (role == VillageRole.Carpenter)
            {
                OpenHousing(true);
                return;
            }
            journalHost = role;
            boughtAccessory = false;
            if (role == VillageRole.Mayor)
            {
                OpenBuddyWork(true);
                return;
            }
            string panel = role == VillageRole.Board ? "routine" : role == VillageRole.Tailor ? "catalog" :
                role == VillageRole.Captain ? "growth" : "dungeons";
            ShowAdventurePanel(panel);
            if (panel == "growth" && record.adventure.walk?.kind == "wild")
                OpenWildEncounter(record.adventure.walk, "growth");
            RunAdventure("status");
        }

        private void DrawAdventureButton()
        {
            if (HudButton("adventure.open", adventureButton, HudIcon.Book, narrow ? "" : GameLanguage.Text("수첩","Journal"),
                GameLanguage.Text("성장·탐험 수첩","Adventure Journal"), InteractionFree && world && !world.InteractionBusy))
            {
                if (world.Visiting) world.ReturnFromAnnex();
                ShowAdventurePanel("growth");
                if (record.adventure.walk?.kind == "wild")
                    OpenWildEncounter(record.adventure.walk, "growth");
                RunAdventure("status");
            }
        }

        private void ShowAdventurePanel(string panel)
        {
            if (adventurePanel != panel)
            {
                if (adventurePanel == "life") ReleaseDiary();
                if (adventurePanel == "album") CloseAlbumPreview();
                if (adventurePanel == "catalog") CloseCatalogPreview();
                if (adventurePanel == "wild") CloseWildEncounter();
                if (Event.current != null) GUI.FocusControl(null);
                journalScroll = Vector2.zero;
                adventureNotice = "";
            }
            adventurePanel = panel;
            if (world) { world.StopRoutine(); world.SetActivityPaused(true); }
            if (bubble) bubble.Dismiss();
        }

        private void CloseAdventure()
        {
            ReleaseDiary();
            CloseDungeonScene();
            CloseWildEncounter();
            CloseAlbumPreview();
            CloseCatalogPreview();
            adventurePanel = adventureNotice = "";
            if (world)
            {
                world.SetActivityPaused(false);
                if (journalHost == VillageRole.Tailor && boughtAccessory)
                    world.VillageFarewell(VillageRole.Tailor, true);
            }
            boughtAccessory = false;
            journalHost = null;
        }

        private void OpenEvolution()
        {
            if (AdventureBusy || record.adventure == null || !record.adventure.ready || record.adventure.blocked) return;
            ShowAdventurePanel("evolution");
            RunAdventure("prepare");
        }

        private void RunAdventure(string action, string choiceId = null, string routeId = null, string dungeonId = null,
            string itemId = null, string day = null, int fieldTick = 0, string fieldTrace = null)
        {
            if (AdventureBusy || !InteractionFree || record == null) return;
            var request = new GameRequest {
                op = "adventure", action = action, draftId = record.draftId, notebookId = notebookId,
                stage = record.adventure?.stage ?? 1, choiceId = choiceId, routeId = routeId, dungeonId = dungeonId,
                itemId = itemId, day = day, fieldTick = fieldTick, fieldTrace = fieldTrace,
                requestId = Guid.NewGuid().ToString("N")
            };
            if (retryAdventure != null && retryAdventure.draftId == request.draftId &&
                retryAdventure.action == action && retryAdventure.stage == request.stage &&
                retryAdventure.choiceId == choiceId && retryAdventure.routeId == routeId && retryAdventure.dungeonId == dungeonId &&
                retryAdventure.itemId == itemId && retryAdventure.day == day &&
                retryAdventure.fieldTick == fieldTick && retryAdventure.fieldTrace == fieldTrace)
                request = retryAdventure;
            _ = UpdateAdventure(request);
        }

        private async Task UpdateAdventure(GameRequest request)
        {
            adventureLoading = true;
            adventureNotice = "";
            var owner = record;
            try
            {
                await Task.Yield();
                GameReply reply = await GameBridge.CallAsync(request);
                if (!this || record != owner) return;
                if (reply == null || !reply.ok || reply.adventure == null)
                    throw new InvalidOperationException(reply?.error ?? GameLanguage.Text("수첩을 불러오지 못했어요.", "Couldn't load the journal."));
                if (request.action != "status" || retryAdventure?.action == "status") retryAdventure = null;
                if (request.action == "debug-rebirth" && reply.accepted)
                {
                    await Request(new GameRequest { op = "load" });
                    if (this && phase == "born" && failure == null)
                    {
                        ShowAdventurePanel("growth");
                        adventureNotice = reply.line;
                    }
                    return;
                }
                var state = reply.adventure;
                int before = owner.adventure?.stage ?? 1;
                if (reply.care != null) owner.care = reply.care;
                SyncAdventureView(state);
                if (journalHost == VillageRole.Tailor && request.action == "buy" && reply.accepted)
                    boughtAccessory = true;
                owner.element = state.element;
                adventureNotice = reply.line ?? "";
                if (request.action == "evolve" && reply.accepted && state.stage > before)
                {
                    adventurePanel = "transform";
                    world.PlayEvolution(owner.recipeJson, owner.species, state.stage, state.element, () => {
                        if (!this || record != owner) return;
                        CloseAdventure();
                        if (bubble) bubble.Say(GameLanguage.Text("한 뼘 더 자랐어!", "Look how much I've grown!"));
                    });
                }
                else if (before != state.stage)
                    world.ApplyGrowth(owner.recipeJson, owner.species, state.stage, state.element);
                if (request.action == "walk" && reply.accepted)
                {
                    if (state.walk?.kind == "story") ShowAdventurePanel("story");
                    else if (state.walk?.kind == "wild") OpenWildEncounter(state.walk, adventurePanel);
                    else if (adventurePanel == "story") ShowAdventurePanel("growth");
                    adventureNotice = reply.line ?? "";
                }
                HandleWildReply(reply);
                if (reply.accepted && (request.action == "collect" || request.action == "leave") &&
                    !string.IsNullOrEmpty(request.choiceId) && request.choiceId == state.lastStory?.choiceId)
                    PlayStoryOutcomeFeedback(request.choiceId);
                HandleDungeonReply(request, reply);
            }
            catch (Exception ex)
            {
                if (this && record == owner)
                {
                    retryAdventure = request;
                    adventureNotice = string.IsNullOrEmpty(ex.Message) ? GameLanguage.Text("수첩을 읽을 수 없어요.", "Couldn't read the journal.") : ex.Message;
                    if (adventurePanel == "transform") adventurePanel = "growth";
                    if (adventurePanel == "wild")
                    {
                        string message = adventureNotice;
                        ShowAdventurePanel("growth");
                        adventureNotice = message;
                    }
                }
            }
            finally { adventureLoading = false; }
        }

        private void DrawAdventure()
        {
            using var motion = motions.Panel(adventurePanel, new Rect(0, 0, vw, vh), .024f);
            switch (adventurePanel)
            {
                case "life": DrawLifeJournal(); return;
                case "memories": DrawMemoryNotebook(); return;
                case "evolution": DrawEvolutionPanel(); return;
                case "album": DrawGrowthAlbum(); return;
                case "office": DrawOffice(false); return;
                case "work": DrawBuddyWork(); return;
                case "catalog": DrawItemCatalog(); return;
                case "story": DrawWalkStoryModal(); return;
                case "wild": DrawWildEncounter(); return;
                case "routine": DrawDailyRoutine(); return;
                case "transform": return;
                case "dungeons": DrawDungeonMap(); return;
                case "explore": DrawExpedition(); return;
                default: DrawGrowthJournal(); return;
            }
        }

        private void DrawGrowthJournal()
        {
            Fill(new Rect(0, 0, vw, vh), Sage);
            float w = Mathf.Min(vw - 32, 760), x = (vw - w) / 2;
            ink.Text(new Rect(x, 10, w - 108, 41), GameBridge.Laboratory ? GameLanguage.Text("성장·탐험 실험실", "Adventure Lab") : GameLanguage.Text("성장·탐험 수첩", "Adventure Journal"), 24, Forest, true, true);
            if (Action("adventure.home", new Rect(x+w-94, 12, 94, 34), GameLanguage.Text("마이홈", "Home"), !AdventureBusy)) CloseAdventure();
            var viewport = new Rect(x, 61, w, Mathf.Max(60, vh - 68));
            float inner = w - 18;
            journalScroll = GUI.BeginScrollView(viewport, journalScroll, new Rect(0,0,inner,GameBridge.Laboratory ? 875 : 825));
            registrationOffset = viewport.position - journalScroll;
            DrawGrowthSummary(new Rect(0, 0, inner, 185));
            float tab = (inner - 24) / 5;
            if (Action("growth.album", new Rect(0, 194, tab, 37), GameLanguage.Text("성장 앨범", "Growth Album"), !AdventureBusy)) ShowAdventurePanel("album");
            if (Action("growth.dungeons", new Rect(tab+6, 194, tab, 37), GameLanguage.Text("던전 지도", "Dungeon Map"), !AdventureBusy)) ShowAdventurePanel("dungeons");
            if (Action("growth.catalog", new Rect(2*(tab+6), 194, tab, 37), GameLanguage.Text("아이템 도감", "Item Catalog"), !AdventureBusy)) ShowAdventurePanel("catalog");
            if (Action("growth.routine", new Rect(3*(tab+6), 194, tab, 37), GameLanguage.Text("오늘의 일과", "Daily Routine"), !AdventureBusy)) ShowAdventurePanel("routine");
            if (Action("growth.work", new Rect(4*(tab+6),194,tab,37), GameLanguage.Text("업무","Buddy Work"), !AdventureBusy)) OpenBuddyWork();
            Frame(new Rect(0, 244, inner, 179), Line, Paper, 10);
            var walk = record.adventure?.walk;
            bool pending = walk != null && !string.IsNullOrEmpty(walk.kind) && walk.kind != "none";
            string title = pending ? walk.title : GameLanguage.Text("오늘의 활동", "Today's Activities");
            string details = pending ? walk.description : GameLanguage.Text($"산책 {record.care?.energy ?? 0} / {record.care?.energyMax ?? 5}회  ·  산책 중 새 이야기와 던전을 발견해요.", $"Walks: {record.care?.energy ?? 0}/{record.care?.energyMax ?? 5}. Go for a walk to discover stories and dungeons.");
            ink.Text(new Rect(14, 251, inner-28, 31), title, 18, Forest, true);
            ink.Text(new Rect(14, 287, inner-28, 64), details, 15, Ink, wrap:true);
            float b = (inner-38) / 2;
            var l = new Rect(14, 363, b, 41);
            var r = new Rect(22+b, 363, b, 41);
            if (walk?.kind == "story")
            {
                if (Action("growth.story", new Rect(l.x, l.y, inner-28, l.height), GameLanguage.Text("산책 이야기 이어가기", "Continue Walk Story"), !AdventureBusy, primary:true))
                    ShowAdventurePanel("story");
            }
            else if (walk?.kind == "wild")
            {
                if (Action("growth.wild", new Rect(l.x,l.y,inner-28,l.height), GameLanguage.Text("야생 친구 만나기", "Meet the wild buddy"), !AdventureBusy, primary:true))
                    OpenWildEncounter(walk, "growth");
            }
            else if (pending)
            {
                if (Action("walk.first", l, GameLanguage.Text("챙겨 가기", "Collect"), !AdventureBusy))
                    RunAdventure("collect", walk.choiceId);
                if (Action("walk.second", r, GameLanguage.Text("지나가기", "Pass By"), !AdventureBusy))
                    RunAdventure("leave", walk.choiceId);
            }
            else
            {
                if (Action("growth.train", l, GameLanguage.Text("훈련하기", "Train"), !AdventureBusy)) RunAdventure("train");
                if (Action("growth.walk", r, GameLanguage.Text("산책하기", "Go for a Walk"), !AdventureBusy, primary:true)) RunAdventure("walk");
            }
            bool history = !pending && !string.IsNullOrEmpty(record.adventure?.lastStory?.choiceId);
            float messageWidth = history ? inner-155 : inner-10;
            ink.Text(new Rect(5, 429, messageWidth, 66), adventureLoading ? GameLanguage.Text("수첩을 펼치는 중…", "Opening journal…") : adventureNotice, 15, Forest, wrap:true);
            if (history && Action("growth.story", new Rect(inner-140, 438, 140, 36), GameLanguage.Text("지난 이야기", "Last Story"), !AdventureBusy))
                ShowAdventurePanel("story");
            if (GameBridge.Laboratory && record.adventure != null)
            {
                bool finalStage = record.adventure.stage == 4;
                if (Action(finalStage ? "lab.rebirth" : "lab.ready", new Rect(0, 500, inner, 40),
                    finalStage ? GameLanguage.Text("테스트 공책 · 새싹기부터 다시 테스트", "Test notebook · Restart from the first stage") : GameLanguage.Text("테스트 공책 · 다음 진화 조건 채우기", "Test notebook · Meet the next evolution requirements"), !AdventureBusy))
                    RunAdventure(finalStage ? "debug-rebirth" : "debug-ready");
            }
            float row = GameBridge.Laboratory ? 550 : 500;
            ink.Text(new Rect(5,row,inner-10,28), GameLanguage.Text("주민과 가구 도안", "Residents and furniture blueprints"), 18, Forest, true);
            row += 30;
            foreach (var resident in record.adventure.residents ?? Array.Empty<ResidentProgress>())
            {
                ink.Text(new Rect(9,row,inner-18,26), FriendshipLine(resident), 15, Ink);
                row += 27;
            }
            row += 10;
            ink.Text(new Rect(5,row,inner-10,28), GameLanguage.Text("업무 성향과 진화 경로", "Work aptitudes and evolution paths"), 18, Forest, true);
            row += 30;
            foreach (var trait in record.adventure.aptitudes ?? Array.Empty<AptitudeProgress>())
            {
                ink.Text(new Rect(9,row,inner-18,26), $"{AptitudeName(trait.id)}  {trait.points}/{trait.target}  ·  {trait.path}", 15, Ink);
                row += 27;
            }
            GUI.EndScrollView();
            registrationOffset = Vector2.zero;
        }
    }
}
