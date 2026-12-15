using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly string[] RepeatRules = {"once","daily","weekdays","weekly","monthly","monthEnd"};
        private static string RepeatName(string rule) => rule switch {
            "daily" => OfficeLabel("매일","Daily"), "weekdays" => OfficeLabel("평일","Weekdays"),
            "weekly" => OfficeLabel("매주","Weekly"), "monthly" => OfficeLabel("매월","Monthly"),
            "monthEnd" => OfficeLabel("월말","Month end"), _ => OfficeLabel("한 번","Once") };

        private static string ScheduleHint(OfficeChecklist list)
        {
            string status = RepeatName(list.repeatRule);
            if (list.paused) return status + OfficeLabel(" · 일시정지"," · Paused");
            if (!string.IsNullOrEmpty(list.nextAt)) return status + OfficeLabel(" · 다음 "," · Next ") + list.nextAt;
            return string.IsNullOrEmpty(list.day) ? status : status + " · " + list.day;
        }

        private void EditChecklist(OfficeChecklist original)
        {
            desk.notice = "";
            desk.noteScroll = Vector2.zero;
            desk.listDraft = original == null
                ? new OfficeChecklist { title="", day=OfficeDate(DateTime.Today), lines="", repeatRule="once" }
                : new OfficeChecklist { itemId=original.itemId, revision=original.revision, title=original.title,
                    day=original.day, repeatRule=original.repeatRule, lines=string.Join("\n",Array.ConvertAll(original.items,i=>i.text)) };
        }

        private void SaveChecklist(OfficeChecklist list, string action)
        {
            var request=Interaction("office");
            request.action=action;
            request.itemId=list.itemId;
            request.revision=list.revision;
            if (action=="list-save")
            {
                request.message=list.title.Trim();
                request.day=list.day.Trim();
                request.details=list.lines.Trim();
                request.repeatRule=list.repeatRule;
            }
            _ = RequestOffice(request);
        }

        private void DrawChecklistEditor(Rect a)
        {
            var draft=desk.listDraft;
            float x=a.x,y=a.y,w=a.width;
            ink.Text(new Rect(x,y,w-164,23),OfficeLabel("프로젝트 · 목록 이름","Project or list name"),14,Ink,true);
            ink.Text(new Rect(a.xMax-155,y,155,23),draft.repeatRule=="once" ?
                OfficeLabel("기한 (선택)","Due date (optional)") : OfficeLabel("시작일","Start date"),14,Ink,true);
            draft.title=OfficeLine("project",new Rect(x,y+27,w-165,37),draft.title,48);
            draft.day=OfficeLine("start",new Rect(a.xMax-155,y+27,155,37),draft.day,10);
            if (draft.day.Length==0 && GUI.GetNameOfFocusedControl()!="office.input.start")
                ink.Text(new Rect(a.xMax-145,y+27,135,37),"YYYY-MM-DD",14,Dim);
            float third=(w-12)/3;
            for (int i=0;i<RepeatRules.Length;i++)
            {
                string rule=RepeatRules[i];
                if (Action("office.rule."+rule,new Rect(x+(i%3)*(third+6),y+76+(i/3)*39,third,33),
                    RepeatName(rule),true,draft.repeatRule==rule))
                {
                    draft.repeatRule=rule;
                    if (rule!="once" && draft.day.Length==0) draft.day=OfficeDate(DateTime.Today);
                }
            }
            string hint=draft.repeatRule switch {
                "once" => OfficeLabel("즉시 등록해요. 기한은 비워 둬도 돼요.","Added immediately. You can leave the due date blank."),
                "weekly" => OfficeLabel("시작일과 같은 요일에 등록해요.","Repeats on the weekday of the start date."),
                "monthly" => OfficeLabel("같은 날짜가 없는 달에는 말일에 등록해요.","Uses the last day in shorter months."),
                "monthEnd" => OfficeLabel("매달 마지막 날짜에 등록해요.","Repeats on the last calendar day of each month."),
                "weekdays" => OfficeLabel("월요일부터 금요일까지 등록해요.","Repeats Monday through Friday."),
                _ => OfficeLabel("주말을 포함해 매일 등록해요.","Repeats every day, including weekends.") };
            ink.Text(new Rect(x,y+152,w,31),hint,13,Dim,wrap:true);
            ink.Text(new Rect(x,y+188,w,23),OfficeLabel("할 일 · 한 줄에 하나씩, 최대 30개","Tasks · one per line, up to 30"),14,Ink,true);
            draft.lines=OfficeArea("items",new Rect(x,y+216,w,a.height-271),draft.lines,4000,ref desk.noteScroll);
            if (draft.lines.Length==0 && GUI.GetNameOfFocusedControl()!="office.input.items")
                ink.Text(new Rect(x+11,y+224,w-24,54),OfficeLabel("지난주 실적 확인\n주간보고 공유","Review last week’s figures\nShare the weekly report"),15,Dim,wrap:true);
            if (Action("office.lists.cancel",new Rect(x,a.yMax-40,94,38),OfficeLabel("취소","Cancel")))
            { desk.listDraft=null; desk.notice=""; }
            if (Action("office.lists.save",new Rect(a.xMax-131,a.yMax-40,131,38),OfficeLabel("목록 저장","Save list"),
                !string.IsNullOrWhiteSpace(draft.title) && !string.IsNullOrWhiteSpace(draft.lines),primary:true))
                SaveChecklist(draft,"list-save");
        }

        private void DrawOfficeLists(Rect a)
        {
            if (desk.listDraft!=null) { DrawChecklistEditor(a); return; }
            var lists=desk.log?.lists ?? Array.Empty<OfficeChecklist>();
            var selected=Array.Find(lists,l=>l.itemId==desk.selectedList);
            float x=a.x,y=a.y,w=a.width;
            if (selected==null)
            {
                ink.Text(new Rect(x,y,w-136,37),OfficeLabel("반복 업무와 프로젝트","Routines and projects"),18,Forest,true);
                if (Action("office.lists.new",new Rect(a.xMax-125,y,125,37),OfficeLabel("+ 새 목록","+ New list"),primary:true))
                    EditChecklist(null);
                y+=52;
                if (lists.Length==0)
                {
                    var empty=new Rect(x,y,w,a.yMax-y);
                    Frame(empty,Line,Snow,6);
                    ink.Text(Inset(empty,20),OfficeLabel("매주 금요일에 쓸 주간보고나 월말 정산을 등록해 보세요.\n기한이 되면 오늘 화면에서 확인할 수 있어요.",
                        "Create a weekly report or a month-end checklist.\nTasks appear on Today when due."),16,Dim,anchor:TextAnchor.MiddleCenter,wrap:true);
                    return;
                }
            }
            else
            {
                if (Action("office.lists.back",new Rect(x,y,80,34),OfficeLabel("목록","Lists")))
                { desk.selectedList=null; desk.checklistScroll=Vector2.zero; desk.removeList=false; desk.notice=""; }
                ink.Text(new Rect(x+91,y,w-91,34),selected.title,18,Forest,true,sansOnly:true);
                int done=Array.FindAll(selected.items,i=>i.state=="done").Length;
                ink.Text(new Rect(x,y+41,w-84,27),ScheduleHint(selected),14,Dim);
                ink.Text(new Rect(a.xMax-81,y+41,81,27),$"{done} / {selected.items.Length}",15,Green,true,anchor:TextAnchor.MiddleRight);
                Fill(new Rect(x,y+73,w,5),Line);
                if (done>0) Fill(new Rect(x,y+73,w*done/selected.items.Length,5),Green);
                y+=92;
                float bottom=a.yMax-40;
                if (desk.removeList)
                {
                    ink.Text(new Rect(x,bottom,w-205,38),OfficeLabel("기존 기록을 남기고 목록을 삭제할까요?",
                        "Remove list and keep entries?"),14,Ink,wrap:true);
                    if (Action("office.lists.keep",new Rect(a.xMax-195,bottom,88,38),OfficeLabel("취소","Cancel"))) desk.removeList=false;
                    if (Action("office.lists.remove",new Rect(a.xMax-98,bottom,98,38),OfficeLabel("삭제 확인","Remove"),primary:true))
                        SaveChecklist(selected,"list-remove");
                }
                else
                {
                    if (Action("office.lists.delete",new Rect(x,bottom,99,38),OfficeLabel("목록 삭제","Remove"))) desk.removeList=true;
                    if (selected.repeatRule!="once" && Action("office.lists.pause",new Rect(a.xMax-228,bottom,111,38),
                        selected.paused ? OfficeLabel("반복 재개","Resume") : OfficeLabel("일시정지","Pause")))
                        SaveChecklist(selected,selected.paused?"list-resume":"list-pause");
                    if (Action("office.lists.edit",new Rect(a.xMax-109,bottom,109,38),OfficeLabel("목록 수정","Edit list")))
                        EditChecklist(selected);
                }
            }
            var viewport=new Rect(x,y,w,a.yMax-y-(selected==null?0:53));
            int count=selected?.items.Length ?? lists.Length;
            float rowW=w-19;
            desk.checklistScroll=GUI.BeginScrollView(viewport,desk.checklistScroll,new Rect(0,0,rowW,Mathf.Max(viewport.height,count*65)));
            registrationOffset=viewport.position-desk.checklistScroll;
            for (int i=0;i<count;i++)
            {
                float t=i*65;
                if (t+65<desk.checklistScroll.y || t>desk.checklistScroll.y+viewport.height) continue;
                Frame(new Rect(0,t,rowW,59),Line,Snow,5);
                var button=new Rect(rowW-99,t+12,87,34);
                var title=new Rect(14,t+4,rowW-120,26);
                var info=new Rect(14,t+30,rowW-120,23);
                if (selected==null)
                {
                    var list=lists[i];
                    int done=Array.FindAll(list.items,r=>r.state=="done").Length;
                    ink.Text(title,list.title,15,Ink,true,sansOnly:true);
                    ink.Text(info,$"{done}/{list.items.Length}  ·  "+ScheduleHint(list),13,Dim);
                    if (Action("office.lists.open."+i,button,OfficeLabel("열기","Open")))
                    { desk.selectedList=list.itemId; desk.checklistScroll=Vector2.zero; desk.notice=""; }
                    continue;
                }
                var item=selected.items[i];
                bool complete=item.state=="done", open=item.state=="todo" || item.state=="waiting";
                bool late=open && !string.IsNullOrEmpty(item.due) && string.CompareOrdinal(item.due,desk.log.today)<0;
                Fill(new Rect(0,t+6,4,47),complete ? Green : late ? Amber : Line);
                string label=item.state=="pending" ? OfficeLabel("등록 예정","Scheduled") :
                    item.state=="removed" ? OfficeLabel("기록 삭제됨","Entry removed") : StateLabel(Array.IndexOf(OfficeStates,item.state));
                string date=open ? item.due : item.day;
                string prefix="["+selected.title+"] ";
                string text=string.IsNullOrEmpty(item.title) ? item.text : item.title.StartsWith(prefix,StringComparison.Ordinal)
                    ? item.title.Substring(prefix.Length) : item.title;
                ink.Text(title,text,15,complete?Green:Ink,true,sansOnly:true);
                ink.Text(info,label+(string.IsNullOrEmpty(date)?"":"  ·  "+date),13,late?Amber:Dim);
                if ((open || complete) && Action("office.lists.toggle."+i,button,complete ? OfficeLabel("되돌리기","Undo") :
                    OfficeLabel("완료","Done"),!desk.removeList))
                {
                    if (complete) StoreOffice(new OfficeEntry {itemId=item.itemId,revision=item.revision,state="todo",
                        title=item.title,details=item.details,due=item.due});
                    else StoreOffice(item,done:true);
                }
            }
            GUI.EndScrollView();
            registrationOffset=Vector2.zero;
        }
    }
}
