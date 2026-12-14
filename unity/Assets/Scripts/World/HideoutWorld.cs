using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    [DefaultExecutionOrder(-100)]
    public sealed partial class HideoutWorld : MonoBehaviour
    {
        internal const int PreviewLayer = 30;
        private const float HomeCameraDistance = 27f;
        private Camera view;
        private Light sun;
        private AtelierVisualMaster visuals;
        private Transform stage;
        private Scenery yard, room;
        private RecipeBuddy pet;
        private AtelierVillageBuilder village;
        private VillageNpcInteractable destinationSite, speakingSite;
        private VillageRole? pendingFarewell;
        private Action afterFarewell;
        private string hostToday;
        private int shopHour;
        internal void SetDailySchedule(string host,int hour)
        {
            hostToday=host;
            shopHour=hour;
            if (village) village.SetFestival(host,hour);
        }

        private int villageLevel = 1;
        private string villageRecommendedItem;
        private bool villageHasGear, villageAffordable, villageEligibleTip, visitCompleted;
        private bool openServiceAfterGreeting, pendingCoinReward;
        internal bool VillageConversationBusy => destinationSite || speakingSite || pendingFarewell.HasValue || afterFarewell != null;
        private float greetingTime, chatCloseup, conversationTurn, conversationLift;
        private InteractionJuiceController juice;
        private Vector3 cameraFocus, focusVelocity;
        private Vector2 orbitTarget, orbitVelocity;
        private float sizeVelocity, turnVelocity, liftVelocity;
        private Vector2 conversationAngle;
        private bool hasCameraPose;
        internal bool InVillage => Zone == "yard" && location.x > 8.1f && !desktop;
        internal event Action<VillageRole> VillageRequested;
        internal void UpdateVillageContext(int level, bool hasGear, bool affordable, bool eligibleTip, string recommendedItem = null)
        {
            villageLevel = Mathf.Max(1, level);
            villageHasGear = hasGear;
            villageAffordable = affordable;
            villageEligibleTip = eligibleTip;
            villageRecommendedItem = recommendedItem;
        }

        internal void VillageFarewell(VillageRole role, bool completed, Action after = null)
        {
            if (!InVillage || !village || (uint)role >= (uint)VillageRole.Board ||
                (village.Targets[(int)role].Position-location).sqrMagnitude > 9.01f)
            {
                after?.Invoke();
                return;
            }
            if (after != null) afterFarewell=after;
            visitCompleted = completed || (pendingFarewell == role && visitCompleted);
            pendingFarewell = role;
        }

        internal void ShowCoinReward() => pendingCoinReward = true;

        internal bool GoHomeForPlacement(string zone)
        {
            if (!InVillage || (zone != "room" && zone != "yard")) return false;
            // The placement editor takes camera ownership on the same frame.
            hasCameraPose=false;
            Enter(zone, zone == "room" ? roomPaths.Spawn : yardPaths.Spawn, true);
            return true;
        }
        private string[] equipmentIds;
        private Texture2D drawing;
        private DioramaSky sky;
        private Material markerPaint;
        private GameObject marker;
        private Mesh markerMesh;
        private readonly List<Vector2> route = new List<Vector2>();
        private readonly PetTouchInteraction touch = new PetTouchInteraction();
        private Vector2 location, mealLocation;
        private CharacterController manualController;
        private Vector3 manualVelocity, manualAcceleration;
        private float yaw, elevation, zoom, initialYaw, initialElevation, checkpointTime;
        private bool entering, dirty;
        private Action<string,float,float> save;
        private enum CarePhase { None, Approach, Performing, AwaitingResult }
        private CarePhase carePhase;
        private string careAction;
        private Action commit;
        private PetFeedingInteraction food;
        private PetCareEffects effects;
        private float performTime, performDuration, deadline, nextSymbol;
        private float idleSeconds;
        private int symbolsEmitted;
        public string Zone { get; private set; }
        public event Action<string> CareRequested;
        public event Action CareCancelled;
        public event Action MemoryRequested;
        public Func<bool> CanWander { internal get; set; }
        public Func<bool> CanUseMovementKeys { private get; set; }
        internal float ManualSpeed => manualVelocity.magnitude;
        public bool InteractionBusy => carePhase != CarePhase.None;
        internal void Greet() { if (pet) pet.Segments.Greet(); }
        public Camera ViewCamera => view;
        public Transform BuddyAnchor => pet ? pet.transform : null;
        public Vector2 CurrentPosition => location;
        public Vector3 BubbleAnchorPosition => pet ? pet.transform.position + Vector3.up * (pet.BodyHeight + .1f + pet.Animator.HeightAboveGround) : transform.position;
        public bool PetUnderScreenPoint(Vector2 pixel) => pet && view && pet.HitBy(view.ScreenPointToRay(pixel), desktop);
#if UNITY_STANDALONE_WIN
        // The isolated player smoke runner uses a projected, reachable floor point for a real mouse click.
        public Vector2 PetScreenPoint => view.WorldToScreenPoint(pet.transform.position +
            Vector3.up * (.68f + pet.Animator.HeightAboveGround));
        public float PetHeight => pet.Animator.HeightAboveGround;
        internal bool TryHousingItemScreenPoint(string key, out Vector2 pixel)
        {
            pixel = default;
            if (!view || !furnitureViews.TryGetValue(key,out var renderer) || !renderer || !renderer.enabled) return false;
            pixel = view.WorldToScreenPoint(renderer.bounds.center);
            return true;
        }

        internal bool TryMemoryScreenPoint(out Vector2 pixel)
        {
            pixel = default;
            if (Zone != "room" || !view || !room || !room.MemoryFrame) return false;
            var point = view.WorldToScreenPoint(room.MemoryFrame.WorldCenter);
            pixel = point;
            return point.z > 0 && view.pixelRect.Contains(pixel) && room.MemoryFrame.Contains(view.ScreenPointToRay(pixel));
        }

        internal HousingPlacement PreviewHousingPlacement => ghost && ghost.activeSelf ? selection : null;
        internal bool PreviewHousingValid => validSelection && PreviewHousingPlacement != null;
        public bool TryGetWalkProbePoint(out Vector2 screen)
        {
            screen = default;
            if (desktop || !view || Zone == null || route.Count != 0 || InteractionBusy) return false;
            var scene = Zone == "yard" ? yard : room;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * .25f;
                Vector2 target = location + 1.45f * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                if (!Paths.Walkable(target)) continue;
                Vector3 pixel = view.WorldToScreenPoint(Place(target, 0f));
                if (pixel.z <= 0 || pixel.x < Screen.width * .14f || pixel.x > Screen.width * .86f ||
                    pixel.y < Screen.height * .16f || pixel.y > Screen.height * .80f) continue;
                var ray = view.ScreenPointToRay(pixel);
                if (pet.HitBy(ray) || scene.DoorBounds.IntersectRay(ray) || Paths.Route(location, target) == null) continue;
                screen = new Vector2(pixel.x, pixel.y);
                return true;
            }
            return false;
        }
