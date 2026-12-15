using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private bool HudProbePressed(string id, bool enabled)
        {
#if UNITY_STANDALONE_WIN
            if (enabled && hudPendingButton == id && Event.current.type == EventType.Repaint)
            {
                hudPendingButton = null;
                return true;
            }
#endif
            return false;
        }

        partial void FocusHudCheckField();
        partial void CheckDockCaption(string id, Rect button, Rect text, string caption, int size);

#if UNITY_STANDALONE_WIN
        private string hudPendingButton, hudPendingFocus, hudDirectory, hudStep;
        private bool hudMeasureCaptions;
        private int hudCaptionCount;
        private string hudCaptionError;

        partial void FocusHudCheckField()
        {
            if (Event.current.type != EventType.Repaint) return;
            hudMeasureCaptions = false;
            if (hudPendingFocus == null) return;
            GUI.FocusControl(hudPendingFocus.Length == 0 ? null : hudPendingFocus);
            hudPendingFocus = null;
        }

        // Inspect the actual rendered label and slot, including the icon spacing.
        partial void CheckDockCaption(string id, Rect button, Rect text, string caption, int size)
        {
            if (!hudMeasureCaptions) return;
            hudCaptionCount++;
            var style = ink.Style(size * 2, true, sansOnly:true);
            var required = style.CalcSize(buttonCaption) * .5f;
            if (text.xMin < button.xMin || text.xMax > button.xMax || required.x > text.width || required.y > text.height)
                hudCaptionError = $"{id}: {caption} needs {required} inside {text.size}.";
            if (world.Zone == "room" && id.StartsWith("care.", StringComparison.Ordinal))
            {
                if (caption != smokeLabels[id]) hudCaptionError = $"Incomplete workshop action: {caption}.";
                if (Screen.width >= 640 && Screen.height >= 400 && (size * scale < 9 || button.height * scale < 24))
                    hudCaptionError = $"{id}: {size * scale:F1}px type, {button.height * scale:F1}px target.";
                if (id == "care.pet")
                    Debug.Log($"Workshop HUD ({GameLanguage.Code}): {size * scale:F1}px type, {button.height * scale:F1}px target.");
            }
        }

        private async Task CheckHomeCaptions()
        {
            hudStep = "measure " + world.Zone + " HUD captions";
            hudCaptionCount = 0;
            hudCaptionError = null;
            hudMeasureCaptions = true;
            await ProbeUntil(() => !hudMeasureCaptions);
            HudExpect(hudCaptionError == null, hudCaptionError);
            HudExpect(hudCaptionCount == (narrow ? 7 : 10), "Missing home button captions.");
            Debug.Log($"HUD captions ({GameLanguage.Code}, {world.Zone}): {hudCaptionCount} fit at {Screen.width}x{Screen.height}.");
        }

        private async void StartHudChecks()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool offlineCheck = Array.IndexOf(args, "-notebuddy-offline-check") >= 0;
            if (!offlineCheck && Array.IndexOf(args, "-notebuddy-hud-check") < 0) return;
            try
            {
                string source = Path.GetFullPath(Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE") ?? ".");
                string token = Environment.GetEnvironmentVariable("NOTEBUDDY_HUD_TOKEN");
                if ((offlineCheck ? GameBridge.Laboratory : Array.IndexOf(args, "-notebuddy-lab") < 0) || string.IsNullOrEmpty(token) ||
                    !string.Equals(Path.GetDirectoryName(source), Path.GetTempPath().TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) ||
                    File.ReadAllText(Path.Combine(source, "hud-check.owner")) != token)
                    throw new InvalidOperationException("Run this check through Smoke-HudPhoto.py with a fresh temporary lab.");
                hudDirectory = Directory.CreateDirectory(Environment.GetEnvironmentVariable("NOTEBUDDY_HUD_OUTPUT")).FullName;
                GameLanguage.SetEnglish(Array.IndexOf(args, "-notebuddy-check-en") >= 0);
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 30;
                smokeLabels = new Dictionary<string, string>();
                if (offlineCheck)
                {
                    await CheckOfflineMode(source, args);
                    Debug.Log("Packaged basic mode passed.");
                    Application.Quit(0);
                    return;
                }
                if (Array.IndexOf(args, "-notebuddy-theme-invalid") >= 0)
                {
                    HudExpect(NotebookTheme.Current.Id == "night", "Unknown theme did not fall back to Quiet Night.");
                    Array.Find(NotebookTheme.All, t => t.Id == "dreamforest").Select();
                    Debug.Log("Unknown notebook theme fallback passed.");
                    Application.Quit(0);
                    return;
                }
                if (Array.IndexOf(args, "-notebuddy-theme-resume") >= 0)
                {
                    await ProbeUntil(() => !IsBusy && controls.ContainsKey("settings.open") && phase == "empty");
                    HudExpect(NotebookTheme.Current.Id == "dreamforest", "The saved theme was lost on restart.");
                    HudExpect(Mathf.Abs(AtelierAudio.Current.MusicVolume-.32f)<.002f &&
                        Mathf.Abs(AtelierAudio.Current.EffectsVolume-.64f)<.002f,"Volume settings were lost on restart.");
                    // Only this token-checked, disposable profile is deliberately
                    // given a missing catalog ID for the following launch.
                    PlayerPrefs.SetString("atelier.notebook-theme.v1."+Hash128.Compute(source),"absent-theme");
                    PlayerPrefs.Save();
                    Debug.Log("Notebook theme restart check passed.");
                    Application.Quit(0);
                    return;
                }
                hudStep = "load";
                await ProbeUntil(() => phase == "born" && !IsBusy && controls.ContainsKey("settings.open"));
                HudExpect(GameBridge.Laboratory && failure == null, "The isolated notebook failed to load.");
                string language = GameLanguage.Code, identity = record.draftId;
                string buddyName = GameLanguage.Text("새싹이", "Sprout");
                HudExpect(record.name == buddyName, "The localized lab seed used the wrong name.");
                if (Array.IndexOf(args, "-notebuddy-office-check") >= 0)
                {
                    await CheckOffice(source,language,Array.IndexOf(args,"-notebuddy-office-resume")>=0);
                    Debug.Log("Packaged office checks passed ("+language+").");
                    Application.Quit(0);
                    return;
                }
                if (Array.IndexOf(args, "-notebuddy-life-check") >= 0)
                {
                    await CheckDailyLife(args,language);
                    Debug.Log($"Packaged daily journal passed ({language}).");
                    Application.Quit(0);
                    return;
                }
                await CheckHomeHud(language);
                await PressHud("settings.open");
                await HudReady("settings.language");
                HudExpect(NotebookTheme.Current.Id == "night", "A fresh profile must open in Quiet Night.");
                await PressHud("settings.themes");
                await HudReady("settings.theme.notebook");
                await CaptureHud("themes-" + language);
                await CheckWorldThemes(language,identity);
                await PressHud("settings.theme.night");
                await PressHud("settings.themes.done");
                await HudReady("settings.language");
                HudLabel("settings.save");
                await CaptureHud("settings-" + language);
                await PressHud("settings.language");
                await ProbeUntil(() => !IsBusy && GameLanguage.Code != language);
                await HudReady("settings.save");
                HudLabel("settings.save");
                await PressHud("settings.language");
                await ProbeUntil(() => !IsBusy && GameLanguage.Code == language);
                HudExpect(record.draftId == identity && record.name == buddyName, "Switching languages replaced the companion.");
                await PressHud("settings.codex");
                HudExpect(settingsProvider == "codex", "The provider selection did not change.");
                await PressHud("settings.claude");
                await PressHud("settings.codex");
                settingsScroll.y = 570;
                await HudReady("settings.size.small");
                foreach (var size in new[] { "small", "large", "medium" })
                {
                    await PressHud("settings.size." + size);
                    int expected = size == "small" ? 0 : size == "large" ? 2 : 1;
                    HudExpect(DesktopAppearance.Size == expected, "Wrong desktop size after selecting " + size);
                    CheckDesktopPresentation(false);
                }
                await PressHud("settings.background.paper");
                HudExpect(DesktopAppearance.Paper, "Paper background was not selected.");
                CheckDesktopPresentation(true);
                await PressHud("settings.background.clear");
                HudExpect(!DesktopAppearance.Paper, "Clear background was not selected.");
                CheckDesktopPresentation(false);
                await HudReady("settings.music");
                await HudReady("settings.effects");
                AtelierAudio.Current.SetVolumes(.32f,.64f);
                await CaptureHud("settings-lower-" + language);
                await CheckPhotoHud(language);
                await PressHud("settings.save");
                await ProbeUntil(() => !settingsOpen && !IsBusy && settings.active == "codex");
                await PressHud("care.pet");
                await ProbeUntil(() => InteractionFree && !world.InteractionBusy);
                HudExpect(string.IsNullOrEmpty(interactionError) && !string.IsNullOrEmpty(lastLine),
                    "Pet did not complete its care transaction: " + interactionError);
                await PressHud("chat.history");
                await ProbeUntil(() => adventurePanel == "memories" && !memoryLoading);
                HudExpect(memoryPage == 3 && memoryRecent && memoryBook != null, "Chat history did not open the saved lines.");
                await PressHud("memories.home");
                await PressHud("housing.open");
                await ProbeUntil(() => world.HousingEditing && !housingBusy);
                await PressHud("housing.close");
                HudExpect(!world.HousingEditing, "The furniture editor did not return to home.");
                await HudReady("adventure.open");
                await PressHud("adventure.open");
                await ProbeUntil(() => adventurePanel == "growth" && !AdventureBusy);
                HudExpect(!world.HandlePhotoKey(KeyCode.H), "Journal accepted the photo shortcut.");
                await HudReady("growth.work");
                if (GameLanguage.English)
                {
                    await CaptureHud("journal-en");
                    await PressHud("growth.album");
                    await HudReady("album.back");
                    await CaptureHud("album-en");
                    await PressHud("album.back");
                }
                await PressHud("growth.work");
                await ProbeUntil(() => adventurePanel == "work" && pendingWork == null);
                await PressHud("work.close");
                if (AdventureOpen) await PressHud("adventure.home");
                await HudReady("settings.open");
                hudPendingFocus = "chat.input";
                await ProbeUntil(() => textFocused);
                HudExpect(!world.HandlePhotoKey(KeyCode.H), "H interrupted typing in the chat field.");
                hudPendingFocus = "";
                await ProbeUntil(() => !textFocused);
                hudStep = "H from home";
                HudExpect(world.HandlePhotoKey(KeyCode.H) && world.PhotoActive, "H did not enter photo mode.");
                HudExpect(world.HandlePhotoKey(KeyCode.H) && !world.PhotoActive, "H did not return to the HUD.");
                await CheckWorkshopHud(language);
                await PressHud("settings.open");
                settingsScroll.y = 570;
                await PressHud("settings.reset");
                await HudReady("reset.cancel");
                HudExpect(resetOpen && !world.HandlePhotoKey(KeyCode.H), "Reset confirmation did not own input.");
                await PressHud("reset.cancel");
                HudExpect(!resetOpen && phase == "born" && record.draftId == identity, "Cancel changed the notebook.");
                if (!settingsOpen) await PressHud("settings.open");
                settingsScroll.y = 570;
                await PressHud("settings.reset");
                await PressHud("reset.confirm");
                await ProbeUntil(() => !IsBusy && phase == "empty");
                HudExpect(!string.IsNullOrEmpty(backupName) &&
                    File.Exists(Path.Combine(GameBridge.ProfileDirectory, "backups", backupName)), "Reset backup was not created.");
                await HudReady("mode.draw");
                await CaptureHud("birth-" + language);
                await PressHud("settings.open");
                await PressHud("settings.themes");
                await PressHud("settings.theme.dreamforest");
                await PressHud("settings.themes.done");
                Debug.Log("Packaged HUD and photo checks passed (" + language + ").");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("HUD player check failed at " + hudStep + ". " + failure);
                Debug.LogException(ex);
                Application.Quit(1);
            }
        }

        private async Task CheckOfflineMode(string source, string[] args)
        {
            if (Array.IndexOf(args, "-notebuddy-quit-during-probe") >= 0)
            {
                await HudReady("settings.open");
                OpenSettings();
                HudExpect(settings.claude.connectionStatus == null && settings.codex.connectionStatus == null,
                    "Expected two connection checks in flight at shutdown.");
                return;
            }
            if (Array.IndexOf(args, "-notebuddy-resume") >= 0)
            {
                await HudReady("care.feed");
                HudExpect(phase == "born" && BasicMode && record.mapperVersion == 2 && record.care.history.Length == 1,
                    "Basic buddy or conversation was lost on restart.");
                return;
            }
            if (Array.IndexOf(args, "-notebuddy-continue-draft") >= 0)
            {
                await CheckRestoredDraft();
                await ConfirmOfflineBuddy();
                return;
            }
            await HudReady("tutorial.next");
            await PressHud("tutorial.next");
            await PressHud("tutorial.skip"); // Step two offers Basic Mode directly.
            await ProbeUntil(() => !IsBusy && tutorialStep == 3);
            await PressHud("settings.open");
            await ProbeUntil(() => settings.claude.connectionStatus == "missing" && settings.codex.connectionStatus == "missing");
            HudLabel("settings.basic");
            HudLabel("settings.basic.help");
            HudExpect(!controls["settings.basic.help"].Overlaps(controls["settings.basic"]) &&
                controls["settings.basic.help"].yMax < Screen.height, "Basic Mode guide is hidden");
            foreach (string state in new[] { "ready", "missing", "signed-out", "error", "edited" })
                HudExpect(ConnectionStatusText(state) != ConnectionStatusText(null), "Unknown connection label for " + state);
            HudLabel("settings.claude");
            HudLabel("settings.codex");
            HudExpect(ProfileStatus("claude") == "missing" && ProfileStatus("codex") == "missing" &&
                controls["settings.basic"].yMax < Screen.height, "Missing CLI badges or offscreen Basic Mode action");
            await CaptureHud("settings");
            await PressHud("settings.basic.help");
            HudExpect(basicGuideOpen, "The Basic Mode guide did not open");
            await CaptureHud("settings-guide");
            await PressHud("settings.basic");
            await ProbeUntil(() => !settingsOpen && !IsBusy && BasicMode);
            if (Array.IndexOf(args, "-notebuddy-photo-input") >= 0)
            {
                await PressHud("mode.upload");
                await PickImage(Path.Combine(source, "reference.jpg"));
                HudExpect(uploaded && uploadPng != null, "Photograph import failed.");
            }
            else
            {
                page.Begin(new Vector2(104,220), new Color32(73,133,113,255), 32, false);
                page.Continue(new Vector2(200,332));
                page.Continue(new Vector2(260,214));
                page.Continue(new Vector2(385,220));
                page.Continue(new Vector2(104,220));
                page.End();
            }
            await CaptureHud("original");
            await PressHud("analyze");
            await HudReady("confirm");
            HudExpect(record.mapperVersion == 2 && record.image.Length > 0 && model && string.IsNullOrEmpty(previewError),
                "Expected a rendered basic figurine.");
            var initial = record;
            var initialPage = page;
            bool fromFile = uploadMode;
            string initialName = chosenName;
            chosenName = "Momo";
            int species = speciesIndex = (speciesIndex + 1) % Species.Length;
            int element = elementIndex = (elementIndex + 1) % Elements.Length;
            await PressHud("birth.back");
            await HudReady("birth.resume");
            HudLabel("birth.resume");
            HudExpect(uploadMode == fromFile && (fromFile ? uploadPng == initial.image : page == initialPage && page.CanUndo),
                "Back lost the original input or its undo history.");
            await PressHud("analyze");
            await HudReady("birth.back");
            HudLabel("birth.back");
            HudExpect(record == initial && chosenName == "Momo" && speciesIndex == species && elementIndex == element,
                "Unchanged art was reanalyzed or the birth selections were lost.");
            chosenName = initialName;
            speciesIndex = Array.IndexOf(Species, record.species);
            elementIndex = Array.IndexOf(Elements, record.element);
            foreach (int angle in new[] { 0, 90, 180 })
            {
                previewYaw = angle;
                RefreshPreview();
                await CaptureHud("draft-" + angle);
            }
            previewYaw=0;
            await PressHud("preview.compare");
            await PressHud("fit.open");
            await PressHud("fit.style.next");
            await PressHud("fit.eyes.next");
            HudExpect(compareSource && fittingOpen && fitPreview!=null && fitPreview!=record.recipeJson,
                "Adjustments did not update the comparison.");
            await CaptureHud("fit-compare");
            await PressHud("fit.reset");
            HudExpect(fitPreview==null && appearanceTuning==null, "Reset lost the original.");
            await PressHud("fit.done");
            if (Array.IndexOf(args, "-notebuddy-save-draft") < 0) await ConfirmOfflineBuddy();
        }

        private async Task CheckRestoredDraft()
        {
            await HudReady("birth.back");
            var saved = record;
            await PressHud("birth.back");
            await HudReady("upload.edit");
            HudExpect(uploadMode && uploaded && uploadPng == saved.image, "Reopened draft lost its source image.");
            await CaptureHud("back-to-drawing");
            await PressHud("upload.edit");
            page.Begin(new Vector2(55, 80), new Color32(230, 90, 30, 255), 24, false);
            page.End();
            await PressHud("birth.resume");
            await HudReady("confirm");
            HudExpect(record == saved && !editingDraft, "Opening the saved preview applied unfinished edits.");
            await PressHud("birth.back");
            await PressHud("analyze");
            await HudReady("confirm");
            HudExpect(record.draftId != saved.draftId && record.image != saved.image, "Edited drawing did not get a new preview.");
            await PressHud("birth.back");
            await PressHud("mode.upload");
            await PressHud("analyze");
            await HudReady("confirm");
            HudExpect(record.draftId == saved.draftId && record.image == saved.image, "Original preview could not be recovered.");
        }

        private async Task ConfirmOfflineBuddy()
        {
            await PressHud("fit.open");
            await PressHud("fit.style.next");
            await PressHud("fit.done");
            await PressHud("confirm");
            await HudReady("care.pet");
            HudExpect((int)Newtonsoft.Json.Linq.JObject.Parse(record.recipeJson)["modular"]["tuning"]["style"] == 1,
                "Lost confirmed appearance.");
            if (TutorialVisible) await PressHud("tutorial.next");
            await PressHud("care.pet");
            await ProbeUntil(() => InteractionFree && !world.InteractionBusy);
            chatInput = GameLanguage.Text("산책 갈까?", "Shall we take a walk?");
            await PressHud("chat.send");
            await ProbeUntil(() => InteractionFree && record.care.history.Length == 1);
            HudExpect(record.care.history[0].reply == lastLine && !string.IsNullOrEmpty(lastLine), "Chat was not saved.");
            await CaptureHud("home");
        }

        private async Task CheckWorldThemes(string language,string identity)
        {
            var hour=world.LightingHour;
            var wander=world.CanWander;
            var start=world.CurrentPosition;
            var anchor=world.BuddyAnchor;
            try
            {
                world.LightingHour = () => 12f;
                world.CanWander = () => false;
                foreach (var palette in NotebookTheme.All)
                {
                    string id="settings.theme."+palette.Id;
                    await HudReady(id);
                    HudLabel(id);
                    await PressHud(id);
                    HudExpect(NotebookTheme.Current==palette && record.draftId==identity &&
                        world.ViewCamera.backgroundColor==palette.Page,"Failed to apply "+palette.Id);
                    await PressHud("settings.themes.done");
                    await PressHud("settings.close");
                    await ProbeUntil(() => !settingsOpen && !world.ChangingLight);
                    await HudReady("care.pet");
                    var sky=world.GetComponentInChildren<DioramaSky>();
                    var garden=world.GetComponentInChildren<AtelierThemeScenery>();
                    HudExpect(sky && sky.SceneId==palette.Id && sky.HasCrescent==(palette.Id=="night") &&
                        garden && garden.ActiveId==palette.Id && garden.Dressed &&
                        world.EnvironmentSample.Id==palette.Id && world.CurrentPosition==start && world.BuddyAnchor==anchor,
                        "Theme changed the buddy or failed to reach the yard: "+palette.Id);
                    if (palette.Id=="icekingdom")
                        await ProbeUntil(() => garden.WeatherCount>30);
                    await CaptureHud(palette.Id+"-"+language);
                    await PressHud("settings.open");
                    await PressHud("settings.themes");
                }
                Debug.Log($"World theme checks passed ({language}, noon, {NotebookTheme.All.Length} themes).");
            }
            finally
            {
                world.LightingHour=hour;
                world.CanWander=wander;
            }
        }

        private async Task CheckHomeHud(string language)
        {
            foreach (string id in new[] { "adventure.open", "desktop.open", "door", "settings.open", "care.feed",
                "care.snack", "care.pet", "care.play", "care.sleep", "chat.send", "chat.history", "housing.open", "life.open" })
            {
                await HudReady(id);
                HudLabel(id);
                HudExpect(controls[id].width > 0 && controls[id].height > 0, "Empty home button " + id);
            }
            await HudReady("chat.input");
            HudExpect(controls["chat.input"].width > 0 && controls["chat.input"].height > 0, "Empty chat field");
            foreach (string old in new[] { "reset.open", "language.toggle", "work.open" })
                HudExpect(!controls.ContainsKey(old), "Unexpected home button " + old);
            await CheckHomeCaptions();
            await CaptureHud("home-" + language);
        }

        private async Task CheckWorkshopHud(string language)
        {
            bool reel = Array.IndexOf(Environment.GetCommandLineArgs(), "-notebuddy-work-reel") >= 0;
            if (world.Zone == "yard") await PressHud("door");
            await ProbeUntil(() => world.Zone == "room" && InteractionFree && !IsBusy && !world.InteractionBusy);
            await CheckHomeCaptions();
            hudStep = "pick the workshop drawing";
            HudExpect(world.TryMemoryScreenPoint(out var pixel), "The first drawing is outside the workshop view.");
            world.Pick(pixel);
            await ProbeUntil(() => adventurePanel == "memories" && !memoryLoading);
            HudExpect(memoryBook != null && memoryPage == 0 && !memoryRecent && string.IsNullOrEmpty(memoryError),
                "The wall frame did not open the first drawing.");
            await PressHud("memories.home");
            await ProbeUntil(() => !AdventureOpen && !IsBusy);

            // Exercise the real animation and camera in the isolated player. This
            // probe never submits a project, runs a CLI or grants work rewards.
            var hour = world.LightingHour;
            // The original writing-desk comparison injects noon and 23:00.
            var palette = NotebookTheme.Current;
            Array.Find(NotebookTheme.All,t => t.Id=="notebook").Select();
            world.RefreshNotebookBackdrop();
            await ProbeUntil(() => !world.ChangingLight);
            world.SetActivityPaused(true);
            var origin = world.CurrentPosition;
            try
            {
                hudStep = "walk to the desk";
                world.LightingHour = () => 12f;
                world.BeginSpecWork("generating_spec");
                var writing = reel ? RecordWork("desk-" + language) : Task.CompletedTask;
                await ProbeUntil(() => world.WorkArrived && world.WorkSeconds > (reel ? 3.65f : 1.25f));
                var desk = world.CurrentPosition;
                HudExpect(world.WorkWalkable && desk.y < -1.7f, "Could not reach the writing desk.");
                await CaptureHud("desk-" + language);
                world.PresentSpecWhenReady("spec_ready", false);
                await ProbeUntil(() => world.SpecPresented);
                await writing;
                HudExpect(world.WorkWalkable && world.WorkPose == "spec_ready", "Book presentation failed.");
                await CaptureHud("present-" + language);

                hudStep = "walk to the workbench";
                world.LightingHour = () => 23f;
                world.BeginSpecWork("executing_spec");
                var building = reel ? RecordWork("bench-" + language) : Task.CompletedTask;
                await ProbeUntil(() => world.WorkArrived && world.WorkSeconds > (reel ? 3.65f : 1.25f));
                var bench = world.CurrentPosition;
                HudExpect(world.WorkWalkable && bench.x > 2.2f && bench.y > .85f, "Could not reach the workbench.");
                await CaptureHud("bench-" + language);
                world.PresentSpecWhenReady("execution_done", false);
                await ProbeUntil(() => world.SpecPresented);
                await building;
                HudExpect(world.WorkWalkable && world.WorkPose == "execution_done", "Result presentation failed.");
                Debug.Log($"Workshop route ({language}) from {origin} via desk {desk}, bench {bench} to {world.CurrentPosition}.");
            }
            finally
            {
                world.LightingHour = hour;
                world.SetActivityPaused(false);
            }
            HudExpect(world.WorkPose.Length == 0 && world.CurrentPosition == origin, "Work changed the home position.");
            // Simulate losing the pending request at the desk and mid-press.
            // The first tap after each interruption must work without waiting for a flourish.
            foreach (string phase in new[] { "generating_spec", "executing_spec" })
            {
                hudStep = "interrupt " + phase;
                bool desk = phase == "generating_spec";
                world.SetActivityPaused(true);
                try
                {
                    world.LightingHour = () => desk ? 12f : 23f;
                    if (reel) world.SetEquipment(new[] { "traveler-hat" });
                    world.BeginSpecWork(phase);
                    await ProbeUntil(() => world.WorkArrived && world.WorkSeconds > (desk ? .69f : .94f));
                    if (reel) await CaptureHud((desk ? "hat-desk-" : "hat-bench-") + language);
                }
                finally
                {
                    world.LightingHour = hour;
                    world.SetActivityPaused(false);
                    if (reel) world.SetEquipment(null);
                }
                HudExpect(!world.InteractionBusy && world.WorkPose.Length == 0 && world.CurrentPosition == origin,
                    "Work still owns the controls after an interruption.");
                if (desk)
                {
                    HudExpect(world.TryMemoryScreenPoint(out pixel), "The camera did not return to the drawing.");
                    world.Pick(pixel);
                    await ProbeUntil(() => adventurePanel == "memories" && !memoryLoading);
                    await PressHud("memories.home");
                    await ProbeUntil(() => !AdventureOpen && !IsBusy);
                }
            }
            await PressHud("door");
            await ProbeUntil(() => world.Zone == "yard" && !world.InteractionBusy && !IsBusy);
            palette.Select();
            world.RefreshNotebookBackdrop();
            await ProbeUntil(() => !world.ChangingLight);
            Debug.Log($"Workshop interruptions released the drawing and door ({language}).");
        }

        // Optional footage for the temporary, token-checked HUD lab. Use the live
        // backbuffer and its clock, including the walk in and the hand-off.
        private Task RecordWork(string name)
        {
            var done = new TaskCompletionSource<bool>();
            StartCoroutine(RecordWorkFrames(Directory.CreateDirectory(Path.Combine(hudDirectory, name)).FullName, done));
            return done.Task;
        }

        private IEnumerator RecordWorkFrames(string path, TaskCompletionSource<bool> done)
        {
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var end = new WaitForEndOfFrame();
            var start = Time.unscaledTimeAsDouble;
            var times = new List<string>();
            try
            {
                while (!world.SpecPresented && Time.unscaledTimeAsDouble - start < 18)
                {
                    yield return end;
                    var target = RenderTexture.active;
                    try
                    {
                        RenderTexture.active = null;
                        frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                        File.WriteAllBytes(Path.Combine(path, $"{times.Count:D4}.jpg"), frame.EncodeToJPG(94));
                        long ms = (long)Math.Round(1000 * (Time.unscaledTimeAsDouble - start));
                        times.Add($"{ms},{world.WorkPose},{Mathf.RoundToInt(world.WorkSeconds * 1000)}");
                    }
                    catch (Exception ex) { done.TrySetException(ex); yield break; }
                    finally { RenderTexture.active = target; }
                }
                try
                {
                    HudExpect(world.SpecPresented, "Workshop recording timed out.");
                    File.WriteAllLines(Path.Combine(path, "times.csv"), times);
                    done.TrySetResult(true);
                }
                catch (Exception ex) { done.TrySetException(ex); }
            }
            finally { Destroy(frame); }
        }

        private void CheckDesktopPresentation(bool paper)
        {
            var camera = world.ViewCamera;
            var data = camera.GetUniversalAdditionalCameraData();
            Vector2 home = world.CurrentPosition;
            Color previousColor = camera.backgroundColor;
            bool previousPost = data.renderPostProcessing;
            HudExpect(previousPost, "Post processing was already disabled in the hideout.");
            try
            {
                // Run the real world presentation adapter; the native window remains on the test desktop.
                world.EnterDesktop(camera.pixelRect.center);
                var oval = world.transform.Find("Desktop paper");
                bool showPaper = oval && oval.gameObject.activeInHierarchy && oval.GetComponent<MeshRenderer>().enabled;
                HudExpect(!world.GetComponentInChildren<AtelierThemeScenery>() && !world.GetComponentInChildren<DioramaSky>(),
                    "Outdoor weather reached the transparent desktop.");
                HudExpect(showPaper == paper && camera.backgroundColor.a == 0f && !data.renderPostProcessing,
                    "The desktop backdrop, alpha or post-processing state is incorrect.");
                float expected = camera.pixelHeight / (2f * 96f * DesktopAppearance.Scale);
                HudExpect(Mathf.Approximately(world.DesktopScale, DesktopAppearance.Scale) &&
                    Mathf.Approximately(camera.orthographicSize, expected), "The desktop pet scale was not applied.");
                HudExpect(!world.TryEnterPhotoModeFromSettings(), "The desktop accepted the hideout camera.");
            }
            finally { world.ExitDesktop(); }
            HudExpect(camera.backgroundColor == previousColor && data.renderPostProcessing == previousPost &&
                world.CurrentPosition == home, "Returning from the desktop did not restore the home camera and position.");
        }

        private async Task CheckPhotoHud(string language)
        {
            var camera = world.ViewCamera;
            bubble.Say(GameLanguage.Text("좋은 날이야!", "What a lovely day!"));
            var canvases = world.GetComponentsInChildren<Canvas>(true);
            var flags = Array.ConvertAll(canvases, c => c.enabled);
            Vector2 at = world.CurrentPosition;
            await PressHud("settings.photo");
            await ProbeUntil(() => world.PhotoActive && controls.Count == 0);
            await ProbeUntil(()=>AtelierAudio.Current.CurrentPlace == AtelierAudio.Place.Photo);
            HudExpect(!bubble.Visible && Array.TrueForAll(canvases, c => !c.enabled), "A world overlay remained visible.");
            Vector3 point = camera.WorldToViewportPoint(world.PhotoFocusPoint);
            HudExpect(point.z > 0 && Mathf.Abs(point.x - .5f) < .01f && Mathf.Abs(point.y - .5f) < .01f,
                "The companion was outside the focal center.");
            var startRotation = camera.transform.rotation;
            float initialZoom = camera.orthographicSize;
            world.AdjustPhotoCamera(new Vector2(24f, 5f), .5f, 7f);
            HudExpect(world.PhotoRoll == 0 && camera.orthographicSize == initialZoom, "Camera input skipped damping.");
            await ProbeUntil(() => world.PhotoRoll > 6.9f);
            await ProbeUntil(() => Quaternion.Angle(startRotation, camera.transform.rotation) > 1f);
            HudExpect(camera.orthographicSize < initialZoom, "Scroll did not zoom the photo camera.");
            string picture = Path.Combine(hudDirectory, "photo-" + language + ".png");
            world.StartCoroutine(world.SavePhotoFrame(picture));
            await ProbeUntil(() => File.Exists(picture));
            HudExpect(world.ShutterFlash > 0, "A saved photo should trigger the shutter feedback.");
            await ProbeUntil(() => world.ShutterFlash <= 0);
            HudExpect(world.PhotoActive, "The shutter flash should fade while photo mode stays open.");
            HudExpect(world.HandlePhotoKey(KeyCode.Escape) && !world.PhotoActive && world.CurrentPosition == at,
                "Esc failed to restore the world.");
            for (int i = 0; i < canvases.Length; i++) HudExpect(canvases[i].enabled == flags[i], "A canvas did not restore.");
            await ProbeUntil(()=>AtelierAudio.Current.CurrentPlace == (world.InVillage ? AtelierAudio.Place.Village :
                world.Zone=="room" ? AtelierAudio.Place.Room : AtelierAudio.Place.Yard));
            HudExpect(settingsOpen && bubble.Visible, "Settings or speech page was lost after photo mode.");
            bubble.Dismiss();
            await HudReady("settings.save");
        }

        private async Task HudReady(string id)
        {
            hudStep = "show " + id;
            await Task.Yield();
            await ProbeUntil(() => controls.ContainsKey(id));
        }

        private async Task PressHud(string id)
        {
            await HudReady(id);
            hudStep = "press " + id;
            hudPendingButton = id;
            await ProbeUntil(() => hudPendingButton == null);
            await Task.Yield();
        }

        private void HudLabel(string id)
        {
            if (!smokeLabels.TryGetValue(id, out string label)) throw new InvalidOperationException("Missing label for " + id);
            bool korean = false, english = false;
            foreach (char c in label)
            {
                korean |= c >= '가' && c <= '힣';
                english |= c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z';
            }
            HudExpect(GameLanguage.English ? english && !korean : korean, "Wrong localized label for " + id + ": " + label);
        }

        private static void HudExpect(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }

        private Task CaptureHud(string name)
        {
            hudStep = "capture " + name;
            var done = new TaskCompletionSource<bool>();
            StartCoroutine(ReadHudFrame(Path.Combine(hudDirectory, name + ".png"), done));
            return done.Task;
        }

        // Successful button registration alone cannot catch a clipped text transform.
        // Sample the interior of each label, excluding outlines and status dots.
        private void CheckConnectionInk(Texture2D frame, bool expanded)
        {
            void Check(Rect area, string label)
            {
                int x = Mathf.RoundToInt(area.x), y = frame.height - Mathf.RoundToInt(area.yMax);
                int w = Mathf.RoundToInt(area.width), h = Mathf.RoundToInt(area.height);
                HudExpect(x >= 0 && y >= 0 && x+w <= frame.width && y+h <= frame.height,
                    "Offscreen AI setting: " + label);
                var samples = frame.GetPixels(x, y, w, h);
                float background = samples[0].grayscale;
                int contrast = 0;
                foreach (var sample in samples)
                    if (Mathf.Abs(sample.grayscale - background) > .2f) contrast++;
                HudExpect(contrast > samples.Length * .012f, "Missing visible text: " + label);
            }

            foreach (string id in new[] { "settings.claude", "settings.codex" })
            {
                var card = controls[id];
                bool compact = card.width < 211 * scale;
                Check(new Rect(card.x+10*scale, card.y+(compact ? 4 : 12)*scale,
                    card.width*.40f, 13*scale), id);
                Check(new Rect(card.xMax-card.width*.40f, card.y+(compact ? 21 : 12)*scale,
                    card.width*.33f, 13*scale), id + " status");
            }
            var right = controls["settings.codex"];
            Check(new Rect(right.xMax-147*scale, right.y-22*scale, 129*scale, 13*scale), "mode");
            var action = controls["settings.basic"];
            var message = new Rect(action.x+12*scale, action.yMax+4*scale, action.width*.75f, (expanded ? 13 : 28)*scale);
            Check(message, "Basic Mode explanation");
            if (expanded)
            {
                message.y += 16*scale;
                Check(message, "Basic Mode data retention");
            }
        }

        private IEnumerator ReadHudFrame(string path, TaskCompletionSource<bool> done)
        {
            string view = Path.GetFileNameWithoutExtension(path);
            bool checkInk = view == "settings" || view == "settings-guide" || view == "settings-ko" || view == "settings-en";
            // Registered click boxes stay fixed while panels spring into view.
            if (checkInk) yield return new WaitForSecondsRealtime(.42f);
            yield return null;
            yield return new WaitForEndOfFrame();
            var target = RenderTexture.active;
            Texture2D frame = null;
            try
            {
                RenderTexture.active = null;
                frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                frame.Apply(false, false);
                File.WriteAllBytes(path, frame.EncodeToPNG());
                if (checkInk) CheckConnectionInk(frame, view == "settings-guide");
                done.SetResult(true);
            }
            catch (Exception ex) { done.SetException(ex); }
            finally { RenderTexture.active = target; if (frame) Destroy(frame); }
        }
#endif
    }
}
