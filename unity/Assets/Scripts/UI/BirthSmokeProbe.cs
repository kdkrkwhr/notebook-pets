#if UNITY_STANDALONE_WIN
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Read-only instrumentation for the isolated Windows player smoke test.
    public sealed partial class BirthScreen
    {
        private Dictionary<string, string> smokeLabels;

        partial void ObserveButtonLabel(string id, string label)
        {
            if (smokeLabels != null) smokeLabels[id] = label;
        }

        [Serializable] private sealed class HitArea
        {
            public string id, label;
            public float x, y, w, h;
        }

        [Serializable] private sealed class StudioState
        {
            public string language, phase, working, error, provider, name, species, element, draftId, zone;
            public bool hasInk, canUndo, erasing, preview, walkTarget, settingsOpen, uploadReady, uploadMode;
            public string settingsStatus, settingsProvider, settingsPath, settingsModel;
            public int projectLength, savePathLength, specInputLength;
            public string specState, specNotice;
            public string workPose;
            public bool workArrived, workWalkable;
            public float workSeconds;
            public bool projectConfigured, specVerified;
            public float specScroll;
            public string interaction, interactionError, line, input;
            public bool speech, overlay, quickMenu, desktopChat;
            public int fullness, bond, turns;
            public string adventurePage, adventureMessage, dungeonPhase, dungeonName, rewardItem;
            public int stage, room, rooms, coins, playbackSpeed;
            public float albumAngle, birthAngle;
            public string renderPipeline;
            public string albumError;
            public string catalogItem, catalogError, walkKind, walkToken, storyToken, dailyDate;
            public string[] equippedItems;
            public int catalogCount, energyCharges, storyChapter, storyXp;
            public bool attended, questReady, questClaimed;
            public bool albumShowsEgg;
            public bool laboratory, readyToEvolve, adventureBusy, paused, bossCleared;
            public bool directDungeon;
            public DungeonField field;
            public Vector3 fieldHero, fieldCamera;
            public int width, height, color, size;
            public float x, z, walkX, walkY, petX, petY, petHeight;
            public float manualSpeed;
            public bool textFocused;
            public string imeMode;
            public HitArea[] controls;
            public string music;
            public float audioPeak;
            public bool housingEditing, housingBusy, previewValid, memoryReady, nestVisible, frameVisible;
            public int housingRevision, housingCoins, memoryPage;
            public string memoryError, housingMessage;
            public HousingPlacement[] placements;
            public HousingPlacement housingPreview;
            public Vector2 homeGrid00, homeGrid10, homeGrid01, nestScreen, frameScreen;
        }

        private static void LogAudioClip(AudioClip clip) => Debug.Log("[Audio probe] " + clip.name);

        private void StartSmokeProbe()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-notebuddy-smoke") < 0) return;
            string dir = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_QA");
            string store = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE");
            if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(store)) return;
            try { StartCoroutine(Observe(Directory.CreateDirectory(Path.GetFullPath(dir)).FullName)); }
            catch (Exception ex) { Debug.LogWarning("플레이어 검증을 시작하지 못했습니다. " + ex.Message); }
        }

        // A paired request from Smoke-Polish samples only a disposable player.
        // Counting object types walks the loaded resources, so never do it per frame.
        private void SampleResources(string directory)
        {
            int Count<T>() where T : UnityEngine.Object => Resources.FindObjectsOfTypeAll<T>().Length;
            string path = Path.Combine(directory, "resources.csv");
            if (!File.Exists(path))
                File.WriteAllText(path, "frame,managed_bytes,game_objects,meshes,materials,textures,particle_systems,audio_sources,audio_clips,motions\n");
            var row = FormattableString.Invariant($"{Time.frameCount},{GC.GetTotalMemory(false)},{Count<GameObject>()},{Count<Mesh>()},{Count<Material>()},{Count<Texture>()},{Count<ParticleSystem>()},{Count<AudioSource>()},{Count<AudioClip>()},{motions.Count}");
            File.AppendAllText(path, row + "\n");
        }

        private IEnumerator Observe(string directory)
        {
            smokeLabels = new Dictionary<string, string>();
            string lastState = null, statePath = Path.Combine(directory, "ui.json");
            string captureRequest = Path.Combine(directory, "capture.request");
            string resourceRequest = Path.Combine(directory, "resources.request");
            var audio = AtelierAudio.Current;
            if (audio) audio.PlaybackStarted += LogAudioClip;
            var sources = GetComponents<AudioSource>();
            var samples = new float[256];
            float peak = 0f;
            var interval = new WaitForSecondsRealtime(0.15f);
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return interval;
                string capture = null;
                try
                {
                    var hits = new List<HitArea>(controls.Count);
                    foreach (var pair in controls)
                    {
                        Rect a = pair.Value;
                        smokeLabels.TryGetValue(pair.Key, out string label);
                        hits.Add(new HitArea { id = pair.Key, label = label, x = a.x, y = a.y, w = a.width, h = a.height });
                    }
                    var snapshot = new StudioState {
                        phase = phase, working = working ?? "", error = failure ?? "", provider = settings.active,
                        settingsOpen = settingsOpen, settingsStatus = settingsStatus ?? "", uploadReady = uploaded != null, uploadMode = uploadMode,
                        settingsProvider = settingsProvider, settingsPath = settingsPath, settingsModel = settingsModel,
                        projectLength = projectPath.Length, savePathLength = specPath.Length, specInputLength = specInput.Length,
                        projectConfigured = !string.IsNullOrEmpty(settings.workspacePath), specScroll = specRightScroll.y,
                        specState = pendingWork?.action ?? projectSpec?.state ?? "",
                        workPose = world ? world.WorkPose : "", workSeconds = world ? world.WorkSeconds : 0,
                        workArrived = world && world.WorkArrived, workWalkable = world && world.WorkWalkable,
                        specVerified = projectSpec?.verifyPassed == true,
                        specNotice = projectSettingsOpen && settingsOpen ? projectNotice : specNotice,
                        name = phase == "born" ? record.name : chosenName, species = phase == "born" ? record.species : Species[speciesIndex],
                        element = phase == "born" ? record.element : Elements[elementIndex], draftId = record?.draftId ?? "",
                        preview = model != null, hasInk = page.HasInk, canUndo = page.CanUndo,
                        color = pigment, size = brush, erasing = erasing, zone = world != null ? world.Zone : "",
                        width = Screen.width, height = Screen.height, controls = hits.ToArray()
                    };
                    if (phase == "born" && world != null)
                    {
                        Vector2 p = world.CurrentPosition;
                        snapshot.x = p.x;
                        snapshot.z = p.y;
                        snapshot.manualSpeed = world.ManualSpeed;
                        snapshot.textFocused = textFocused;
                        snapshot.imeMode = Input.imeCompositionMode.ToString();
                        var buddy = world.PetScreenPoint;
                        snapshot.petX = buddy.x;
                        snapshot.petY = Screen.height - buddy.y;
                        snapshot.petHeight = world.PetHeight;
                        snapshot.interaction = pendingInteraction?.action ?? pendingInteraction?.op ?? "";
                        snapshot.interactionError = interactionError;
                        snapshot.line = lastLine;
                        snapshot.input = chatInput;
                        snapshot.speech = bubble != null && bubble.Visible;
                        snapshot.overlay = desktop && desktop.Active;
                        snapshot.quickMenu = desktop && desktop.MenuOpen;
                        snapshot.desktopChat = desktop && desktop.ChatOpen;
                        snapshot.fullness = record.care?.fullness ?? -1;
                        snapshot.bond = record.care?.bond ?? -1;
                        snapshot.turns = record.care?.history?.Length ?? 0;
                        var progress = record.adventure;
                        snapshot.adventurePage = adventurePanel;
                        snapshot.adventureMessage = adventureNotice;
                        snapshot.adventureBusy = AdventureBusy;
                        snapshot.stage = progress?.stage ?? 1;
                        snapshot.readyToEvolve = progress?.ready ?? false;
                        snapshot.laboratory = GameBridge.Laboratory;
                        snapshot.albumAngle = albumYaw;
                        snapshot.albumError = albumPreviewError;
                        snapshot.catalogItem = catalogSelected;
                        snapshot.catalogError = catalogPreviewError;
                        snapshot.catalogCount = progress?.wardrobe?.items?.Length ?? 0;
                        snapshot.equippedItems = progress?.wardrobe?.equippedIds ?? Array.Empty<string>();
                        snapshot.walkKind = progress?.walk?.kind;
                        snapshot.walkToken = progress?.walk?.choiceId;
                        snapshot.storyToken = progress?.lastStory?.choiceId;
                        snapshot.storyXp = progress?.lastStory?.xp ?? 0;
                        snapshot.storyChapter = progress?.walk?.kind == "story" ? progress.walk.chapter : progress?.lastStory?.chapter ?? 0;
                        snapshot.energyCharges = progress?.energy?.charges ?? -1;
                        snapshot.dailyDate = progress?.daily?.date;
                        snapshot.attended = progress?.daily?.attended ?? false;
                        snapshot.questReady = progress?.daily?.ready ?? false;
                        snapshot.questClaimed = progress?.daily?.claimed ?? false;
                        snapshot.albumShowsEgg = albumEgg;
                        snapshot.dungeonPhase = dungeonView;
                        snapshot.directDungeon = explorer ? explorer.Direct : !autoDungeon;
                        if (explorer && explorer.Direct)
                        {
                            snapshot.field = explorer.Field;
                            snapshot.fieldHero = explorer.FieldPosition;
                            snapshot.fieldCamera = explorer.FieldCamera.transform.localPosition;
                        }
                        snapshot.dungeonName = presentedRun?.dungeonId ?? progress?.expedition?.dungeonId;
                        snapshot.room = presentedRun?.roomIndex ?? progress?.expedition?.roomIndex ?? 0;
                        snapshot.rooms = presentedRun?.roomCount ?? progress?.expedition?.roomCount ?? 0;
                        snapshot.coins = progress?.coins ?? 0;
                        snapshot.bossCleared = presentedRun?.complete ?? false;
                        snapshot.rewardItem = presentedRun?.itemName;
                        snapshot.paused = explorer && explorer.Paused;
                        snapshot.playbackSpeed = explorer ? explorer.PlaybackSpeed : 1;
                        snapshot.housingEditing = world.HousingEditing;
                        snapshot.housingBusy = housingBusy;
                        snapshot.housingMessage = housingMessage;
                        snapshot.housingRevision = record.housing?.revision ?? -1;
                        snapshot.housingCoins = record.housing?.coins ?? 0;
                        snapshot.placements = record.housing?.placements ?? Array.Empty<HousingPlacement>();
                        snapshot.housingPreview = world.PreviewHousingPlacement;
                        snapshot.previewValid = world.PreviewHousingValid;
                        Vector2 ClientPoint(Vector2 at) => new Vector2(at.x,Screen.height-at.y);
                        snapshot.homeGrid00 = ClientPoint(world.HousingCellScreenPoint(0,0));
                        snapshot.homeGrid10 = ClientPoint(world.HousingCellScreenPoint(1,0));
                        snapshot.homeGrid01 = ClientPoint(world.HousingCellScreenPoint(0,1));
                        snapshot.nestVisible = world.TryHousingItemScreenPoint("nest",out var nestPixel);
                        snapshot.nestScreen = ClientPoint(nestPixel);
                        snapshot.frameVisible = world.TryMemoryScreenPoint(out var framePixel);
                        snapshot.frameScreen = ClientPoint(framePixel);
                        snapshot.memoryReady = memoryBook != null && !memoryLoading;
                        snapshot.memoryPage = memoryPage;
                        snapshot.memoryError = memoryError;
                        if (world.TryGetWalkProbePoint(out Vector2 target))
                        {
                            snapshot.walkTarget = true;
                            snapshot.walkX = target.x;
                            snapshot.walkY = Screen.height - target.y;
                        }
                    }
                    snapshot.music = "";
                    foreach (var source in sources)
                        if (source.loop && source.isPlaying && source.volume > .01f)
                            snapshot.music += source.clip.name + " ";
                    AudioListener.GetOutputData(samples, 0);
                    foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                    snapshot.audioPeak = peak;
                    snapshot.birthAngle = previewYaw;
                    snapshot.renderPipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().Name ?? "BuiltIn";
                    snapshot.language = GameLanguage.Code;
                    string json = JsonUtility.ToJson(snapshot);
                    if (lastState != json)
                    {
                        string temp = statePath + ".tmp";
                        File.WriteAllText(temp, json, new UTF8Encoding(false));
                        if (File.Exists(statePath)) File.Replace(temp, statePath, null);
                        else File.Move(temp, statePath);
                        lastState = json;
                    }
                    if (File.Exists(resourceRequest))
                    {
                        SampleResources(directory);
                        File.Delete(resourceRequest);
                    }
                    if (File.Exists(captureRequest))
                    {
                        string label = File.ReadAllText(captureRequest).Trim();
                        if (label.Length > 0 && label.Length <= 48 &&
                            System.Text.RegularExpressions.Regex.IsMatch(label, "^[a-zA-Z0-9_-]+$"))
                            capture = Path.Combine(directory, label + ".png");
                        File.Delete(captureRequest);
                    }
                }
                catch (IOException) { /* The inspector may briefly be reading a replaced file. */ }
                if (capture == null) continue;
                yield return endOfFrame;
                Texture2D frame = null;
                try
                {
                    frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                    frame.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
                    frame.Apply(false, false);
                    File.WriteAllBytes(capture + ".tmp", ImageConversion.EncodeToPNG(frame));
                    File.Move(capture + ".tmp", capture);
                }
                catch (Exception ex) { Debug.LogWarning("플레이어 화면 캡처 실패: " + ex.Message); }
                finally { if (frame != null) Destroy(frame); }
            }
        }
    }
}
#endif