#endif
        private readonly HideoutPaths yardPaths = new HideoutPaths(true), roomPaths = new HideoutPaths(false);
        private HideoutPaths Paths => annexPaths ?? (Zone == "yard" ? yardPaths : roomPaths);
        private static Vector3 Place(Vector2 at, float height) => new Vector3(at.x,height,-at.y);

        public void Open(string recipeJson, Texture2D portrait, string zone, float x, float z,
                         Action<string,float,float> onPosition, string species = null, int growthStage = 1,
                         string growthElement = null, string[] equippedIds = null)
        {
            StopRoutine();
            EndEvolution();
            var next = RecipeBuddy.Spawn(transform, recipeJson, species, 0, true, growthStage, growthElement);
            if (desktop) ExitDesktop();
            CancelCare();
            SavePosition();
            ClearAnnex();
            if (pet) { pet.gameObject.SetActive(false); Destroy(pet.gameObject); }
            pet = next;
            SetEquipment(equippedIds);
            drawing = portrait;
            save = onPosition;
            if (!view) PrepareStage();
            Enter(zone == "room" ? "room" : "yard",new Vector2(x,z),false);
            if (room) room.SetPortrait(drawing);
        }

        public void SetEquipment(string[] equippedIds)
        {
            equipmentIds = equippedIds == null ? null : (string[])equippedIds.Clone();
            if (pet) pet.Equipment.Apply(equipmentIds, pet.RenderLayer);
            if (evolution != null && evolution.Next)
                evolution.Next.Equipment.Apply(equipmentIds, evolution.Next.RenderLayer);
        }

        private void PrepareStage()
        {
            juice=gameObject.AddComponent<InteractionJuiceController>();
            effects = new GameObject("버디의 감정").AddComponent<PetCareEffects>();
            effects.transform.SetParent(transform, false);
            view = new GameObject("오두막 카메라").AddComponent<Camera>();
            view.transform.SetParent(transform,false);
            view.tag = "MainCamera";
            view.clearFlags = CameraClearFlags.SolidColor;
            view.orthographic = true;
            view.nearClipPlane = .1f; view.farClipPlane = 150;
            view.allowHDR = false;
            view.cullingMask = ~((1 << PreviewLayer) | (1 << 28));
            sun = MakeSun(transform, view.cullingMask);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .68f;
            sun.shadowBias = .035f; sun.shadowNormalBias = .12f;

            visuals = AtelierVisualMaster.Attach(view, sun);
            stage = new GameObject("Diorama backdrop").transform;
            stage.SetParent(transform, false);
            sky = stage.gameObject.AddComponent<DioramaSky>();
            sky.Bind(view);
            marker = new GameObject("목적지");
            marker.transform.SetParent(transform,false);
            markerMesh = MakeRing();
            marker.AddComponent<MeshFilter>().sharedMesh = markerMesh;
            markerPaint = Scenery.Paint();
            var ring = marker.AddComponent<MeshRenderer>();
            ring.sharedMaterial = markerPaint; ring.shadowCastingMode = ShadowCastingMode.Off;
            marker.SetActive(false);
        }

        internal void RefreshNotebookBackdrop()
        {
            if (!view || !sky) return;
            var theme = NotebookTheme.Current;
            sky.SetZone(Zone == "yard");
            if (desktop) homeBackground = theme.Page;
            else view.backgroundColor = theme.Page;
            // Enter() also calls this method. A change of room must not discard
            // an F6 preview or start another blend toward the same theme.
            if (environment.Id != null && environment.Id != theme.Id)
            {
                previewHour = -1;
                BeginLightTransition();
            }
            RefreshDaylight();
        }

        internal static Light MakeSun(Transform parent,int mask)
        {
            var light = new GameObject("햇빛").AddComponent<Light>();
            light.transform.SetParent(parent,false);
            light.type = LightType.Directional;
            light.color = new Color(1f,.965f,.885f);
            light.intensity = 1.07f;
            light.cullingMask = mask;
            light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        private static Mesh MakeRing()
        {
            const int segments = 40;
            var points = new Vector3[segments*2]; var colors = new Color32[points.Length];
            var normals = new Vector3[points.Length]; var indices = new int[segments*6];
            for (int i = 0; i < segments; i++)
            {
                var d = new Vector3(Mathf.Cos(2*Mathf.PI*i/segments),0,Mathf.Sin(2*Mathf.PI*i/segments));
                int a = 2*i, b = 2*((i+1)%segments);
                points[a] = d*.17f; points[a+1] = d*.125f;
                normals[a] = normals[a+1] = Vector3.up;
                colors[a] = colors[a+1] = new Color32(255,242,177,255);
                indices[i*6] = a; indices[i*6+1] = a+1; indices[i*6+2] = b;
                indices[i*6+3] = b; indices[i*6+4] = a+1; indices[i*6+5] = b+1;
            }
            var mesh = new Mesh { name = "발자국 표시", vertices = points, normals = normals, colors32 = colors };
            mesh.triangles = indices;
            return mesh;
        }

        private void Enter(string zone,Vector2 at,bool persist)
        {
            StopRoutine();
            EndTrail();
            ExitPhotoMode();
            EndManualMovement();
            CancelCare();
            touch.Clear();
            effects.Clear();
            bool outside = zone == "yard";
            var scene = outside ? yard : room;
            if (!scene)
            {
                scene = new GameObject(outside ? "개울가 마당" : "버디의 방").AddComponent<Scenery>();
                scene.transform.SetParent(transform,false);
                try { scene.Load(zone); }
                catch { Destroy(scene.gameObject); throw; }
                if (outside) yard = scene;
                else { room = scene; room.SetPortrait(drawing); }
            }
            if (yard) yard.gameObject.SetActive(outside);
            if (room) room.gameObject.SetActive(!outside && !Visiting);
            if (outside && !village) village=AtelierVillageBuilder.Build(yard,yardPaths);
            if (outside && !string.IsNullOrEmpty(hostToday)) village.SetFestival(hostToday,shopHour);
            destinationSite=speakingSite=null; chatCloseup=0; juice.ResetSpin();
            pendingFarewell=null; afterFarewell=null; pendingCoinReward=false;
            conversationTurn=conversationLift=0;
            EndHousingEdit();
            Zone = zone;
            RenderHousing();
            route.Clear(); entering = false; marker.SetActive(false);
            location = Paths.Walkable(at) ? at : Paths.Spawn;
            PlacePet();
            pet.Animator.ResetFacing(outside ? -14 : -35);
            pet.Pose(0, Vector3.zero);
            stage.localPosition = Vector3.up*(outside ? -.94f : -.63f);
            var towardSun = outside ? new Vector3(-8,15,-9) : new Vector3(3,10,-7);
            sun.transform.rotation = Quaternion.LookRotation(-towardSun,Vector3.up);
            visuals.SetZone(Annex == "garden" ? "yard" : zone, room ? room.transform : null);
            RefreshNotebookBackdrop();
            yaw = outside ? .39f : .42f; elevation = outside ? .48f : .53f; zoom = 1;
            orbitTarget = new Vector2(yaw, elevation);
            hasCameraPose = false;
            CameraPose();
            dirty = persist || location != at;
            SavePosition();
        }

        private void PlacePet()
        {
            if (desktop || Visiting) { pet.SetGround(Place(location, Visiting ? AnnexFloor(location) : 0), Vector3.up); return; }
            var scene = Zone == "yard" ? yard : room;
            var ground = scene.SampleFloor(Place(location, Paths.Height(location)), out var normal);
            pet.SetGround(ground, normal);
        }

        private void CameraPose()
        {
            if (desktop) { DesktopCameraPose(); return; }
            float cameraStep = Mathf.Min(.12f, speakingSite ? Time.deltaTime : Time.unscaledDeltaTime);
            if (!hasCameraPose)
            {
                orbitVelocity = Vector2.zero;
                focusVelocity = Vector3.zero;
                sizeVelocity = turnVelocity = liftVelocity = 0;
            }
            else if (cameraStep > 0f)
            {
                var orbit = Vector2.SmoothDamp(new Vector2(yaw, elevation), orbitTarget,
                    ref orbitVelocity, .105f, 12f, cameraStep);
                yaw = orbit.x;
                elevation = orbit.y;
            }
            bool outside = Zone == "yard";
            var focus = outside ? new Vector3(0,1.23f,0) : new Vector3(-.1f,1.36f,.12f);
            float villageMix = outside ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,10,location.x)) : 0;
            var follow = Place(location,Paths.Height(location)+.85f);
            focus = Vector3.Lerp(focus,follow,villageMix);
            float width = outside ? Mathf.Lerp(8.9f,7.2f,villageMix) : 5.96f;
            float roomSize = Annex=="attic" ? 5.96f : Visiting ? 5.38f : 4.75f;
            float size = Mathf.Max(outside ? Mathf.Lerp(6.65f,5.6f,villageMix) : roomSize,width/Mathf.Max(.25f,view.aspect))/zoom;
            float shotTurn = 0, shotLift = 0;
            if (workProps != null)
                FrameSpecWork(ref focus, ref size, ref shotTurn, ref shotLift);
            else if (speakingSite && outside)
            {
                var between = speakingSite.Feet - pet.transform.localPosition;
                focus = pet.transform.localPosition + between*.5f + Vector3.up*Mathf.Max(1.15f, pet.BodyHeight*.55f);
                size = Mathf.Max(2.35f, Mathf.Max(pet.BodyHeight*.65f+.9f, (between.magnitude*.5f+1.7f)/Mathf.Max(.25f,view.aspect)));
                shotTurn = conversationAngle.x;
                shotLift = conversationAngle.y-elevation;
            }
            else if (chatCloseup > 0 || carePhase == CarePhase.Performing)
            {
                // Frame the face and the dish together. Orthographic size is the lens here.
                bool meal = carePhase == CarePhase.Performing && food;
                focus = pet.transform.localPosition + Vector3.up * (pet.BodyHeight * .57f + .26f);
                bool play = carePhase == CarePhase.Performing && careAction == "play";
                if (meal) focus += Place(mealLocation - location, 0f) * .3f;
                if (play) focus += Vector3.up * .23f;
                float roomForAction = play ? 3.2f : meal ? 2.95f : 2.48f;
                size = Mathf.Min(size, Mathf.Max(roomForAction, Mathf.Max(pet.BodyHeight * 1.12f + .68f,
                    (meal ? 1.62f : 1.28f) / Mathf.Max(view.aspect, .25f))));
                shotLift = .36f - elevation;
            }
            // Optical zoom is orthographic. Keep the near plane clear of all
            // foreground geometry throughout the transition.
            if (!hasCameraPose)
            {
                conversationTurn = shotTurn;
                conversationLift = shotLift;
                cameraFocus = focus;
                view.orthographicSize = size;
            }
            else if (cameraStep > 0f)
            {
                float ease = speakingSite ? .19f : .24f;
                conversationTurn = Mathf.SmoothDampAngle(conversationTurn, shotTurn, ref turnVelocity, ease, 980f, cameraStep);
                conversationLift = Mathf.SmoothDamp(conversationLift, shotLift, ref liftVelocity, ease, 7f, cameraStep);
                cameraFocus = Vector3.SmoothDamp(cameraFocus, focus, ref focusVelocity, ease, 80f, cameraStep);
                view.orthographicSize = Mathf.SmoothDamp(view.orthographicSize, size, ref sizeVelocity,
                    ease, 36f, cameraStep);
            }
            hasCameraPose=true; focus=cameraFocus;
            float angle=yaw+conversationTurn*Mathf.Deg2Rad, height=elevation+conversationLift;
            var offset = new Vector3(Mathf.Sin(angle)*Mathf.Cos(height),Mathf.Sin(height),-Mathf.Cos(angle)*Mathf.Cos(height));
            view.transform.position = focus + offset * HomeCameraDistance;
            view.transform.LookAt(focus);
        }

        public void UseDoor()
        {
            if (HousingEditing || ActivityBlocked || desktop || !pet || Zone == null || InteractionBusy) return;
            // A release on the door button must not also set a floor destination that frame.
            touch.Clear();
            Go(Paths.Door,true);
        }

        public bool BeginCare(string action, Action onReadyToCommit)
        {
            if (HousingEditing || ActivityBlocked || !isActiveAndEnabled || !pet || Zone == null || InteractionBusy || onReadyToCommit == null) return false;
            bool serving = action == "feed" || action == "snack";
            if (!serving && action != "play" && action != "sleep" && action != "pet") return false;
            List<Vector2> approach = null;
            if (serving)
            {
                if (desktop) approach = DesktopServingRoute(out mealLocation);
                else if (!PetFeedingInteraction.TryPlan(Paths, location, pet.Animator.FacingYaw, pet.FeedingReach,
                    out mealLocation, out approach)) return false;
            }
            touch.Clear();
            StopWalking();
            effects.Clear();
            careAction = action;
            commit = onReadyToCommit;
            if (serving)
            {
                var normal = Vector3.up;
                Vector3 ground = Place(mealLocation, Visiting ? AnnexFloor(mealLocation) : 0);
                if (!desktop && !Visiting)
                {
                    var scene = Zone == "yard" ? yard : room;
                    ground = scene.SampleFloor(Place(mealLocation, Paths.Height(mealLocation)), out normal);
                }
                food = PetFeedingInteraction.Serve(transform, ground, normal, action == "snack");
                route.AddRange(approach);
                carePhase = CarePhase.Approach;
                deadline = Time.realtimeSinceStartup + 15f;
            }
            else Perform();
            return true;
        }

        private void StopWalking()
        {
            headingToDesk = false;
            StopRoutine();
            EndManualMovement();
            destinationSite=speakingSite=null;
            idleSeconds = 0;
            route.Clear();
            entering = false;
            marker.SetActive(false);
            SavePosition();
        }

        private void Perform()
        {
            carePhase = CarePhase.Performing;
            performTime = 0;
            performDuration = food ? 2.45f : careAction == "sleep" ? 2.3f : careAction == "play" ? 1.6f : .85f;
            nextSymbol = .08f;
            symbolsEmitted = 0;
            pet.Animator.PlayCare(careAction, performDuration);
            if (careAction == "pet") Greet();
            AtelierAudio.Current?.Care(careAction);
        }

        private void StepCare(float dt)
        {
            if (!InteractionBusy) return;
            if (carePhase == CarePhase.Approach && route.Count == 0) Perform();
            if (carePhase != CarePhase.Performing)
            {
                if (Time.realtimeSinceStartup >= deadline) CancelCare();
                return;
            }
            performTime += dt;
            if (food)
            {
                pet.Animator.Face(Place(mealLocation - location, 0), dt);
                if(food.TakeBites(performTime/performDuration))
                {
                    var dish=food.transform.position+Vector3.up*.23f;
                    effects.Emit(PetCareEffects.Symbol.Crumb,dish,view,-.08f);
                    effects.Emit(PetCareEffects.Symbol.Crumb,dish,view,.08f);
                    effects.Emit(PetCareEffects.Symbol.Spark, BubbleAnchorPosition, view, .2f);
                }
            }
            if (performTime >= nextSymbol)
            {
                var symbol = PetCareEffects.Symbol.Heart;
                if (careAction == "sleep") symbol = PetCareEffects.Symbol.Sleep;
                else if (careAction == "play" || food) symbol = PetCareEffects.Symbol.Note;
                // Accent alternate landings without creating another particle system.
                if (careAction == "play")
                {
                    float side = symbolsEmitted % 2 == 0 ? -.32f : .32f;
                    effects.Emit(PetCareEffects.Symbol.Spark, BubbleAnchorPosition, view, side, .12f);
                }
                effects.Emit(symbol, BubbleAnchorPosition, view);
                symbolsEmitted++;
                // A short trail of three ascending Zs, followed by a breath.
                nextSymbol = performTime + (careAction == "sleep" ? (symbolsEmitted % 3 == 0 ? .78f : .32f) : .48f);
            }
            if (performTime >= performDuration)
            {
                carePhase = CarePhase.AwaitingResult;
                deadline = Time.realtimeSinceStartup + 30f;
                var ready = commit;
                commit = null;
                ready?.Invoke();
            }
        }

        public void FinishCare(bool accepted)
        {
            if (!InteractionBusy || (accepted && carePhase != CarePhase.AwaitingResult)) return;
            bool sleeping = accepted && careAction == "sleep";
            bool meal=accepted && food;
            bool happy = accepted && careAction != "sleep";
            EndCare();
            if (happy)
            {
                pet.Animator.PlayHappyBounce();
                if(meal) juice.CelebrateMeal(pet);
                effects.Emit(PetCareEffects.Symbol.Heart, BubbleAnchorPosition, view);
            }
            else effects.Emit(sleeping ? PetCareEffects.Symbol.Sleep : PetCareEffects.Symbol.Question, BubbleAnchorPosition, view);
            if (desktop && location.sqrMagnitude > .001f) route.Add(Vector2.zero);
        }

        private void EndCare()
        {
            carePhase = CarePhase.None;
            careAction = null;
            commit = null;
            if (food) { food.gameObject.SetActive(false); Destroy(food.gameObject); food = null; }
            effects.Clear();
            pet.Animator.Settle();
            StopWalking();
        }

        private void CancelCare()
        {
            if (!InteractionBusy) return;
            EndCare();
            CareCancelled?.Invoke();
        }

        internal void StartChatPresentation()
        {
            if(!pet || ActivityBlocked || HousingEditing || InteractionBusy) return;
            if(!desktop) { StopWalking(); chatCloseup=3.3f; }
            pet.Animator.Listen();
            effects.Emit(PetCareEffects.Symbol.Question,BubbleAnchorPosition,view);
        }

        public void TalkReaction(string line, int bond)
        {
            if (HousingEditing || ActivityBlocked || !isActiveAndEnabled || !pet || InteractionBusy) return;
            pet.Animator.Listen();
            if(!desktop) chatCloseup=1.6f;
            var symbol = !string.IsNullOrEmpty(line) && line.TrimEnd().EndsWith("?") ? PetCareEffects.Symbol.Question :
                bond >= 60 ? PetCareEffects.Symbol.Heart : PetCareEffects.Symbol.Note;
            effects.Emit(symbol,BubbleAnchorPosition,view);
        }

        private void Go(Vector2 end,bool throughDoor)
        {
            destinationSite=speakingSite=null;
            StopRoutine();
            headingToDesk = false;
            var next = Paths.Route(location,end);
            if (next == null || next.Count == 0) return;
            EndManualMovement();
            route.Clear(); route.AddRange(next);
            entering = throughDoor;
            marker.transform.localPosition = Place(end,Paths.Height(end)+.09f);
            marker.SetActive(true);
        }

        internal void Pick(Vector2 pixel)
        {
            StopRoutine();
            var ray = view.ScreenPointToRay(pixel);
            if (AnnexHit(ray) || TrailHit(ray)) return;
            var scene = Zone == "yard" ? yard : room;
            if (Zone=="yard" && village)
            {
                var site=village.Pick(ray);
                if (site && (CanUseMovementKeys?.Invoke() ?? true)) { Visit(site); return; }
                if (village.GroundHit(ray,out var hit))
                {
                    var point=transform.InverseTransformPoint(hit.point);
                    Go(new Vector2(point.x,-point.z),false); return;
                }
            }
            if (!Visiting && scene.MemoryFrame && scene.MemoryFrame.Contains(ray)) { MemoryRequested?.Invoke(); return; }
            if (!Visiting && scene.DoorBounds.IntersectRay(ray)) { UseDoor(); return; }
            var floor = new Plane(Vector3.up,Vector3.zero);
            if (floor.Raycast(ray,out float distance))
            {
                var p = ray.GetPoint(distance);
                Go(new Vector2(p.x,-p.z),false);
            }
        }

        private void Visit(VillageNpcInteractable site)
        {
            if (afterFarewell!=null || (speakingSite && openServiceAfterGreeting)) return;
            // A second explicit visit can interrupt an ordinary send-off.
            speakingSite=null;
            pendingFarewell=null;
            var away=location-site.Position;
            if (away.sqrMagnitude<=9f && (!site.HasActor || away.magnitude>=2f)) { BeginGreeting(site); return; }
            // Take a short step back when needed so the two heads can turn toward each
            // other without touching. Find a free spot on the approaching side of the stall.
            float start=Mathf.Atan2(away.x,away.y);
            for(int i=0;i<16;i++)
            {
                float angle=start+((i+1)/2)*(i%2==0 ? -1 : 1)*Mathf.PI/8;
                Vector2 approach=site.Position+(site.HasActor ? 2.12f : 1.55f)*new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
                if((site.HasActor && village.Nearest(approach)!=site) || Paths.Route(location,approach)==null) continue;
                Go(approach,false); destinationSite=site; return;
            }
            if (away.sqrMagnitude<=9f) BeginGreeting(site);
        }

        internal void TalkToNearest()
        {
            if (Zone!="yard" || !village || desktop || ActivityBlocked || HousingEditing || InteractionBusy ||
                (CanUseMovementKeys?.Invoke()==false)) return;
            var site=speakingSite ? speakingSite : village.Nearest(location);
            if(site) Visit(site);
        }

        internal Func<VillageRole, string> FriendshipCaption;

        private void BeginGreeting(VillageNpcInteractable site)
        {
            if (speakingSite || afterFarewell != null) return;
            pendingFarewell=null;
            StopWalking();
            if (!site.HasActor)
            {
                AtelierAudio.Current?.Bubble();
                VillageRequested?.Invoke(site.Role);
                return;
            }
            var text = site.Greeting(villageLevel, villageHasGear, villageAffordable, villageEligibleTip, villageRecommendedItem);
            string caption = FriendshipCaption?.Invoke(site.Role);
            if (!string.IsNullOrEmpty(caption)) text += "\n" + caption;
            PresentVillageLine(site, text, true, site.Role == VillageRole.Mayor && villageEligibleTip);
        }

        private void PresentVillageLine(VillageNpcInteractable site, string text, bool openService, bool celebrate)
        {
            speakingSite=site;
            conversationAngle = VillageFraming.Choose(pet.transform.localPosition, site.Feet, yaw);
            openServiceAfterGreeting=openService;
            greetingTime=openService ? 2.6f : 2.85f;
            site.Say(text, greetingTime, celebrate);
            pet.Segments.Greet();
            pet.Animator.Nod();
            var symbol = celebrate || site.Role == VillageRole.Mayor ? PetCareEffects.Symbol.Heart :
                site.Role == VillageRole.Captain ? PetCareEffects.Symbol.Alert :
                site.Role == VillageRole.Tailor ? PetCareEffects.Symbol.Spark : PetCareEffects.Symbol.Note;
            effects.Emit(celebrate ? PetCareEffects.Symbol.Heart : PetCareEffects.Symbol.Note, BubbleAnchorPosition, view);
            effects.Emit(symbol, site.transform.position+Vector3.up*1.38f, view, .38f);
            AtelierAudio.Current?.Dialogue(openService);
        }

        private void ReadInput()
        {
            Vector2 mouse = Input.mousePosition;
            if (InteractionBusy || BirthScreen.PointerOverUi)
            {
                touch.Clear();
                return;
            }
            if (Input.GetMouseButtonDown(0))
            {
                StopRoutine();
                touch.Press(mouse, PetUnderScreenPoint(mouse));
                initialYaw = orbitTarget.x; initialElevation = orbitTarget.y;
            }
            if (touch.Pressed && Input.GetMouseButton(0))
            {
                if (touch.Move(mouse, PetUnderScreenPoint(mouse)))
                {
                    touch.Clear();
                    CareRequested?.Invoke("pet");
                    return;
                }
                if (touch.Orbiting)
                {
                    var delta = touch.Delta;
                    orbitTarget.x = Mathf.Clamp(initialYaw-delta.x*.006f,Zone=="yard" ? -1.3f : -.08f,Zone=="yard" ? 1.45f : 1.12f);
                    orbitTarget.y = Mathf.Clamp(initialElevation-delta.y*.004f,.22f,.95f);
                }
            }
            if (Input.GetMouseButtonUp(0) && touch.Pressed)
            {
                if (touch.Release(PetUnderScreenPoint(mouse), out bool floorClick)) CareRequested?.Invoke("pet");
                else if (floorClick) Pick(mouse);
            }
            zoom = Mathf.Clamp(zoom*Mathf.Exp(Input.mouseScrollDelta.y*.13f),.78f,1.75f);
        }

        private static Vector2 HeldDirection()
        {
            var key = Vector2.zero;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) key.x--;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) key.x++;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) key.y--;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) key.y++;
            return key.normalized;
        }

        private void EndManualMovement()
        {
            manualVelocity = manualAcceleration = Vector3.zero;
            if (!manualController || !manualController.enabled) return;
            manualController.enabled = false;
            SavePosition();
        }

        internal static Vector3 ManualDisplacement(ref Vector3 speed, ref Vector3 acceleration,
                                                   Vector3 target, float maxSpeed, float dt)
        {
            if (dt <= 0f) return Vector3.zero;
            bool releasing = target == Vector3.zero;
            float smoothTime = releasing ? .10f : .08f;
            float stopSpeed = .001f * maxSpeed;
            float stopAcceleration = 2f * stopSpeed / smoothTime;
            // Sample the velocity curve even on long frames, then move the controller once.
            int samples = Mathf.Max(1, Mathf.CeilToInt(dt * 240f));
            float step = dt / samples;
            var distance = Vector3.zero;
            for (int i = 0; i < samples; i++)
            {
                var previous = speed;
                speed = Vector3.SmoothDamp(previous, target, ref acceleration, smoothTime, Mathf.Infinity, step);
                distance += (previous + speed) * (.5f * step);
                // A critically damped release approaches zero asymptotically. Check its
                // derivative too so reversing through zero doesn't end a moving gesture.
                if (releasing && speed.sqrMagnitude <= stopSpeed * stopSpeed &&
                    acceleration.sqrMagnitude <= stopAcceleration * stopAcceleration)
                {
                    speed = acceleration = Vector3.zero;
                    break;
                }
            }
            return distance;
        }

        internal bool StepManualMovement(Vector2 keys, float dt, out Vector3 velocity)
        {
            velocity = Vector3.zero;
            if (desktop || ActivityBlocked || HousingEditing || InteractionBusy || CanUseMovementKeys?.Invoke() == false)
            {
                EndManualMovement();
                return false;
            }
            if (keys == Vector2.zero && (!manualController || !manualController.enabled)) return false;
            StopRoutine();
            var scene = Zone == "yard" ? yard : room;
            if (!manualController || manualController.gameObject != pet.gameObject)
            {
                manualController = pet.gameObject.AddComponent<CharacterController>();
                manualController.radius = BodyMargin;
                manualController.height = .8f;
                manualController.center = Vector3.up * .4f;
                manualController.skinWidth = .01f;
                manualController.stepOffset = .12f;
                manualController.minMoveDistance = 0;
                manualController.enabled = false;
            }
            if (!manualController.enabled)
            {
                destinationSite=speakingSite=null;
                route.Clear();
                entering = false;
                marker.SetActive(false);
                manualController.enabled = true;
                headingToDesk = false;
                if (!Visiting) scene.IgnoreSampledFloors(manualController);
            }
            idleSeconds = 0;
            float movementYaw=yaw+conversationTurn*Mathf.Deg2Rad;
            float c = Mathf.Cos(movementYaw), s = Mathf.Sin(movementYaw);
            var direction = new Vector2(c*keys.x + s*keys.y, c*keys.y - s*keys.x);
            var delta = ManualDisplacement(ref manualVelocity, ref manualAcceleration,
                Place(direction * pet.Speed, 0), pet.Speed, dt);
            var target = Paths.Slide(location, new Vector2(delta.x, -delta.z));
            var normal = Vector3.up;
            var ground = Visiting ? Place(target,AnnexFloor(target)) : scene.SampleFloor(Place(target, Paths.Height(target)), out normal);
            Vector2 previous = location;
            manualController.Move(transform.TransformPoint(ground) - pet.transform.position);
            var actual = pet.transform.localPosition;
            location = new Vector2(actual.x, -actual.z);
            pet.SetGroundNormal(normal);
            if (dt > 0) velocity = Place((location - previous) / dt, 0);
            dirty |= location != previous;
            if (keys == Vector2.zero && manualVelocity == Vector3.zero && manualAcceleration == Vector3.zero)
                EndManualMovement();
            else if (Time.unscaledTime-checkpointTime >= 2) SavePosition();
            return true;
        }

        internal Func<float> LightingHour = () => (float)DateTime.Now.TimeOfDay.TotalHours;
        private static readonly float[] PreviewHours = { 7f, 12f, 18.25f, 23f };
        private int previewHour = -1;
        private float nextLightUpdate, lightTransition = -1f;
        private AtelierWorldTheme environment, previousLight;
        internal AtelierWorldTheme EnvironmentSample => environment;
        internal bool ChangingLight => lightTransition >= 0;
        internal bool PreviewingHour => previewHour >= 0;

        internal void CycleDaylight()
        {
            previewHour = previewHour < PreviewHours.Length - 1 ? previewHour + 1 : -1;
            BeginLightTransition();
            RefreshDaylight();
        }

        private void BeginLightTransition()
        {
            previousLight = environment;
            lightTransition = Time.unscaledTime;
        }

        private void RefreshDaylight()
        {
            string id = NotebookTheme.Current.Id;
            float hour = AtelierWorldTheme.Hour(id, LightingHour(), previewHour < 0 ? -1 : PreviewHours[previewHour]);
            var target = AtelierWorldTheme.At(id, AtelierDaylight.At(hour), PreviewingHour);
            float t = ChangingLight ? (Time.unscaledTime - lightTransition) / .85f : 1f;
            environment = AtelierWorldTheme.Blend(previousLight, target, t);
            visuals.ApplyTheme(environment);
            sky.ApplyTheme(environment);
            if (village) village.ApplyTheme(environment);
            if (yard) yard.Themes.ApplyTheme(environment, view);
            if (t >= 1) lightTransition = -1;
            nextLightUpdate = Time.unscaledTime + (ChangingLight ? 0 : .5f);
        }

        private void Update()
        {
            if (!pet || Zone == null) return;
            if (!desktop && Application.isFocused && Input.GetKeyDown(KeyCode.F6) &&
                (PhotoActive || (!HousingEditing && !ActivityBlocked && !VillageConversationBusy &&
                    (CanUseMovementKeys?.Invoke() ?? true))))
                CycleDaylight();
            if (Time.unscaledTime >= nextLightUpdate) RefreshDaylight();
            // Furniture and its ParticleSystem must advance on the same simulation clock.
            AnimateHousing(Mathf.Min(Time.deltaTime, .1f));
            if (Routine != Habit.None && (!Application.isFocused || ActivityBlocked || !SelfDirected ||
                CanWander?.Invoke() != true || Input.mouseScrollDelta.y != 0)) StopRoutine();
            if (UpdatePhotoCapture()) return;
            if (evolution != null) { AdvanceEvolution(); return; }
            if (WorkPose.Length > 0) { StepSpecWork(Mathf.Min(Time.unscaledDeltaTime, .1f)); return; }
            float dt = Mathf.Min(Time.deltaTime,.12f);
            juice.Advance(dt); chatCloseup=Mathf.Max(0,chatCloseup-dt);
            bool available = !HousingEditing && !ActivityBlocked && !InteractionBusy && (CanUseMovementKeys?.Invoke() ?? true);
            TickAnnex(dt,available);
            TickTrail(dt,available);
            if (available && pendingCoinReward)
            {
                pendingCoinReward=false;
                effects.Emit(PetCareEffects.Symbol.Coin, BubbleAnchorPosition, view, -.36f);
                effects.Emit(PetCareEffects.Symbol.Coin, BubbleAnchorPosition, view, 0, .13f);
                effects.Emit(PetCareEffects.Symbol.Coin, BubbleAnchorPosition, view, .36f, .26f);
            }
            if (!desktop && Zone=="yard" && village)
            {
                if (available && !speakingSite && !destinationSite && pendingFarewell.HasValue)
                {
                    var site = village.Targets[(int)pendingFarewell.Value];
                    if (afterFarewell == null) pendingFarewell = null;
                    if ((site.Position-location).sqrMagnitude <= 9.01f)
                    {
                        StopWalking();
                        PresentVillageLine(site, site.Farewell(visitCompleted), false, visitCompleted);
                    }
                    else FinishFarewell();
                }
                village.Tick(dt,location,view,available);
                if (!available) destinationSite=speakingSite=null;
                if (available && Application.isFocused && Input.GetKeyDown(KeyCode.F)) TalkToNearest();
                if (destinationSite && route.Count==0) BeginGreeting(destinationSite);
                if (speakingSite)
                {
                    if (!openServiceAfterGreeting && afterFarewell==null && Application.isFocused &&
                        Input.GetMouseButtonUp(0) && !BirthScreen.PointerOverUi)
                    {
                        var clicked=village.Pick(view.ScreenPointToRay(Input.mousePosition));
                        if (clicked) Visit(clicked);
                        if (!speakingSite) return;
                    }
                    var delta=speakingSite.Position-location;
                    pet.Animator.Face(Place(delta,0),dt);
                    pet.Pose(dt,Vector3.zero); CameraPose(); effects.Step(dt,view);
                    greetingTime-=dt;
                    if (greetingTime<=0)
                    {
                        var role=speakingSite.Role; speakingSite=null;
                        if(openServiceAfterGreeting)
                        {
                            VillageRequested?.Invoke(role);
                            if (ActivityBlocked) VillageFarewell(role, false);
                        }
                        else FinishFarewell();
                    }
                    return;
                }
            }
            if (HousingEditing) { UpdateHousing(); pet.Pose(dt, Vector3.zero, view); return; }
            if (activityPaused) { pet.Pose(dt, Vector3.zero, view); return; }
            var velocity = Vector3.zero;
            if (!desktop)
            {
                ReadInput();
                if (speakingSite || activityPaused) return;
                if (!Application.isFocused) EndManualMovement();
                else if (!StepManualMovement(HeldDirection(), Time.deltaTime, out velocity)) WanderWhenIdle(dt);
            }
            CameraPose();
            if (desktop && !InteractionBusy && route.Count == 0)
                velocity = Vector3.right * (desktopSpeed / DesktopPixelsPerUnit);
            if (route.Count > 0)
            {
                Vector2 target = route[0], direction = target-location;
                var previous = location;
                if (direction.sqrMagnitude > .000001f)
                {
                    float wanted = -Mathf.Atan2(direction.x,direction.y)*Mathf.Rad2Deg;
                    float delta = Mathf.DeltaAngle(pet.Animator.FacingYaw,wanted);
                    float pace = carePhase == CarePhase.Approach ? Mathf.Max(.85f, pet.Speed) : pet.Speed;
                    float speed = pace * Mathf.Max(.13f,Mathf.Cos(delta*Mathf.Deg2Rad));
                    location = Vector2.MoveTowards(location,target,speed*dt);
                    if (dt > 0) velocity = Place((location - previous) / dt, 0);
                    PlacePet();
                }
                if (!desktop) dirty = true;
                if ((target-location).sqrMagnitude < .000001f)
                {
                    route.RemoveAt(0);
                    if (route.Count == 0)
                    {
                        marker.SetActive(false);
                        if (entering)
                        {
                            if (Visiting) ReturnFromAnnex();
                            else if (Zone == "yard") Enter("room",roomPaths.Spawn,true);
                            else Enter("yard",new Vector2(-2.53f,1.26f),true);
                            return;
                        }
                        else SavePosition();
                    }
                }
                if (Time.unscaledTime-checkpointTime >= 2) SavePosition();
            }
            StepCare(dt);
            float previousStride = pet.Animator.StridePhase;
            pet.Pose(dt,velocity, InteractionBusy ? null : view);
            if (!desktop && !pet.Hovers && pet.Animator.StridePhase < previousStride && velocity.sqrMagnitude > .0001f)
                AtelierAudio.Current?.Footstep(Paths.FootstepSurface(location));
            effects.Step(dt, view);
        }

        private void FinishFarewell()
        {
            var next=afterFarewell;
            pendingFarewell=null;
            afterFarewell=null;
            next?.Invoke();
        }

        private void SavePosition()
        {
            if (desktop || Visiting || !dirty || Zone == null || WorkPose.Length > 0) return;
            dirty = false;
            checkpointTime = Time.unscaledTime;
            save?.Invoke(Zone,location.x,location.y);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus) { StopRoutine(); EndManualMovement(); CancelHousingSelection(); touch.Clear(); SavePosition(); }
        }

        private void OnApplicationQuit()
        {
            SavePosition();
            GameBridge.FlushPositions();
        }
        private void OnDisable()
        {
            ExitPhotoMode();
            EndManualMovement();
            EndHousingEdit();
            EndEvolution();
            if (desktop) ExitDesktop();
            CancelCare();
            touch.Clear();
            if (effects) effects.Clear();
            SavePosition();
        }

        private void OnDestroy()
        {
            ClearAnnex();
            EndTrail();
            readingSet?.Dispose();
            workProps?.Dispose();
            DisposeHousing();
            if (desktopPaperPaint) Destroy(desktopPaperPaint);
            if (desktopPaperMesh) Destroy(desktopPaperMesh);
            if (markerPaint) Destroy(markerPaint);
            if (markerMesh) Destroy(markerMesh);
        }

        public static Texture2D CreatePreview(string recipeJson, Texture2D portrait, string species = null)
        {
            using var studio = new GrowthTurntable();
            var previous = RenderTexture.active;
            var resolved = RenderTexture.GetTemporary(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                Graphics.Blit(studio.Render(recipeJson, species, 1, null, 0f), resolved);
                RenderTexture.active = resolved;
                var image = new Texture2D(512, 512, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                image.Apply(false);
                return image;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(resolved);
            }
        }
    }
}
