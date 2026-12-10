using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    [DefaultExecutionOrder(-100)]
    public sealed class HideoutWorld : MonoBehaviour
    {
        private const int PreviewLayer = 30;
        private Camera view;
        private Light sun;
        private Transform stage;
        private Scenery yard, room;
        private RecipeBuddy pet;
        private Texture2D drawing;
        private Material bookPaper, markerPaint, shadowPaint;
        private Texture2D shadowTexture;
        private Transform contact;
        private GameObject marker;
        private Mesh markerMesh;
        private readonly List<Vector2> route = new List<Vector2>();
        private Vector2 location, press;
        private float yaw, elevation, zoom, initialYaw, initialElevation, checkpointTime;
        private bool pressed, dragging, entering, dirty;
        private Action<string,float,float> save;
        public string Zone { get; private set; }
#if UNITY_STANDALONE_WIN
        // The isolated player smoke runner uses a projected, reachable floor point for a real mouse click.
        public Vector2 CurrentPosition => location;
        public bool TryGetWalkProbePoint(out Vector2 screen)
        {
            screen = default;
            if (!view || Zone == null || route.Count != 0) return false;
            var scene = Zone == "yard" ? yard : room;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * .25f;
                Vector2 target = location + 1.45f * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                if (!Paths.Walkable(target)) continue;
                Vector3 pixel = view.WorldToScreenPoint(Place(target, 0f));
                if (pixel.z <= 0 || pixel.x < Screen.width * .14f || pixel.x > Screen.width * .86f ||
                    pixel.y < Screen.height * .16f || pixel.y > Screen.height * .80f) continue;
                if (scene.DoorBounds.IntersectRay(view.ScreenPointToRay(pixel)) || Paths.Route(location, target) == null) continue;
                screen = new Vector2(pixel.x, pixel.y);
                return true;
            }
            return false;
        }
