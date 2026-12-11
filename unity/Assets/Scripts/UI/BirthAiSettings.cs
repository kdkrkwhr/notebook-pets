using System;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static string AiLabel(string key) => key == "codex" ? "Codex" : "Claude Code";
        private bool BasicMode => settings.mode != "ai";

        private string ConnectionLabel(string key)
        {
            string state = settings.Profile(key).connectionStatus;
            string text = state switch {
                "ready" => GameLanguage.Text("사용 가능","Ready"),
                "missing" => GameLanguage.Text("미설치","Not installed"),
                "signed-out" => GameLanguage.Text("로그인 필요","Sign in"),
                "error" => GameLanguage.Text("확인 실패","Check failed"),
                _ => GameLanguage.Text("확인 중","Checking")
            };
            return AiLabel(key) + " · " + text;
        }

        private async Task ProbeSavedProfile(string key)
        {
            AiProfile profile = settings.Profile(key);
            profile.connectionStatus = null;
            try
            {
                var reply = await GameBridge.CallAsync(new GameRequest { op="check-ai", provider=key, cliPath=profile.path });
                if (profile.connectionStatus == null) profile.connectionStatus = reply.connectionStatus ?? "error";
            }
            catch (Exception) { if (profile.connectionStatus == null) profile.connectionStatus = "error"; }
        }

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
            settingsScroll = Vector2.zero;
            themePickerOpen = false;
            settingsOpen = true;
            _ = ProbeSavedProfile("claude");
            _ = ProbeSavedProfile("codex");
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

        private async Task ApplySettings(bool check, bool basic = false)
        {
            if (IsBusy) return;
            working = check ? "check-ai" : "set-ai";
            settingsStatus = check ? GameLanguage.Text("설치와 로그인 상태를 확인하고 있어요…", "Checking installation and sign-in…") : GameLanguage.Text("설정을 저장하고 있어요…", "Saving settings…");
            try
            {
                var reply = await GameBridge.CallAsync(new GameRequest { op = working, provider = settingsProvider,
                    cliPath = (settingsPath ?? "").Trim(), model = (settingsModel ?? "").Trim(), mode = basic ? "basic" : "ai" });
                if (this == null) return;
                if (check) settings.Profile(settingsProvider).connectionStatus = reply.connectionStatus ?? "error";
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
            Frame(box, GUI.GetNameOfFocusedControl() == id ? Green : Line, Snow, 5);
            Register(id, box);
            GUI.SetNextControlName(id);
            var style = ink.Style(15);
            style.normal.textColor = Ink;
            style.focused.textColor = Ink;
            return GUI.TextField(new Rect(box.x + 9, box.y, box.width - 18, box.height), value ?? "", limit, style);
        }

    }
}
