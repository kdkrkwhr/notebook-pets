using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    public sealed class PetVisualEnhancer : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float smoothness = .20f;
        [SerializeField] private Color shadowColor = new Color(.22f, .16f, .12f, .36f);
        [SerializeField, Min(.1f)] private float footprintScale = 1.12f;
        [Tooltip("World-space clearance at which the contact shadow reaches its faintest size and opacity.")]
        [SerializeField, Min(.01f)] private float fadeHeight = .45f;
        [SerializeField, Range(.1f, 1f)] private float airborneSize = .70f;
        [SerializeField, Range(0f, 1f)] private float airborneOpacity = .40f;

        private Transform shadow;
        private MeshRenderer shadowRenderer;
        private Mesh shadowMesh;
        private Material shadowMaterial;
        private Shader petShader;
        private float diameter;
        private Vector3 groundNormal = Vector3.up;
        private float clearance, lastLift = -1f;
        private bool shadowVisible;

        // Each returned material belongs to its recipe, which reuses it per color.
        public Material CreatePetMaterial(Color color, bool chibi = false)
        {
            if (!petShader) petShader = Resources.Load<Shader>("Hideout/PetLit");
            var shader = chibi ? petShader : GraphicsSettings.currentRenderPipeline.defaultShader;
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            if (!chibi) material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        public void Bind(float footprintWidth, float footprintDepth, int layer, bool showShadow)
        {
            // Keep the contact circular when a long tail or wings change the bounding box.
            diameter = Mathf.Sqrt(Mathf.Max(.01f, footprintWidth) * Mathf.Max(.01f, footprintDepth));
            shadowVisible = showShadow;
            if (showShadow && !shadow) CreateShadow();
            if (!shadow) return;
            shadow.gameObject.layer = layer;
            shadowRenderer.enabled = showShadow && isActiveAndEnabled;
            SetGroundNormal(groundNormal);
            lastLift = -1f;
            SetHeight(clearance);
        }

        private void CreateShadow()
        {
            shadow = new GameObject("Pet contact shadow").transform;
            shadow.SetParent(transform, false);
            shadow.localPosition = Vector3.up * .013f;
            // A broad penumbra and a smaller umbra share a renderer and the same
            // radial falloff. Overdraw is confined to the innermost contact patch.
            shadowMesh = new Mesh {
                name = "Pet shadow plane",
                vertices = new[] {
                    new Vector3(-.76f, 0f, -.76f), new Vector3(-.76f, 0f, .76f),
                    new Vector3(.76f, 0f, .76f), new Vector3(.76f, 0f, -.76f),
                    new Vector3(-.42f, 0f, -.42f), new Vector3(-.42f, 0f, .42f),
                    new Vector3(.42f, 0f, .42f), new Vector3(.42f, 0f, -.42f)
                },
                uv = new[] {
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right,
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 }
            };
            shadow.gameObject.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
            shadowMaterial = new Material(Resources.Load<Shader>("Hideout/PetContactShadow"));
            shadowRenderer = shadow.gameObject.AddComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = shadowMaterial;
            shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;
            shadowRenderer.lightProbeUsage = LightProbeUsage.Off;
            shadowRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public void SetGroundNormal(Vector3 localNormal)
        {
            groundNormal = localNormal.sqrMagnitude > .0001f ? localNormal.normalized : Vector3.up;
            if (shadow) shadow.localRotation = Quaternion.FromToRotation(Vector3.up, groundNormal);
        }

        public void SetHeight(float worldClearance)
        {
            clearance = Mathf.Max(0f, worldClearance);
            if (!shadow || !shadowVisible) return;
            float lifted = Mathf.Clamp01(clearance / Mathf.Max(.01f, fadeHeight));
            // Most villagers are planted for long stretches. Avoid dirtying their
            // transforms and materials for an identical contact patch each frame.
            if (Mathf.Abs(lifted-lastLift) < .0001f) return;
            lastLift = lifted;
            float size = diameter * footprintScale * Mathf.Lerp(1f, airborneSize, lifted);
            shadow.localScale = new Vector3(size, 1f, size);
            var color = shadowColor;
            color.a *= Mathf.Lerp(1f, airborneOpacity, lifted);
            shadowMaterial.color = color;
        }

        private void OnEnable()
        {
            if (shadowRenderer) shadowRenderer.enabled = shadowVisible;
        }

        private void OnDisable()
        {
            if (shadowRenderer) shadowRenderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (shadow) Destroy(shadow.gameObject);
            if (shadowMesh) Destroy(shadowMesh);
            if (shadowMaterial) Destroy(shadowMaterial);
        }
    }
}
