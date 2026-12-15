using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    internal sealed class OfficeComparison
    {
        internal readonly List<string> paths=new List<string>();
        internal string report, combined;
        internal bool merge, partial;
        internal Vector2 scroll;
        internal void ResetResult()
        {
            report=combined=null;
            scroll=Vector2.zero;
            merge=partial=false;
        }
    }

    public sealed partial class BirthScreen
    {
        private static string OfficeExtension(string path)
        {
            string ext=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
            if (Array.IndexOf(new[]{"txt","md","csv","pdf","docx","xlsx","pptx"},ext)<0 ||
                !Path.IsPathRooted(path) || path.StartsWith(@"\\") || path.StartsWith("//"))
                throw new InvalidDataException();
            return ext;
        }

        private static OfficeFile[] ReadOfficeFiles(string[] paths)
        {
            var files=new OfficeFile[paths.Length];
            int left=16*1024*1024;
            for (int i=0;i<paths.Length;i++)
            {
                string ext=OfficeExtension(paths[i]);
                using var file=new FileStream(paths[i],FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                long size=file.Length;
                if (size<=0 || size>8*1024*1024 || size>left) throw new InvalidDataException();
                using var reader=new BinaryReader(file);
                var data=reader.ReadBytes((int)size);
                if (data.Length!=size) throw new InvalidDataException();
                files[i]=new OfficeFile {extension=ext,fileData=Convert.ToBase64String(data)};
                left-=data.Length;
            }
            return files;
        }

        private void AddComparisonFiles(string[] paths)
        {
            if (paths==null || paths.Length==0) return;
            var comparison=desk.comparison ?? new OfficeComparison();
            var next=new List<string>();
            try
            {
                foreach (string path in paths)
                {
                    OfficeExtension(path);
                    string full=Path.GetFullPath(path);
                    if (!comparison.paths.Exists(p=>string.Equals(p,full,StringComparison.OrdinalIgnoreCase)) &&
                        !next.Exists(p=>string.Equals(p,full,StringComparison.OrdinalIgnoreCase))) next.Add(full);
                }
            }
            catch (Exception)
            {
                desk.notice=OfficeLabel("지원하는 로컬 문서를 골라 주세요.","Choose supported local documents.");
                return;
            }
            if (next.Count==0 || next.Count+comparison.paths.Count>5)
            {
                desk.notice=OfficeLabel("서로 다른 파일을 최대 5개까지 선택해 주세요.","Choose up to five different files.");
                return;
            }
            comparison.paths.AddRange(next);
            comparison.ResetResult();
            desk.comparison=comparison;
            desk.notice="";
        }

        private async Task CompareDocuments(OfficeComparison comparison)
        {
            var current=desk;
            if (current.busy) return;
            current.busy=true;
            current.notice=OfficeLabel("이 PC에서 자료를 비교하고 있어요…","Comparing documents on this PC…");
            try
            {
                var paths=comparison.paths.ToArray();
                var files=await Task.Run(()=>ReadOfficeFiles(paths));
                if (!this || desk!=current) return;
                var result=await GameBridge.CallAsync(new GameRequest {op="office-compare",officeFiles=files});
                if (!this || desk!=current || comparison!=current.comparison) return;
                if (!result.ok) { current.notice=result.error; return; }
                comparison.report=result.officeText;
                comparison.combined=result.officeCombined;
                comparison.partial=result.officeTruncated;
                current.notice="";
            }
            catch (Exception)
            {
                current.notice=OfficeLabel("파일을 확인해 주세요. 개당 8MB, 합계 16MB까지예요.",
                    "Check the files. Limits are 8 MB each and 16 MB in total.");
            }
            finally { current.busy=false; }
        }

        private void UseComparison(string text,bool merged,bool partial)
        {
            if (desk.source.Length!=0)
            {
                desk.notice=OfficeLabel("이전 참고 내용이 있어요. 먼저 비우거나 복사해 주세요.",
                    "Your previous reference is still open. Clear it first or copy these results.");
                return;
            }
            if (text.Length>16000)
            {
                desk.notice=OfficeLabel("16,000자가 넘어요. 복사해서 필요한 부분만 붙여 넣어 주세요.",
                    "Over 16,000 characters. Copy and paste the relevant section.");
                return;
            }
            desk.comparison=null;
            desk.source=text;
            desk.sourceScroll=Vector2.zero;
            desk.filename="";
            if (string.IsNullOrWhiteSpace(desk.task))
                desk.task=merged ? OfficeLabel("자료를 종합해 출처별 핵심 내용과 할 일을 정리한 업무보고를 작성해 줘.",
                    "Write a work report with key points and action items by source.") :
                    OfficeLabel("기준 자료 A와 비교해 달라진 수치와 조건을 출처별로 구분해 보고서로 정리해 줘.",
                    "Write a report on changes in figures and terms by source compared with A.");
            desk.notice=partial ? OfficeLabel("일부 자료가 생략됐어요. 원본을 확인해 주세요.","Some content was omitted. Check the originals.") :
                OfficeLabel("참고 내용에 넣었어요. 아직 전송하지 않았어요.","Added as reference. Nothing has been sent.");
        }

        private void DrawOfficeComparison(Rect a)
        {
            var view=desk.comparison;
            float x=a.x, y=a.y, w=a.width, bottom=a.yMax-40;
            var files=view.paths;
            if (view.report!=null)
            {
                float half=(w-6)/2;
                for (int i=0;i<2;i++)
                    if (Action("office.compare.view."+i,new Rect(x+i*(half+6),y,half,34),
                        i==0 ? OfficeLabel("변경 비교","Changes") : OfficeLabel("자료 취합","Combined"),true,view.merge==(i==1)))
                    { view.merge=i==1; view.scroll=Vector2.zero; }
                y+=40;
                for (int i=0;i<files.Count;i++)
                {
                    ink.Text(new Rect(x+3,y,22,21),((char)('A'+i)).ToString(),14,Green,true);
                    ink.Text(new Rect(x+28,y,w-28,21),Path.GetFileName(files[i]),13,Dim,sansOnly:true);
                    y+=21;
                }
                if (view.partial)
                {
                    ink.Text(new Rect(x,y,w,26),OfficeLabel("일부 생략 · 원본도 확인해 주세요.","Partial results · check the original files."),14,Amber,true);
                    y+=26;
                }
                string text=view.merge ? view.combined : view.report;
                OfficeArea("comparison",new Rect(x,y+6,w,bottom-y-18),text,0,ref view.scroll,true);
                if (Action("office.compare.files",new Rect(x,bottom,117,38),OfficeLabel("파일 목록","Files")))
                { view.ResetResult(); desk.notice=""; }
                if (Action("office.compare.copy",new Rect(x+125,bottom,84,38),OfficeLabel("복사","Copy"))) CopyOffice(text);
                if (Action("office.compare.use",new Rect(a.xMax-164,bottom,164,38),OfficeLabel("업무로 가져오기","Use as reference"),primary:true))
                    UseComparison(text,view.merge,view.partial);
                return;
            }
            ink.Text(new Rect(x,y,w-132,36),OfficeLabel("파일 비교와 취합","Compare and combine"),18,Forest,true);
            if (Action("office.compare.add",new Rect(a.xMax-121,y,121,36),OfficeLabel("+ 파일 추가","+ Add files"),files.Count<5))
                AddComparisonFiles(ImportDrawing.PickDocuments());
            ink.Text(new Rect(x,y+40,w,43),OfficeLabel("A를 기준으로 비교해요. 표의 첫 행은 열 이름, 첫 열은 항목 이름으로 사용해요.",
                "A is the baseline. The first row supplies column names and the first column identifies each item."),14,Dim,wrap:true);
            y+=91;
            float rowHeight=Mathf.Min(46,(bottom-y-52)/5);
            for (int i=0;i<files.Count;i++)
            {
                float t=y+i*rowHeight;
                Frame(new Rect(x,t,w,rowHeight-4),Line,i==0?Mint:Snow,5);
                ink.Text(new Rect(x+10,t,24,rowHeight-4),((char)('A'+i)).ToString(),15,Green,true);
                ink.Text(new Rect(x+36,t,w-216,rowHeight-4),Path.GetFileName(files[i]),14,Ink,sansOnly:true);
                if (i==0)
                    ink.Text(new Rect(a.xMax-174,t,88,rowHeight-4),OfficeLabel("기준 파일","Baseline"),13,Green,true,anchor:TextAnchor.MiddleCenter);
                else if (Action("office.compare.base."+i,new Rect(a.xMax-174,t+3,88,rowHeight-10),OfficeLabel("기준 지정","Set base")))
                {
                    string path=files[i];
                    files.RemoveAt(i); files.Insert(0,path);
                    desk.notice="";
                }
                if (Action("office.compare.drop."+i,new Rect(a.xMax-81,t+3,75,rowHeight-10),OfficeLabel("빼기","Remove")))
                { files.RemoveAt(i); desk.notice=""; }
            }
            if (files.Count==0)
            {
                var empty=new Rect(x,y,w,rowHeight*5-4);
                Frame(empty,Line,Snow,6);
                ink.Text(Inset(empty,16),OfficeLabel("비교할 파일을 2~5개 골라 주세요.\n바탕화면의 버디에게 파일을 함께 놓아도 돼요.",
                    "Choose 2 to 5 files.\nYou can also drop them together on your desktop buddy."),15,Dim,anchor:TextAnchor.MiddleCenter,wrap:true);
            }
            ink.Text(new Rect(x,bottom-49,w,44),"TXT · MD · CSV · XLSX · DOCX · PPTX · PDF\n"+
                OfficeLabel("파일당 8MB · 전체 16MB까지","Up to 8 MB per file and 16 MB total"),13,Dim,wrap:true);
            if (Action("office.compare.back",new Rect(x,bottom,104,38),OfficeLabel("돌아가기","Back")))
            { desk.comparison=null; desk.notice=""; }
            if (Action("office.compare.run",new Rect(a.xMax-152,bottom,152,38),OfficeLabel("비교하기","Compare")+"  "+files.Count,
                files.Count>=2,primary:true)) _=CompareDocuments(view);
        }
    }
}
