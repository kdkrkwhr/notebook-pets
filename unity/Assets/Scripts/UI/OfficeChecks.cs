#if UNITY_STANDALONE_WIN
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
#if !UNITY_EDITOR
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr length);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);

        // The token-checked private player delivers the same HDROP an Explorer drop produces.
        private void ProbeOfficeDrop(params string[] files)
        {
            var hwnd=DesktopPetWindow.FindPlayerWindow();
            var point=world.PetScreenPoint;
            HudExpect(hwnd!=IntPtr.Zero && world.PetUnderScreenPoint(point),"Missing desktop drop target.");
            var bytes=Encoding.Unicode.GetBytes(string.Join("\0",files)+"\0\0");
            IntPtr buffer=GlobalAlloc(0x42,(UIntPtr)(uint)(20+bytes.Length));
            IntPtr pointer=GlobalLock(buffer);
            if (pointer==IntPtr.Zero) throw new InvalidOperationException("Could not stage the file drop.");
            Marshal.WriteInt32(pointer,0,20);
            Marshal.WriteInt32(pointer,4,(int)point.x);
            Marshal.WriteInt32(pointer,8,Screen.height-1-(int)point.y);
            Marshal.WriteInt32(pointer,16,1);
            Marshal.Copy(bytes,0,IntPtr.Add(pointer,20),bytes.Length);
            GlobalUnlock(buffer);
            SendMessageW(hwnd,0x0233,buffer,IntPtr.Zero);
        }
