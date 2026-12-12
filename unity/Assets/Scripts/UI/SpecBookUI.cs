using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static Color SpecPaper => Color.Lerp(new Color32(255,247,222,255),Paper,.072f);
        private static readonly Color SpecInk = new Color32(58,48,40,255);
        private static readonly Color SpecMuted = new Color32(112,93,75,255);
        private static readonly Color SpecGreen = new Color32(38,102,79,255);
        private static readonly Color SpecRust = new Color32(156,57,37,255);
        private static readonly Color SpecRule = new Color32(196,166,121,255);
        private string measuredMarkdown;
        private string[] specLines;
        private float[] specLineY;
        private float measuredWidth;
        private int measuredFont;

        private void DrawSpecBook()
        {
            bool busy = pendingWork != null;
            if (pendingWork?.action == "generate_spec")
            {
                DrawSpecProgress(GameLanguage.Text("책상에서 지시서를 쓰고 있어요…","Writing the spec at the desk…"));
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
            float height = Mathf.Min(vh-124, 580);
            var spread = new Rect((vw-width)/2, (vh-height-78)/2, width, height);
            var left = new Rect(spread.x, spread.y, stacked ? width : width*.46f, stacked ? height*.43f : height);
            var right = stacked ? new Rect(left.x, left.yMax, width, height-left.height) :
                new Rect(left.xMax,left.y,width-left.width,height);
            using var motion = motions.Panel("spec.spread", spread, .04f);
            DrawBinding(spread, left, right, stacked);
            DrawSpecOverview(Inset(left, stacked ? 13 : 26), stacked);
            DrawSpecPages(Inset(right, stacked ? 13 : 26), stacked);
            DrawSpecActions(new Rect(spread.x,spread.yMax+15,spread.width,74), busy);
        }

        private void DrawBinding(Rect spread, Rect left, Rect right, bool stacked)
        {
            var shadow = new Rect(spread.x-7,spread.y+5,spread.width+15,spread.height+12);
            Fill(shadow, new Color(0,.015f,.01f,.36f), 18);
            Frame(Inset(spread,-9),Hud.Edge,new Color32(126,75,44,255),17,2);
            Frame(Inset(spread,-5),SpecRule,new Color32(101,54,31,255),14,1);
            for (int i=3; i>0; i--)
            {
                var sheet = new Rect(spread.x-i,spread.y+i*2,spread.width+2*i,spread.height);
                Frame(sheet, SpecRule, SpecPaper, 12);
            }
            Frame(left,SpecRule,SpecPaper,10);
            Frame(right,SpecRule,SpecPaper,10);
            for (int i=18; i>=1; i--)
            {
                var fold = stacked ? new Rect(left.x+2,left.yMax-i,left.width-4,2*i) :
                    new Rect(left.xMax-i,left.y+2,2*i,left.height-4);
                Fill(fold,new Color(.34f,.15f,.02f,.022f));
            }
            for (int i=1; i<=6; i++)
            {
                float x = stacked ? left.x+left.width*i/7 : left.xMax;
                float y = stacked ? left.yMax : left.y+left.height*i/7;
                float dx = stacked ? 0 : 7, dy = stacked ? 7 : 0;
                Dot(x-dx,y-dy,2.8f,SpecMuted);
                Dot(x+dx,y+dy,2.8f,SpecMuted);
                Stroke(x-dx,y-dy,x+dx,y+dy,SpecInk,3);
                Stroke(x-dx,y-dy-1,x+dx,y+dy-1,SpecRule,2);
            }
            float tab = right.xMax-48, end = right.y+(stacked ? 17 : 32);
            Fill(new Rect(tab,right.y-5,19,end-right.y+5),SpecRust,1);
            for(int i=0;i<8;i++)
            {
                Fill(new Rect(tab,end+i,9-i,1.1f),SpecRust);
                Fill(new Rect(tab+10+i,end+i,9-i,1.1f),SpecRust);
            }
            Dot(tab+9.5f,right.y+6,2.5f,SpecPaper);
        }

        private void DrawSpecOverview(Rect area, bool stacked)
        {
            var spec = projectSpec;
            Mark(area.x+2,area.y+3,1.3f,SpecGreen);
            ink.Text(new Rect(area.x+30,area.y,area.width-34,24),"S P E C F O R G E    /    01",12,SpecGreen,true,sansOnly:true);
            var stamp = new Rect(area.x,area.yMax-(stacked ? 33 : 54),area.width,stacked ? 33 : 54);
            var viewport = new Rect(area.x,area.y+27,area.width,stamp.y-area.y-35);
            float width = viewport.width-19;
            float Overview(bool paint)
            {
                float y = 0;
                void LineOfText(string text, int size, Color color, bool bold = false, float gap = 4)
                {
                    var style = ink.Style(size,bold,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                    float h = style.CalcHeight(new GUIContent(text),width)+2;
                    if (paint) ink.Text(new Rect(0,y,width,h),text,size,color,bold,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                    y += h+gap;
                }
                LineOfText(spec.title,stacked ? 17 : 23,SpecInk,true,7);
                LineOfText(spec.summary,15,SpecInk,gap:15);
                if (paint) Fill(new Rect(0,y-7,width,1),SpecRule);
                LineOfText(GameLanguage.Text("대상 파일","Target files"),15,SpecGreen,true,6);
                foreach (var file in spec.targetFiles ?? Array.Empty<string>())
                {
                    bool add = Array.IndexOf(spec.newFiles ?? Array.Empty<string>(),file) >= 0;
                    LineOfText((add ? GameLanguage.Text("＋ 새 파일  ","+ New  ") : GameLanguage.Text("· 수정  ","· Edit  "))+file,14,SpecInk);
                }
                foreach (var file in spec.referenceFiles ?? Array.Empty<string>())
                    LineOfText(GameLanguage.Text("· 참조만  ","· Read only  ")+file,14,SpecMuted);
                foreach (var warning in spec.verifyWarnings ?? Array.Empty<string>())
                    LineOfText("!  "+warning,14,SpecRust,true);
                y += 10;
                if (paint) Fill(new Rect(0,y-7,width,1),SpecRule);
                LineOfText(GameLanguage.Text("대상 프로젝트","Project"),13,SpecGreen,true);
                LineOfText(spec.workspacePath,14,SpecInk);
                LineOfText(GameLanguage.Text("사용할 AI","Selected AI"),13,SpecGreen,true);
                LineOfText(AiLabel(spec.provider)+(string.IsNullOrEmpty(spec.model) ? "" : "  ·  "+spec.model),14,SpecInk);
                LineOfText(GameLanguage.Text("저장 위치","Save to"),13,SpecGreen,true);
                LineOfText(string.IsNullOrEmpty(spec.savedPath) ? spec.specSavePath : spec.savedPath,14,SpecInk);
                return y;
            }
            Register("spec.overview", viewport);
            float height = Overview(false);
            specLeftScroll = GUI.BeginScrollView(viewport,specLeftScroll,new Rect(0,0,width,Mathf.Max(height,viewport.height)));
            Overview(true);
            GUI.EndScrollView();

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
            string label = spec.verifyPassed ? GameLanguage.Text("검증 통과","Verified") :
                GameLanguage.Text($"검토 필요 · {count}건",$"Needs review · {count}");
            ink.Text(new Rect(stamp.x+45,stamp.y,stamp.width-54,stamp.height),label,16,seal,true,sansOnly:true);
            if (!stacked && stamp.width>310)
                ink.Text(new Rect(stamp.xMax-113,stamp.y,98,stamp.height),"verify_spec",13,seal,anchor:TextAnchor.MiddleRight);
        }

        private void DrawSpecPages(Rect area, bool stacked)
        {
            ink.Text(new Rect(area.x,area.y,area.width-43,25),GameLanguage.Text("02    /    지시서 원문","02    /    Full specification"),15,SpecGreen,true,sansOnly:true);
            Fill(new Rect(area.x,area.y+31,area.width,1),SpecRule);
            var page = new Rect(area.x,area.y+41,area.width,area.height-41);
            Register("spec.pages",page);
            float width = page.width-20;
            int size = stacked ? 14 : 16;
            string body = projectSpec.specMarkdown;
            if (measuredMarkdown != body || measuredWidth != width || measuredFont != size)
            {
                measuredMarkdown = body;
                measuredWidth = width;
                measuredFont = size;
                specLines = body.Split('\n');
                specLineY = new float[specLines.Length+1];
                for (int i=0; i<specLines.Length; i++)
                {
                    bool heading = specLines[i].StartsWith("#",StringComparison.Ordinal);
                    var style = ink.Style(size,heading,anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
                    float h = string.IsNullOrEmpty(specLines[i]) ? 7 : style.CalcHeight(new GUIContent(specLines[i]),width)+4;
                    specLineY[i+1] = specLineY[i]+h+(heading && i>0 ? 8 : 0);
                }
            }
            float full = specLineY[specLines.Length]+12;
            specRightScroll = GUI.BeginScrollView(page,specRightScroll,new Rect(0,0,width,Mathf.Max(page.height,full)));
            // Preserve every character of the reviewed text, even Markdown punctuation. Never parse rich text.
            for (int i=0; i<specLines.Length && specLineY[i]<specRightScroll.y+page.height; i++)
            {
                if (specLineY[i+1] < specRightScroll.y) continue;
                bool heading = specLines[i].StartsWith("#",StringComparison.Ordinal);
                float y = specLineY[i]+(heading && i>0 ? 8 : 0);
                ink.Text(new Rect(0,y,width,specLineY[i+1]-y),specLines[i],size,heading ? SpecGreen : SpecInk,heading,
                    anchor:TextAnchor.UpperLeft,wrap:true,sansOnly:true);
            }
            GUI.EndScrollView();
        }

        private void DrawSpecActions(Rect bar, bool busy)
        {
            Frame(bar,Hud.Edge,Paper,9,2);
            float x = bar.x+11, y = bar.y+9, width = bar.width-22;
            bool saved = !string.IsNullOrEmpty(projectSpec.savedPath);
            float button = (width-16)/3;
            if (Action("spec.new",new Rect(x,y,button,35),GameLanguage.Text("새 지시서","New draft"),!busy))
            { composingSpec = true; specNotice = specInput = ""; }
            if (Action(saved ? "spec.folder" : "spec.save",new Rect(x+button+8,y,button,35),
                saved ? GameLanguage.Text("폴더 열기","Open folder") : GameLanguage.Text("저장","Save"),!busy,primary:true))
                StartSpecRequest(saved ? "open_spec_folder" : "save_spec");
            if (Action("spec.close",new Rect(x+2*(button+8),y,button,35),GameLanguage.Text("닫기","Close"),!busy))
                CloseAdventure();
            string hint = saved ? projectSpec.savedPath : projectSpec.specSavePath;
            ink.Text(new Rect(x,y+37,width,24),string.IsNullOrEmpty(specNotice) ? hint : specNotice,13,
                string.IsNullOrEmpty(specNotice) ? Dim : NotebookTheme.Current.DangerInk,anchor:TextAnchor.MiddleCenter);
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
            { specOpen = false; return; }
            string project = settings.workspacePath;
            bool ready = !BasicMode && !string.IsNullOrEmpty(project);
            string prompt = BasicMode ? GameLanguage.Text("설정에서 AI를 연결해 주세요.","Connect an AI in Settings.") :
                string.IsNullOrEmpty(project) ? GameLanguage.Text("설정에서 개발 폴더를 선택해 주세요.","Choose project folders in Settings.") :
                AiLabel(settings.active)+"   ·   "+project;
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
                composingSpec = false;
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
