using System;
using System.Collections.Generic;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private void FindOfficeTasks(Rect rect, string source)
        {
            if (!Action("office.extract",rect,OfficeLabel("할 일 찾기","Find tasks"),!string.IsNullOrWhiteSpace(source))) return;
            GUI.FocusControl(null);
            var request=Interaction("office");
            request.action="extract";
            request.details=source;
            _=RequestOffice(request);
        }

        private void SaveMeetingTasks()
        {
            var items=new List<OfficeTaskInput>();
            foreach (var task in desk.tasks)
            {
                if (!task.selected) continue;
                items.Add(new OfficeTaskInput {title=task.title.Trim(),due=task.due.Trim(),state=task.state});
            }
            GUI.FocusControl(null);
            var request=Interaction("office");
            request.action="import-tasks";
            request.approved=true;
            request.officeItems=items.ToArray();
            _=RequestOffice(request);
        }

        private void DrawMeetingTasks(Rect a)
        {
            var tasks=desk.tasks;
            int selected=0;
            bool valid=true, all=true;
            foreach (var row in tasks)
            {
                if (row.selected)
                {
                    selected++;
                    valid &= !string.IsNullOrWhiteSpace(row.title);
                }
                else if (!row.duplicate && !row.shortened) all=false;
            }
            int pages=(tasks.Length+1)/2;
            float x=a.x, w=a.width, y=a.y;
            ink.Text(new Rect(x,y,w-136,33),OfficeLabel($"할 일 검토  ·  {tasks.Length}건",$"Review tasks  ·  {tasks.Length}"),18,Forest,true);
            if (Action("office.tasks.all",new Rect(a.xMax-130,y,130,33),all && selected>0 ?
                OfficeLabel("선택 해제","Clear selection") : OfficeLabel("새 항목 선택","Select new"),
                !all || selected>0))
            {
                foreach (var row in tasks) row.selected=!all && !row.duplicate && !row.shortened;
            }
            ink.Text(new Rect(x,y+35,w,26),OfficeLabel("이 PC에서 찾았어요. 원문과 비교해 제목과 기한을 확인하세요.",
                "Found locally. Check titles and dates against the original lines."),13,Dim);
            float h=(a.height-124)/2;
            for (int i=0;i<2;i++)
            {
                int n=desk.taskPage*2+i;
                if (n<tasks.Length) DrawMeetingTask(new Rect(x,y+66+i*(h+9),w,h),tasks[n],n);
            }
            float bottom=a.yMax-40;
            if (Action("office.tasks.cancel",new Rect(x,bottom,85,39),OfficeLabel("취소","Cancel")))
            {
                GUI.FocusControl(null);
                desk.tasks=null;
                desk.notice="";
                return;
            }
            if (pages>1)
            {
                if (Action("office.tasks.prev",new Rect(x+96,bottom,39,39),"<",desk.taskPage>0))
                { GUI.FocusControl(null); desk.taskPage--; }
                ink.Text(new Rect(x+137,bottom,72,39),$"{desk.taskPage+1} / {pages}",14,Ink,anchor:TextAnchor.MiddleCenter);
                if (Action("office.tasks.next",new Rect(x+211,bottom,39,39),">",desk.taskPage+1<pages))
                { GUI.FocusControl(null); desk.taskPage++; }
            }
            if (Action("office.tasks.save",new Rect(a.xMax-153,bottom,153,39),OfficeLabel($"선택 {selected}건 등록",$"Add selected ({selected})"),
                       selected>0 && valid,primary:true))
                SaveMeetingTasks();
        }

        private void DrawMeetingTask(Rect area, OfficeTaskSuggestion row, int n)
        {
            Frame(area,row.selected ? Green : Line,row.selected ? Mint : Snow,6);
            float x=area.x+10, y=area.y+8, w=area.width-20;
            string id="office.tasks."+n;
            string label=row.selected ? OfficeLabel("선택됨","Selected") :
                row.duplicate ? OfficeLabel("중복","Duplicate") :
                row.shortened ? OfficeLabel("제목 축약","Shortened") : OfficeLabel("선택","Select");
            float col=(w-160)/3;
            if (Action(id+".pick",new Rect(x,y,col,32),label,primary:row.selected))
                row.selected=!row.selected;
            if (Action(id+".todo",new Rect(x+col+5,y,col,32),StateLabel(0),true,row.state=="todo"))
                row.state="todo";
            if (Action(id+".wait",new Rect(x+2*col+10,y,col,32),StateLabel(1),true,row.state=="waiting"))
                row.state="waiting";
            var dateArea=new Rect(x+w-144,y,144,33);
            row.due=OfficeLine("date."+n,dateArea,row.due,10);
            if (row.due.Length==0 && GUI.GetNameOfFocusedControl()!="office.input.date."+n)
                ink.Text(Inset(dateArea,7),OfficeLabel("기한 YYYY-MM-DD","Due YYYY-MM-DD"),12,Dim);
            row.title=OfficeLine("title."+n,new Rect(x,y+40,w,35),row.title,180);
            ink.Text(new Rect(x,y+82,51,area.height-98),OfficeLabel("원문","Source"),12,Dim);
            OfficeArea("line."+n,new Rect(x+54,y+82,w-54,area.height-98),row.original,0,ref row.scroll,true);
        }
    }
}