#endif

        private async Task CheckMeetingTasks(string language)
        {
            await PressHud("office.tab.1");
            desk.source=OfficeLabel("회의록\n할 일: 제안서 초안 공유 (내일까지)\n회신 대기: 협력사 일정 확인\n- [ ] 현장 사진 정리\n- [x] 계약 검토",
                "Meeting minutes\nTODO: Share proposal draft by tomorrow\nWaiting for: Vendor timeline\n- [ ] Sort event photos\n- [x] Review contract");
            await PressHud("office.extract");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.tasks?.Length==3 && desk.tasks[0].due==OfficeDate(DateTime.Today.AddDays(1)) &&
                desk.tasks[1].state=="waiting" && !Array.Exists(desk.tasks,t=>t.selected),"Bad meeting preview.");
            await PressHud("office.tasks.cancel");
            HudExpect(desk.tasks==null && desk.log.entries.Length==5 && desk.source.Length>0,"Cancelling changed the log.");
            await PressHud("office.extract");
            await ProbeUntil(()=>!desk.busy);
            await PressHud("office.tasks.all");
            await PressHud("office.tasks.next");
            await PressHud("office.tasks.2.pick");
            await PressHud("office.tasks.prev");
            await CaptureHud("meeting-"+language);
            desk.tasks[1].due="2026-02-30";
            await PressHud("office.tasks.save");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.tasks!=null && desk.log.entries.Length==5 && desk.notice.Length>0,"Invalid dates must keep the preview.");
            desk.tasks[1].due="";
            var title=desk.tasks[0].title;
            var ignored=desk.tasks[2].title;
            await PressHud("office.tasks.save");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.tasks==null && desk.tab==0 && desk.log.entries.Length==7,"Could not save selected tasks: "+desk.notice);
            await PressHud("office.tab.3");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.report.Contains(title) && !desk.log.report.Contains(ignored) &&
                Array.Exists(desk.log.entries,r=>r.attention=="reply"),"Imported work did not persist in the briefing and report.");
            await PressHud("office.tab.1");
            await PressHud("office.extract");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(Array.FindAll(desk.tasks,t=>t.duplicate).Length==2,"Could not detect duplicate entries.");
            await PressHud("office.tasks.cancel");
            desk.answer=desk.source;
            await PressHud("office.extract");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.tasks?.Length==3,"Cannot review tasks from a local draft.");
            await PressHud("office.tasks.cancel");
        }

        private async Task CheckOfficeLists(string language)
        {
            await PressHud("office.tab.4");
            await ProbeUntil(()=>!desk.busy);
            await PressHud("office.lists.new");
            desk.listDraft.title=OfficeLabel("주간보고 준비","Weekly report");
            desk.listDraft.lines=OfficeLabel("팀별 실적 확인\n이번 주 진행 상황 정리\n다음 주 일정 공유",
                "Review results by team\nSummarize progress this week\nShare next week’s schedule");
            await PressHud("office.rule.weekly");
            await CaptureHud("schedule-"+language);
            await PressHud("office.lists.save");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.lists?.Length==1 && desk.log.entries.Length==10 &&
                desk.log.lists[0].nextAt==OfficeDate(DateTime.Today.AddDays(7)),"List not saved: "+desk.notice);
            await PressHud("office.lists.toggle.0");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.lists[0].items[0].state=="done","Task not completed.");
            await CaptureHud("checklist-"+language);
            await PressHud("office.lists.toggle.0");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.lists[0].items[0].due==OfficeDate(DateTime.Today),"Undo lost due date.");
            await PressHud("office.lists.pause");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.lists[0].paused,"Could not pause.");
            await PressHud("office.lists.back");
            await PressHud("office.lists.open.0");
            await PressHud("office.lists.pause");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(!desk.log.lists[0].paused && desk.log.entries.Length==10,"Duplicate after resume.");
            await PressHud("office.lists.edit");
            await PressHud("office.lists.save");
            await ProbeUntil(()=>!desk.busy);
            await PressHud("office.lists.delete");
            await PressHud("office.lists.keep");
            await PressHud("office.tab.3");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.entries.Length==10 && desk.log.report.Contains(desk.log.lists[0].title) &&
                Array.FindAll(desk.log.entries,r=>r.attention=="today").Length==4,"Checklist briefing failed.");
        }

        private async Task CheckOffice(string source,string language,bool resume)
        {
            if (resume)
                HudExpect(desk.alarm != null && desk.alarm.snoozed && desk.nextAlarm>DateTime.Now,
                    "A snoozed reminder did not load on restart.");
            string waiting=OfficeLabel("수정 견적서 회신 확인","Follow up on the revised estimate");
            await PressHud("adventure.open");
            await PressHud("growth.work");
            await ProbeUntil(()=>pendingWork==null);
            await PressHud("work.office");
            await ProbeUntil(()=>!desk.busy && desk.log!=null);
            if (resume)
            {
                HudExpect(desk.log.entries.Length==5 && desk.log.report.Contains(waiting) &&
                    !desk.log.report.Contains("private-only"),"The work log did not reopen.");
                HudExpect(desk.tab==OfficeSession.Today,"The notebook did not open on Today.");
                await PressHud("office.today.2");
                await PressHud("office.done.0");
                await ProbeUntil(()=>!desk.busy);
                HudExpect(Array.FindAll(desk.log.entries,r=>r.state=="done").Length==2,"Completion not recorded.");
                HudExpect(!Array.Exists(desk.log.entries,e=>e.attention=="reply"),"Reply still needs attention.");
                await PressHud("office.clock");
                await PressHud("office.mute");
                await ProbeUntil(()=>!desk.busy);
                HudExpect(desk.alarm==null,"Unable to turn off reminders.");
                await CheckMeetingTasks(language);
                await CheckOfficeLists(language);
                return;
            }
            HudExpect(desk.tab==OfficeSession.Today && desk.alarm==null,"Reminders should be off by default.");
            string[] titles={OfficeLabel("다음 주 제안서 초안 작성","Draft next week’s proposal"),waiting,
                OfficeLabel("신규 고객 미팅 자료 전달","Sent the client presentation"),
                OfficeLabel("다음 회의에서 예산 범위 논의","Discuss the budget at the next meeting"),
                OfficeLabel("협력사 계약서 검토","Review the supplier agreement")};
            for (int i=0;i<titles.Length;i++)
            {
                await PressHud("office.add");
                await PressHud("office.state."+(i%4));
                if (i==0)
                {
                    hudPendingFocus="office.input.title";
                    await ProbeUntil(()=>hudPendingFocus==null && textFocused);
                    HudExpect(Input.imeCompositionMode==IMECompositionMode.On,"Cannot compose Korean text in a title.");
                }
                if (i==0)
                {
                    await PressHud("office.due.tomorrow");
                    HudExpect(desk.draft.due==OfficeDate(DateTime.Today.AddDays(1)),"Tomorrow shortcut failed.");
                    await PressHud("office.due.today");
                }
                desk.draft.title=titles[i];
                desk.draft.details="private-only";
                if (i==1) desk.draft.due="";
                if (i==4) desk.draft.due=OfficeDate(DateTime.Today.AddDays(-1));
                await PressHud("office.save");
                await ProbeUntil(()=>!desk.busy);
                HudExpect(desk.draft==null && desk.log.entries.Length==i+1, "Entry not saved: "+desk.notice);
            }
            foreach (string kind in BriefingKinds)
                HudExpect(Array.FindAll(desk.log.entries,e=>e.attention==kind).Length==1,"Bad briefing: "+kind);
            await CaptureHud("today-"+language);
            await PressHud("office.tab.0");
            await ProbeUntil(()=>!desk.busy);
            await CaptureHud("entries-"+language);
            await PressHud("office.tab.2");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.report.Contains(waiting) && !desk.log.report.Contains("private-only"),"Invalid report.");
            await CaptureHud("weekly-"+language);
            await PressHud("office.previous");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.entries.Length==0,"This week leaked into the past.");
            await PressHud("office.day");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.log.entries.Length==5,"Today’s report is incomplete.");
            await PressHud("office.close");
            await PressHud("work.close");
            if (AdventureOpen) await PressHud("adventure.home");
