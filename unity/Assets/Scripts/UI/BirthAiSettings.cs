using System;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static string AiLabel(string key) => key == "codex" ? "Codex" : "Claude Code";

        private void EditProfile(string key)
        {
            AiProfile profile = settings.Profile(key);
            settingsProvider = key;
            settingsPath = profile.path;
            settingsModel = profile.model;
            settingsStatus = "";
            GUI.FocusControl(null);
        }

        private void OpenSettings()
        {
            EditProfile(settings.active);
            settingsOpen = true;
        }

        private void DrawLanguageToggle(string id, Rect bounds)
        {
            if (!Action(id, bounds, GameLanguage.Text("English", "한국어"), !IsBusy && InteractionFree)) return;
            GameLanguage.SetEnglish(!GameLanguage.English);
            settingsStatus = interactionError = "";
            if (phase == "born") _ = RefreshNotebookLanguage();
        }

        private async Task RefreshNotebookLanguage()
        {
            // Update the labels already in memory without reopening the scene or replacing draft input.
            var owner = record;
            working = "language";
            try
            {
                var reply = await GameBridge.CallAsync(new GameRequest { op = "load", notebookId = notebookId });
                if (!this || record != owner) return;
                if (!reply.ok) throw new InvalidOperationException(reply.error);
                if (reply.notebookId != notebookId || reply.draftId != owner.draftId) return;
                if (reply.housing != null) owner.housing = reply.housing;
                if (reply.work != null) owner.work = reply.work;
                SyncAdventureView(reply.adventure);
            }
            catch (Exception ex)
            {
                if (this && record == owner)
                {
                    if (settingsOpen) settingsStatus = ex.Message;
                    else if (bubble) bubble.Say(ex.Message);
                }
            }
            finally { working = null; }
        }

        private async Task ApplySettings(bool check)
        {
            if (IsBusy) return;
            working = check ? "check-ai" : "set-ai";
            settingsStatus = check ? GameLanguage.Text("설치와 로그인 상태를 확인하고 있어요…", "Checking installation and sign-in…") : GameLanguage.Text("설정을 저장하고 있어요…", "Saving settings…");
            try
            {
                var reply = await GameBridge.CallAsync(new GameRequest { op = working, provider = settingsProvider,
                    cliPath = settingsPath.Trim(), model = settingsModel.Trim() });
                if (this == null) return;
                if (!reply.ok) throw new InvalidOperationException(reply.error);
                if (check) settingsStatus = AiLabel(settingsProvider) + GameLanguage.Text(" 설치 및 로그인 확인 완료", " is installed and signed in.");
                else
                {
                    settings = reply.settings;
                    if (tutorialStep == 2) SetTutorialStep(3);
                    settingsOpen = false;
                    settingsStatus = "";
                }
            }
            catch (Exception ex) { if (this != null) settingsStatus = ex.Message; }
            finally { working = null; }
        }

        private string SettingField(string id, Rect box, string value, int limit)
        {
            Frame(box, GUI.GetNameOfFocusedControl() == id ? Green : Line, Color.white, 5);
            Register(id, box);
            GUI.SetNextControlName(id);
            var style = ink.Style(15);
            style.normal.textColor = Ink;
            style.focused.textColor = Ink;
            return GUI.TextField(new Rect(box.x + 9, box.y, box.width - 18, box.height), value ?? "", limit, style);
        }

        private void DrawAiSettings()
        {
            Fill(new Rect(0, 0, vw, vh), new Color(0.08f, 0.15f, 0.12f, 0.65f));
            float w = Mathf.Min(vw - 34, 510), h = 425;
            Rect box = new Rect((vw - w) / 2, (vh - h) / 2, w, h);
            Frame(box, DarkLine, Paper, 12);
            float x = box.x + 25, y = box.y + 17, width = w - 50, half = (width - 8) / 2;
            bool previous = GUI.enabled;
            GUI.enabled = !IsBusy;
            ink.Text(new Rect(x, y, width - 100, 35), GameLanguage.Text("활성 AI 설정", "AI Settings"), 23, Forest, true);
            DrawLanguageToggle("settings.language", new Rect(x + width - 90, y, 90, 32));
            ink.Text(new Rect(x, y + 38, width, 29), GameLanguage.Text("버디를 만들 때 사용할 PC의 AI 연결을 저장하세요.", "Choose the AI tool on this PC that will create your buddy."), 14, Dim);
            if (Action("settings.claude", new Rect(x, y + 80, half, 37), "Claude Code", selected:settingsProvider == "claude")
                && settingsProvider != "claude") EditProfile("claude");
            if (Action("settings.codex", new Rect(x + half + 8, y + 80, half, 37), "Codex", selected:settingsProvider == "codex")
                && settingsProvider != "codex") EditProfile("codex");
            ink.Text(new Rect(x, y + 131, width, 24), GameLanguage.Text("모델 ID  ·  비워 두면 CLI 기본 모델", "Model ID · Leave blank for the CLI default"), 14, Ink, true);
            settingsModel = SettingField("settings.model", new Rect(x, y + 160, width, 36), settingsModel, 100);
            ink.Text(new Rect(x, y + 209, width, 24), GameLanguage.Text("실행 파일 경로  ·  비워 두면 자동 탐색", "Executable path · Leave blank to detect automatically"), 14, Ink, true);
            settingsPath = SettingField("settings.path", new Rect(x, y + 238, width, 36), settingsPath, 2000);
            ink.Text(new Rect(x, y + 278, width, 31), string.IsNullOrEmpty(settingsStatus)
                ? GameLanguage.Text("연결 확인은 그림을 보내지 않고 CLI 설치와 로그인을 확인합니다.", "Checks your CLI installation and sign-in without sending a drawing.") : settingsStatus, 13, Dim, wrap:true);
            if (Action("settings.tutorial", new Rect(x, y + 310, 149, 28), GameLanguage.Text("처음 안내 다시 보기", "Replay Tutorial"))) ReplayTutorial();
            float third = (width - 16) / 3;
            if (Action("settings.check", new Rect(x, y + 344, third, 42), GameLanguage.Text("연결 확인", "Check Connection"))) _ = ApplySettings(true);
            if (Action("settings.close", new Rect(x + third + 8, y + 344, third, 42), GameLanguage.Text("취소", "Cancel"))) settingsOpen = false;
            if (Action("settings.save", new Rect(x + 2 * (third + 8), y + 344, third, 42), GameLanguage.Text("설정 저장", "Save Settings"), primary:true)) _ = ApplySettings(false);
            if (!IsBusy && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                settingsOpen = false;
                Event.current.Use();
            }
            GUI.enabled = previous;
        }
    }
}
