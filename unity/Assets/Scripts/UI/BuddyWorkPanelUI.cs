using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private void DrawBuddyWork()
        {
            if (specOpen)
            {
                DrawSpecBook();
                return;
            }
            Fill(new Rect(0, 0, vw, vh), Sage);
            float width = Mathf.Min(710, vw - 32), x = (vw - width) / 2;
            var banner = new Rect(x, 15, width, 62);
            Frame(banner, DarkLine, Paper, 5);
            ink.Text(new Rect(x+16, 18, width-250, 53), GameLanguage.Text("버디의 업무 수첩", "Buddy Work"), narrow ? 18 : 23, Ink, true, true);
            if (width>=650)
                ink.Text(new Rect(banner.xMax-484,24,94,40),CoinCaption(),15,Amber,true,anchor:TextAnchor.MiddleRight);
            if (!narrow && Action("work.office", new Rect(banner.xMax-379,28,122,34),
                GameLanguage.Text("업무 노트","Work log"),pendingWork == null)) { OpenOffice(false); return; }
            if (Action("work.spec", new Rect(banner.xMax-247,28,140,34),
                GameLanguage.Text("개발 지시서","Project spec"),pendingWork == null, primary:true))
                StartSpecRequest("spec_status");
            if (Action("work.close", new Rect(banner.xMax-98, 28, 86, 34), GameLanguage.Text("닫기", "Close"),
                pendingWork == null || pendingWork.action == "run"))
            {
                CloseAdventure();
                return;
            }
            var state = record.work;
            bool hasResult = state?.state == "ready" || state?.state == "rated";
            bool writing = pendingWork?.action == "run";
            bool showResult = hasResult && !composeWork && !writing;
            float left = x+18, inner = width-36;
            float top = banner.yMax+12;
            float bottom = Mathf.Min(vh-20, top+515);
            Frame(new Rect(x,top,width,bottom-top), Line, Paper, 10);
            float y = top+12;
            string heading = writing ? GameLanguage.Text("버디가 일하는 중이에요…", "Your buddy is working…") :
                showResult ? GameLanguage.Text("업무 결과", "Work result") : GameLanguage.Text("무엇을 도와줄까요?", "What can I help with?");
            ink.Text(new Rect(left,y,inner-(narrow?104:0),34), heading, narrow?16:20, Forest, true);
            if (narrow && Action("work.office", new Rect(left+inner-97,y,97,33),
                GameLanguage.Text("업무 노트","Work log"),pendingWork == null)) { OpenOffice(false); return; }
            y += 42;
            if (writing)
            {
                ink.Text(new Rect(left,y,inner,80), GameLanguage.Text("수첩을 닫고 마을을 둘러봐도 돼요. 완료된 답변은 여기에 보관해요.",
                    "You can close the journal and explore. Your finished answer will be kept here."), 15, Ink, wrap:true);
                return;
            }
            if (showResult)
            {
                string label = state.mode == "thorough" ? GameLanguage.Text("꼼꼼하게", "Thorough") : GameLanguage.Text("빠르게", "Quick");
                ink.Text(new Rect(left,y,inner,25), GameLanguage.Text($"{label} · {state.elapsedSeconds}초", $"{label} · {state.elapsedSeconds}s"), 14, Dim);
                y += 33;
                float bodyWidth = inner-22;
                string content = state.message + "\n\n" + state.result;
                float contentHeight = GrowthTextHeight(content, bodyWidth, 16);
                Rect viewport = new Rect(left,y,inner,Mathf.Max(44,bottom-y-174));
                workScroll = GUI.BeginScrollView(viewport, workScroll, new Rect(0,0,bodyWidth,Mathf.Max(viewport.height,contentHeight)));
                ink.Text(new Rect(0,0,bodyWidth,contentHeight), content, 16, Ink, wrap:true);
                GUI.EndScrollView();
                y = viewport.yMax+12;
                if (state.state == "ready")
                {
                    string[] keys = { "insight", "empathy", "courage" };
                    string[] names = { GameLanguage.Text("지능", "Insight"), GameLanguage.Text("감성", "Empathy"), GameLanguage.Text("모험심", "Courage") };
                    ink.Text(new Rect(left,y,inner,22), GameLanguage.Text("어떤 점을 평가할까요?", "Which quality are you rating?"), 14, Dim);
                    y += 23;
                    float third = (inner-8)/3;
                    for (int i=0; i<keys.Length; i++)
                        if (Action("work.feedback."+keys[i], new Rect(left+i*(third+4),y,third,30), names[i], pendingWork==null, workFeedback==keys[i]))
                            workFeedback=keys[i];
                    y += 35;
                    float half = (inner-8)/2;
                    if (Action("work.positive", new Rect(left,y,half,40), GameLanguage.Text("★ 잘했어!", "★ Well done!"), pendingWork == null, primary:true))
                        StartWorkRequest("rate", state.workId, "positive");
                    if (Action("work.negative", new Rect(left+half+8,y,half,40), GameLanguage.Text("별로야", "Needs work"), pendingWork == null))
                        StartWorkRequest("rate", state.workId, "negative");
                }
                else
                {
                    ink.Text(new Rect(left,y,inner-147,40), GameLanguage.Text($"정산 완료 · 경험치 +{state.rewardXp} · {state.rewardCoins} 코인",
                        $"Paid · +{state.rewardXp} XP · {state.rewardCoins} coins"), 15, Forest, true, wrap:true);
                    if (Action("work.new", new Rect(left+inner-140,y,140,40), GameLanguage.Text("새 업무", "New task"), pendingWork == null))
                    { composeWork = true; workText = ""; workNotice = ""; }
                }
            }
            else if (BasicMode)
            {
                var jobs = state?.commissions ?? System.Array.Empty<VillageCommission>();
                foreach (var job in jobs)
                {
                    if (Action("work.job."+job.id, new Rect(left,y,inner,35), job.title, pendingWork==null, selectedJob==job.id))
                        selectedJob = job.id;
                    y += 39;
                }
                var selection = System.Array.Find(jobs, job => job.id==selectedJob);
                ink.Text(new Rect(left,y,inner,52), selection?.brief ?? "", 15, Dim, wrap:true);
                y += 55;
                if (Action("work.run", new Rect(left,y,inner,40), GameLanguage.Text("마을 의뢰 맡기기", "Take commission"), selection!=null && pendingWork==null, primary:true))
                    StartWorkRequest("run");
            }
            else
            {
                ink.Text(new Rect(left,y,inner,43), GameLanguage.Text("요약, 번역, 아이디어 등 글로 답할 수 있는 일을 적어 주세요.",
                    "Ask for a summary, a translation, ideas, or another written answer."), 15, Dim, wrap:true);
                y += 51;
                Rect field = new Rect(left,y,inner,Mathf.Clamp(bottom-y-205,45,116));
                Frame(field, GUI.GetNameOfFocusedControl() == "work.input" ? Green : Line, Snow, 6);
                Register("work.input", field);
                GUI.SetNextControlName("work.input");
                var style = ink.Style(16, anchor:TextAnchor.UpperLeft, wrap:true);
                style.normal.textColor = style.focused.textColor = Ink;
                workText = GUI.TextArea(Inset(field,9), workText, 4000, style);
                y = field.yMax + 10;
                float half = (inner-8)/2;
                if (Action("work.quick", new Rect(left,y,half,34), GameLanguage.Text("빠르게", "Quick"), pendingWork == null, workMode=="quick"))
                    workMode = "quick";
                if (Action("work.thorough", new Rect(left+half+8,y,half,34), GameLanguage.Text("꼼꼼하게", "Thorough"), pendingWork == null, workMode=="thorough"))
                    workMode = "thorough";
                y += 43;
                bool previousUnconfirmed = state?.state == "unconfirmed";
                string send = previousUnconfirmed ? GameLanguage.Text("새 요청으로 시작", "Start a fresh request") : GameLanguage.Text("업무 맡기기", "Give task");
                if (Action("work.run", new Rect(left,y,inner,40), send, pendingWork == null && !string.IsNullOrWhiteSpace(workText), primary:true))
                    StartWorkRequest("run");
                if (previousUnconfirmed && string.IsNullOrEmpty(workNotice))
                    workNotice = GameLanguage.Text("이전 요청의 결과를 확인할 수 없어요.", "The previous request has no confirmed result.");
            }
            y += 48;
            ink.Text(new Rect(left,y,inner-102,Mathf.Max(40,bottom-y-5)), workNotice, 14, Forest, wrap:true);
            if (Action("work.refresh", new Rect(left+inner-98,y+3,98,32), GameLanguage.Text("새로고침", "Refresh"), pendingWork == null))
                StartWorkRequest("status");
        }

        private string CoinCaption() => GameLanguage.Text($"{Mathf.RoundToInt(shownCoins)} 코인", $"{Mathf.RoundToInt(shownCoins)} coins");
    }
}