#endif
        private HideoutPaths Paths => Zone == "yard" ? HideoutPaths.Yard : HideoutPaths.Room;
        private static Vector3 Place(Vector2 at, float height) => new Vector3(at.x,height,-at.y);

        public void Open(string recipeJson, Texture2D portrait, string zone, float x, float z,
                         Action<string,float,float> onPosition)
        {
            var next = new GameObject("버디").AddComponent<RecipeBuddy>();
            next.transform.SetParent(transform,false);
            try { next.Build(recipeJson,0); }
            catch { next.gameObject.SetActive(false); Destroy(next.gameObject); throw; }
            if (pet) { pet.gameObject.SetActive(false); Destroy(pet.gameObject); }
            pet = next;
            drawing = portrait;
            save = onPosition;
            if (!view) PrepareStage();
            Enter(zone == "room" ? "room" : "yard",new Vector2(x,z),false);
            if (room) room.SetPortrait(drawing);
        }

        private void PrepareStage()
        {
            view = new GameObject("오두막 카메라").AddComponent<Camera>();
            view.transform.SetParent(transform,false);
            view.tag = "MainCamera";
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.93f,.9f,.805f);
            view.orthographic = true;
            view.nearClipPlane = .1f; view.farClipPlane = 150;
            view.allowHDR = false;
            view.cullingMask = ~(1 << PreviewLayer);
            sun = MakeSun(transform,~(1 << PreviewLayer));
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
            contact = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            contact.name = "버디의 그림자";
            contact.SetParent(transform,false);
            contact.localRotation = Quaternion.Euler(90,0,0);
            contact.localScale = new Vector3(1.27f,1.03f,1);
            Destroy(contact.GetComponent<Collider>());
            var shadow = contact.GetComponent<MeshRenderer>();
            shadow.shadowCastingMode = ShadowCastingMode.Off;
            shadow.receiveShadows = false;
            shadowTexture = new Texture2D(48,48,TextureFormat.RGBA32,true);
            var pixels = new Color32[48*48];
            for (int y = 0; y < 48; y++)
                for (int x = 0; x < 48; x++)
                {
                    float radius = new Vector2(x-23.5f,y-23.5f).magnitude/24;
                    float fade = 1-Mathf.SmoothStep(0,1,Mathf.Clamp01(radius));
                    pixels[48*y+x] = new Color32(67,48,34,(byte)(fade*91));
                }
            shadowTexture.SetPixels32(pixels); shadowTexture.Apply(true,true);
            shadowPaint = Scenery.Paint();
            shadowPaint.mainTexture = shadowTexture;
            Scenery.Transparent(shadowPaint);
            shadowPaint.renderQueue = (int)RenderQueue.Transparent+1;
            shadow.sharedMaterial = shadowPaint;
        }

        private static Light MakeSun(Transform parent,int mask)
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
            Zone = zone;
            route.Clear(); entering = false; marker.SetActive(false);
            location = Paths.Walkable(at) ? at : Paths.Spawn;
            pet.transform.localPosition = Place(location,Paths.Height(location)+.045f);
            contact.localPosition = Place(location,Paths.Height(location)+.068f);
            pet.transform.localRotation = Quaternion.Euler(0,outside ? -14 : -35,0);
            stage.localPosition = Vector3.up*(outside ? -.94f : -.63f);
            bookPaper.SetFloat("_Room",outside ? 0 : 1);
            var towardSun = outside ? new Vector3(-8,15,-9) : new Vector3(3,10,-7);
            sun.transform.rotation = Quaternion.LookRotation(-towardSun,Vector3.up);
            yaw = outside ? .39f : .42f; elevation = outside ? .48f : .53f; zoom = 1;
            CameraPose();
            dirty = persist || location != at;
            SavePosition();
        }

        private void CameraPose()
        {
            bool outside = Zone == "yard";
            var focus = outside ? new Vector3(0,1.23f,0) : new Vector3(-.1f,1.36f,.12f);
            float width = outside ? 8.9f : 5.96f;
            view.orthographicSize = Mathf.Max(outside ? 6.65f : 4.75f,width/Mathf.Max(.25f,view.aspect))/zoom;
            var offset = new Vector3(Mathf.Sin(yaw)*Mathf.Cos(elevation),Mathf.Sin(elevation),-Mathf.Cos(yaw)*Mathf.Cos(elevation));
            view.transform.position = focus + offset*27;
            view.transform.LookAt(focus);
        }

        public void UseDoor()
        {
            if (pet && Zone != null) Go(Paths.Door,true);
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
            bool overHud = BirthScreen.PointerOverUi;
            if (Input.GetMouseButtonDown(0) && !overHud)
            {
                pressed = true; dragging = false; press = mouse;
                initialYaw = yaw; initialElevation = elevation;
            }
            if (pressed && Input.GetMouseButton(0))
            {
                var delta = mouse-press;
                if (delta.sqrMagnitude > 36) dragging = true;
                if (dragging)
                {
                    yaw = Mathf.Clamp(initialYaw-delta.x*.006f,Zone=="yard" ? -1.3f : -.08f,Zone=="yard" ? 1.45f : 1.12f);
                    elevation = Mathf.Clamp(initialElevation-delta.y*.004f,.22f,.95f);
                }
            }
            if (Input.GetMouseButtonUp(0) && pressed)
            {
                pressed = false;
                if (!dragging && !overHud) Pick(mouse);
            }
            if (!overHud)
                zoom = Mathf.Clamp(zoom*Mathf.Exp(Input.mouseScrollDelta.y*.13f),.78f,1.75f);
            Vector2 key = Vector2.zero;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) key.x--;
            if (Input.GetKeyDown(KeyCode.RightArrow)) key.x++;
            if (Input.GetKeyDown(KeyCode.UpArrow)) key.y--;
            if (Input.GetKeyDown(KeyCode.DownArrow)) key.y++;
            if (key != Vector2.zero && !overHud)
                Go(location + .7f*new Vector2(key.x*Mathf.Cos(yaw)+key.y*Mathf.Sin(yaw),key.y*Mathf.Cos(yaw)-key.x*Mathf.Sin(yaw)),false);
        }

        private void Update()
        {
            if (!pet || Zone == null) return;
            float dt = Mathf.Min(Time.deltaTime,.12f);
            ReadInput();
            CameraPose();
            float speed = 0;
            if (route.Count > 0)
            {
                Vector2 target = route[0], direction = target-location;
                if (direction.sqrMagnitude > .000001f)
                {
                    float wanted = -Mathf.Atan2(direction.x,direction.y)*Mathf.Rad2Deg;
                    float delta = Mathf.DeltaAngle(pet.transform.eulerAngles.y,wanted);
                    float turn = Mathf.MoveTowardsAngle(pet.transform.eulerAngles.y,wanted,dt*510);
                    pet.transform.rotation = Quaternion.Euler(0,turn,0);
                    speed = pet.Speed * Mathf.Max(.13f,Mathf.Cos(delta*Mathf.Deg2Rad));
                }
                location = Vector2.MoveTowards(location,target,speed*dt);
                pet.transform.localPosition = Place(location,Paths.Height(location)+.045f);
                contact.localPosition = Place(location,Paths.Height(location)+.068f);
                dirty = true;
                if ((target-location).sqrMagnitude < .000001f)
                {
                    route.RemoveAt(0);
                    if (route.Count == 0)
                    {
                        marker.SetActive(false);
                        if (entering)
                        {
                            if (Zone == "yard") Enter("room",HideoutPaths.Room.Spawn,true);
                            else Enter("yard",new Vector2(-2.53f,1.26f),true);
                        }
                        else SavePosition();
                    }
                }
                if (Time.unscaledTime-checkpointTime >= 2) SavePosition();
            }
            pet.Pose(dt,speed);
        }

        private void SavePosition()
        {
            if (!dirty || Zone == null) return;
            dirty = false;
            checkpointTime = Time.unscaledTime;
            save?.Invoke(Zone,location.x,location.y);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus) { pressed = false; SavePosition(); }
        }

        private void OnApplicationQuit()
        {
            SavePosition();
            GameBridge.FlushPositions();
        }
        private void OnDisable() => SavePosition();

        private void OnDestroy()
        {
            if (bookPaper) Destroy(bookPaper);
            if (markerPaint) Destroy(markerPaint);
            if (markerMesh) Destroy(markerMesh);
            if (shadowPaint) Destroy(shadowPaint);
            if (shadowTexture) Destroy(shadowTexture);
        }

        public static Texture2D CreatePreview(string recipeJson, Texture2D portrait)
        {
            var root = new GameObject("도안 미리보기");
            var previous = RenderTexture.active;
            RenderTexture target = null, resolved = null;
            try
            {
                root.transform.position = new Vector3(300,0,200);
                var buddy = root.AddComponent<RecipeBuddy>();
                buddy.Build(recipeJson,PreviewLayer);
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
