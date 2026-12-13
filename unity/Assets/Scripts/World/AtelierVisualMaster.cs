using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    internal sealed class AtelierVisualMaster : MonoBehaviour
    {
        // Renderer zero stays available for the transparent desktop, turntable and encounters.
        private const int WorldRenderer = 1;
        private const int GradeLayer = 27;

        private Camera view;
        private UniversalAdditionalCameraData cameraData;
        private Light sun;
        private Volume grade;
        private VolumeProfile runtimeGrade;
        private ColorAdjustments colorGrade;
        private Vignette vignette;
        private float dayExposure, originalVignette;
        private bool vignetteWasOverridden;
        private GameObject windowLight;
        private Light windowFill, readingLamp, deskLamp;
        private Scenery workshop;
        private Vector2 windowSlope;
        private AtelierWorldTheme theme = AtelierWorldTheme.At("notebook", default);
        private AtelierDaylight daylight => theme.Light;
        private Material beamMaterial, dustMaterial, aperture;
        private Color originalSunColor;
        private Quaternion zoneSun;
        private float originalShadow;
        private ParticleSystem windowDust;
        private bool atmosphereApplied;
        private Color previousAmbient, previousFog;
        private AmbientMode previousAmbientMode;
        private bool previousFogEnabled;
        private float previousDensity;
        private FogMode previousFogMode;
        private float originalIntensity;
        private bool worldVisible, indoors, focusEnabled;
        private Vector3 focusPoint;
        private UniversalRenderPipelineAsset photoPipeline;
        private int previousShadowResolution;

        internal static AtelierVisualMaster Attach(Camera view, Light sun)
        {
            var master = view.gameObject.AddComponent<AtelierVisualMaster>();
            master.view = view;
            master.sun = sun;
            master.originalSunColor = sun.color;
            master.originalIntensity = sun.intensity;
            master.originalShadow = sun.shadowStrength;
            master.zoneSun = sun.transform.rotation;
            sun.GetUniversalAdditionalLightData().softShadowQuality = SoftShadowQuality.High;
            master.cameraData = view.GetUniversalAdditionalCameraData();

            var holder = new GameObject("Atelier master grade") { layer = GradeLayer };
            holder.transform.SetParent(view.transform, false);
            master.grade = holder.AddComponent<Volume>();
            master.grade.isGlobal = true;
            master.grade.priority = 10f;
            master.grade.sharedProfile = Resources.Load<VolumeProfile>("Hideout/AtelierGrade");
            // Volume.profile instantiates a private copy. Keep ownership even if the
            // child with the Volume is destroyed before the camera.
            master.runtimeGrade = master.grade.profile;
            if (master.runtimeGrade.TryGet(out master.colorGrade))
                master.dayExposure = master.colorGrade.postExposure.value;
            if (!master.runtimeGrade.TryGet(out master.vignette))
                master.vignette = master.runtimeGrade.Add<Vignette>();
            master.originalVignette = master.vignette.intensity.value;
            master.vignetteWasOverridden = master.vignette.intensity.overrideState;
            master.SetWorldVisible(true);
            return master;
        }

        internal void SetZone(string zone, Transform room)
        {
            indoors = zone == "room";
            zoneSun = sun.transform.rotation;
            if (indoors && room && !windowLight) BuildWindowLight(room);
            ApplySunlight();
        }

        internal void SetWorldVisible(bool visible)
        {
            worldVisible = visible;
            SetPhotoFocus(false, default);
            view.allowHDR = visible;
            view.allowMSAA = !visible;
            cameraData.antialiasing = visible ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            cameraData.SetRenderer(visible ? WorldRenderer : 0);
            cameraData.requiresDepthOption = visible ? CameraOverrideOption.On : CameraOverrideOption.Off;
            cameraData.renderPostProcessing = visible;
            cameraData.volumeLayerMask = visible ? 1 << GradeLayer : 1;
            grade.enabled = visible;
            ApplySunlight();
        }

        internal void ApplyTheme(AtelierWorldTheme value)
        {
            theme = value;
            ApplySunlight();
        }

        private void ApplySunlight()
        {
            if (windowLight) windowLight.SetActive(worldVisible && indoors);
            if (!worldVisible)
            {
                sun.color = originalSunColor;
                sun.intensity = originalIntensity;
                sun.transform.rotation = zoneSun;
                sun.shadowStrength = originalShadow;
                return;
            }
            sun.transform.rotation = zoneSun * daylight.SunOffset;
            sun.shadowStrength = daylight.ShadowStrength;
            sun.color = (indoors ? new Color(1f,.89f,.77f) : new Color(1f,.94f,.83f)) * daylight.SunTint * (indoors ? Color.white : theme.Sun);
            sun.intensity = (indoors ? 1.15f : 1.24f) * daylight.SunIntensity;
            if (colorGrade)
            {
                colorGrade.postExposure.value = dayExposure + daylight.ExposureOffset * (indoors ? .75f : 1f) +
                    (indoors ? 0 : theme.Exposure);
                // Indoors the moon is already blue at the window and in the shadows.
                // A second blue pass over the bulbs turns even their highlights green.
                colorGrade.colorFilter.Override(indoors
                    ? Color.Lerp(daylight.GradeTint, Color.white, daylight.Night)
                    : daylight.GradeTint * theme.Filter);
            }
            if (windowFill && indoors)
            {
                float warmth = daylight.LanternGlow;
                readingLamp.enabled = deskLamp.enabled = warmth > .001f;
                readingLamp.intensity = warmth * 3.8f;
                deskLamp.intensity = warmth * 1.35f;
                var beam = daylight.WindowTint * Color.Lerp(Color.white, theme.Sun, .50f);
                windowFill.color = beam;
                windowFill.intensity = 4.2f * daylight.WindowIntensity;
                beam.a = daylight.WindowIntensity;
                beamMaterial.SetColor("_BeamTint", beam);
                var ray = new Vector4(windowSlope.x, windowSlope.y, warmth, daylight.Night);
                foreach (var surface in workshop.WorkshopSurfaces)
                {
                    surface.SetVector("_WindowRay", ray);
                    surface.SetColor("_WindowLight", beam);
                }
                if (windowDust)
                {
                    var main = windowDust.main;
                    beam.a = Mathf.Min(1f, .78f * daylight.WindowIntensity);
                    main.startColor = beam;
                }
            }
        }

        internal void SetPhotoFocus(bool enabled, Vector3 worldPoint)
        {
            bool focus = enabled && worldVisible;
            if (focus && !focusEnabled && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline &&
                pipeline.mainLightShadowmapResolution < 4096 && SystemInfo.maxTextureSize >= 4096)
            {
                photoPipeline = pipeline;
                previousShadowResolution = pipeline.mainLightShadowmapResolution;
                pipeline.mainLightShadowmapResolution = 4096;
            }
            else if (!focus && photoPipeline)
            {
                photoPipeline.mainLightShadowmapResolution = previousShadowResolution;
                photoPipeline = null;
            }
            if (vignette && focus != focusEnabled)
            {
                vignette.intensity.value = focus ? Mathf.Max(.31f, originalVignette) : originalVignette;
                vignette.intensity.overrideState = focus || vignetteWasOverridden;
            }
            focusEnabled = focus;
            focusPoint = worldPoint;
        }

        internal Material GetPhotoAperture()
        {
            if (!focusEnabled || !worldVisible) return null;
            if (!aperture) aperture = new Material(Resources.Load<Shader>("Hideout/PhotoAperture"));
            float depth = Vector3.Dot(focusPoint - view.transform.position, view.transform.forward);
            aperture.SetFloat("_FocusDepth", Mathf.Clamp(depth, view.nearClipPlane, view.farClipPlane));
            return aperture;
        }

        private void BuildWindowLight(Transform room)
        {
            var pane = room.Find("둥근 풍경창");
            if (!pane || !pane.TryGetComponent<MeshFilter>(out var window)) return;
            var bounds = window.sharedMesh.bounds;
            var center = room.InverseTransformPoint(pane.TransformPoint(bounds.center));
            var source = center + Vector3.right * .14f;
            // The port in the left wall looks across the bed and down onto the woven rug.
            var travel = new Vector3(4.52f, -center.y, -1.78f);
            windowSlope = new Vector2(travel.y, travel.z) / travel.x;
            var facing = Quaternion.LookRotation(travel.normalized, Vector3.up);
            windowLight = new GameObject("Round window sunlight");
            windowLight.transform.SetParent(room, false);
            windowLight.transform.localPosition = source;
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "Window light shaft";
            var collider = beam.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            beam.transform.SetParent(windowLight.transform, false);
            beam.transform.localPosition = travel * .5f;
            beam.transform.localRotation = facing;
            beam.transform.localScale = new Vector3(bounds.size.z * 1.13f, bounds.size.y, travel.magnitude);
            beamMaterial = new Material(Resources.Load<Shader>("Hideout/WindowSunbeam"));
            var shell = beam.GetComponent<MeshRenderer>();
            shell.sharedMaterial = beamMaterial;
            shell.shadowCastingMode = ShadowCastingMode.Off;
            shell.receiveShadows = false;

            // Keep the beam and motes in room coordinates; aim only the light.
            var spot = new GameObject("Warm window bounce").transform;
            spot.SetParent(windowLight.transform, false);
            // A single unshadowed fill lights nearby surfaces through their normal shading.
            var fill = windowFill = spot.gameObject.AddComponent<Light>();
            spot.localRotation = facing;
            fill.type = LightType.Spot;
            fill.range = 6.8f;
            fill.spotAngle = 68f;
            fill.innerSpotAngle = 43f;
            fill.color = new Color(1f, .82f, .58f);
            fill.intensity = 4.2f;
            fill.cullingMask = 1 << room.gameObject.layer;
            fill.shadows = LightShadows.None;
            var reading = AtelierRoom.ReadingLamp;
            var writing = AtelierRoom.WritingLamp;
            readingLamp = Bulb("Bedside lamp", reading - Vector3.up * .07f, 4.8f);
            deskLamp = Bulb("Writing lamp", writing - Vector3.up * .07f, 3.2f);
            workshop = room.GetComponent<Scenery>();
            foreach (var surface in workshop.WorkshopSurfaces)
            {
                surface.EnableKeyword("WORKSHOP_LIGHT");
                surface.SetVector("_RoundPane", new Vector4(center.x, center.y, center.z, bounds.extents.y));
                surface.SetVector("_ReadingLamp", reading);
                surface.SetVector("_WritingLamp", writing);
            }
            BuildDust(travel, facing);

            Light Bulb(string label, Vector3 localPoint, float range)
            {
                var light = new GameObject(label).AddComponent<Light>();
                light.transform.SetParent(windowLight.transform, false);
                light.transform.localPosition = localPoint - source;
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.color = new Color(1f,.72f,.39f);
                light.range = range;
                light.cullingMask = fill.cullingMask;
                return light;
            }
        }

        private void BuildDust(Vector3 travel, Quaternion facing)
        {
            var dust = new GameObject("Sunlit dust");
            dust.SetActive(false);
            dust.transform.SetParent(windowLight.transform, false);
            dust.transform.localPosition = travel * .46f;
            dust.transform.localRotation = facing;
            var particles = windowDust = dust.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 48;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.8f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.012f, .029f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.022f, .066f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f,.87f,.64f,.34f), new Color(1f,.96f,.81f,.76f));
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.74f, .69f, travel.magnitude * .71f);
            var emission = particles.emission;
            emission.rateOverTime = 6f;
            var noise = particles.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = .08f;
            noise.frequency = .24f;
            noise.scrollSpeed = .10f;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f,0f), new GradientAlphaKey(1f,.2f),
                        new GradientAlphaKey(1f,.72f), new GradientAlphaKey(0f,1f) });
            var overLife = particles.colorOverLifetime;
            overLife.enabled = true;
            overLife.color = fade;
            dustMaterial = new Material(Resources.Load<Shader>("Hideout/WindowDust"));
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            dust.SetActive(true);
        }

        // A preview, town encounter or transparent desktop can render in the same
        // frame. Scope the global Unity render settings to this camera only.
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginLighting;
            RenderPipelineManager.endCameraRendering += EndLighting;
        }

        private void BeginLighting(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || !worldVisible || atmosphereApplied) return;
            atmosphereApplied = true;
            previousAmbientMode = RenderSettings.ambientMode;
            previousAmbient = RenderSettings.ambientLight;
            previousFogEnabled = RenderSettings.fog;
            previousFog = RenderSettings.fogColor;
            previousDensity = RenderSettings.fogDensity;
            previousFogMode = RenderSettings.fogMode;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = daylight.Ambient * (indoors ? Color.white : theme.Filter);
            RenderSettings.fogColor = Color.Lerp(daylight.Mist, theme.Middle, .68f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0055f + .003f * daylight.Night;
            RenderSettings.fog = !indoors;
        }

        private void EndLighting(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view) RestoreLighting();
        }

        private void RestoreLighting()
        {
            if (!atmosphereApplied) return;
            RenderSettings.ambientLight = previousAmbient;
            RenderSettings.ambientMode = previousAmbientMode;
            RenderSettings.fog = previousFogEnabled;
            RenderSettings.fogColor = previousFog;
            RenderSettings.fogMode = previousFogMode;
            RenderSettings.fogDensity = previousDensity;
            atmosphereApplied = false;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginLighting;
            RenderPipelineManager.endCameraRendering -= EndLighting;
            RestoreLighting();
        }

        private void OnDestroy()
        {
            SetPhotoFocus(false, default);
            if (windowLight) Destroy(windowLight);
            if (aperture) Destroy(aperture);
            if (beamMaterial) Destroy(beamMaterial);
            if (dustMaterial) Destroy(dustMaterial);
            if (runtimeGrade)
            {
                if (grade) grade.profile = null;
                foreach (var component in runtimeGrade.components) if (component) Destroy(component);
                Destroy(runtimeGrade);
            }
        }
    }
}
