using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    public sealed class GrowthTurntable : IDisposable
    {
        private const int Layer = HideoutWorld.PreviewLayer;
        private GameObject rig;
        private RecipeBuddy model;
        private Camera camera;
        private Light key, fill, rim;
        private readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
        private RenderTexture target;
        private Vector3 center;
        private float radius;
        private string recipeKey, speciesKey, elementKey;
        private int stageKey;
        private float angle = float.NaN;

        // The original sketch remains visible through exactly the same body generator as the home.
        public Texture Render(string recipe, string species, int stage, string element, float yaw, string[] equipment = null)
        {
            if (!rig) Prepare();
            if (!model || recipe != recipeKey || species != speciesKey || stage != stageKey || element != elementKey)
            {
                RecipeBuddy next = stage == 0
                    ? RecipeBuddy.SpawnAlbumEgg(rig.transform, EggRecipe(element), Layer, element)
                    : RecipeBuddy.Spawn(rig.transform, recipe, species, Layer, true, stage, element);
                if (model) { model.gameObject.SetActive(false); Object.Destroy(model.gameObject); }
                model = next;
                // Album poses are still. Orbit the camera so drag never advances the simulation.
                model.GetComponent<PetBlinkController>().enabled = false;
                recipeKey = recipe; speciesKey = species; stageKey = stage; elementKey = element;
                angle = float.NaN;
            }
            if (model.Equipment.Apply(stage == 0 ? null : equipment, Layer) || float.IsNaN(angle))
            {
                var bounds = model.VisibleBounds();
                center = bounds.center;
                float horizontal = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
                const float tilt = .18f;
                radius = Mathf.Max(horizontal, bounds.extents.y * Mathf.Cos(tilt) + horizontal * Mathf.Sin(tilt));
                angle = float.NaN;
            }
            yaw = Mathf.Repeat(yaw, 360f);
            if (angle == yaw && target.IsCreated()) return target;
            if (!target.IsCreated()) target.Create();
            var orbit = Quaternion.Euler(10.3f, yaw - 10f, 0f);
            camera.orthographicSize = Mathf.Max(.12f, radius) * 1.09f;
            float distance = radius * 2f + 3f;
            camera.farClipPlane = distance + radius * 2f + 2f;
            camera.transform.SetPositionAndRotation(center + orbit * Vector3.back * distance, orbit);
            key.transform.rotation = orbit * Quaternion.LookRotation(new Vector3(.55f, -.86f, .79f));
            float lampDistance = Mathf.Max(.45f, radius) * 2.7f;
            PlaceLamp(fill, orbit * new Vector3(.9f, .25f, -.6f), lampDistance, .68f);
            PlaceLamp(rim, orbit * new Vector3(.65f, .8f, .93f), lampDistance, 1.15f);
            var previousSun = RenderSettings.sun;
            try
            {
                key.enabled = fill.enabled = rim.enabled = true;
                RenderSettings.sun = key;
                RenderPipeline.SubmitRenderRequest(camera, request);
                angle = yaw;
            }
            finally
            {
                RenderSettings.sun = previousSun;
                key.enabled = fill.enabled = rim.enabled = false;
            }
            return target;
        }

        private void Prepare()
        {
            rig = new GameObject("성장 도감 촬영대");
            rig.transform.position = new Vector3(600f, 250f, 600f);
            camera = new GameObject("도감 카메라").AddComponent<Camera>();
            camera.transform.SetParent(rig.transform, false);
            camera.enabled = false;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.orthographic = true;
            camera.aspect = 1f;
            camera.nearClipPlane = .03f;
            camera.allowHDR = false;
            target = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) {
                name = "버디 360도 도감", antiAliasing = 2, filterMode = FilterMode.Bilinear
            };
            request.destination = target;
            key = HideoutWorld.MakeSun(rig.transform, 1 << Layer);
            key.color = new Color(1f, .92f, .82f);
            key.intensity = 1.28f;
            key.enabled = false;
            fill = StudioLamp("Fill", new Color(.87f, .92f, 1f));
            rim = StudioLamp("Rim", new Color(1f, .84f, .68f));
        }

        private Light StudioLamp(string name, Color color)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(rig.transform, false);
            lamp.enabled = false;
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.cullingMask = 1 << Layer;
            return lamp;
        }

        private void PlaceLamp(Light lamp, Vector3 offset, float distance, float energy)
        {
            lamp.transform.position = center + offset.normalized * distance;
            lamp.range = distance * 2.9f;
            lamp.intensity = energy * distance * distance;
        }

        private static string EggRecipe(string element)
        {
            const string egg = @"{""gait"":""biped"",""parts"":[
                {""name"":""알껍질"",""joint"":""body"",""shape"":""drop"",""p"":[0,0.78,0],""s"":[1.2,1.54,1.18],""color"":""#F8EACF""},
                {""name"":""큰 무늬"",""joint"":""body"",""shape"":""oval"",""p"":[0.19,0.63,0.52],""s"":[0.23,0.28,0.10],""color"":""#ACCENT""},
                {""name"":""작은 무늬"",""joint"":""body"",""shape"":""oval"",""p"":[-0.21,0.87,0.45],""s"":[0.16,0.19,0.15],""color"":""#ACCENT""},
                {""name"":""뒤 무늬"",""joint"":""body"",""shape"":""oval"",""p"":[-0.14,0.54,-0.52],""s"":[0.23,0.21,0.13],""color"":""#ACCENT""}]}";
            return egg.Replace("ACCENT", ColorUtility.ToHtmlStringRGB(RecipeBuddy.ElementTint(element)));
        }

        public void Dispose()
        {
            if (camera) camera.targetTexture = null;
            if (rig) { rig.SetActive(false); Object.Destroy(rig); }
            if (target) { target.Release(); Object.Destroy(target); }
            request.destination = null;
            rig = null; target = null; model = null; camera = null; key = fill = rim = null;
        }
    }
}
