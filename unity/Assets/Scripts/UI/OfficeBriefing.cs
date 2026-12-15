using System;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly string[] BriefingKinds = {"late", "today", "reply"};
        private static string OfficeDate(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private void TickOfficeReminder()
        {
            if (Time.unscaledTime < desk.nextTick || phase != "born" || !world || !bubble) return;
            desk.nextTick = Time.unscaledTime + 1;
            if (desk.busy || desk.checking) return;
            bool overlay = desktop && desktop.Active;
            bool open = overlay ? desktop.OfficeOpen : adventurePanel == "office";
            if (open)
            {
                if ((desk.tab == OfficeSession.Today || desk.tab == OfficeSession.Lists) &&
                    desk.draft == null && desk.listDraft == null && !desk.alarmOpen &&
                    desk.log != null && desk.log.today != OfficeDate(DateTime.Today))
                {
                    desk.nextTick += 29;
                    _ = ReadOffice();
                }
                return;
            }
            if (desk.alarm == null || !HomeKeysAvailable || bubble.Visible || world.PhotoActive ||
                world.InteractionBusy || world.HousingEditing || world.VillageConversationBusy ||
                !world.ViewCamera || !world.ViewCamera.isActiveAndEnabled || chatInput.Length > 0 ||
                (overlay ? desktop.MenuOpen || desktop.ChatOpen : !Application.isFocused)) return;
            if (desk.pendingCounts != null)
            {
                var counts = desk.pendingCounts;
                desk.pendingCounts = null;
                if (desk.pendingDate == DateTime.Today)
                    bubble.Remind(OfficeLabel($"기한 지남 {counts[0]}건 · 오늘 마감 {counts[1]}건\n회신 확인 {counts[2]}건! 업무 노트를 봐 줘.",
                        $"Overdue {counts[0]} · Due today {counts[1]}\nFollow-ups {counts[2]} · See your work log."));
                return;
            }
            // A local clock check, with no polling of the service while we wait.
            if (DateTime.Now >= desk.nextAlarm) _ = CheckOfficeReminder(desk);
        }

        private async Task CheckOfficeReminder(OfficeSession current)
        {
            current.checking = true;
            var alarm = current.alarm;
            current.nextTick = Time.unscaledTime + 60;
            try
            {
                var request = Interaction("office");
                request.action = "ring";
                var result = await GameBridge.CallAsync(request);
                if (!this || current != desk || !result.ok) return;
                if (alarm == current.alarm) current.SetAlarm(result.officeAlarm);
                if (result.officeCounts?.Length == 3 && current.alarm != null && !current.alarm.snoozed)
                {
                    current.pendingCounts = result.officeCounts;
                    current.pendingDate = DateTime.Today;
                }
                current.nextTick = 0;
            }
            catch (Exception)
            {
                // Let the next idle check recover from a temporarily unavailable local service.
            }
            finally { current.checking = false; }
        }

        private void SetOfficeReminder(string action)
        {
            GUI.FocusControl(null);
            var request = Interaction("office");
            request.action = action;
            if (action == "alarm") request.alarmTime = desk.alarmTime.Trim();
            _ = RequestOffice(request);
        }

        private void DrawOfficeBriefing(Rect a)
        {
            if (desk.alarmOpen) { DrawOfficeClock(a); return; }
            float x = a.x, y = a.y, w = a.width;
            var alarm = desk.alarm;
            var entries = desk.log?.entries ?? Array.Empty<OfficeEntry>();
            int total = 0;
            float col = (w-14)/3;
            for (int i=0; i<3; i++)
            {
                int count = 0;
                foreach (var row in entries) if (row.attention == BriefingKinds[i]) count++;
                total += count;
                string label = i==0 ? OfficeLabel("기한 지남","Overdue") :
                    i==1 ? OfficeLabel("오늘 마감","Due today") : OfficeLabel("회신 확인","Follow-ups");
                var r = new Rect(x+i*(col+7),y+45,col,54);
                if (Action("office.today."+i, r, "", true, desk.todayFilter==i))
                {
                    desk.todayFilter = desk.todayFilter==i ? -1 : i;
                    desk.listScroll = Vector2.zero;
                }
                Color tint = count==0 ? Dim : i==0 ? Amber : Forest;
                ink.Text(new Rect(r.x+12,r.y,r.width-62,54),label,14,Ink,true);
                ink.Text(new Rect(r.xMax-55,r.y,43,54),count.ToString(),count>99?16:23,tint,true,
                    anchor:TextAnchor.MiddleRight);
                if (count>0) Fill(new Rect(r.x+1,r.y+11,3,32),i==0?Amber:Green);
            }
            ink.Text(new Rect(x,y,w-149,35),OfficeLabel($"오늘 확인할 업무 {total}건",$"Today’s briefing  ·  {total}"),
                18,Forest,true);
            if (Action("office.add",new Rect(a.xMax-127,y,127,35),OfficeLabel("+ 새 기록","+ New entry"),primary:true))
            {
                desk.Edit();
                desk.draft.due = OfficeDate(DateTime.Today);
            }
            var matches = Array.FindAll(entries,r => desk.todayFilter<0 ?
                !string.IsNullOrEmpty(r.attention) : r.attention==BriefingKinds[desk.todayFilter]);
            DrawOfficeRows(new Rect(x,y+111,w,a.height-168),matches,true,true);

            float bottom=a.yMax-44;
            Frame(new Rect(x,bottom,w,44),Line,Mint,6);
            bool later = alarm != null && alarm.notified && !alarm.snoozed && total>0;
            string status = alarm==null ? OfficeLabel("버디 알림 꺼짐","Reminders off") :
                alarm.snoozed ? OfficeLabel("다시 알림  ","Snoozed to  ")+alarm.nextAt.Substring(11) :
                OfficeLabel("매일  ","Daily  ")+alarm.time+(alarm.notified ? OfficeLabel("  ·  알림 받음","  ·  Sent") : "");
            ink.Text(new Rect(x+13,bottom,w-(later?265:145),44),status,14,Forest,true);
            if (later && Action("office.later",new Rect(a.xMax-240,bottom+6,113,32),OfficeLabel("30분 뒤 다시","Snooze 30m")))
                SetOfficeReminder("later");
            if (Action("office.clock",new Rect(a.xMax-120,bottom+6,113,32),OfficeLabel("알림 설정","Reminder")))
            {
                desk.alarmOpen=true;
                desk.notice="";
                desk.alarmTime=alarm?.time ?? "09:00";
            }
        }

        private void DrawOfficeClock(Rect a)
        {
            float x=a.x, y=a.y, w=a.width;
            ink.Text(new Rect(x,y,w,37),OfficeLabel("버디의 업무 알림","Daily reminder"),20,Forest,true);
            ink.Text(new Rect(x,y+42,w,62),OfficeLabel(
                "마이홈과 바탕화면에서 하루 한 번, 소리 없이 건수만 알려줘요.\n앱이 꺼져 있으면 그날 다시 열 때 확인해요.",
                "Once a day at home or on the desktop, Buddy shows counts silently. If the app is closed, reopen it that day to catch up."),
                15,Ink,wrap:true);
            Frame(new Rect(x,y+118,w,126),Line,Snow,6);
            ink.Text(new Rect(x+15,y+126,w-169,38),OfficeLabel("이 PC의 시각 · 24시간제","Local time · 24-hour"),15,Forest,true);
            desk.alarmTime=OfficeLine("alarm",new Rect(a.xMax-139,y+126,124,39),desk.alarmTime,5);
            string[] choices = {"09:00","10:00","13:00","17:00"};
            float col=(w-51)/4;
            for (int i=0;i<choices.Length;i++)
                if (Action("office.time."+i,new Rect(x+15+i*(col+7),y+184,col,40),choices[i],true,desk.alarmTime==choices[i]))
                {
                    desk.alarmTime=choices[i];
                    GUI.FocusControl(null);
                }
            ink.Text(new Rect(x,y+254,w,a.height-308),OfficeLabel(
                "할 일과 회신은 기한이 된 날부터 확인해요. 기한 없는 회신은 매일 확인하고, 남은 일이 없으면 알리지 않아요.",
                "Tasks appear on their due date. Follow-ups without a date appear every day. Nothing due? Buddy stays quiet."),
                14,Dim,wrap:true);
            float bottom=a.yMax-40;
            if (desk.alarm!=null && Action("office.mute",new Rect(x,bottom,118,39),OfficeLabel("알림 끄기","Turn off")))
                SetOfficeReminder("mute");
            if (Action("office.clock.cancel",new Rect(a.xMax-237,bottom,89,39),OfficeLabel("취소","Cancel")))
            { desk.alarmOpen=false; desk.notice=""; GUI.FocusControl(null); }
            if (Action("office.clock.save",new Rect(a.xMax-139,bottom,139,39),desk.alarm==null ?
                OfficeLabel("알림 켜기","Turn on") : OfficeLabel("시각 저장","Save time"),primary:true))
                SetOfficeReminder("alarm");
        }
    }
}
