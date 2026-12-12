using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly Color SpecPaper = new Color32(252,245,220,255);
        private static readonly Color SpecInk = new Color32(58,48,40,255);
        private static readonly Color SpecMuted = new Color32(112,93,75,255);
        private static readonly Color SpecGreen = new Color32(38,102,79,255);
        private static readonly Color SpecRust = new Color32(156,57,37,255);
        private static readonly Color SpecRule = new Color32(196,166,121,255);
        private string measuredMarkdown;
        private SpecRow[] specRows;
        private float specFullHeight;
        private float measuredWidth;
        private int measuredFont;

        // Some Korean Windows fonts render backslashes as won signs. Keep the service's exact path for I/O.
        private static string DisplaySpecPath(string path) => (path ?? "").Replace('\\','/');

        private void DrawSpecBook()
        {
            bool busy = pendingWork != null;
            if (pendingWork?.action == "generate_spec" || pendingWork?.action == "execute_spec")
            {
                string phase = world ? world.WorkPose : "";
                string label = phase == "spec_ready" ? GameLanguage.Text("지시서를 가져왔어요!","Here’s the spec!") :
                    phase == "execution_done" ? GameLanguage.Text("작업 결과를 가져왔어요!","Here’s what changed!") :
                    pendingWork.action == "generate_spec" ? GameLanguage.Text("책상에서 지시서를 쓰고 있어요…","Writing the spec at the desk…") :
                    GameLanguage.Text("작업대에서 만들고 검사하고 있어요…","Building and checking at the workbench…");
                DrawSpecProgress(label);
                return;
            }
            Fill(new Rect(0,0,vw,vh), new Color(.09f,.10f,.10f,.38f));
            if (composingSpec || projectSpec == null || string.IsNullOrEmpty(projectSpec.specMarkdown))
            {
                DrawSpecRequest(busy);
                return;
            }

            bool stacked = vw < 730;
            float width = Mathf.Min(vw-32, 1030);
            // The stacked layout needs two lines for the approval notice.
            // Reserve them before opening the spread so its controls don't jump.
            float extra = stacked ? 17 : 0;
            float height = Mathf.Min(vh-124-extra, 580);
            var spread = new Rect((vw-width)/2, (vh-height-78-extra)/2, width, height);
            var left = new Rect(spread.x, spread.y, stacked ? width : width*.46f, stacked ? height*.43f : height);
            var right = stacked ? new Rect(left.x, left.yMax, width, height-left.height) :
                new Rect(left.xMax,left.y,width-left.width,height);
            using var motion = motions.Panel("spec.spread", spread, .04f, snapScale: true);
            DrawBinding(spread, left, right, stacked);
            DrawSpecOverview(Inset(left, stacked ? 13 : 26), stacked);
            DrawSpecPages(Inset(right, stacked ? 13 : 26), stacked);
            DrawSpecActions(new Rect(spread.x,spread.yMax+15,spread.width,74+extra), busy);
        }

        private void DrawSpecOverview(Rect area, bool stacked)
        {
            var spec = projectSpec;
            bool approving = specApproval != null;
            bool saved = !string.IsNullOrEmpty(spec.savedPath);
            Mark(area.x+2,area.y+3,1.28f,SpecGreen);
            ink.HudText(new Rect(area.x+30,area.y,area.width-170,23),"SPEC FORGE    /    01",13,SpecGreen);
            string status = approving ? GameLanguage.Text("승인 대기","Approval required") :
                !spec.verifyPassed ? GameLanguage.Text("검토 필요","Needs review") :
                spec.state != "spec_ready" ? GameLanguage.Text("실행 기록","Run record") :
                saved ? GameLanguage.Text("저장됨","Saved") : GameLanguage.Text("검토 중","For review");
            ink.HudText(new Rect(area.xMax-139,area.y,139,23),status,13,
                approving || !spec.verifyPassed ? SpecRust : SpecGreen,true,TextAnchor.MiddleRight);
            Fill(new Rect(area.x,area.y+27,area.width,1),SpecRule);
            var stamp = new Rect(area.x,area.yMax-(stacked ? 33 : 53),area.width,stacked ? 33 : 53);
            var viewport = new Rect(area.x,area.y+35,area.width,stamp.y-area.y-43);
            float width = viewport.width-19;
            float Overview(bool paint)
            {
                float y = 0;
                void LineOfText(string text, int size, Color color, bool bold = false, float gap = 4)
                {
                    var style = ink.Style(size,bold,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                    buttonCaption.text = text;
                    float h = style.CalcHeight(buttonCaption,width)+2;
                    if (paint) ink.Text(new Rect(0,y,width,h),text,size,color,bold,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                    y += h+gap;
                }
                void FileRow(string label, string path, Color tone)
                {
                    const int tab = 75;
                    var style = ink.Style(14,false,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                    buttonCaption.text = path;
                    float h = Mathf.Max(24,style.CalcHeight(buttonCaption,width-tab)+4);
                    if (paint)
                    {
                        var chip = new Rect(0,y,tab-8,23);
                        Fill(chip,Color.Lerp(SpecPaper,tone,.1f),4);
                        ink.Text(chip,label,13,tone,true,anchor:TextAnchor.MiddleCenter,sansOnly:true);
                        ink.Text(new Rect(tab,y+1,width-tab,h),path,14,SpecInk,
                            anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                    }
                    y += h+5;
                }
                bool report = spec.state == "execution_done" || spec.state == "execution_failed";
                if (approving)
                {
                    LineOfText(GameLanguage.Text("실행 전 확인","Review before running"),21,SpecRust,true,7);
                    var provider = AiLabel(spec.provider)+(string.IsNullOrEmpty(spec.model) ? "" : "  ·  "+spec.model);
                    LineOfText(GameLanguage.Text("대상 프로젝트","Target project")+"   ·   "+provider,14,SpecGreen,true);
                    LineOfText(DisplaySpecPath(spec.workspacePath),14,SpecInk,true,9);
                    LineOfText(GameLanguage.Text("지시서 원문과 아래 대상·참조 파일의 코드를 선택한 AI에 보냅니다. 격리 검사 후 표시된 대상만 변경합니다.",
                        "Your AI receives this spec and the listed source files. Only the targets below can change, after isolated checks."),14,SpecInk,gap:9);
                    LineOfText(DisplaySpecPath(specApproval.resolvedCli),13,SpecInk);
                    LineOfText(spec.testCommand,14,SpecInk,true,gap:13);
                }
                else if (report)
                {
                    bool done = spec.state == "execution_done";
                    LineOfText(done ? GameLanguage.Text("작업 완료","Work complete") :
                        GameLanguage.Text("작업 중단","Work stopped"),22,done ? SpecGreen : SpecRust,true,8);
                    if (done)
                    {
                        LineOfText(GameLanguage.Text($"보상   +{spec.rewardCoins} 코인   ·   +{spec.rewardXp} XP",
                            $"Reward   +{spec.rewardCoins} coins   ·   +{spec.rewardXp} XP"),16,SpecGreen,true,10);
                        foreach (var change in spec.changes ?? Array.Empty<SpecChange>())
                            LineOfText((change.isNew ? GameLanguage.Text("새 파일  ","New  ") : GameLanguage.Text("수정  ","Edited  "))+
                                change.path+$"    +{change.added}  −{change.deleted}",15,SpecInk,true);
                    }
                    else LineOfText(spec.issue,15,SpecRust,true,9);
                    LineOfText(GameLanguage.Text("격리 검사","Isolated check"),13,SpecGreen,true);
                    LineOfText(spec.testCommand,14,SpecInk);
                    string outcome = spec.testTimedOut ? GameLanguage.Text("시간 초과","Timed out") :
                        spec.testsPassed ? GameLanguage.Text("테스트 통과","Tests passed") :
                        spec.testsRan ? GameLanguage.Text("테스트 실패 또는 미완료","Tests failed or incomplete") :
                        GameLanguage.Text("테스트 미실행","Tests not run");
                    if (spec.testExitCode >= 0) outcome += GameLanguage.Text($"  ·  종료 코드 {spec.testExitCode}",$"  ·  Exit code {spec.testExitCode}");
                    LineOfText(outcome,15,spec.testsPassed ? SpecGreen : SpecRust,true,13);
                }
                else if (spec.state == "executing_spec")
                    LineOfText(GameLanguage.Text("실행 기록을 확인 중이에요. 다시 실행하지 않아요. 잠시 후 공책을 다시 열어 주세요.",
                        "This run has no confirmed result yet. Reopen the notebook later. It will not run twice."),15,SpecRust,true,10);
                if (!approving)
                {
                    LineOfText(spec.title,stacked || report ? 19 : 25,SpecInk,true,7);
                    LineOfText(spec.summary,16,SpecInk,gap:17);
                }
                if (paint) Fill(new Rect(0,y-7,width,1),SpecRule);
                LineOfText(GameLanguage.Text("대상 파일","Target files"),15,SpecGreen,true,6);
                foreach (var file in spec.targetFiles ?? Array.Empty<string>())
                {
                    bool add = Array.IndexOf(spec.newFiles ?? Array.Empty<string>(),file) >= 0;
                    FileRow(add ? GameLanguage.Text("새 파일","New") : GameLanguage.Text("수정","Edit"),
                        file,add ? SpecGreen : SpecRust);
                }
                foreach (var file in spec.referenceFiles ?? Array.Empty<string>())
                    FileRow(GameLanguage.Text("참조만","Read only"),file,SpecMuted);
                foreach (var warning in spec.verifyWarnings ?? Array.Empty<string>())
                    LineOfText("!  "+warning,14,SpecRust,true);
                if (approving) return y;
                y += 10;
                if (paint) Fill(new Rect(0,y-7,width,1),SpecRule);
                LineOfText(GameLanguage.Text("대상 프로젝트","Project"),13,SpecGreen,true);
                LineOfText(DisplaySpecPath(spec.workspacePath),14,SpecInk);
                LineOfText(GameLanguage.Text("사용할 AI","Selected AI"),13,SpecGreen,true);
                LineOfText(AiLabel(spec.provider)+(string.IsNullOrEmpty(spec.model) ? "" : "  ·  "+spec.model),14,SpecInk);
                LineOfText(GameLanguage.Text("저장 위치","Save to"),13,SpecGreen,true);
                LineOfText(DisplaySpecPath(string.IsNullOrEmpty(spec.savedPath) ? spec.specSavePath : spec.savedPath),14,SpecInk);
                return y;
            }
            Register("spec.overview", viewport);
            float height = Overview(false)+8;
            specLeftScroll = GUI.BeginScrollView(viewport,specLeftScroll,new Rect(0,0,width,Mathf.Max(height,viewport.height)));
            Overview(true);
            GUI.EndScrollView();

            DrawSpecScroll(viewport,height,specLeftScroll.y);
            Color seal = spec.verifyPassed ? SpecGreen : SpecRust;
            Frame(stamp,seal,Color.Lerp(SpecPaper,seal,.06f),7,1.5f);
            Frame(Inset(stamp,4),Color.Lerp(SpecPaper,seal,.55f),Color.Lerp(SpecPaper,seal,.06f),4);
            float cx = stamp.x+24, cy = stamp.center.y;
            if (!stacked)
            {
                Dot(cx,cy,16,seal);
                Dot(cx,cy,14,SpecPaper);
            }
            Dot(cx,cy,11,seal);
            if (spec.verifyPassed)
            {
                Stroke(cx-5,cy,cx-1,cy+4,SpecPaper,2.3f);
                Stroke(cx-1,cy+4,cx+6,cy-4,SpecPaper,2.3f);
            }
            else ink.Text(new Rect(cx-8,cy-11,16,22),"!",15,SpecPaper,true,anchor:TextAnchor.MiddleCenter);
            int count = spec.verifyWarnings?.Length ?? 0;
            string label = spec.verifyPassed ? GameLanguage.Text("지시서 검증 통과","Spec verified") :
                GameLanguage.Text($"검토 필요 · {count}건",$"Needs review · {count}");
            ink.Text(new Rect(stamp.x+45,stamp.y,stamp.width-54,stamp.height),label,16,seal,true,sansOnly:true);
            if (!stacked && stamp.width>310)
                ink.Text(new Rect(stamp.xMax-113,stamp.y,98,stamp.height),"verify_spec",13,seal,anchor:TextAnchor.MiddleRight);
        }

        private struct SpecRow
        {
            public string Prefix, Text;
            public int Size;
            public bool Heading;
            public float Y, Height, RuleStart;
        }

        // Preserve the reviewed source, including Markdown punctuation. Only
        // separate a leading list number for a hanging indent. Never use rich text.
        private void MeasureSpecRows(string body, float width, int size)
        {
            if (measuredMarkdown == body && measuredWidth == width && measuredFont == size) return;
            measuredMarkdown = body;
            measuredWidth = width;
            measuredFont = size;
            var lines = body.Split('\n');
            specRows = new SpecRow[lines.Length];
            float y = 0;
            bool code = false;
            for (int i=0; i<lines.Length; ++i)
            {
                string raw = lines[i];
                if (raw.StartsWith("```",StringComparison.Ordinal) || raw.StartsWith("~~~",StringComparison.Ordinal))
                    code = !code;
                bool title = !code && raw.StartsWith("# ",StringComparison.Ordinal);
                bool heading = title || (!code && raw.StartsWith("##",StringComparison.Ordinal));
                int dot = raw.IndexOf(". ",StringComparison.Ordinal);
                bool number = !code && (dot == 1 || dot == 2) && char.IsDigit(raw[0]) && (dot == 1 || char.IsDigit(raw[1]));
                var row = new SpecRow {
                    Prefix = number ? raw.Substring(0,dot+2) : null,
                    Text = number ? raw.Substring(dot+2) : raw,
                    Size = title ? size+5 : heading ? size+1 : size,
                    Heading = heading,
                    Y = y + (heading && i>0 ? 6 : 0)
                };
                float inset = number ? 30 : 0;
                var style = ink.Style(row.Size,heading,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                buttonCaption.text = row.Text;
                row.Height = raw.Length == 0 ? 5 : style.CalcHeight(buttonCaption,width-inset)+2;
                if (heading && !title) row.RuleStart = style.CalcSize(buttonCaption).x+12;
                if (number) row.Height = Mathf.Max(row.Height,24);
                specRows[i] = row;
                y = row.Y+row.Height+(number ? 9 : heading ? 6 : 3);
            }
            specFullHeight = y+12;
        }

        private void DrawSpecPages(Rect area, bool stacked)
        {
            var page = new Rect(area.x,area.y+41,area.width,area.height-41);
            Register("spec.pages",page);
            float width = page.width-20;
            MeasureSpecRows(projectSpec.specMarkdown,width,stacked ? 15 : 16);
            float range = Mathf.Max(0,specFullHeight-page.height);
            float progress = range > 0 ? Mathf.Clamp01(specRightScroll.y/range) : 1;
            ink.HudText(new Rect(area.x,area.y,area.width-111,25),
                GameLanguage.Text("02    /    지시서 원문","02    /    Full specification"),15,SpecGreen);
            if (range > 0)
                ink.HudText(new Rect(area.xMax-102,area.y,58,25),Mathf.RoundToInt(progress*100)+"%",14,
                    SpecGreen,true,TextAnchor.MiddleRight);
            Fill(new Rect(area.x,area.y+31,area.width,1),SpecRule);
            if (range > 0)
            {
                Fill(new Rect(area.x,area.y+30,area.width*progress,2.5f),SpecGreen);
                Dot(area.x+area.width*progress,area.y+31,3,SpecGreen);
            }
            specRightScroll = GUI.BeginScrollView(page,specRightScroll,
                new Rect(0,0,width,Mathf.Max(page.height,specFullHeight)));
            for (int i=0; i<specRows.Length; i++)
            {
                var row = specRows[i];
                if (row.Y >= specRightScroll.y+page.height) break;
                if (row.Y+row.Height < specRightScroll.y) continue;
                var line = new Rect(0,row.Y,width,row.Height);
                if (row.Prefix != null)
                {
                    Dot(13,row.Y+12,12,SpecGreen);
                    ink.Text(new Rect(1,row.Y,28,23),row.Prefix,13,BookIvory,true,
                        anchor:TextAnchor.MiddleCenter,sansOnly:true);
                    line.xMin += 30;
                }
                else if (row.RuleStart > 0 && row.RuleStart < width)
                    Fill(new Rect(row.RuleStart,line.center.y,width-row.RuleStart,1),SpecRule);
                ink.Text(line,row.Text,row.Size,row.Heading ? SpecGreen : SpecInk,row.Heading,
                    anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
            }
            GUI.EndScrollView();
            DrawSpecScroll(page,specFullHeight,specRightScroll.y);
        }

        // Only shorten the footer copy. The complete path is always on page one.
        private string SpecSaveCaption(Rect note, string path)
        {
            var style = ink.Style(26,anchor:TextAnchor.MiddleCenter,wrap:true,sansOnly:true);
            bool Fits(string text)
            {
                buttonCaption.text = text;
                return style.CalcHeight(buttonCaption,note.width*2) <= note.height*2;
            }
            string full = DisplaySpecPath(path);
            if (Fits(full)) return full;
            int leaf = full.LastIndexOf('/');
            if (leaf > 0)
            {
                int folder = full.LastIndexOf('/',leaf-1);
                if (folder > 0)
                {
                    string tail = "…"+full.Substring(folder);
                    if (Fits(tail)) return tail;
                }
                string name = "…"+full.Substring(leaf);
                if (Fits(name)) return name;
            }
            return GameLanguage.Text("전체 저장 경로는 첫 페이지에 있어요.","See the first page for the full save path.");
        }

        private void DrawSpecActions(Rect bar, bool busy)
        {
            Frame(bar,new Color32(55,31,23,255),BookLeather,10,2);
            Frame(Inset(bar,3),new Color32(167,108,61,255),new Color32(97,57,38,255),8);
            float x = bar.x+11, y = bar.y+9, width = bar.width-22;
            var note = new Rect(x,y+37,width,bar.height-51);
            bool saved = !string.IsNullOrEmpty(projectSpec.savedPath);
            if (specApproval != null)
            {
                float half = (width-8)/2;
                if (Action("spec.cancel",new Rect(x,y,half,35),GameLanguage.Text("취소","Cancel"),!busy,bookKey:true))
                { specLeftScroll = Vector2.zero; StartSpecRequest("cancel_spec"); }
                if (Action("spec.confirm",new Rect(x+half+8,y,half,35),
                    GameLanguage.Text("변경 승인 및 실행","Approve changes and run"),!busy,primary:true,bookKey:true))
                    StartSpecRequest("execute_spec");
                string warning = GameLanguage.Text("승인한 파일의 실제 내용이 바뀝니다.","This will change project files.")
                    + (note.height > 23 ? "\n" : " ")
                    + GameLanguage.Text("원문과 경로를 확인해 주세요.","Check the exact spec and paths before approving.");
                ink.HudText(note,warning,13,
                    new Color32(255,222,168,255),true,anchor:TextAnchor.MiddleCenter,wrap:true);
                return;
            }
            bool ready = projectSpec.state == "spec_ready";
            int slots = ready ? 4 : 3;
            float button = (width-8*(slots-1))/slots;
            if (Action("spec.new",new Rect(x,y,button,35),GameLanguage.Text("새 지시서","New draft"),!busy,bookKey:true))
            { composingSpec = true; specNotice = specInput = ""; }
            if (Action(saved ? "spec.folder" : "spec.save",new Rect(x+button+8,y,button,35),
                saved ? GameLanguage.Text("폴더 열기","Open folder") : GameLanguage.Text("저장","Save"),!busy,primary:!saved,bookKey:true))
                StartSpecRequest(saved ? "open_spec_folder" : "save_spec");
            if (ready && Action("spec.execute",new Rect(x+2*(button+8),y,button,35),
                GameLanguage.Text("바로 실행","Execute now"),!busy && projectSpec.verifyPassed,primary:saved,bookKey:true))
                StartSpecRequest("prepare_spec");
            if (Action("spec.close",new Rect(x+(slots-1)*(button+8),y,button,35),GameLanguage.Text("닫기","Close"),!busy,bookKey:true))
                CloseAdventure();
            if (Event.current.type != EventType.Repaint) return;
            bool notice = !string.IsNullOrEmpty(specNotice);
            string hint = notice ? specNotice : busy ? GameLanguage.Text("내용을 확인하고 있어요…","Checking the details…") :
                SpecSaveCaption(note,saved ? projectSpec.savedPath : projectSpec.specSavePath);
            ink.HudText(note,hint,13,notice ? (Color)new Color32(255,213,155,255) : BookIvory,
                notice,TextAnchor.MiddleCenter,wrap:true);
        }

        private void DrawSpecRequest(bool busy)
        {
            float width = Mathf.Min(620,vw-32), height = Mathf.Min(500,vh-32);
            var box = new Rect((vw-width)/2,(vh-height)/2,width,height);
            Frame(Inset(box,-5),Hud.Edge,Hud.Lip,14);
            Frame(box,DarkLine,Paper,10,2);
            float x=box.x+24, y=box.y+18, line=width-48;
            Mark(x,y+5,1.7f,Green);
            ink.Text(new Rect(x+34,y,line-114,35),GameLanguage.Text("개발 지시서","Project spec"),23,Ink,true,true);
            if (Action("spec.back",new Rect(box.xMax-98,y,74,32),GameLanguage.Text("뒤로","Back"),!busy))
            { GUI.FocusControl(null); specOpen = false; return; }
            string project = settings.workspacePath;
            bool ready = !BasicMode && !string.IsNullOrEmpty(project);
            string prompt = BasicMode ? GameLanguage.Text("설정에서 AI를 연결해 주세요.","Connect an AI in Settings.") :
                string.IsNullOrEmpty(project) ? GameLanguage.Text("설정에서 개발 폴더를 선택해 주세요.","Choose project folders in Settings.") :
                AiLabel(settings.active)+"   ·   "+DisplaySpecPath(project);
            ink.Text(new Rect(x,y+49,line-118,48),prompt,14,Dim,wrap:true);
            if (Action("spec.settings",new Rect(x+line-112,y+55,112,32),GameLanguage.Text("설정","Settings"),!busy))
            { OpenSettings(); if (!BasicMode) EditProject(); }
            ink.Text(new Rect(x,y+115,line,30),GameLanguage.Text("버디에게 어떤 일을 맡길까요?","What would you like to build?"),17,Ink,true);
            var field = new Rect(x,y+155,line,height-332);
            Frame(field,GUI.GetNameOfFocusedControl()=="spec.input" ? Green : Line,Snow,7);
            Register("spec.input",field);
            GUI.SetNextControlName("spec.input");
            var style = ink.Style(16,anchor:TextAnchor.UpperLeft,wrap:true);
            style.normal.textColor = style.focused.textColor = Ink;
            specInput = GUI.TextArea(Inset(field,10),specInput,4000,style);
            string info = GameLanguage.Text("코드 이름과 요청을 AI에 보내 지시서만 작성해요. 이 단계에서는 파일을 수정하지 않아요.",
                "Your AI receives the task and code symbols to draft a spec. No project files change at this step.");
            ink.Text(new Rect(x,field.yMax+10,line,70),string.IsNullOrEmpty(specNotice) ? info : specNotice,
                14,string.IsNullOrEmpty(specNotice) ? Dim : NotebookTheme.Current.DangerInk,wrap:true);
            bool canResume = !string.IsNullOrEmpty(projectSpec?.specMarkdown);
            if (canResume && Action("spec.resume",new Rect(x,box.yMax-65,126,40),GameLanguage.Text("이전 지시서","Last spec"),!busy))
            {
                GUI.FocusControl(null);
                composingSpec = false;
            }
            float offset = canResume ? 136 : 0;
            if (Action("spec.generate",new Rect(x+offset,box.yMax-65,line-offset,40),
                GameLanguage.Text("지시서 작성","Draft spec"),ready && !busy && !string.IsNullOrWhiteSpace(specInput),primary:true))
                StartSpecRequest("generate_spec");
        }

        private void DrawSpecProgress(string label)
        {
            float width = Mathf.Min(vw-38,510);
            var panel = new Rect((vw-width)/2,vh-96,width,68);
            Frame(panel,Hud.Edge,Paper,12,2);
            Mark(panel.x+21,panel.y+22,1.65f,Green);
            ink.Text(new Rect(panel.x+61,panel.y,panel.width-77,panel.height),label,17,Ink,true,wrap:true,sansOnly:true);
            Register("spec.progress",panel);
        }
    }
}
