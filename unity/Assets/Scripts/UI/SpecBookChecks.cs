#if UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        // Play Mode uses only the disposable lab prepared by Smoke-SpecForge.py.
        private const string SpecCheckFlag = "NoteBuddy.SpecBookChecks";

        public static void RunSpecBookChecks()
        {
            var profile = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE");
            var token = Environment.GetEnvironmentVariable("NOTEBUDDY_SPEC_TOKEN");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-notebuddy-spec-check") < 0 || string.IsNullOrEmpty(profile) ||
                Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_LAB") != "1" ||
                !string.Equals(Path.GetDirectoryName(profile),Path.GetTempPath().TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrEmpty(token) || File.ReadAllText(Path.Combine(profile, "spec-check.owner")) != token)
                throw new InvalidOperationException("A disposable SpecForge lab is required.");
            EditorSceneManager.OpenScene("Assets/Scenes/Notebook.unity");
            if (!Application.isBatchMode)
            {
                var game = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
                game.Focus();
                game.maximized = true;
            }
            SessionState.SetBool(SpecCheckFlag, true);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static async void CheckBookInPlayMode()
        {
            if (!SessionState.GetBool(SpecCheckFlag, false)) return;
            SessionState.EraseBool(SpecCheckFlag);
            try
            {
                Application.runInBackground = true;
                await ProbeUntil(() => current && current.phase == "born" && !current.IsBusy);
                await current.CheckBookControls();
                Debug.Log("SpecForge Play Mode checks passed.");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogError("SpecForge check failed at " + current?.hudStep + ": " + error);
                EditorApplication.Exit(1);
            }
        }

        private async Task CheckBookControls()
        {
            HudExpect(GameBridge.Laboratory && failure == null, "Lab load failed.");
            await PressHud("settings.open");
            await HudReady("settings.project");
            await PressHud("settings.project");
            await HudReady("settings.workspace");
            await HudReady("settings.specPath");
            await HudReady("settings.applyProject");
            var profile = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE");
            projectPath = Path.Combine(profile, "project");
            specPath = Path.Combine(profile, "specs");
            hudDirectory = Environment.GetEnvironmentVariable("NOTEBUDDY_SPEC_OUTPUT");
            await CaptureHud("project-settings");
            await PressHud("settings.applyProject");
            await ProbeUntil(() => !IsBusy);
            HudExpect(settings.workspacePath == projectPath && settings.specSavePath == specPath, "Project settings failed: " + projectNotice);
            await PressHud("settings.projectBack");
            await PressHud("settings.codex");
            await PressHud("settings.save");
            await ProbeUntil(() => !IsBusy && !settingsOpen);
            await PressHud("adventure.open");
            await ProbeUntil(() => adventurePanel == "growth" && !AdventureBusy);
            await PressHud("growth.work");
            await ProbeUntil(() => pendingWork == null && adventurePanel == "work");
            await PressHud("work.spec");
            await ProbeUntil(() => pendingWork == null);
            if (controls.ContainsKey("spec.new")) await PressHud("spec.new");
            await HudReady("spec.input");
            specInput = "Fix add in calc.py to return the sum of two integers. Edit only calc.py. Keep the tests unchanged.";
            await PressHud("spec.generate");
            await HudReady("spec.progress");
            double deadline = Time.realtimeSinceStartupAsDouble + 210;
            while (pendingWork != null && Time.realtimeSinceStartupAsDouble < deadline) await Task.Yield();
            HudExpect(projectSpec?.verifyPassed == true, "Verification failed: " + specNotice + " " +
                string.Join(", ", projectSpec?.verifyWarnings ?? Array.Empty<string>()));
            await HudReady("spec.save");
            await Task.Delay(480);
            await CaptureHud("spec-ready");
            await PressHud("spec.save");
            await HudReady("spec.folder");
            HudExpect(Path.GetDirectoryName(projectSpec.savedPath) == specPath &&
                File.ReadAllText(projectSpec.savedPath) == projectSpec.specMarkdown, "Saved file mismatch.");
            await PressHud("spec.close");
            HudExpect(!AdventureOpen, "Book did not close.");
        }
    }
}
#endif
