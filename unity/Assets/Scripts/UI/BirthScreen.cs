using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen : MonoBehaviour
    {
        private static BirthScreen current;
        private readonly Dictionary<string, Rect> controls = new Dictionary<string, Rect>();
        private BookInk ink;
        private readonly GUIContent buttonCaption = new GUIContent();
        private SketchPage page;
        private GameReply record;
        private HideoutWorld world;
        private Texture2D original;
        private Texture model;
        private GrowthTurntable birthTurntable;
        private Texture2D studioPaper;
        private float previewYaw, previewPointerX;
        private int previewDrag;
        private string previewError, failure, lastOp, working, chosenName = "", phase = "loading";
        private int speciesIndex, elementIndex, pigment, brush = 1;
        private bool erasing;
        private AiSettings settings = new AiSettings();
        private bool settingsOpen, uploadMode, resetOpen;
        private bool editingDraft, hasDrawingSource;
        private bool ReviewingDraft => phase == "draft" && !editingDraft;
        private string notebookId, backupName;
        private string settingsProvider, settingsPath, settingsModel, settingsStatus, uploadName, uploadPng;
        private Texture2D uploaded;
        private Rect homeSettings;
        private float scale, vw, vh;
        private Vector2 registrationOffset, scroll, errorScroll;
        private Rect homeInfo, homeDoor, homeHint, homeSaveError;
        private bool narrow;
        private bool textFocused;
        private bool HomeKeysAvailable => phase == "born" && !textFocused && InteractionFree && !IsBusy &&
            !lifeBusy && !settingsOpen && !resetOpen && !AdventureOpen && !villageShop && recoveryNotice == null && failure == null;

        private bool PhotoControlsAvailable(bool fromSettings) =>
            phase == "born" && InteractionFree && !IsBusy && !resetOpen && !AdventureOpen && !villageShop &&
            !(desktop && desktop.Active) && recoveryNotice == null && failure == null &&
            (fromSettings ? settingsOpen : !settingsOpen && !textFocused) && string.IsNullOrEmpty(Input.compositionString);

        public string CurrentPhase => phase;
        public bool IsBusy => working != null;
        public bool TryGetControlRect(string id, out Rect screenRect) => controls.TryGetValue(id, out screenRect);

        // Rects and the automation API use client pixels with origin at top left.
        public static bool PointerOverUi
        {
            get {
                if (current == null) return false;
                if (current.phase != "born" || current.failure != null || current.settingsOpen || current.resetOpen ||
                    current.IsBusy || current.AdventureOpen || current.villageShop || current.recoveryNotice != null) return true;
                Vector3 mouse = Input.mousePosition;
                Vector2 p = new Vector2(mouse.x, Screen.height - mouse.y) / Mathf.Max(current.scale, 0.01f);
                return current.tutorialPanel.Contains(p) || current.housingButton.Contains(p) ||
                    current.homeInfo.Contains(p) || current.homeDoor.Contains(p) || current.homeHint.Contains(p) ||
                    current.homeSaveError.Contains(p) || current.homeSettings.Contains(p) ||
                    current.desktopButton.Contains(p) || current.adventureButton.Contains(p) ||
                       current.lifeButton.Contains(p) || current.lifeHint.Contains(p);
            }
        }

        private static readonly string[] Species = { "mammal", "bird", "reptile", "machine", "fairy", "monster", "dragon", "plant", "ghost" };
        private static readonly string[] SpeciesKo = { "포유류족", "조류족", "파충류족", "기계족", "요정족", "괴수족", "용족", "식물족", "유령족" };
        private static readonly string[] SpeciesEn = { "Mammal", "Bird", "Reptile", "Machine", "Fairy", "Monster", "Dragon", "Plant", "Ghost" };
        private static string[] SpeciesNames => GameLanguage.English ? SpeciesEn : SpeciesKo;
        private static readonly string[] Elements = { "fire", "water", "thunder", "nature", "wind", "earth", "light", "dark" };
        private static readonly string[] ElementsKo = { "불", "물", "번개", "자연", "바람", "땅", "빛", "어둠" };
        private static readonly string[] ElementsEn = { "Fire", "Water", "Thunder", "Nature", "Wind", "Earth", "Light", "Dark" };
        private static string[] ElementNames => GameLanguage.English ? ElementsEn : ElementsKo;
        private static readonly Color[] ElementColors = { Hex("D26E4D"), Hex("5784A6"), Hex("D9AE3B"), Hex("67935F"), Hex("79A59C"), Hex("94714F"), Hex("CFAB65"), Hex("786683") };
        private static readonly Color[] Pigments = {
            Hex("333B36"), Hex("8B6250"), Hex("CE6B58"), Hex("E49A50"), Hex("EFCA66"),
            Hex("729354"), Hex("64A39A"), Hex("648DB7"), Hex("9180B5"), Hex("D78DA3")
        };
        private static readonly int[] Diameters = { 5, 12, 25 };

        private void Start()
        {
            current = this;
            ink = new BookInk();
            page = new SketchPage();
            Input.imeCompositionMode = IMECompositionMode.Off;
#if UNITY_STANDALONE_WIN
            StartSmokeProbe();
            StartHudChecks();
            VerifyVillagePlayer();
#endif
            _ = Request(new GameRequest { op = "load" });
            ConfigureUpdates();
        }

        private void OnDestroy()
        {
            ReleaseDiary();
            foreach (var stamp in stampInk.Values) if (stamp) Destroy(stamp);
            stampInk.Clear();
            motions.Clear();
            if (current == this) current = null;
            CloseDungeonScene();
            CloseAlbumPreview();
            CloseCatalogPreview();
            ink?.Dispose();
            if (specPaperStock) Destroy(specPaperStock);
            page?.Dispose();
            CloseBirthPreview();
            if (original != null) Destroy(original);
            if (uploaded != null) Destroy(uploaded);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && page != null) page.End();
        }

        private async Task Request(GameRequest request)
        {
            if (IsBusy) return;
            working = lastOp = request.op;
            failure = null;
            request.notebookId = notebookId;
            // OnDisable queues the current position before the bridge waits for it.
            if (request.op == "reset" && world != null) world.enabled = false;
            try
            {
                // Keep Unity object creation and camera rendering out of an IMGUI event.
                await Task.Yield();
                if (this == null) return;
                GameReply reply = await GameBridge.CallAsync(request);
                if (this == null) return;
                if (reply == null || !reply.ok)
                    throw new InvalidOperationException(string.IsNullOrWhiteSpace(reply?.error) ? GameLanguage.Text("저장소에서 응답을 받지 못했어요.", "No response from notebook storage.") : reply.error);
                if (reply.settings != null) settings = reply.settings;
                bool changedNotebook = notebookId != reply.notebookId;
                notebookId = reply.notebookId;
                backupName = reply.backupName;
                ReadTutorial(reply, request.op);
                if (reply.phase == "empty")
                {
                    if (request.op != "load" && request.op != "lab-open" && request.op != "reset") throw new InvalidOperationException(GameLanguage.Text("저장된 탄생 기록을 확인할 수 없어요.", "Couldn't find the saved birth record."));
                    if (request.op == "reset" || record != null || (phase != "loading" && changedNotebook))
                        ClearNotebookView();
                    phase = "empty";
                    return;
                }
                if (reply.phase != "draft" && reply.phase != "born")
                    throw new InvalidOperationException(GameLanguage.Text("이 버전에서 읽을 수 없는 탄생 기록이에요.", "This version can't read that birth record."));
                if (changedNotebook && record != null) ClearNotebookView();
                bool sameDraft = record != null && record.draftId == reply.draftId;
                if (!sameDraft || original == null)
                {
                    Texture2D decoded = DecodeImage(reply.image);
                    if (original != null) Destroy(original);
                    original = decoded;
                    CloseBirthPreview();
                }
                bool newDesign = sameDraft && record.recipeJson != reply.recipeJson;
                if (newDesign)
                {
                    if (chosenName == record.name) chosenName = reply.name;
                    CloseBirthPreview();
                }
                if (!sameDraft || newDesign)
                {
                    fittingOpen = compareSource = false;
                    ResetFitting();
                    canFit = Newtonsoft.Json.Linq.JObject.Parse(reply.recipeJson)["modular"]?["fit"] != null;
                }
                record = reply;
                if (reply.phase == "born")
                {
                    CloseBirthPreview();
                    desk.SetAlarm(reply.officeAlarm);
                    lastOp = "load";
                    if (world == null)
                    {
                        var root = new GameObject("버디의 아지트");
                        root.transform.SetParent(transform, false);
                        world = root.AddComponent<HideoutWorld>();
                        bubble = root.AddComponent<PetSpeechBubbleUI>();
                        bubble.Spoke += world.Greet;
                        world.CareRequested += StartCare;
                        world.MemoryRequested += OpenMemoryNotebook;
                        BindHomeLife();
                        world.Condition = () => record?.care;
                        world.Thought += text => { if (HomeKeysAvailable && !bubble.Visible) bubble.Say(text); };
                        world.VillageRequested += OpenVillageService;
                        world.HousingPointerOverUI = HousingUiAt;
                        world.HousingHint += value => housingMessage = value;
                        world.CareCancelled += CancelPresentation;
                        world.CanUseMovementKeys = () => HomeKeysAvailable;
                        world.CanUsePhotoControls = PhotoControlsAvailable;
                        world.CanWander = () => HomeKeysAvailable && chatInput.Length == 0 && !bubble.Visible;
                    }
                    world.SetHousing(reply.housing);
                    world.Open(reply.recipeJson, original, reply.zone, reply.x, reply.z,
                        (zone, x, z) => GameBridge.QueuePosition(reply.draftId, zone, x, z), reply.species,
                        reply.adventure?.stage ?? 1, reply.element);
                    SyncAdventureView(reply.adventure);
                    bubble.Bind(world.ViewCamera, () => world.BubbleAnchorPosition,
                        () => desktop ? desktop.OfficeBounds : default);
                    if (request.op == "birth" && phase == "draft") AtelierAudio.Current?.Birth();
                    phase = "born";
                    InitializeLife(reply.life);
                }
                else
                {
                    if (!sameDraft || phase != "draft" || newDesign)
                    {
                        if (!newDesign) chosenName = reply.name ?? "";
                        speciesIndex = Mathf.Max(0, Array.IndexOf(Species, reply.species));
                        elementIndex = Mathf.Max(0, Array.IndexOf(Elements, reply.element));
                    }
                    if (!sameDraft || request.op == "analyze")
                    {
                        hasDrawingSource = request.op == "analyze";
                        editingDraft = false;
                    }
                    phase = "draft";
                    if (model == null) RefreshPreview();
                }
                scroll = Vector2.zero;
            }
            catch (Exception ex)
            {
                if (this != null) { failure = ex.Message; errorScroll = Vector2.zero; }
            }
            finally
            {
                if (request.op == "reset")
                {
                    if (failure == null) settingsOpen = false;
                    resetOpen = false;
                    if (world != null) world.enabled = true;
                }
                working = null;
            }
        }

        private void ClearNotebookView()
        {
            CloseAdventure();
            retryAdventure = null;
            ClearWorkView();
            desk = new OfficeSession();
            if (world != null)
            {
                world.gameObject.SetActive(false);
                Destroy(world.gameObject);
                world = null;
            }
            if (original != null) Destroy(original);
            CloseBirthPreview();
            if (uploaded != null) Destroy(uploaded);
            original = uploaded = null;
            page.Dispose();
            page = new SketchPage();
            record = null;
            pendingInteraction = retryInteraction = null;
            chatInput = interactionError = lastLine = "";
            bubble = null;
            uploadName = uploadPng = previewError = null;
            chosenName = "";
            speciesIndex = elementIndex = pigment = 0;
            brush = 1;
            erasing = uploadMode = false;
            editingDraft = hasDrawingSource = false;
            scroll = Vector2.zero;
        }

        private static Texture2D DecodeImage(string base64)
        {
            if (string.IsNullOrWhiteSpace(base64)) throw new FormatException(GameLanguage.Text("저장된 원본 그림을 불러올 수 없어요.", "Couldn't load the saved drawing."));
            if (base64.StartsWith("data:", StringComparison.Ordinal)) base64 = base64.Substring(base64.IndexOf(',') + 1);
            byte[] data = Convert.FromBase64String(base64);
            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            if (ImageConversion.LoadImage(decoded, data)) return decoded;
            Destroy(decoded);
            throw new FormatException(GameLanguage.Text("저장된 원본 그림의 형식을 읽을 수 없어요.", "Couldn't read the saved drawing format."));
        }

        private void RefreshPreview()
        {
            try
            {
                previewError = null;
                birthTurntable ??= new GrowthTurntable();
                model = birthTurntable.Render(fitPreview ?? record.recipeJson, Species[speciesIndex], 1, Elements[elementIndex], previewYaw);
                if (model == null) throw new InvalidOperationException(GameLanguage.Text("미리보기 이미지를 만들지 못했어요.", "Couldn't create the preview image."));
            }
            catch (Exception ex) { model = null; previewError = ex.Message; }
        }

        private void CloseBirthPreview()
        {
            if (previewDrag != 0 && Event.current != null && GUIUtility.hotControl == previewDrag)
                GUIUtility.hotControl = 0;
            previewDrag = 0;
            previewYaw = 0f;
            model = null;
            birthTurntable?.Dispose();
            birthTurntable = null;
            if (studioPaper) Destroy(studioPaper);
            studioPaper = null;
        }

        private async Task RetryPreview()
        {
            if (IsBusy) return;
            working = "preview";
            try
            {
                await Task.Yield();
                if (this != null) RefreshPreview();
            }
            finally { working = null; }
        }

        private void OnGUI()
        {
            if (ink == null) return;
            if (world && world.PhotoActive)
            {
                controls.Clear();
                float flash = world.ShutterFlash;
                if (flash > 0 && Event.current.type == EventType.Repaint)
                {
                    Color saved = GUI.color;
                    GUI.color = new Color(1, .98f, .91f, flash * .58f);
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                    GUI.color = saved;
                }
                return;
            }
            // Esc can restore the settings panel; only the next Esc should close it.
            if (world && world.PhotoExitFrame == Time.frameCount && Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Escape || Event.current.keyCode == KeyCode.H)) Event.current.Use();
            narrow = Screen.width < Screen.height * 1.1f;
            scale = narrow ? Mathf.Clamp(Screen.width / 480f, 0.35f, 2.5f) :
                Mathf.Clamp(Mathf.Min(Screen.width / 1024f, Screen.height / 680f), 0.35f, 3f);
            if (adventurePanel=="office" || (desktop && desktop.OfficeOpen))
                scale = Mathf.Min(scale, Screen.height/600f);
            if (desktop && desktop.OfficeOpen)
            {
                float room = Mathf.Max(desktop.Foot.x, Screen.width-desktop.Foot.x) - 94f*world.DesktopScale;
                scale = Mathf.Min(scale, 1.2f, Mathf.Max(.55f,room/501f));
            }
            vw = Screen.width / scale;
            vh = Screen.height / scale;
            Matrix4x4 savedMatrix = GUI.matrix;
            bool previousEnabled = GUI.enabled;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -20;
            controls.Clear();
            registrationOffset = Vector2.zero;
            recoveryNotice = GameBridge.TakeBackupWarning() ?? recoveryNotice;
            GUI.enabled = failure == null && !IsBusy && !lifeBusy && !settingsOpen && !resetOpen && recoveryNotice == null;
            if (phase == "born" && desktop && desktop.Active) DrawDesktop();
            else if (phase == "born" && AdventureOpen) DrawAdventure();
            else if (phase == "born" && world && (world.HousingEditing || villageShop)) DrawHousingEditor();
            else if (phase == "born") DrawHome();
            else DrawStudio();
            GUI.enabled = previousEnabled;
            DrawTutorial();
            if (settingsOpen && !resetOpen) DrawSettingsModal();
            if (resetOpen) DrawResetDialog();
            if (failure != null) DrawFailure();
            if (!string.IsNullOrEmpty(recoveryNotice)) DrawRecoveryNotice();
            FocusHudCheckField();
            string focused = GUI.GetNameOfFocusedControl();
            textFocused = (focused != null && focused.StartsWith("office.input.")) || focused == "chat.input" || focused == "work.input" || focused == "name" ||
                focused == "settings.path" || focused == "settings.model" || focused == "spec.input" ||
                focused == "settings.workspace" || focused == "settings.specPath";
            var ime = textFocused ? IMECompositionMode.On : IMECompositionMode.Off;
            if (Input.imeCompositionMode != ime) Input.imeCompositionMode = ime;
            GUI.matrix = savedMatrix;
        }

        private void LateUpdate()
        {
            bool homeVisible = phase == "born" && world && world.isActiveAndEnabled &&
                world.ViewCamera && world.ViewCamera.isActiveAndEnabled && !(desktop && desktop.Active);
            var music = AtelierAudio.Place.Silent;
            if (phase == "born" && explorer && explorer.isActiveAndEnabled) music = AtelierAudio.Place.Dungeon;
            else if (homeVisible)
                music = world.PhotoActive ? AtelierAudio.Place.Photo : world.InVillage ? AtelierAudio.Place.Village :
                    world.Zone == "room" ? AtelierAudio.Place.Room : AtelierAudio.Place.Yard;
            AtelierAudio.Current?.SetPlace(music);
        }

        private readonly AtelierMotion motions = new AtelierMotion();
        private readonly AtelierMotion.Counter fullnessBadge = new AtelierMotion.Counter();
        private readonly AtelierMotion.Counter bondBadge = new AtelierMotion.Counter();
        private readonly AtelierMotion.Counter coinBadge = new AtelierMotion.Counter();

        private static bool BookButton(Rect area)
        {
            if (!GUI.Button(area, GUIContent.none, GUIStyle.none)) return false;
            AtelierAudio.Current?.Click();
            return true;
        }

        private void DrawStudio()
        {
            Fill(new Rect(0, 0, vw, vh), Sage);
            DrawGraphPaper(new Rect(0, 65, vw, vh - 65), NotebookTheme.Current.Grid, 24);
            DrawHeader();
            if (phase == "loading")
            {
                ink.Text(new Rect(0, vh*0.45f, vw, 50), failure == null ? GameLanguage.Text("스케치북을 펼치는 중…", "Opening sketchbook…") : "",
                    24, Forest, display:true, anchor:TextAnchor.MiddleCenter);
                return;
            }
            bool draft = ReviewingDraft;
            float width = Mathf.Min(vw - (narrow ? 36 : 72), 1080);
            float left = (vw - width) * 0.5f;
            float top = narrow ? 14f : Mathf.Max(12f, (vh - 680) * 0.3f + 14);
            float bodyY = 65 + StudioGuideHeight;
            float panelY = top + 78;
            float panelH = narrow ? 398f : Mathf.Min(vh - bodyY - panelY - 26, 580);
            float toolsH = narrow ? 490f : panelH;
            float boardWidth = narrow ? width : width * 0.584f;
            if (narrow)
            {
                float contentH = panelY + panelH + 15f + toolsH + 26;
                scroll = GUI.BeginScrollView(new Rect(0, bodyY, vw, vh - bodyY), scroll,
                    new Rect(0, 0, vw - 16, contentH), false, true);
                registrationOffset = new Vector2(-scroll.x, bodyY - scroll.y);
                width -= 14;
                boardWidth = width;
            }
            else
            {
                top += bodyY;
                panelY += bodyY;
            }
            ink.Text(new Rect(left, top, width, 45), draft ? GameLanguage.Text("동료의 탄생 기록", "Buddy's Birth Record") : GameLanguage.Text("버디 만들기", "Create a Buddy"), 33, Forest, true, true);
            if (!draft)
            {
                if (Action("mode.draw", new Rect(left + width - 205, top + 5, 94, 35), GameLanguage.Text("직접 그리기", "Draw"), selected:!uploadMode)) uploadMode = false;
                if (Action("mode.upload", new Rect(left + width - 106, top + 5, 106, 35), GameLanguage.Text("이미지 업로드", "Upload Image"), selected:uploadMode)) uploadMode = true;
            }
            if (draft && Action("birth.back", new Rect(left + width - 150, top + 5, 150, 35),
                GameLanguage.Text("그림으로 돌아가기", "Back to Drawing")))
                SetDraftEditor(true);

            bool hasBackup = phase == "empty" && !string.IsNullOrEmpty(backupName);
            bool canResume = phase == "draft" && !draft;
            if (canResume && Action("birth.resume", new Rect(left + width - 150, top + 44, 150, 28),
                GameLanguage.Text("기존 미리보기 열기", "Open Saved Preview")))
                SetDraftEditor(false);
            ink.Text(new Rect(left + 1, top + 47, width - (canResume ? 160 : hasBackup ? 117 : 0), 23), draft ? GameLanguage.Text("그림에서 태어난 모습을 살펴보고 이름을 지어 주세요.", "Meet the buddy from your drawing and give them a name.") :
                canResume ? GameLanguage.Text("그림을 수정하거나 교체할 수 있어요.", "Edit or replace your drawing.") :
                hasBackup ? GameLanguage.Text("이전 공책을 백업했어요. 새 그림을 준비해 주세요.", "Your last notebook is backed up. Start a new drawing.") :
                uploadMode ? GameLanguage.Text("준비한 이미지를 골라 3D 버디로 만들어 보세요.", "Choose an image to bring your 3D buddy to life.") : GameLanguage.Text("공책에 버디의 모습과 색을 담아 주세요.", "Sketch your buddy and give them some color."), 14, Dim);
            if (hasBackup && Action("reset.backup", new Rect(left + width - 108, top + 45, 108, 27), GameLanguage.Text("최근 백업 보기", "Latest Backup")))
            {
                try { GameBridge.ShowBackup(backupName); }
                catch (Exception ex) { lastOp = "backup"; failure = ex.Message; }
            }
            Rect board = new Rect(left, panelY, boardWidth, panelH);
            Rect tools = narrow ? new Rect(left, board.yMax + 15, width, toolsH) :
                new Rect(board.xMax + 20, panelY, width - boardWidth - 20, toolsH);
            if (draft) { DrawPreview(board); DrawReview(tools); }
            else { if (uploadMode) DrawUpload(board); else DrawCanvas(board); DrawTools(tools); }
            if (narrow) GUI.EndScrollView();
            registrationOffset = Vector2.zero;
        }

        private void DrawHeader()
        {
            Fill(new Rect(0, 0, vw, 64), Paper);
            Fill(new Rect(0, 63, vw, 2), Line);
            float pad = narrow ? 18 : Mathf.Max(36, (vw - 1080) * 0.5f);
            Frame(new Rect(pad, 13, 38, 38), Line, Mint, 4f);
            Mark(pad + 8, 20, 1.55f, Green);
            ink.Text(new Rect(pad + 48, 12, GameLanguage.English ? 127 : 109, 38), GameLanguage.Text("노트버디", "NoteBuddy"), 22, Ink, true, true);
            if (!narrow)
            {
                Fill(new Rect(pad + (GameLanguage.English ? 177 : 155), 23, 1, 17), Line);
                ink.Text(new Rect(pad + (GameLanguage.English ? 192 : 172), 17, 100, 30), GameLanguage.Text("그림 공방", "Art Studio"), 15, Dim);
            }
            if (Action("settings.open", new Rect(vw - pad - 104, 14, 104, 34), GameLanguage.Text("설정", "Settings"), phase != "loading")) OpenSettings();
            if (narrow) return;
            float start = vw - pad - 428;
            string[] steps = { GameLanguage.Text("그리기", "Draw"), GameLanguage.Text("탄생 기록", "Birth"), GameLanguage.Text("은신처", "Hideout") };
            int active = ReviewingDraft ? 1 : 0;
            for (int i = 0; i < steps.Length; i++)
            {
                float x = start + i * 76;
                Color c = active == i ? Green : Dim;
                Dot(x + 4, 32, active == i ? 3.5f : 2f, c);
                ink.Text(new Rect(x + 13, 19, 64, 26), steps[i], 13, c, active == i);
            }
        }

        private void Register(string id, Rect r)
        {
            if (settingsOpen && !resetOpen && !id.StartsWith("settings.", StringComparison.Ordinal)) return;
            if (resetOpen && id != "reset.confirm" && id != "reset.cancel") return;
            if (failure != null && !id.StartsWith("error.", StringComparison.Ordinal)) return;
            controls[id] = new Rect((r.x + registrationOffset.x) * scale, (r.y + registrationOffset.y) * scale,
                r.width * scale, r.height * scale);
        }

        partial void ObserveButtonLabel(string id, string label);

        private bool Action(string id, Rect r, string label, bool available = true, bool selected = false,
                            bool primary = false, bool bookKey = false)
        {
            Register(id, r);
            ObserveButtonLabel(id, label);
            bool enabled = GUI.enabled && available;
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            using var motion = motions.Button(id, r, enabled);
            if (bookKey) DrawSpecKey(id, r, label, enabled, hover, primary);
            else
            {
                var theme = NotebookTheme.Current;
                Color background = selected ? Mint : hover ? theme.Hover : Snow;
                if (primary && enabled) background = hover ? theme.ActionHover : theme.Action;
                Color edge = selected || hover ? Green : Line;
                Frame(r, edge, background, 4, selected || primary ? 1.5f : 1);
                Color foreground = primary && enabled ? theme.ActionInk : enabled ? Ink : Dim;
                DrawActionLabel(r, label, primary ? 16 : 14, foreground, selected || primary);
            }
            bool before = GUI.enabled;
            GUI.enabled = enabled;
            GUI.SetNextControlName(id);
            bool pressed = BookButton(r) || HudProbePressed(id, enabled);
            GUI.enabled = before;
            return pressed;
        }

        private void DrawActionLabel(Rect r, string label, int size, Color color, bool bold)
        {
            bool wrap = false;
            if (GameLanguage.English && Event.current.type == EventType.Repaint && !string.IsNullOrEmpty(label))
            {
                r.xMin += 3;
                r.xMax -= 3;
                buttonCaption.text = label;
                while (ink.Style(size, bold).CalcSize(buttonCaption).x > r.width)
                {
                    wrap = ink.Style(size, bold, wrap:true).CalcHeight(buttonCaption, r.width) <= r.height - 2;
                    if (wrap || size <= 12) break;
                    size--;
                }
            }
            ink.Text(r, label, size, color, bold, anchor:TextAnchor.MiddleCenter, wrap:wrap);
        }

        private void DrawFailure()
        {
            Fill(new Rect(0, 0, vw, vh), new Color(0.08f, 0.15f, 0.12f, 0.60f));
            float width = Mathf.Min(vw - 40, 526);
            Rect dialog = new Rect((vw - width)/2, (vh - 275)/2, width, 275);
            using var motion = motions.Panel("error.panel", dialog);
            Frame(dialog, DarkLine, Paper, 12);
            float x = dialog.x + 24, w = dialog.width - 48;
            ink.Text(new Rect(x, dialog.y + 15, w, 42), lastOp == "birth" ? GameLanguage.Text("탄생 기록을 저장하지 못했어요", "Couldn't save the birth record") :
                lastOp == "reset" ? GameLanguage.Text("공책을 초기화하지 못했어요", "Couldn't reset the notebook") : lastOp == "backup" ? GameLanguage.Text("백업 파일을 열지 못했어요", "Couldn't open the backup") :
                (lastOp == "analyze" || lastOp == "refresh-design") ? GameLanguage.Text("그림 분석을 마치지 못했어요", "Couldn't analyze the drawing") : lastOp == "import" ? GameLanguage.Text("이미지를 열지 못했어요", "Couldn't open the image") : GameLanguage.Text("스케치북을 열지 못했어요", "Couldn't open the sketchbook"), 22, Ink, true);
            Rect viewport = new Rect(x, dialog.y + 69, w, 116);
            GUIStyle textStyle = ink.Style(14, anchor:TextAnchor.UpperLeft, wrap:true);
            float contentH = Mathf.Max(viewport.height, textStyle.CalcHeight(new GUIContent(failure), w - 20) + 5);
            errorScroll = GUI.BeginScrollView(viewport, errorScroll, new Rect(0, 0, w - 18, contentH));
            ink.Text(new Rect(0, 0, w - 20, contentH), failure, 14, Dim, anchor:TextAnchor.UpperLeft, wrap:true);
            GUI.EndScrollView();
            bool reload = lastOp == "load";
            float leftWidth = reload ? w : (w - 8) * 0.57f;
            if (Action("error.dismiss", new Rect(x, dialog.yMax - 66, leftWidth, 45), reload ? GameLanguage.Text("다시 불러오기", "Reload") :
                lastOp == "reset" ? GameLanguage.Text("공책으로 돌아가기", "Back to Notebook") : lastOp == "birth" ? GameLanguage.Text("탄생 기록으로 돌아가기", "Back to Birth Record") : GameLanguage.Text("그림으로 돌아가기", "Back to Drawing"), primary:true))
            {
                failure = null;
                if (reload) _ = Request(new GameRequest { op = "load" });
            }
            if (!reload && Action("error.reload", new Rect(x + leftWidth + 8, dialog.yMax - 66, w - leftWidth - 8, 45),
                    GameLanguage.Text("저장 상태 확인", "Check Save")))
                _ = Request(new GameRequest { op = "load" });
        }
    }
}
