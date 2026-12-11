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

#if UNITY_STANDALONE_WIN
        private string hudPendingButton, hudPendingFocus, hudDirectory, hudStep;
        private bool hudMeasureCaptions;
        private string hudCaptionError;

        partial void FocusHudCheckField()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (hudMeasureCaptions)
            {
                hudCaptionError = null;
                CheckDockCaption("adventure.open", GameLanguage.Text("수첩", "Journal"));
                CheckDockCaption("desktop.open", GameLanguage.Text("바탕화면", "Desktop"));
                CheckDockCaption("door", world.Zone == "room" ? GameLanguage.Text("마당", "Yard") : GameLanguage.Text("실내", "Cabin"));
                hudMeasureCaptions = false;
            }
            if (hudPendingFocus == null) return;
            GUI.FocusControl(hudPendingFocus.Length == 0 ? null : hudPendingFocus);
            hudPendingFocus = null;
        }

        private void CheckDockCaption(string id, string caption)
        {
            // Measure the same font in the live IMGUI scale, against the space the
            // icon and the horizontal insets leave inside the registered button.
            Rect button = controls[id];
            float icon = Mathf.Min(23f, button.height / scale - 9f);
            int available = Mathf.FloorToInt(button.width - (8f + icon + 10f) * scale);
            var style = ink.Style(13, true, anchor:TextAnchor.MiddleCenter);
            int required = Mathf.CeilToInt(style.CalcSize(new GUIContent(caption)).x * scale);
            if (available < required)
                hudCaptionError = $"{id}: {caption} needs {required}px, only {available}px available.";
        }

        private async void StartHudChecks()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-notebuddy-hud-check") < 0) return;
            try
            {
                string source = Path.GetFullPath(Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE") ?? ".");
                string token = Environment.GetEnvironmentVariable("NOTEBUDDY_HUD_TOKEN");
                if (Array.IndexOf(args, "-notebuddy-lab") < 0 || string.IsNullOrEmpty(token) ||
                    !string.Equals(Path.GetDirectoryName(source), Path.GetTempPath().TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) ||
                    File.ReadAllText(Path.Combine(source, "hud-check.owner")) != token)
                    throw new InvalidOperationException("Run this check through Smoke-HudPhoto.py with a fresh temporary lab.");
                hudDirectory = Directory.CreateDirectory(Environment.GetEnvironmentVariable("NOTEBUDDY_HUD_OUTPUT")).FullName;
                GameLanguage.SetEnglish(Array.IndexOf(args, "-notebuddy-check-en") >= 0);
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 30;
                smokeLabels = new Dictionary<string, string>();
                hudStep = "load";
                await ProbeUntil(() => phase == "born" && !IsBusy && controls.ContainsKey("settings.open"));
                HudExpect(GameBridge.Laboratory && failure == null, "The isolated notebook failed to load.");
                string language = GameLanguage.Code, identity = record.draftId;
                string buddyName = GameLanguage.Text("새싹이", "Sprout");
                HudExpect(record.name == buddyName, "The localized lab seed used the wrong name.");
                await CheckHomeHud(language);
                await PressHud("settings.open");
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

        private async Task CheckHomeHud(string language)
        {
            foreach (string id in new[] { "adventure.open", "desktop.open", "door", "settings.open", "care.feed",
                "care.snack", "care.pet", "care.play", "care.sleep", "chat.send", "chat.history", "housing.open" })
            {
                await HudReady(id);
                HudLabel(id);
                HudExpect(controls[id].width > 0 && controls[id].height > 0, "Empty home button " + id);
            }
            await HudReady("chat.input");
            HudExpect(controls["chat.input"].width > 0 && controls["chat.input"].height > 0, "Empty chat field");
            foreach (string old in new[] { "reset.open", "language.toggle", "work.open" })
                HudExpect(!controls.ContainsKey(old), "Unexpected home button " + old);
            hudMeasureCaptions = true;
            await ProbeUntil(() => !hudMeasureCaptions);
            HudExpect(hudCaptionError == null, hudCaptionError);
            await CaptureHud("home-" + language);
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
            HudExpect(!bubble.Visible && Array.TrueForAll(canvases, c => !c.enabled), "A world overlay remained visible.");
            Vector3 point = camera.WorldToViewportPoint(world.PhotoFocusPoint);
            HudExpect(point.z > 0 && Mathf.Abs(point.x - .5f) < .01f && Mathf.Abs(point.y - .5f) < .01f,
                "The companion was outside the focal center.");
            var startRotation = camera.transform.rotation;
            float initialZoom = camera.orthographicSize;
            world.AdjustPhotoCamera(new Vector2(24f, 5f), .5f);
            await ProbeUntil(() => Quaternion.Angle(startRotation, camera.transform.rotation) > 1f);
            HudExpect(camera.orthographicSize < initialZoom, "Scroll did not zoom the photo camera.");
            string picture = Path.Combine(hudDirectory, "photo-" + language + ".png");
            world.StartCoroutine(world.SavePhotoFrame(picture));
            await ProbeUntil(() => File.Exists(picture));
            HudExpect(world.HandlePhotoKey(KeyCode.Escape) && !world.PhotoActive && world.CurrentPosition == at,
                "Esc failed to restore the world.");
            for (int i = 0; i < canvases.Length; i++) HudExpect(canvases[i].enabled == flags[i], "A canvas did not restore.");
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

        private static IEnumerator ReadHudFrame(string path, TaskCompletionSource<bool> done)
        {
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
                done.SetResult(true);
            }
            catch (Exception ex) { done.SetException(ex); }
            finally { RenderTexture.active = target; if (frame) Destroy(frame); }
        }
#endif
    }
}
