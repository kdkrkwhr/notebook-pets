using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [Serializable] public sealed class OfficeTaskInput
    {
        public string title, due, state;
    }

    [Serializable] public sealed class OfficeTaskSuggestion
    {
        public string title, due, state, original;
        public bool duplicate, shortened;
        [NonSerialized] public bool selected;
        [NonSerialized] public Vector2 scroll;
    }

    [Serializable] public sealed class OfficeEntry
    {
        public string itemId, day, state, title, due, details, attention, text;
        public int revision;
    }

    [Serializable] public sealed class OfficeChecklist
    {
        public string itemId, title, repeatRule, day, nextAt;
        public int revision;
        public bool paused;
        public OfficeEntry[] items;
        [NonSerialized] public string lines;
    }

    [Serializable] public sealed class OfficeFile
    {
        public string extension, fileData;
    }

    [Serializable] public sealed class OfficeLog
    {
        public string today, caption, report, mode;
        public int offset;
        public OfficeEntry[] entries;
        public OfficeChecklist[] lists;
    }

    [Serializable] public sealed class OfficeAlarm
    {
        public string time, nextAt;
        public bool notified, snoozed;
    }

    internal sealed class OfficeSession
    {
        internal OfficeLog log;
        internal const int Today = 3, Lists = 4;
        internal OfficeChecklist listDraft;
        internal string selectedList;
        internal bool removeList;
        internal Vector2 checklistScroll;
        internal OfficeComparison comparison;
        internal int tab = Today, filter = -1, todayFilter = -1;
        internal OfficeAlarm alarm;
        internal DateTime nextAlarm;
        internal bool alarmOpen, checking;
        internal float nextTick;
        internal string alarmTime;
        internal int[] pendingCounts;
        internal DateTime pendingDate;
        internal void SetAlarm(OfficeAlarm value)
        {
            alarm = value;
            if (value == null || !DateTime.TryParseExact(value.nextAt, "yyyy-MM-dd'T'HH:mm",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out nextAlarm))
                nextAlarm = DateTime.MaxValue;
            if (value == null || value.snoozed) pendingCounts = null;
        }

        internal bool busy, reviewing, deleting;
        internal string notice = "", task = "", source = "", filename = "", answer = "";
        internal OfficeEntry draft;
        internal OfficeTaskSuggestion[] tasks;
        internal int taskPage;
        internal Vector2 listScroll, noteScroll, taskScroll, sourceScroll, resultScroll, reportScroll;

        internal void Edit(OfficeEntry original = null)
        {
            deleting = false;
            notice = "";
            noteScroll = Vector2.zero;
            draft = original == null ? new OfficeEntry {state="todo", title="", due="", details=""} :
                new OfficeEntry {itemId=original.itemId, revision=original.revision, state=original.state,
                    title=original.title, due=original.due, details=original.details};
        }

        internal void ClearReference()
        {
            reviewing = false;
            source = filename = "";
            sourceScroll = Vector2.zero;
        }
    }

    public sealed partial class BirthScreen
    {
        private OfficeSession desk = new OfficeSession();
        private static string OfficeLabel(string ko, string en) => GameLanguage.Text(ko,en);

        private void OpenOffice(bool overlay)
        {
            if (overlay) desktop.OpenOffice();
            else ShowAdventurePanel("office");
            desk.reviewing = desk.deleting = desk.alarmOpen = false;
            if (!desk.busy && desk.draft == null && desk.tasks == null && desk.listDraft == null && desk.comparison == null)
            {
                desk.tab = OfficeSession.Today;
                desk.todayFilter = -1;
                _ = ReadOffice();
            }
        }

        private Task ReadOffice(string mode = "week", int offset = 0)
        {
            var request = Interaction("office");
            request.action = "list";
            request.mode = mode;
            request.offset = offset;
            return RequestOffice(request);
        }

        private void StoreOffice(OfficeEntry item, bool remove = false, bool done = false)
        {
            var request = Interaction("office");
            request.action = remove ? "delete" : "save";
            request.choiceId = done ? "done" : item.state;
            request.message = item.title.Trim();
            request.day = item.due.Trim();
            request.details = item.details.Trim();
            request.itemId = item.itemId;
            request.revision = item.revision;
            _ = RequestOffice(request);
        }

        private void SendOffice()
        {
            if (!desk.reviewing || BasicMode) return;
            desk.reviewing = false;
            var request = Interaction("office");
            request.action = "assist";
            request.provider = settings.active;
            request.message = desk.task.Trim();
            request.details = desk.source.Trim();
            request.approved = true;
            _ = RequestOffice(request);
        }

        private async Task RequestOffice(GameRequest request)
        {
            var current = desk;
            if (current.busy) return;
            current.busy = true;
            current.notice = request.action == "assist" ?
                OfficeLabel("버디가 초안을 쓰고 있어요. 잠시 닫아도 돼요.", "Writing your draft. You can close this panel.") :
                OfficeLabel("업무 노트를 확인하고 있어요…","Opening the work log…");
            try
            {
                await Task.Yield();
                if (!this || current != desk) return;
                var result = await GameBridge.CallAsync(request);
                if (!this || current != desk) return;
                if (!result.ok) { current.notice = result.error; return; }
                current.notice = "";
                if (request.action == "assist")
                {
                    current.answer = result.officeText;
                    current.resultScroll = Vector2.zero;
                    current.notice = OfficeLabel("저장 전 초안이에요. 내용을 확인해 주세요.", "Unsaved draft. Review before using.");
                    if (bubble && desktop && desktop.Active && !desktop.OfficeOpen)
                        bubble.Say(OfficeLabel("초안을 다 썼어. 업무 노트에서 확인해 줘!", "Your draft is ready in the work log."));
                    return;
                }
                if (request.action == "extract")
                {
                    if (result.officeCandidates == null || result.officeCandidates.Length == 0)
                    {
                        current.notice = OfficeLabel("할 일이 보이지 않아요. 각 줄을 ‘할 일’이나 ‘회신 대기’로 시작해 보세요.",
                            "No tasks found. Start each action line with “TODO” or “Waiting for”.");
                        return;
                    }
                    current.tasks = result.officeCandidates;
                    current.taskPage = 0;
                    current.tab = 1;
                    if (result.officeTruncated)
                        current.notice = OfficeLabel("앞 40건만 표시해요. 나머지는 나눠서 확인해 주세요.",
                            "Showing the first 40 suggestions. Review the rest separately.");
                    return;
                }
                current.log = result.office;
                current.SetAlarm(result.officeAlarm);
                current.reportScroll = current.listScroll = Vector2.zero;
                if (request.action.StartsWith("list-",StringComparison.Ordinal))
                {
                    current.removeList = false;
                    current.listDraft = null;
                    current.selectedList = request.action == "list-remove" ? null :
                        string.IsNullOrEmpty(request.itemId) ? current.log.lists[0].itemId : request.itemId;
                    current.checklistScroll = Vector2.zero;
                    if (request.action == "list-remove")
                        current.notice = OfficeLabel("목록을 삭제했어요. 기존 업무 기록은 남아 있어요.", "List removed. Existing journal entries are kept.");
                }
                else if (request.action == "import-tasks")
                {
                    int skipped = request.officeItems.Length - result.officeAdded;
                    current.tasks = null;
                    current.tab = 0;
                    current.filter = -1;
                    current.notice = OfficeLabel($"업무 {result.officeAdded}건을 등록했어요. 중복 {skipped}건은 건너뛰었어요.",
                        $"Added {result.officeAdded} to the log. Skipped {skipped} duplicates.");
                }
                else if (request.action == "alarm" || request.action == "mute" || request.action == "later")
                {
                    current.alarmOpen = false;
                    current.notice = request.action == "mute" ? OfficeLabel("업무 알림을 껐어요.", "Reminders are off.") :
                        request.action == "later" ? OfficeLabel("30분 뒤에 다시 확인할게요.", "I’ll check again in 30 minutes.") :
                        OfficeLabel("매일 확인할 시각을 저장했어요.", "Daily reminder time saved.");
                }
                else if (request.action != "list")
                {
                    current.deleting = false;
                    current.draft = null;
                    current.todayFilter = -1;
                    if (current.tab != OfficeSession.Today && current.tab != OfficeSession.Lists) current.tab = 0;
                    current.filter = -1;
                    current.notice = request.action == "delete" ? OfficeLabel("기록을 삭제했어요.", "Entry deleted.") :
                        OfficeLabel("이 공책에 저장했어요.", "Saved to this notebook.");
                }
            }
            catch (Exception) { current.notice = OfficeLabel("노트를 다시 열어 저장 상태를 확인해 주세요.", "Reopen your log to check what was saved."); }
            finally { current.busy = false; }
        }

        private void OfficeDocumentDropped(string[] paths)
        {
            if (desk.busy || !InteractionFree) return;
            desktop.OpenOffice();
            desk.reviewing = desk.alarmOpen = false;
            if (desk.draft != null || desk.listDraft != null || desk.tasks != null || desk.answer.Length > 0)
            {
                desk.notice = OfficeLabel("열어 둔 기록이나 초안을 먼저 닫아 주세요.", "Close the open entry or draft first.");
                return;
            }
            desk.tab = 1;
            if (paths == null || paths.Length == 0)
                desk.notice = OfficeLabel("파일은 한 번에 5개까지 놓아 주세요.", "Drop up to five files at once.");
            else if (desk.comparison != null || paths.Length > 1) AddComparisonFiles(paths);
            else if (desk.source.Length > 0)
                desk.notice = OfficeLabel("참고 내용을 비우거나 파일 비교를 열어 주세요.", "Clear your reference or open Compare.");
            else _ = PreviewDocument(paths[0]);
        }

        private async Task PreviewDocument(string path)
        {
            var current = desk;
            if (current.busy || string.IsNullOrEmpty(path)) return;
            current.busy = true;
            current.reviewing = false;
            current.notice = OfficeLabel("이 PC에서 문서를 읽고 있어요…", "Reading the document on this PC…");
            try
            {
                var request = await Task.Run(() => ReadOfficeFiles(new[] {path})[0]);
                if (!this || desk != current) return;
                var result = await GameBridge.CallAsync(new GameRequest {
                    op="office-preview",extension=request.extension,fileData=request.fileData});
                if (!this || desk != current) return;
                if (!result.ok) { current.notice = result.error; return; }
                current.filename = Path.GetFileName(path);
                current.source = result.officeText;
                current.sourceScroll = Vector2.zero;
                current.notice = result.officeTruncated ?
                    OfficeLabel("긴 문서라 앞부분만 가져왔어요. 전송 전에 확인하세요.", "Long document. Review the excerpt before sending.") :
                    OfficeLabel("PC에서 읽은 미리보기예요. 전송 전에 편집할 수 있어요.", "Local preview. You can edit it before sending.");
            }
            catch (Exception) { current.notice = OfficeLabel("8MB 이하의 지원 파일 한 개를 골라 주세요.", "Choose a supported local file up to 8 MB."); }
            finally { current.busy = false; }
        }
    }
}
