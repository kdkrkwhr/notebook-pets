using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly int[] OfficeTabs = { OfficeSession.Today, 0, OfficeSession.Lists, 1, 2 };
        private static readonly string[] OfficeStates = { "todo", "waiting", "done", "note" };
        private static string StateLabel(int i) => i switch {
            0 => OfficeLabel("할 일","To do"), 1 => OfficeLabel("회신 대기","Waiting"),
            2 => OfficeLabel("완료","Done"), _ => OfficeLabel("메모","Notes") };

        private void DrawOffice(bool overlay)
        {
            float width = Mathf.Min(vw-24,620), height = Mathf.Min(vh-20,580);
            float x = (vw-width)*.5f, y = (vh-height)*.5f;
            if (overlay)
            {
                Vector2 foot = new Vector2(desktop.Foot.x, Screen.height-desktop.Foot.y)/scale;
                float gap = 94f*world.DesktopScale/scale;
                width = Mathf.Clamp(Mathf.Max(foot.x,vw-foot.x)-gap-12, 465, width);
                x = Mathf.Clamp(foot.x + (foot.x > vw*.5f ? -width-gap : gap),12,vw-width-12);
                y = Mathf.Clamp(foot.y-height+6,10,vh-height-10);
                desktop.SetPanel(new Rect(x*scale,Screen.height-(y+height)*scale,width*scale,height*scale));
            }
            else Fill(new Rect(0,0,vw,vh), Sage);
            var panel = new Rect(x,y,width,height);
            Frame(panel,DarkLine,Paper,9);
            float left=x+18, inner=width-36;
            Frame(new Rect(left,y+14,34,34),Green,Mint,5);
            for (int i=0;i<3;i++)
            {
                Fill(new Rect(left+8,y+24+i*6,3,2),Green);
                Fill(new Rect(left+14,y+24+i*6,i==2?9:13,2),Forest);
            }
            ink.Text(new Rect(left+44,y+8,inner-155,44),OfficeLabel("업무 노트","Work log"),21,Forest,true,true);
            if (desk.log != null) ink.Text(new Rect(left+inner-227,y+12,138,36),desk.log.today,14,Dim,anchor:TextAnchor.MiddleRight);
            if (Action("office.close",new Rect(left+inner-76,y+13,76,34), overlay ? OfficeLabel("닫기","Close") : OfficeLabel("돌아가기","Back")))
            {
                GUI.FocusControl(null);
                desk.reviewing = desk.deleting = desk.alarmOpen = false;
                if (overlay) desktop.ClosePanel(); else ShowAdventurePanel("work");
                return;
            }
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !desk.busy;
            float tw = (inner-24)/5;
            for (int pos=0;pos<OfficeTabs.Length;pos++)
            {
                int i = OfficeTabs[pos];
                string label = i==OfficeSession.Today ? OfficeLabel("오늘","Today") :
                    i==OfficeSession.Lists ? OfficeLabel("체크리스트","Lists") : i==0 ? OfficeLabel("기록","Entries") :
                    i==1 ? OfficeLabel("업무 맡기기","Ask Buddy") : OfficeLabel("보고서","Reports");
                if (Action("office.tab."+i,new Rect(left+pos*(tw+6),y+60,tw,36),label,desk.draft==null && desk.tasks==null && desk.listDraft==null && desk.comparison==null,i==desk.tab) && desk.tab!=i)
                {
                    GUI.FocusControl(null);
                    desk.tab=i;
                    desk.removeList=false;
                    desk.todayFilter=-1;
                    desk.reviewing=desk.alarmOpen=false;
                    desk.notice="";
                    if (i!=1) _ = ReadOffice();
                }
            }
            var area = new Rect(left,y+110,inner,height-157);
            if (desk.draft!=null) DrawOfficeEditor(area);
            else if (desk.tasks!=null) DrawMeetingTasks(area);
            else if (desk.tab==OfficeSession.Today) DrawOfficeBriefing(area);
            else if (desk.tab==OfficeSession.Lists) DrawOfficeLists(area);
            else if (desk.comparison!=null) DrawOfficeComparison(area);
            else if (desk.tab==1) DrawOfficeRequest(area);
            else if (desk.tab==2) DrawOfficeReport(area);
            else DrawOfficeLog(area);
            GUI.enabled=enabled;
            Fill(new Rect(left,panel.yMax-40,inner,1),Line);
            string footer = desk.notice;
            if (footer.Length==0)
                footer = desk.tasks!=null ? OfficeLabel("선택한 제목·기한·상태만 저장해요. 제목은 보고서에 표시돼요.",
                    "Only selected titles, dates and states are saved. Titles appear in reports.") :
                    desk.comparison!=null ? OfficeLabel("이 PC에서만 비교해요. 원본은 수정하지 않아요.", "Local comparison. Original files stay unchanged.") :
                    desk.tab==OfficeSession.Lists ? OfficeLabel("미완료 업무는 원래 기한을 유지해요. 기존 기록은 목록을 바꿔도 남아요.",
                        "Open tasks keep their dates. Editing a list preserves past entries.") :
                    desk.tab==1 ? OfficeLabel("참고 자료는 자동 저장되지 않아요.", "Reference text is not saved automatically.") :
                    OfficeLabel("이 PC의 공책과 백업에 저장돼요.", "Saved in this notebook and its local backups.");
            ink.Text(new Rect(left,panel.yMax-38,inner,36),footer,13,Dim,wrap:true);
        }

        private void DrawOfficeLog(Rect a)
        {
            var rows = desk.log?.entries ?? Array.Empty<OfficeEntry>();
            float x=a.x, y=a.y, w=a.width;
            int week = desk.log?.offset ?? 0;
            if (Action("office.older",new Rect(x,y,43,36),"<",week>-520))
                _ = ReadOffice("week",week-1);
            if (Action("office.newer",new Rect(x+w-175,y,43,36),">",week<0))
                _ = ReadOffice("week",week+1);
            ink.Text(new Rect(x+49,y,w-230,36),desk.log?.caption ?? "",w<505 ? 13:15,Ink,
                true,anchor:TextAnchor.MiddleCenter,sansOnly:true);
            if (Action("office.add",new Rect(a.xMax-122,y,122,36),OfficeLabel("+ 새 기록","+ New entry"),primary:true))
                desk.Edit();
            y+=47;
            float col=(w-15)/4;
            for (int i=0;i<4;i++)
            {
                int count=0;
                foreach (var row in rows) if (row.state==OfficeStates[i]) count++;
                if (Action("office.filter."+i,new Rect(x+i*(col+5),y,col,32),StateLabel(i)+"  "+count,true,desk.filter==i))
                { desk.filter=desk.filter==i ? -1:i; desk.listScroll=Vector2.zero; }
            }
            y+=43;
            var matches=desk.filter<0 ? rows : Array.FindAll(rows, r=>r.state==OfficeStates[desk.filter]);
            DrawOfficeRows(new Rect(x,y,w,a.yMax-y),matches,week==0,false);
        }

        private void DrawOfficeRows(Rect viewport,OfficeEntry[] matches,bool editable,bool today)
        {
            float w=viewport.width;
            if (matches.Length==0)
            {
                Frame(viewport,Line,Snow,6);
                ink.Text(Inset(viewport,20),today ? (desk.todayFilter>=0 ?
                    OfficeLabel("이 항목은 모두 확인했어요.", "All clear in this category.") :
                    OfficeLabel("오늘 확인할 마감과 회신이 없어요.\n다른 할 일은 기록에서 볼 수 있어요.",
                                "No deadlines or follow-ups to check today.\nSee Entries for your other tasks.")) : desk.filter>=0 ? OfficeLabel("해당하는 기록이 없어요.","No entries in this category.") :
                    OfficeLabel("오늘 한 일을 한 줄로 남겨 보세요.\n끝내지 않은 일은 다음 주에도 보여요.",
                                "Start with one line about today.\nOpen tasks carry over to next week."),
                    16,Dim,anchor:TextAnchor.MiddleCenter,wrap:true);
                return;
            }
            float rowW=w-19;
            desk.listScroll=GUI.BeginScrollView(viewport,desk.listScroll,new Rect(0,0,rowW,Mathf.Max(viewport.height,matches.Length*65)));
            registrationOffset=viewport.position-desk.listScroll;
            for (int i=0;i<matches.Length;i++)
            {
                var row=matches[i];
                float t=i*65;
                if (t+65<desk.listScroll.y || t>desk.listScroll.y+viewport.height) continue;
                int kind=Array.IndexOf(OfficeStates,row.state);
                bool open=kind<2, hasDue=open && !string.IsNullOrEmpty(row.due);
                bool late=hasDue && string.CompareOrdinal(row.due,desk.log.today)<0;
                Frame(new Rect(0,t,rowW,59),Line,Snow,5);
                Fill(new Rect(0,t+6,4,47),late ? Amber : open ? Green : Line);
                ink.Text(new Rect(14,t+4,rowW-177,26),row.title,15,Ink,true,sansOnly:true);
                string info=StateLabel(kind)+"   ·   "+(hasDue ?
                    (late ? OfficeLabel("기한 지남  ","Overdue  ") : OfficeLabel("기한  ","Due  "))+row.due :
                    today ? OfficeLabel("기한 미지정","No due date") : row.day);
                ink.Text(new Rect(14,t+29,rowW-170,24),info,13,late?Amber:Dim);
                if (editable && open && Action("office.done."+i,new Rect(rowW-151,t+12,68,34),OfficeLabel("완료","Done")))
                    StoreOffice(row,done:true);
                if (Action("office.edit."+i,new Rect(rowW-76,t+12,66,34),OfficeLabel("열기","Open")))
                    desk.Edit(row);
            }
            GUI.EndScrollView();
            registrationOffset=Vector2.zero;
        }

        private void DrawOfficeEditor(Rect a)
        {
            var item=desk.draft;
            bool existing=!string.IsNullOrEmpty(item.itemId);
            if (existing && desk.log.offset!=0)
            {
                ink.Text(new Rect(a.x,a.y,a.width,30),desk.log.caption+"   ·   "+StateLabel(Array.IndexOf(OfficeStates,item.state)),15,Ink,true);
                OfficeArea("archive",new Rect(a.x,a.y+41,a.width,a.height-95),item.title+"\n\n"+item.details,0,ref desk.noteScroll,true);
                if (desk.deleting) ConfirmOfficeDelete(a,item);
                else
                {
                    if (Action("office.delete",new Rect(a.x,a.yMax-41,90,39),OfficeLabel("삭제","Delete"))) desk.deleting=true;
                    if (Action("office.cancel",new Rect(a.xMax-108,a.yMax-41,108,38),OfficeLabel("목록","Back"))) desk.draft=null;
                }
                return;
            }
            float x=a.x, y=a.y, w=a.width, col=(w-18)/4;
            for (int i=0;i<4;i++)
                if (Action("office.state."+i,new Rect(x+i*(col+6),y,col,34),StateLabel(i),true,item.state==OfficeStates[i]))
                    item.state=OfficeStates[i];
            ink.Text(new Rect(x,y+43,w,24),OfficeLabel("제목 · 보고서에 표시","Title · included in reports"),14,Dim);
            item.title=OfficeLine("title",new Rect(x,y+70,w,39),item.title,180);
            y+=119;
            if (item.state=="waiting" || item.state=="todo")
            {
                ink.Text(new Rect(x,y,96,34),OfficeLabel("기한 (선택)","Due date"),14,Ink,true);
                item.due=OfficeLine("due",new Rect(x+98,y,148,35),item.due,10);
                float quick=(w-260)/2;
                if (Action("office.due.today",new Rect(x+254,y,quick,35),OfficeLabel("오늘","Today")))
                    item.due=OfficeDate(DateTime.Today);
                if (Action("office.due.tomorrow",new Rect(x+260+quick,y,quick,35),OfficeLabel("내일","Tomorrow")))
                    item.due=OfficeDate(DateTime.Today.AddDays(1));
                if (item.due.Length==0 && GUI.GetNameOfFocusedControl()!="office.input.due")
                    ink.Text(new Rect(x+107,y,130,35),"YYYY-MM-DD",14,Dim);
                y+=47;
            }
            ink.Text(new Rect(x,y,w,24),OfficeLabel("상세 메모 · 보고서에서 제외","Details · excluded from reports"),14,Dim);
            item.details=OfficeArea("details",new Rect(x,y+27,w,a.yMax-y-82),item.details,8000,ref desk.noteScroll);
            float bottom=a.yMax-41;
            if (desk.deleting) { ConfirmOfficeDelete(a,item); return; }
            if (existing && Action("office.delete",new Rect(x,bottom,90,39),OfficeLabel("삭제","Delete"))) desk.deleting=true;
            if (Action("office.cancel",new Rect(a.xMax-214,bottom,90,39),OfficeLabel("취소","Cancel")))
            { desk.draft=null; desk.notice=""; }
            if (Action("office.save",new Rect(a.xMax-115,bottom,115,39),OfficeLabel("기록 저장","Save"),!string.IsNullOrWhiteSpace(item.title),primary:true))
                StoreOffice(item);
        }

        private void ConfirmOfficeDelete(Rect a,OfficeEntry item)
        {
            float x=a.x, w=a.width, bottom=a.yMax-41;
            ink.Text(new Rect(x,bottom,w-206,40),OfficeLabel("이 기록과 이전 수정본을 삭제할까요?","Delete this entry and its revisions?"),14,Ink,wrap:true);
            if (Action("office.keep",new Rect(a.xMax-196,bottom,90,39),OfficeLabel("취소","Cancel"))) desk.deleting=false;
            if (Action("office.remove",new Rect(a.xMax-99,bottom,99,39),OfficeLabel("삭제 확인","Delete"),primary:true))
                StoreOffice(item,remove:true);
        }

        private void DrawOfficeRequest(Rect a)
        {
            float x=a.x, y=a.y, w=a.width, bottom=a.yMax-40;
            if (desk.answer.Length>0)
            {
                ink.Text(new Rect(x,y,w,27),OfficeLabel("버디가 작성한 초안","Buddy’s draft"),17,Ink,true);
                OfficeArea("answer",new Rect(x,y+35,w,bottom-y-47),desk.answer,8000,ref desk.resultScroll,true);
                float quarter=(w-18)/4;
                if (Action("office.discard",new Rect(x,bottom,quarter,38),OfficeLabel("초안 닫기","Dismiss")))
                { desk.answer=""; desk.notice=""; }
                if (Action("office.copyAnswer",new Rect(x+quarter+6,bottom,quarter,38),OfficeLabel("복사","Copy")))
                    CopyOffice(desk.answer);
                FindOfficeTasks(new Rect(a.xMax-2*quarter-6,bottom,quarter,38),desk.answer);
                if (Action("office.keepAnswer",new Rect(a.xMax-quarter,bottom,quarter,38),OfficeLabel("기록에 추가","Add to log"),primary:true))
                    PrepareNote(desk.answer);
                return;
            }
            string provider=settings.active=="codex" ? "Codex" : "Claude Code";
            bool review=desk.reviewing && !BasicMode;
            if (!review)
            {
                string[] labels={OfficeLabel("요약","Summary"),OfficeLabel("회의록","Minutes"),OfficeLabel("메일","Email"),OfficeLabel("분석","Analysis")};
                string[] prompts={OfficeLabel("핵심 내용과 다음 할 일을 정리해 줘.","Summarize key points and next steps."),
                    OfficeLabel("결정 사항과 할 일을 구분해 회의록을 작성해 줘. 할 일은 한 줄에 하나씩 ‘할 일: 담당자 업무 (기한 YYYY-MM-DD)’로 적고, 확실하지 않은 담당자나 기한은 생략해 줘.","Separate decisions from action items. Write one line per task as TODO: owner, task (due YYYY-MM-DD). Omit unknown owners and dates."),
                    OfficeLabel("아래 내용을 바탕으로 정중한 업무 메일 제목과 본문을 써 줘.","Draft a professional email with a subject and body."),
                    OfficeLabel("자료에서 확인되는 수치와 변화, 확인이 필요한 점을 정리해 줘.","Analyze the figures, changes and gaps in this reference.")};
                float part=(w-24)/5;
                if (Action("office.compare",new Rect(a.xMax-part,y,part,33),OfficeLabel("파일 비교","Compare")))
                { desk.comparison=new OfficeComparison(); desk.notice=""; GUI.FocusControl(null); }
                for (int i=0;i<4;i++)
                    if (Action("office.prompt."+i,new Rect(x+i*(part+6),y,part,33),labels[i]))
                        desk.task=prompts[i];
            }
            else ink.Text(new Rect(x,y,w,34),OfficeLabel("전송 전 확인  ·  ","Review before sending  ·  ")+provider,17,Ink,true);
            y+=43;
            desk.task=OfficeArea("task",new Rect(x,y,w,68),desk.task,2000,ref desk.taskScroll,review);
            if (!review && desk.task.Length==0 && GUI.GetNameOfFocusedControl()!="office.input.task")
                ink.Text(new Rect(x+10,y+6,w-22,23),OfficeLabel("버디에게 부탁할 일","What should Buddy do?"),14,Dim);
            y+=78;
            if (!review)
            {
                if (Action("office.pick",new Rect(x,y,108,32),OfficeLabel("파일 선택","Choose file"),desk.source.Length==0))
                    _ = PreviewDocument(ImportDrawing.PickDocument());
                if (Action("office.clear",new Rect(a.xMax-71,y,71,32),OfficeLabel("비우기","Clear"),desk.source.Length>0 || desk.filename.Length>0))
                { desk.ClearReference(); desk.notice=""; }
                FindOfficeTasks(new Rect(a.xMax-190,y,112,32),desk.source);
                ink.Text(new Rect(x+116,y,w-313,32),desk.filename.Length>0 ? desk.filename :
                    "TXT, MD, CSV, XLSX, DOCX, PPTX, PDF",12,Dim,wrap:true);
            }
            else ink.Text(new Rect(x,y,w,32),OfficeLabel("전송할 참고 내용","Reference text to send"),14,Ink,true);
            y+=40;
            desk.source=OfficeArea("reference",new Rect(x,y,w,bottom-y-47),desk.source,16000,ref desk.sourceScroll,review);
            if (!review && desk.source.Length==0 && GUI.GetNameOfFocusedControl()!="office.input.reference")
                ink.Text(new Rect(x+10,y+8,w-20,49),OfficeLabel("자료를 붙여 넣거나 파일을 선택하세요.\n회의록을 넣고 ‘할 일 찾기’를 누르면 이 PC에서 정리해요.",
                    "Paste text or choose a file.\nUse Find tasks to review meeting notes on this PC."),14,Dim,wrap:true);
            ink.Text(new Rect(x,bottom-45,w,41),review ?
                OfficeLabel("위 요청과 참고 내용만 선택한 AI로 보냅니다. 민감한 정보를 확인하세요.",
                            "Only the text above goes to your AI. Check for sensitive details.") :
                BasicMode ? OfficeLabel("기본 모드 · AI 초안은 설정에서 AI를 연결하면 쓸 수 있어요.",
                                        "Basic mode · Connect an AI in Settings for drafts.") :
                OfficeLabel("파일명과 다른 기록은 전송하지 않아요.", "The filename and other log entries stay on this PC."),13,Dim,wrap:true);
            if (review)
            {
                if (Action("office.back",new Rect(x,bottom,108,38),OfficeLabel("수정","Edit"))) desk.reviewing=false;
                if (Action("office.send",new Rect(a.xMax-195,bottom,195,38),OfficeLabel(provider+"에 전송","Send to "+provider),primary:true))
                    SendOffice();
            }
            else
            {
                if (Action("office.toNote",new Rect(x,bottom,122,38),OfficeLabel("메모로 저장","Make note"),
                    !string.IsNullOrWhiteSpace(desk.source) || !string.IsNullOrWhiteSpace(desk.task)))
                    PrepareNote(string.IsNullOrWhiteSpace(desk.source) ? desk.task : desk.source);
                if (Action("office.copySource",new Rect(x+130,bottom,85,38),OfficeLabel("복사","Copy"),desk.source.Length>0))
                    CopyOffice(desk.source);
                if (Action("office.review",new Rect(a.xMax-181,bottom,181,38),OfficeLabel("AI 전송 검토","Review AI request"),
                    !BasicMode && !string.IsNullOrWhiteSpace(desk.task),primary:true))
                { desk.reviewing=true; desk.sourceScroll=desk.taskScroll=Vector2.zero; desk.notice=""; GUI.FocusControl(null); }
            }
        }

        private void PrepareNote(string text)
        {
            if (text.Length>8000)
            {
                desk.notice=OfficeLabel("메모에 담을 부분을 8,000자 이하로 줄여 주세요.","Shorten the text to 8,000 characters for a note.");
                return;
            }
            desk.Edit();
            desk.draft.state="note";
            desk.draft.details=text;
            desk.draft.title=desk.filename.Length>0 ? System.IO.Path.GetFileNameWithoutExtension(desk.filename) :
                OfficeLabel("업무 메모","Work note");
            if (desk.draft.title.Length>180) desk.draft.title=OfficeLabel("업무 메모","Work note");
        }

        private void DrawOfficeReport(Rect a)
        {
            var log=desk.log;
            if (log==null)
            {
                if (Action("office.refresh",new Rect(a.x,a.y,120,38),OfficeLabel("새로고침","Refresh"))) _ = ReadOffice();
                return;
            }
            bool week=log.mode=="week";
            float col=(a.width-12)/3;
            if (Action("office.day",new Rect(a.x,a.y,col,34),OfficeLabel("일일보고","Daily"),true,!week))
                _ = ReadOffice("day");
            if (Action("office.week",new Rect(a.x+col+6,a.y,col,34),OfficeLabel("주간보고","Weekly"),true,week))
                _ = ReadOffice();
            if (Action("office.current",new Rect(a.xMax-col,a.y,col,34),OfficeLabel("현재로","Current"),log.offset!=0))
                _ = ReadOffice(log.mode);
            float y=a.y+44;
            if (Action("office.previous",new Rect(a.x,y,82,33),OfficeLabel("이전","Previous"),log.offset>-520))
                _ = ReadOffice(log.mode,log.offset-1);
            if (Action("office.next",new Rect(a.xMax-82,y,82,33),OfficeLabel("다음","Next"),log.offset<0))
                _ = ReadOffice(log.mode,log.offset+1);
            ink.Text(new Rect(a.x+83,y,a.width-166,33),log.caption,15,Ink,true,anchor:TextAnchor.MiddleCenter);
            OfficeArea("report",new Rect(a.x,y+44,a.width,a.height-144),log.report,0,ref desk.reportScroll,true);
            if (Action("office.refresh",new Rect(a.x,a.yMax-41,91,39),OfficeLabel("새로고침","Refresh")))
                _ = ReadOffice(log.mode,log.offset);
            if (Action("office.use",new Rect(a.x+99,a.yMax-41,142,39),OfficeLabel("업무로 가져오기","Use as reference"),
                log.entries.Length>0 && log.report.Length<=16000))
            {
                if (desk.source.Length>0 || desk.answer.Length>0 || desk.task.Length>0)
                    desk.notice=OfficeLabel("업무 맡기기의 이전 내용부터 비워 주세요.","Clear your previous request first.");
                else
                {
                    desk.tab=1;
                    desk.source=log.report;
                    desk.task=OfficeLabel("이 보고서를 간결한 공유용 초안으로 다듬어 줘.","Polish this report into a concise team update.");
                    desk.notice="";
                }
            }
            if (Action("office.copy",new Rect(a.xMax-134,a.yMax-41,134,39),OfficeLabel("보고서 복사","Copy report"),
                log.entries.Length>0,primary:true)) CopyOffice(log.report);
        }

        private void CopyOffice(string value)
        {
            GUIUtility.systemCopyBuffer=value;
            desk.notice=OfficeLabel("클립보드에 복사했어요.","Copied to clipboard.");
        }

        private string OfficeLine(string key,Rect area,string value,int limit)
        {
            string name="office.input."+key;
            Frame(area,GUI.GetNameOfFocusedControl()==name?Green:Line,Snow,5);
            var style=ink.Style(15,sansOnly:true);
            style.normal.textColor=style.focused.textColor=Ink;
            Register(name,area);
            GUI.SetNextControlName(name);
            return GUI.TextField(Inset(area,8),value,limit,style);
        }

        private string OfficeArea(string key,Rect area,string value,int limit,ref Vector2 scrollPos,bool readOnly=false)
        {
            string name="office.input."+key;
            Frame(area,GUI.GetNameOfFocusedControl()==name?Green:Line,Snow,5);
            var viewport=Inset(area,8);
            var style=ink.Style(15,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
            style.normal.textColor=style.focused.textColor=Ink;
            float w=viewport.width-19;
            float h=Mathf.Max(viewport.height,style.CalcHeight(new GUIContent(value),w)+9);
            if (!readOnly) Register(name,area);
            var content=new Rect(0,0,w,h);
            scrollPos=GUI.BeginScrollView(viewport,scrollPos,content);
            if (readOnly) GUI.Label(content,value,style);
            else
            {
                GUI.SetNextControlName(name);
                string change=GUI.TextArea(content,value,limit,style);
                if (change!=value && change.StartsWith(value,StringComparison.Ordinal))
                    scrollPos.y=Mathf.Max(0,style.CalcHeight(new GUIContent(change),w)+9-viewport.height);
                value=change;
            }
            GUI.EndScrollView();
            return value;
        }
    }
}