#if !UNITY_EDITOR
            var home=world.CurrentPosition;
            await PressHud("desktop.open");
            await ProbeUntil(()=>desktop && desktop.Active);
            await Task.Delay(900);
            hudStep="Windows document drop";
            string path=Path.Combine(source,"Sample.csv");
            File.WriteAllText(path,OfficeLabel("구분,금액\n디자인,750000\n개발,1200000","Category,Amount\nDesign,750000\nDevelopment,1200000"));
            ProbeOfficeDrop(path);
            await ProbeUntil(()=>desktop.OfficeOpen && !desk.busy && desk.filename=="Sample.csv");
            HudExpect(desk.source.Contains("1,950,000") && !desk.reviewing,"The reference was not previewed.");
            await PressHud("office.prompt.3");
            HudExpect(!desktop.PanelContains(world.PetScreenPoint),"Work log hides the buddy.");
            bubble.Remind(FirstThought());
            await ProbeUntil(()=>bubble.PageRevealed);
            HudExpect(desktop.OfficeBounds.width > 0 && bubble.Visible &&
                !desktop.OfficeBounds.Overlaps(bubble.ScreenBounds), "Work log obscures the buddy's greeting.");
            await CaptureHud("reference-"+language);
            await PressHud("office.clear");
            await PressHud("office.compare");
            await PressHud("office.compare.back");
            string revised=Path.Combine(source,"Revised.csv");
            File.WriteAllText(revised,OfficeLabel("구분,금액\n개발,1350000\n디자인,800000\n운영,250000",
                "Category,Amount\nDevelopment,1350000\nDesign,800000\nOperations,250000"));
            ProbeOfficeDrop(revised,path);
            await ProbeUntil(()=>desk.comparison?.paths.Count==2);
            await PressHud("office.compare.base.1");
            await PressHud("office.compare.run");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.comparison.report?.Contains("+450,000")==true &&
                desk.comparison.report.Contains("+150,000"),"Comparison failed: "+desk.notice);
            await CaptureHud("comparison-"+language);
            await PressHud("office.compare.view.1");
            await PressHud("office.compare.use");
            HudExpect(desk.source.Contains("B\t") && !desk.source.Contains("Sample.csv") && !desk.reviewing &&
                desk.comparison==null && desk.log.entries.Length==5,"Bad combined reference.");
            await PressHud("office.clear");
            await PressHud("office.close");
            desktop.OpenMenu();
            await PressHud("desktop.office");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.tab==OfficeSession.Today && desk.log.entries.Length==5,"Desktop and home differ.");
            await PressHud("office.clock");
            await PressHud("office.time.0");
            await CaptureHud("clock-"+language);
            desk.alarmTime="00:00";
            await PressHud("office.clock.save");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.alarm!=null && !desk.alarm.notified && !desk.alarmOpen,"Premature alert.");
            await PressHud("office.close");
            hudStep="silent desktop briefing";
            await ProbeUntil(()=>desk.alarm.notified && desk.pendingCounts==null && bubble.Visible);
            await Task.Delay(2450);
            await CaptureHud("reminder-"+language);
            await ProbeUntil(()=>!bubble.Visible);
            desktop.OpenMenu();
            await PressHud("desktop.office");
            await ProbeUntil(()=>!desk.busy);
            await PressHud("office.later");
            await ProbeUntil(()=>!desk.busy);
            HudExpect(desk.alarm.snoozed && desk.nextAlarm>DateTime.Now,"Reminder was not snoozed.");
            await PressHud("office.close");
            desktop.OpenMenu();
            await PressHud("desktop.return");
            await ProbeUntil(()=>!desktop.Active);
            HudExpect(home==world.CurrentPosition,"Desktop movement changed the home location.");
#endif
        }
    }
}
#endif
