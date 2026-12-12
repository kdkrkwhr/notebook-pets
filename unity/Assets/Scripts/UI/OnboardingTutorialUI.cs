using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    // The tutorial follows the same profile as the notebook, including isolated laboratory profiles.
    public sealed partial class BirthScreen
    {
        private int tutorialStep;
        private string tutorialKey;
        private Rect tutorialPanel;
        private string recoveryNotice;
        private bool TutorialVisible => tutorialStep >= 1 && tutorialStep <= 3 && !AdventureOpen && !villageShop &&
            !(desktop && desktop.Active) && !(world && world.HousingEditing);
        private float StudioGuideHeight => TutorialVisible && !settingsOpen ? 79 : 0;

        private void ReadTutorial(GameReply reply, string op)
        {
            if (tutorialKey == null)
            {
                tutorialKey = "atelier.tutorial.v1." + Hash128.Compute(GameBridge.ProfileDirectory);
                int prior = PlayerPrefs.GetInt(tutorialKey, 0);
                if (prior != 0) tutorialStep = prior;
                else if (reply.phase == "empty" && string.IsNullOrEmpty(reply.backupName) && !GameBridge.Laboratory)
                    SetTutorialStep(1);
                else SetTutorialStep(4);
            }
            if (op == "reset" && TutorialVisible) SetTutorialStep(4);
            if (reply.phase == "born" && tutorialStep > 0 && tutorialStep < 3) SetTutorialStep(3);
            if (!string.IsNullOrEmpty(reply.recoveredFrom))
                recoveryNotice = GameLanguage.Text("최근 정상 백업에서 공책을 복구했어요. 버디와 마지막 배치를 확인해 주세요.", "Your notebook was restored from the latest working backup. Check your buddy and furniture layout.");
        }

        private void SetTutorialStep(int step)
        {
            tutorialStep = step;
            PlayerPrefs.SetInt(tutorialKey, step);
            PlayerPrefs.Save();
        }

        private void ReplayTutorial()
        {
            settingsOpen = false;
            SetTutorialStep(1);
        }

        private void DrawRecoveryNotice()
        {
            float width = Mathf.Min(vw - 24, 670);
            var panel = new Rect((vw-width)/2, 4, width, 52);
            using var motion = motions.Panel("recovery.panel", panel);
            Frame(panel, Amber, Paper, 7);
            ink.Text(new Rect(panel.x+10,panel.y+4,width-84,43), recoveryNotice, 12, Forest, wrap:true);
            if (Action("recovery.dismiss", new Rect(panel.xMax-65,panel.y+9,55,32), GameLanguage.Text("확인", "OK"))) recoveryNotice = null;
        }

        private void DrawTutorial()
        {
            tutorialPanel = Rect.zero;
            if (!TutorialVisible || settingsOpen || resetOpen || failure != null || IsBusy || recoveryNotice != null) return;
            bool home = phase == "born";
            float width = home ? Mathf.Min(vw - 185, 404) : Mathf.Min(vw-24, 900);
            tutorialPanel = home ? new Rect(homeInfo.x, Mathf.Max(housingButton.yMax, homeInfo.yMax) + 7, width, narrow ? 158 : 116) :
                new Rect((vw-width)/2, 72, width, 66);
            Rect r = tutorialPanel;
            using var motion = motions.Panel("tutorial.panel", r);
            Frame(r, Green, Paper, 8);
            float x = r.x+12, y = r.y+6;
            string title = tutorialStep == 1 ? GameLanguage.Text("그림 준비", "Prepare Your Drawing") : tutorialStep == 2 ? GameLanguage.Text("플레이 모드", "Choose Your Mode") : GameLanguage.Text("첫 돌봄과 바탕화면", "First Care and Desktop Visit");
            string detail = tutorialStep == 1 ? GameLanguage.Text("공책에 그리거나 이미지 업로드로 원본을 골라 주세요.", "Draw in the sketchbook or upload an image.") :
                tutorialStep == 2 ? GameLanguage.Text("기본 모드에서는 이 PC로 버디를 만들고 대화해요. 설정에서 AI도 연결할 수 있어요.", "Create and chat on this PC in Basic Mode. Connect an AI in Settings anytime.") :
                home ? GameLanguage.Text("아래에서 밥을 주고, ‘밖으로 부르기’로 바탕화면에 데려가세요.", "Feed your buddy below. Choose Visit Desktop to take them to your desktop.") :
                GameLanguage.Text("그림을 분석하고 탄생을 확정하면 밥을 주거나 바탕화면에 부를 수 있어요.", "Create your buddy and confirm their birth to feed them or visit your desktop.");
            bool stacked = home || narrow;
            float copyWidth = stacked && home ? width-24 : width-(narrow ? 125 : 230);
            ink.Text(new Rect(x,y,copyWidth,21), tutorialStep + " / 3    " + title, 15, Forest, true);
            ink.Text(new Rect(x,y+22,copyWidth,home ? 47 : 33), detail, 12, Dim, wrap:true);
            float buttonY = home ? r.yMax-37 : (narrow ? r.y+4 : r.y+15);
            float bx = home ? x : r.xMax-(narrow ? 106 : 208);
            float bw = narrow ? 90 : 94;
            string next = tutorialStep == 1 ? GameLanguage.Text("다음", "Next") : tutorialStep == 2 ? GameLanguage.Text("AI 설정 열기", "AI Settings") : GameLanguage.Text("안내 완료", "Finish");
            if (Action("tutorial.next", new Rect(bx,buttonY,bw,narrow && !home ? 27 : 31), next))
            {
                if (tutorialStep == 2) OpenSettings();
                else SetTutorialStep(tutorialStep == 1 ? 2 : 4);
            }
            Rect skip = narrow && !home ? new Rect(bx,buttonY+30,bw,26) : new Rect(bx+bw+7,buttonY,bw,31);
            if (Action("tutorial.skip", skip, tutorialStep == 2 ? GameLanguage.Text("기본 모드","Basic Mode") : GameLanguage.Text("건너뛰기", "Skip")))
            {
                if (tutorialStep == 2) _ = ApplySettings(false,true);
                else SetTutorialStep(4);
            }
        }
    }
}
