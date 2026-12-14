using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private bool fittingOpen, compareSource, canFit;
        private readonly int[] fitValues = new int[8];
        private string fitPreview, appearanceTuning;
        private static readonly string[] FitKeys = {
            "style","eyes","width","headPart","backPart","tailPart","marking","paint" };
        private static readonly string[][] FitEnglish = Labels(new[] {
            "Style|Auto|Likeness|Cute", "Eyes|Auto|−20%|−10%|+10%|+20%", "Build|Auto|Slender|Slim|Full|Wide",
            "Head|Auto|None|Cat ears|Bunny ears|Bear ears|Horns|Antlers|Sprout|Fin|Headset",
            "Back|Auto|None|Bat wings|Feathers|Spines|Shell", "Tail|Auto|None|Dragon|Fluffy|Cat|Bunny",
            "Coat|Auto|Plain|Belly|Blaze|Stripes|Spots|Mask", "Colors|Auto|Original|Solid" });
        private static readonly string[][] FitKorean = Labels(new[] {
            "느낌|자동|원본에 가깝게|귀엽게","눈 크기|자동|−20%|−10%|+10%|+20%","체형|자동|아주 가늘게|가늘게|통통하게|둥글게",
            "머리|자동|없음|고양이 귀|토끼 귀|곰 귀|작은 뿔|사슴뿔|새싹|지느러미|헤드셋",
            "등|자동|없음|용 날개|깃털 날개|등 가시|등껍질","꼬리|자동|없음|용|풍성한 꼬리|고양이|토끼",
            "무늬|자동|없음|배 무늬|이마 무늬|줄무늬|물방울|가면","색감|자동|원본 색|단색" });

        private static string[][] Labels(string[] rows) =>
            System.Array.ConvertAll(rows, row => row.Split('|'));

        private void ResetFitting()
        {
            System.Array.Clear(fitValues,0,fitValues.Length);
            fitPreview = appearanceTuning = null;
        }

        private void UpdateFit()
        {
            var changes = new JObject();
            for (int i=0;i<fitValues.Length;i++)
                if (fitValues[i]>0) changes[FitKeys[i]] = fitValues[i];
            if (!changes.HasValues) { ResetFitting(); return; }
            var preview = JObject.Parse(record.recipeJson);
            preview["modular"]["tuning"] = changes;
            fitPreview = preview.ToString(Formatting.None);
            appearanceTuning = changes.ToString(Formatting.None);
        }

        private void DrawFitting(Rect area)
        {
            float x=area.x+18,w=area.width-36;
            ink.Text(new Rect(x,area.y+10,w,28),GameLanguage.Text("외형 다듬기","Fine-tune appearance"),18,Forest,true);
            ink.Text(new Rect(x,area.y+39,w,24),GameLanguage.Text("AI 사용 없이 탄생할 때 저장해요.","Saved at birth. No AI request."),13,Dim);
            float row = (area.height-131)/8;
            var labels = GameLanguage.English ? FitEnglish : FitKorean;
            for (int i=0;i<labels.Length;i++)
            {
                var options=labels[i];
                int next=Selector("fit."+FitKeys[i], options[0], options, fitValues[i],
                    new Rect(x,area.y+69+i*row,w,row-5),1);
                if (next!=fitValues[i]) { fitValues[i]=next; UpdateFit(); }
            }
            var bottom = area.yMax-55;
            if (Action("fit.reset",new Rect(x,bottom,w*.4f,39),GameLanguage.Text("원래대로","Reset"))) ResetFitting();
            if (Action("fit.done",new Rect(x+w*.4f+10,bottom,w*.6f-10,39),GameLanguage.Text("미리보기 완료","Done"),primary:true))
                fittingOpen=false;
        }
    }
}
