using System;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly string[] MemorySectionsKo = { "첫 그림", "진화", "첫 던전 승리", "간직한 대사" };
        private static readonly string[] MemorySectionsEn = { "First Drawing", "Evolution", "First Victory", "Saved Lines" };
        private static string[] MemorySections => GameLanguage.English ? MemorySectionsEn : MemorySectionsKo;
        private MemoryNotebookState memoryBook;
        private int memoryPage;
        private bool memoryRecent, memoryLoading;
        private string memoryError = "";
        private Vector2 memoryScroll;
        private float memoryTurnTime = -1;

        private void OpenMemoryNotebook() => OpenMemoryPage(0, false);

        private void OpenMemoryPage(int pageIndex, bool recent)
        {
            if (record == null || !world || world.InteractionBusy || !InteractionFree || IsBusy ||
                settingsOpen || resetOpen || failure != null || AdventureOpen || (desktop && desktop.Active)) return;
            ShowAdventurePanel("memories");
            memoryRecent = recent;
            memoryBook = null;
            SelectMemoryPage(pageIndex);
            _ = ReadMemoryBook("status");
        }

        private void SelectMemoryPage(int index)
        {
            memoryPage = index;
            memoryScroll = Vector2.zero;
            memoryTurnTime = Time.unscaledTime;
        }

        private async Task ReadMemoryBook(string action, MemoryQuote item = null)
        {
            if (memoryLoading) return;
            memoryLoading = true;
            memoryError = "";
            var owner = record;
            try
            {
                var request = new GameRequest { op = "memories", action = action, notebookId = notebookId,
                    draftId = owner.draftId, turnId = item?.turnId, speaker = item?.speaker };
                await Task.Yield();
                var reply = await GameBridge.CallAsync(request);
                if (!this || owner != record || adventurePanel != "memories") return;
                if (!reply.ok || reply.memories == null) throw new InvalidOperationException(reply.error);
                memoryBook = reply.memories;
            }
            catch (Exception ex)
            {
                if (this && owner == record && adventurePanel == "memories")
                    memoryError = string.IsNullOrWhiteSpace(ex.Message) ? GameLanguage.Text("기억 노트를 열 수 없어요.", "Couldn't open the memory book.") : ex.Message;
            }
            finally { memoryLoading = false; }
        }

        private void DrawMemoryNotebook()
        {
            Fill(new Rect(0, 0, vw, vh), Sage);
            float width = Mathf.Min(vw - 28, 770);
            float left = (vw - width) / 2;
            ink.Text(new Rect(left + 3, 10, width - 194, 42), GameLanguage.Text("우리의 기억 노트", "Our Memory Book"), narrow ? 19 : 27, Forest, true, true);
            if (Action("memories.diary", new Rect(left + width - 182, 14, 86, 33), GameLanguage.Text("일기", "Diary"), !memoryLoading))
            {
                OpenLife(2);
                return;
            }
            if (Action("memories.home", new Rect(left + width - 90, 14, 90, 33), GameLanguage.Text("마이홈", "Home"), !memoryLoading))
            {
                CloseAdventure();
                memoryBook = null;
                return;
            }
            float tabWidth = (width - 15) / 4;
            for (int i = 0; i < MemorySections.Length; i++)
                if (Action("memories.tab." + i, new Rect(left + i * (tabWidth + 5), 64, tabWidth, 35),
                    MemorySections[i], selected:memoryPage == i)) SelectMemoryPage(i);

            var sheet = new Rect(left, 108, width, Mathf.Max(120, vh - 165));
            Frame(new Rect(sheet.x, sheet.y + 4, sheet.width, sheet.height), DarkLine, Mint, 10);
            Frame(sheet, DarkLine, Paper, 10);
            Fill(new Rect(sheet.x + 15, sheet.y + 2, 1, sheet.height - 4), Line);
            float turn = Mathf.Clamp01((Time.unscaledTime - memoryTurnTime) / .20f);
            float offset = (1 - turn) * (1 - turn) * 12;
            var body = new Rect(sheet.x + 29 + offset, sheet.y + 16, sheet.width - 48 - offset, sheet.height - 30);
            if (!string.IsNullOrEmpty(memoryError))
            {
                float h = Mathf.Max(36, GrowthTextHeight(memoryError, body.width - 113, 15));
                ink.Text(new Rect(body.x, body.y, body.width - 113, h), memoryError, 15, Ink, wrap:true);
                if (Action("memories.reload", new Rect(body.xMax - 106, body.y, 106, 32), GameLanguage.Text("다시 읽기", "Reload"), !memoryLoading))
                    _ = ReadMemoryBook("status");
                body.yMin += h + 8;
            }
            if (memoryBook == null)
            {
                if (memoryLoading) ink.Text(body, GameLanguage.Text("공책을 펼치는 중…", "Opening notebook…"), 16, Dim, anchor:TextAnchor.MiddleCenter);
            }
            else if (memoryPage == 0) DrawFirstDrawing(body);
            else if (memoryPage == 1 || memoryPage == 2) DrawLifetimeMemories(body);
            else DrawSavedLines(body);

            float navY = sheet.yMax + 11;
            if (Action("memories.previous", new Rect(left, navY, 77, 31), GameLanguage.Text("이전 장", "Previous"), memoryPage > 0))
                SelectMemoryPage(memoryPage - 1);
            ink.Text(new Rect(left + 82, navY, width - 164, 31), $"{memoryPage + 1} / {MemorySections.Length}",
                14, Dim, anchor:TextAnchor.MiddleCenter);
            if (Action("memories.next", new Rect(left + width - 77, navY, 77, 31), GameLanguage.Text("다음 장", "Next"), memoryPage + 1 < MemorySections.Length))
                SelectMemoryPage(memoryPage + 1);
        }

        private static string MemoryDate(MemoryMilestone entry)
        {
            if (entry == null || !entry.hasDate || entry.at < 0 || entry.at > 253402300799d) return GameLanguage.Text("날짜 기록 없음", "Date unknown");
            return DateTimeOffset.FromUnixTimeSeconds((long)entry.at).ToLocalTime()
                .ToString(GameLanguage.Text("yyyy. M. d.", "MMM d, yyyy"), System.Globalization.CultureInfo.InvariantCulture);
        }

        private void DrawFirstDrawing(Rect body)
        {
            var meeting = Array.Find(memoryBook.milestones, e => e.kind == "met");
            ink.Text(new Rect(body.x, body.y, body.width, 36), GameLanguage.Text($"{record.name}의 첫 그림", $"{record.name}'s First Drawing"), 22, Forest, true, true);
            ink.Text(new Rect(body.x, body.y + 39, body.width, 24), GameLanguage.Text("처음 만난 날  ·  ", "First met  ·  ") + MemoryDate(meeting), 14, Dim);
            Rect mat = new Rect(body.x, body.y + 74, body.width, Mathf.Max(20, body.height - 77));
            Frame(mat, Line, Mint, 6);
            DrawGraphPaper(Inset(mat, 2), NotebookTheme.Current.Grid, 24);
            if (original) GUI.DrawTexture(Inset(mat, 10), original, ScaleMode.ScaleToFit, true);
            Register("memories.drawing", mat);
        }

        private void DrawLifetimeMemories(Rect body)
        {
            bool evolutions = memoryPage == 1;
            ink.Text(new Rect(body.x, body.y, body.width, 36), evolutions ? GameLanguage.Text("함께 자란 날", "Growing Up Together") : GameLanguage.Text("처음 기록한 수호자 승리", "First Guardian Victory"), 22, Forest, true, true);
            var events = Array.FindAll(memoryBook.milestones, e => e.kind == (evolutions ? "evolved" : "dungeon"));
            if (events.Length == 0)
            {
                ink.Text(new Rect(body.x, body.y + 48, body.width, 78),
                    evolutions ? GameLanguage.Text("아직 기록된 진화가 없어요.", "Your buddy's first evolution will appear here.") : GameLanguage.Text("지역의 마지막 방에서 수호자를 이기면 여기에 기록해요.", "Defeat the guardian in a region's final room to record your victory here."), 16, Dim, wrap:true);
                return;
            }
            Rect viewport = new Rect(body.x, body.y + 46, body.width, Mathf.Max(30, body.height - 46));
            float width = viewport.width - 18;
            float total = 0;
            var album = record.adventure?.album ?? Array.Empty<GrowthEntry>();
            for (int i = 0; i < events.Length; i++)
            {
                var growth = evolutions ? Array.Find(album, entry => entry.stage == events[i].stage) : null;
                total += MilestoneHeight(growth, width);
            }
            memoryScroll = GUI.BeginScrollView(viewport, memoryScroll, new Rect(0, 0, width, total));
            float y = 0;
            foreach (var milestone in events)
            {
                var growth = evolutions ? Array.Find(album, entry => entry.stage == milestone.stage) : null;
                string name = evolutions ? GameLanguage.Text($"{milestone.stage}단계 진화", $"Stage {milestone.stage} Evolution") : DungeonName(milestone.region);
                if (!string.IsNullOrEmpty(growth?.title)) name += "  ·  " + growth.title;
                float textWidth = width - 28, h = MilestoneHeight(growth, width);
                ink.Text(new Rect(12, y + 8, textWidth, 22), MemoryDate(milestone), 13, Dim);
                ink.Text(new Rect(12, y + 32, textWidth, 29), name, 18, Forest, true);
                if (!string.IsNullOrEmpty(growth?.description))
                    ink.Text(new Rect(12, y + 67, textWidth, h - 78), growth.description, 15, Ink,
                        anchor:TextAnchor.UpperLeft, wrap:true);
                Fill(new Rect(0, y + h - 1, width, 1), Line);
                y += h;
            }
            GUI.EndScrollView();
        }

        private float MilestoneHeight(GrowthEntry growth, float width)
            => 80 + GrowthTextHeight(growth?.description, width - 28, 15);

        private void DrawSavedLines(Rect body)
        {
            float half = (body.width - 6) / 2;
            if (Action("memories.saved", new Rect(body.x, body.y, half, 34),
                GameLanguage.Text($"간직한 대사 {memoryBook.quotes.Length}/20", $"Saved Lines {memoryBook.quotes.Length}/20"), selected:!memoryRecent) && memoryRecent)
            { memoryRecent = false; memoryScroll = Vector2.zero; }
            if (Action("memories.recent", new Rect(body.x + half + 6, body.y, half, 34), GameLanguage.Text("최근 대화", "Recent Chats"), selected:memoryRecent) && !memoryRecent)
            { memoryRecent = true; memoryScroll = Vector2.zero; }
            var lines = memoryRecent ? memoryBook.recent : memoryBook.quotes;
            if (lines.Length == 0)
            {
                string prompt = memoryRecent ? GameLanguage.Text("버디에게 말을 걸면 이곳에서 대사를 간직할 수 있어요.", "Chat with your buddy, then save your favorite lines here.") : GameLanguage.Text("최근 대화에서 간직하고 싶은 문장을 골라 주세요.", "Open Recent Chats to pick a line to keep.");
                ink.Text(new Rect(body.x, body.y + 48, body.width, 60), prompt, 16, Dim, wrap:true);
                return;
            }
            Rect viewport = new Rect(body.x, body.y + 48, body.width, Mathf.Max(20, body.height - 48));
            float width = viewport.width - 18;
            float textWidth = width - 24;
            float total = 0;
            foreach (var line in lines) total += 50 + GrowthTextHeight(line.text, textWidth, 16);
            var previousOffset = registrationOffset;
            memoryScroll = GUI.BeginScrollView(viewport, memoryScroll, new Rect(0, 0, width, total));
            registrationOffset = previousOffset + viewport.position - memoryScroll;
            float y = 0;
            foreach (var line in lines)
            {
                bool saved = Array.Exists(memoryBook.quotes, q => q.turnId == line.turnId && q.speaker == line.speaker);
                float textHeight = GrowthTextHeight(line.text, textWidth, 16);
                ink.Text(new Rect(12, y + 3, width - 124, 27), line.speaker == "user" ? GameLanguage.Text("나", "Me") : record.name, 14, Green, true);
                string action = saved ? "remove" : "save";
                if (Action("memories." + action + "." + line.turnId + "." + line.speaker, new Rect(width - 104, y + 2, 100, 28),
                    saved ? GameLanguage.Text("보관 해제", "Remove") : GameLanguage.Text("노트에 간직", "Save Line"), !memoryLoading, selected:saved)) _ = ReadMemoryBook(action, line);
                ink.Text(new Rect(12, y + 35, textWidth, textHeight), line.text, 16, Ink, anchor:TextAnchor.UpperLeft, wrap:true);
                y += 50 + textHeight;
                Fill(new Rect(0, y - 3, width, 1), Line);
            }
            GUI.EndScrollView();
            registrationOffset = previousOffset;
        }
    }
}
