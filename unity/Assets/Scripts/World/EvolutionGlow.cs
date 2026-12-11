using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    // One transparent mesh supplies the fluted column, ground rings and rising four-point sparks.
    internal sealed class EvolutionGlow : MonoBehaviour
    {
        private const int Segments = 36, Sparks = 34;
        private const int Quads = Segments * 3 + Sparks;
        private readonly Vector3[] vertices = new Vector3[Quads * 4];
        private readonly Color32[] colors = new Color32[Quads * 4];
        private Mesh mesh;
        private Material paint;
        private MeshRenderer display;
        private Color tint;

        public static EvolutionGlow Create(Transform parent, Vector3 ground, Color color, int layer = 0)
        {
            var obj = new GameObject("진화의 빛") { layer = layer };
            obj.transform.SetParent(parent, false);
            obj.transform.position = ground + Vector3.up * .025f;
            var effect = obj.AddComponent<EvolutionGlow>();
            try { effect.Build(color); return effect; }
            catch { obj.SetActive(false); Destroy(obj); throw; }
        }

        private void Build(Color color)
        {
            tint = Color.Lerp(color, Color.white, .32f);
            mesh = new Mesh { name = "빛기둥과 불씨" };
            mesh.MarkDynamic();
            var triangles = new int[Quads * 6];
            for (int i = 0; i < Quads; i++)
            {
                int k = i * 6, v = i * 4;
                triangles[k] = v; triangles[k+1] = v+1; triangles[k+2] = v+2;
                triangles[k+3] = v; triangles[k+4] = v+2; triangles[k+5] = v+3;
            }
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            paint = new Material(Resources.Load<Shader>("Hideout/EvolutionGlow"));
            display = gameObject.AddComponent<MeshRenderer>();
            display.sharedMaterial = paint;
            display.shadowCastingMode = ShadowCastingMode.Off;
            display.receiveShadows = false;
            display.enabled = false;
        }

        private void Quad(int index, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color bottom, Color top)
        {
            int k = index * 4;
            vertices[k] = a; vertices[k+1] = b; vertices[k+2] = c; vertices[k+3] = d;
            colors[k] = colors[k+1] = bottom; colors[k+2] = colors[k+3] = top;
        }

        private static Vector3 Radial(float radians) => new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));

        public void Draw(float time, float opacity, float height, Camera view)
        {
            display.enabled = opacity > .005f;
            if (!display.enabled) return;
            var top = tint; top.a = 0f;
            for (int i = 0; i < Segments; i++)
            {
                float angle = 2f * Mathf.PI * i / Segments;
                Vector3 a = Radial(angle), b = Radial(angle + 2f * Mathf.PI / Segments);
                float radius = height * .41f;
                var baseColor = tint;
                baseColor.a = opacity * (.19f + .14f * Mathf.Cos(angle * 6f - time * 3f));
                Quad(i, a * radius, b * radius, b * radius * .84f + Vector3.up * height * 2.3f,
                    a * radius * .84f + Vector3.up * height * 2.3f, baseColor, top);
                for (int r = 0; r < 2; r++)
                {
                    float p = Mathf.Repeat(time * .72f + r * .5f, 1f);
                    float ring = radius * (.56f + .8f * p);
                    var gold = Color.Lerp(tint, Color.white, .47f);
                    gold.a = opacity * Mathf.Sin(Mathf.PI * p) * .82f;
                    Quad((r + 1) * Segments + i, a * ring, b * ring, b * (ring + .015f), a * (ring + .015f), gold, gold);
                }
            }
            for (int i = 0; i < Sparks; i++)
            {
                float p = Mathf.Repeat(i * .618034f + time * (.34f + i % 4 * .065f), 1f);
                float radians = i * 2.39996f + p * 1.3f;
                Vector3 point = height * (Radial(radians) * (.26f + .14f * Mathf.Sin(i + p * 3f)) + Vector3.up * p * 1.9f);
                float size = height * (.011f + .009f * (i % 3));
                var right = view.transform.right * size;
                var up = view.transform.up * size * 2.2f;
                var spark = Color.Lerp(tint, Color.white, i % 3 * .32f);
                spark.a = opacity * Mathf.Sin(Mathf.PI * p);
                Quad(3 * Segments + i, point - right, point - up, point + right, point + up, spark, spark);
            }
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.bounds = new Bounds(Vector3.up * height, Vector3.one * height * 5f);
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (paint) Destroy(paint);
        }
    }
}
