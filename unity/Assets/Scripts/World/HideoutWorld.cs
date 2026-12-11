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
        private Transform stage;
        private Scenery yard, room;
        private RecipeBuddy pet;
        private string[] equipmentIds;
        private Texture2D drawing;
        private Material bookPaper, markerPaint;
        private GameObject marker;
        private Mesh markerMesh;
        private readonly List<Vector2> route = new List<Vector2>();
        private readonly PetTouchInteraction touch = new PetTouchInteraction();
        private Vector2 location, mealLocation;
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
        public Func<bool> CanWander { private get; set; }
        public bool InteractionBusy => carePhase != CarePhase.None;
        internal void Greet() { if (pet) pet.Segments.Greet(); }
        public Camera ViewCamera => view;
        public Transform BuddyAnchor => pet ? pet.transform : null;
        public Vector3 BubbleAnchorPosition => pet ? pet.transform.position + Vector3.up * (pet.BodyHeight + .1f + pet.Animator.HeightAboveGround) : transform.position;
        public bool PetUnderScreenPoint(Vector2 pixel) => pet && view && pet.HitBy(view.ScreenPointToRay(pixel), desktop);
#if UNITY_STANDALONE_WIN
        // The isolated player smoke runner uses a projected, reachable floor point for a real mouse click.
        public Vector2 CurrentPosition => location;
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
            pixel = view.WorldToScreenPoint(room.MemoryFrame.WorldCenter);
            return true;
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
        private HideoutPaths Paths => Zone == "yard" ? yardPaths : roomPaths;
        private static Vector3 Place(Vector2 at, float height) => new Vector3(at.x,height,-at.y);

        public void Open(string recipeJson, Texture2D portrait, string zone, float x, float z,
                         Action<string,float,float> onPosition, string species = null, int growthStage = 1,
                         string growthElement = null, string[] equippedIds = null)
        {
            EndEvolution();
            var next = RecipeBuddy.Spawn(transform, recipeJson, species, 0, true, growthStage, growthElement);
            if (desktop) ExitDesktop();
            CancelCare();
            SavePosition();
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
            effects = new GameObject("버디의 감정").AddComponent<PetCareEffects>();
            effects.transform.SetParent(transform, false);
            view = new GameObject("오두막 카메라").AddComponent<Camera>();
            view.transform.SetParent(transform,false);
            view.tag = "MainCamera";
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.93f,.9f,.805f);
            view.orthographic = true;
            view.nearClipPlane = .1f; view.farClipPlane = 150;
            view.allowHDR = false;
            view.cullingMask = ~((1 << PreviewLayer) | (1 << 28));
            sun = MakeSun(transform, view.cullingMask);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .68f;
            sun.shadowBias = .035f; sun.shadowNormalBias = .12f;
            sun.shadowResolution = LightShadowResolution.High;

            stage = GameObject.CreatePrimitive(PrimitiveType.Plane).transform;
            stage.name = "공책 배경";
            stage.SetParent(transform,false);
            stage.localScale = Vector3.one*75;
            Destroy(stage.GetComponent<Collider>());
            bookPaper = new Material(Resources.Load<Shader>("Hideout/Backdrop"));
            var floor = stage.GetComponent<MeshRenderer>();
            floor.sharedMaterial = bookPaper;
            floor.shadowCastingMode = ShadowCastingMode.Off;
            marker = new GameObject("목적지");
            marker.transform.SetParent(transform,false);
            markerMesh = MakeRing();
            marker.AddComponent<MeshFilter>().sharedMesh = markerMesh;
            markerPaint = Scenery.Paint();
            var ring = marker.AddComponent<MeshRenderer>();
            ring.sharedMaterial = markerPaint; ring.shadowCastingMode = ShadowCastingMode.Off;
            marker.SetActive(false);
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
            if (room) room.gameObject.SetActive(!outside);
            EndHousingEdit();
            Zone = zone;
            RenderHousing();
            route.Clear(); entering = false; marker.SetActive(false);
            location = Paths.Walkable(at) ? at : Paths.Spawn;
            PlacePet();
            pet.Animator.ResetFacing(outside ? -14 : -35);
            pet.Pose(0, Vector3.zero);
            stage.localPosition = Vector3.up*(outside ? -.94f : -.63f);
            bookPaper.SetFloat("_Room",outside ? 0 : 1);
            var towardSun = outside ? new Vector3(-8,15,-9) : new Vector3(3,10,-7);
            sun.transform.rotation = Quaternion.LookRotation(-towardSun,Vector3.up);
            yaw = outside ? .39f : .42f; elevation = outside ? .48f : .53f; zoom = 1;
            CameraPose();
            dirty = persist || location != at;
            SavePosition();
        }

        private void PlacePet()
        {
            if (desktop) { pet.SetGround(Place(location, 0), Vector3.up); return; }
            var scene = Zone == "yard" ? yard : room;
            var ground = scene.SampleFloor(Place(location, Paths.Height(location)), out var normal);
            pet.SetGround(ground, normal);
        }

        private void CameraPose()
        {
            if (desktop) { DesktopCameraPose(); return; }
            bool outside = Zone == "yard";
            var focus = outside ? new Vector3(0,1.23f,0) : new Vector3(-.1f,1.36f,.12f);
            float width = outside ? 8.9f : 5.96f;
            view.orthographicSize = Mathf.Max(outside ? 6.65f : 4.75f,width/Mathf.Max(.25f,view.aspect))/zoom;
            var offset = new Vector3(Mathf.Sin(yaw)*Mathf.Cos(elevation),Mathf.Sin(elevation),-Mathf.Cos(yaw)*Mathf.Cos(elevation));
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
                Vector3 ground = Place(mealLocation, 0);
                if (!desktop)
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
                food.TakeBites(performTime / performDuration);
            }
            if (performTime >= nextSymbol)
            {
                var symbol = PetCareEffects.Symbol.Heart;
                if (careAction == "sleep") symbol = PetCareEffects.Symbol.Sleep;
                else if (careAction == "play" || (food && symbolsEmitted % 2 == 1)) symbol = PetCareEffects.Symbol.Note;
                effects.Emit(symbol, BubbleAnchorPosition, view);
                nextSymbol = performTime + .48f;
                symbolsEmitted++;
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
            bool happy = accepted && careAction != "sleep";
            EndCare();
            if (happy)
            {
                pet.Animator.PlayHappyBounce();
                effects.Emit(PetCareEffects.Symbol.Heart, BubbleAnchorPosition, view);
            }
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

        public void TalkReaction()
        {
            if (HousingEditing || ActivityBlocked || !isActiveAndEnabled || !pet || InteractionBusy) return;
            pet.Animator.Listen();
        }

        private void Go(Vector2 end,bool throughDoor)
        {
            var next = Paths.Route(location,end);
            if (next == null || next.Count == 0) return;
            route.Clear(); route.AddRange(next);
            entering = throughDoor;
            marker.transform.localPosition = Place(end,Paths.Height(end)+.09f);
            marker.SetActive(true);
        }

        private void Pick(Vector2 pixel)
        {
            var ray = view.ScreenPointToRay(pixel);
            var scene = Zone == "yard" ? yard : room;
            if (scene.MemoryFrame && scene.MemoryFrame.Contains(ray)) { MemoryRequested?.Invoke(); return; }
            if (scene.DoorBounds.IntersectRay(ray)) { UseDoor(); return; }
            var floor = new Plane(Vector3.up,Vector3.zero);
            if (floor.Raycast(ray,out float distance))
            {
                var p = ray.GetPoint(distance);
                Go(new Vector2(p.x,-p.z),false);
            }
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
                touch.Press(mouse, PetUnderScreenPoint(mouse));
                initialYaw = yaw; initialElevation = elevation;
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
                    yaw = Mathf.Clamp(initialYaw-delta.x*.006f,Zone=="yard" ? -1.3f : -.08f,Zone=="yard" ? 1.45f : 1.12f);
                    elevation = Mathf.Clamp(initialElevation-delta.y*.004f,.22f,.95f);
                }
            }
            if (Input.GetMouseButtonUp(0) && touch.Pressed)
            {
                if (touch.Release(PetUnderScreenPoint(mouse), out bool floorClick)) CareRequested?.Invoke("pet");
                else if (floorClick) Pick(mouse);
            }
            zoom = Mathf.Clamp(zoom*Mathf.Exp(Input.mouseScrollDelta.y*.13f),.78f,1.75f);
            Vector2 key = Vector2.zero;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) key.x--;
            if (Input.GetKeyDown(KeyCode.RightArrow)) key.x++;
            if (Input.GetKeyDown(KeyCode.UpArrow)) key.y--;
            if (Input.GetKeyDown(KeyCode.DownArrow)) key.y++;
            if (key != Vector2.zero && !InteractionBusy)
                Go(location + .7f*new Vector2(key.x*Mathf.Cos(yaw)+key.y*Mathf.Sin(yaw),key.y*Mathf.Cos(yaw)-key.x*Mathf.Sin(yaw)),false);
        }

        private void Update()
        {
            if (!pet || Zone == null) return;
            if (evolution != null) { AdvanceEvolution(); return; }
            float dt = Mathf.Min(Time.deltaTime,.12f);
            if (HousingEditing) { UpdateHousing(); pet.Pose(dt, Vector3.zero, view); return; }
            if (activityPaused) { pet.Pose(dt, Vector3.zero, view); return; }
            if (!desktop)
            {
                ReadInput();
                WanderWhenIdle(dt);
            }
            CameraPose();
            var velocity = Vector3.zero;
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
                            if (Zone == "yard") Enter("room",roomPaths.Spawn,true);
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
                AtelierAudio.Current?.Footstep();
            effects.Step(dt, view);
        }

        private void WanderWhenIdle(float dt)
        {
            if (route.Count > 0 || InteractionBusy || touch.Pressed || !Application.isFocused || CanWander?.Invoke() != true)
            {
                idleSeconds = 0;
                return;
            }
            idleSeconds += dt;
            if (idleSeconds < 15f) return;
            idleSeconds = 0;
            // Short, unobstructed segments keep the buddy inside the current zone.
            float angle = UnityEngine.Random.value * Mathf.PI * 2;
            for (int i = 0; i < 8; i++, angle += Mathf.PI * .25f)
            {
                Vector2 target = location + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 1.35f;
                if ((target - Paths.Door).sqrMagnitude < .55f || !Paths.Visible(location, target)) continue;
                route.Add(target);
                return;
            }
        }

        private void SavePosition()
        {
            if (desktop || !dirty || Zone == null) return;
            dirty = false;
            checkpointTime = Time.unscaledTime;
            save?.Invoke(Zone,location.x,location.y);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus) { CancelHousingSelection(); touch.Clear(); SavePosition(); }
        }

        private void OnApplicationQuit()
        {
            SavePosition();
            GameBridge.FlushPositions();
        }
        private void OnDisable()
        {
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
            DisposeHousing();
            if (bookPaper) Destroy(bookPaper);
            if (markerPaint) Destroy(markerPaint);
            if (markerMesh) Destroy(markerMesh);
        }

        public static Texture2D CreatePreview(string recipeJson, Texture2D portrait, string species = null)
        {
            var root = new GameObject("도안 미리보기");
            var previous = RenderTexture.active;
            RenderTexture target = null, resolved = null;
            try
            {
                root.transform.position = new Vector3(300,0,200);
                RecipeBuddy.Spawn(root.transform, recipeJson, species, PreviewLayer, false);
                var renderers = root.GetComponentsInChildren<MeshRenderer>();
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                var camera = new GameObject("도안 카메라").AddComponent<Camera>();
                camera.transform.SetParent(root.transform,false);
                camera.enabled = false; camera.orthographic = true; camera.aspect = 1;
                camera.cullingMask = 1 << PreviewLayer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.allowHDR = false;
                // The preview favors the drawn face, with a little depth visible.
                camera.transform.position = bounds.center + new Vector3(1.05f,.63f,-5);
                camera.transform.LookAt(bounds.center);
                var ext = bounds.extents;
                Vector3 right = camera.transform.right, up = camera.transform.up;
                float spanX = Mathf.Abs(right.x)*ext.x + Mathf.Abs(right.y)*ext.y + Mathf.Abs(right.z)*ext.z;
                float spanY = Mathf.Abs(up.x)*ext.x + Mathf.Abs(up.y)*ext.y + Mathf.Abs(up.z)*ext.z;
                camera.orthographicSize = Mathf.Max(.1f,spanX,spanY)*1.14f;
                var light = MakeSun(root.transform,1 << PreviewLayer);
                light.transform.rotation = Quaternion.LookRotation(new Vector3(.5f,-1,1));
                target = RenderTexture.GetTemporary(512,512,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
                camera.targetTexture = target;
                camera.Render();
                resolved = RenderTexture.GetTemporary(512,512,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                Graphics.Blit(target,resolved);
                RenderTexture.active = resolved;
                var image = new Texture2D(512,512,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,512,512),0,0); image.Apply(false);
                camera.targetTexture = null;
                return image;
            }
            finally
            {
                RenderTexture.active = previous;
                if (resolved) RenderTexture.ReleaseTemporary(resolved);
                if (target) RenderTexture.ReleaseTemporary(target);
                root.SetActive(false);
                Destroy(root);
            }
        }
    }
}
