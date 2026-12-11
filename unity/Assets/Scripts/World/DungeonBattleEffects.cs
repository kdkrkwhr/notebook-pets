using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    // Camera-facing ribbons, sparks and rings share one reusable mesh and one draw call.
    internal sealed class DungeonBattleEffects : MonoBehaviour
    {
        private readonly List<Vector3> vertices = new List<Vector3>(512);
        private readonly List<Color32> colors = new List<Color32>(512);
        private readonly List<int> triangles = new List<int>(768);
        private Mesh mesh;
        private Material material;
        private MeshRenderer display;
        private Vector3 right, up, forward;

        internal static DungeonBattleEffects Create(Transform parent, int layer)
        {
            var obj = new GameObject("탐사 효과") { layer = layer };
            obj.transform.SetParent(parent, false);
            var fx = obj.AddComponent<DungeonBattleEffects>();
            fx.mesh = new Mesh { name = "탐사 효과" };
            fx.mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = fx.mesh;
            fx.material = new Material(Resources.Load<Shader>("Hideout/EvolutionGlow"));
            fx.display = obj.AddComponent<MeshRenderer>();
            fx.display.sharedMaterial = fx.material;
            fx.display.shadowCastingMode = ShadowCastingMode.Off;
            fx.display.receiveShadows = false;
            fx.display.enabled = false;
            return fx;
        }

        public void BeginFrame(Camera view)
        {
            vertices.Clear(); colors.Clear(); triangles.Clear();
            right = view.transform.right; up = view.transform.up; forward = view.transform.forward;
        }

        public void Clear()
        {
            vertices.Clear(); colors.Clear(); triangles.Clear();
            display.enabled = false;
        }

        public void EndFrame()
        {
            display.enabled = vertices.Count > 0;
            if (!display.enabled) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        private static Color Opacity(Color color, float alpha) { color.a = Mathf.Clamp01(alpha); return color; }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int n = vertices.Count;
            Vector3 origin = transform.position;
            vertices.Add(a-origin); vertices.Add(b-origin); vertices.Add(c-origin); vertices.Add(d-origin);
            Color32 cc = color;
            colors.Add(cc); colors.Add(cc); colors.Add(cc); colors.Add(cc);
            triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
            triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
        }

        private void Line(Vector3 a, Vector3 b, float width, Color color)
        {
            var wing = Vector3.Cross(b - a, forward).normalized * width;
            Quad(a-wing, a+wing, b+wing, b-wing, color);
        }

        private void Diamond(Vector3 p, float width, float height, Color color) =>
            Quad(p-right*width, p-up*height, p+right*width, p+up*height, color);

        private static Vector3 Radial(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        private void Ring(Vector3 p, float radius, float width, Color color)
        {
            const int segments = 30;
            for (int i = 0; i < segments; i++)
            {
                var a = Radial(i * Mathf.PI * 2f / segments);
                var b = Radial((i + 1) * Mathf.PI * 2f / segments);
                Quad(p+a*radius, p+b*radius, p+b*(radius+width), p+a*(radius+width), color);
            }
        }

        public void Burst(Vector3 p, float phase, Color color)
        {
            if (phase <= 0 || phase >= .999f) return;
            float spread = Mathf.Sqrt(phase);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 2.39996f;
                var ray = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                float reach = (.30f + .15f * (i % 2)) * spread;
                Line(p + ray * reach * .65f, p + ray * reach, .027f * (1f - phase), Opacity(color, 1f - phase));
            }
            Diamond(p, .085f * (1f-phase), .13f * (1f-phase), Opacity(Color.white, 1f-phase));
        }

        public void SkillImpact(Vector3 center, float phase, string element)
        {
            if (phase <= 0f || phase >= 1f) return;
            var color = Opacity(RecipeBuddy.ElementTint(element), 1f-phase);
            float radius = .12f + .54f*Mathf.Sqrt(phase);
            if (element == "water" || element == "wind")
            {
                Ring(center, radius, .035f, color);
                Ring(center + up*(element == "wind" ? phase*.45f : .03f), radius*.68f, .023f, color);
                return;
            }
            for (int i=0;i<6;i++)
            {
                float angle = i*Mathf.PI/3f + (element == "dark" ? phase*3f : 0f);
                var ray = right*Mathf.Cos(angle) + up*Mathf.Sin(angle);
                var tip = center + ray*(element == "dark" ? .80f-radius : radius);
                switch (element)
                {
                    case "thunder":
                        var elbow = Vector3.Lerp(center,tip,.50f) + up*.09f;
                        Line(center,elbow,.018f,color);
                        Line(elbow,tip,.024f,color);
                        break;
                    case "light":
                        Line(center,tip,.018f,color);
                        Diamond(tip,.055f,.055f,color);
                        break;
                    case "fire": Diamond(tip+up*phase*.38f,.046f,.13f,color); break;
                    case "nature": Diamond(tip+right*Mathf.Sin(phase*5f+i)*.10f,.07f,.105f,color); break;
                    case "earth": Diamond(tip-up*phase*phase*.25f,.09f,.07f,color); break;
                    default: Diamond(tip,.055f,.095f,color); break;
                }
            }
        }

        public void Shot(Vector3 a, Vector3 b, float phase, string element)
        {
            float t = Mathf.InverseLerp(.12f, .64f, phase);
            if (t <= 0f || t >= 1f) return;
            Color color = RecipeBuddy.ElementTint(element);
            Vector3 direction = (b-a).normalized;
            float arc = (element == "earth" || element == "nature") ? .42f : element == "fire" ? .22f : .09f;
            var point = Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arc);
            if (element == "thunder")
            {
                Vector3 last = a;
                for (int i = 1; i <= 6; i++)
                {
                    var next = Vector3.Lerp(a, point, i / 6f);
                    if (i != 6) next += up * (i % 2 == 0 ? .09f : -.08f);
                    Line(last, next, .025f, color); last = next;
                }
            }
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    float f = (i+1)/6f;
                    var trail = point - direction * (.066f * i);
                    if (element == "wind" || element == "water" || element == "dark")
                        trail += (up * Mathf.Sin(t*12f-i) + right * Mathf.Cos(t*12f-i)) * (.048f*f);
                    if (element == "fire") trail += up * .19f * f*f;
                    Diamond(trail, .071f * (1f-f), (.069f + arc * .09f) * (1f-f), Opacity(color, 1f-f*.75f));
                }
            }
            Diamond(point, .095f, element == "light" ? .18f : .103f, color);
            Diamond(point, .041f, .052f, Color.white);
        }

        public void Trap(Vector3 p, float t, Color color)
        {
            float fade = Mathf.Sin(t * Mathf.PI);
            Ring(p + Vector3.up*.04f, .85f - .28f*t, .025f, Opacity(color, fade));
            for (int i = 0; i < 8; i++)
            {
                var basePoint = p + Radial(i * Mathf.PI * .25f) * .48f;
                float spike = Mathf.Sin(Mathf.InverseLerp(.2f, .88f, t) * Mathf.PI);
                Quad(basePoint - right*.065f, basePoint+right*.065f, basePoint+up*spike*.65f, basePoint+up*spike*.65f,
                    Opacity(color, spike));
            }
        }

        public void Aura(Vector3 p, float t, Color color)
        {
            float fade = Mathf.Sin(t * Mathf.PI);
            Ring(p + Vector3.up*.04f, .30f + t*.55f, .024f, Opacity(color, fade*.85f));
            for (int i = 0; i < 9; i++)
            {
                float q = Mathf.Repeat(t+i*.618f, 1f);
                var spark = p + Radial(i*2.39996f+t) * .49f + Vector3.up * q * 1.35f;
                Diamond(spark, .036f, .072f, Opacity(color, fade * Mathf.Sin(q*Mathf.PI)));
            }
        }

        internal void Smoke(Vector3 floor, float phase, float height)
        {
            if (phase <= 0f || phase >= 1f) return;
            float spread = Mathf.Sqrt(phase);
            for (int i=0;i<7;i++)
            {
                var p = floor + Radial(i*2.39996f)*((.11f+.16f*spread)*height);
                p.y += (.13f+spread*(.23f+.073f*(i%3)))*height;
                float radius = (.065f+.065f*spread)*height;
                Color haze = Opacity(i%2 == 0 ? new Color(.31f,.27f,.31f) : new Color(.52f,.43f,.44f),
                    Mathf.Sin(phase*Mathf.PI)*.42f);
                for(int j=0;j<8;j++)
                {
                    float a=j*Mathf.PI*.25f, b=a+Mathf.PI*.25f;
                    var u=(right*Mathf.Cos(a)+up*Mathf.Sin(a))*radius;
                    var v=(right*Mathf.Cos(b)+up*Mathf.Sin(b))*radius;
                    Quad(p,p+u,p+v,p,haze);
                }
            }
        }

        public void Treasure(Vector3 p, float t, bool rare)
        {
            var color = rare ? new Color(.79f, .62f, 1f) : new Color(1f, .77f, .31f);
            var f = Mathf.InverseLerp(.12f, .98f, t);
            float glow = Mathf.Sin(f * Mathf.PI);
            Quad(p-right*.31f, p+right*.31f, p+right*.11f+Vector3.up*1.60f, p-right*.11f+Vector3.up*1.60f,
                Opacity(color, .28f*glow));
            Burst(p + Vector3.up*.19f, f, color);
            for (int i = 0; i < 14; i++)
            {
                var offset = Radial(i*2.39996f+f*.55f) * (.18f+.88f*f);
                offset.y = f*(2.6f - 2.2f*f) * (.68f+i%4*.16f);
                Diamond(p+offset, .048f, .082f, Opacity(i%3 == 0 ? Color.white : color, glow));
            }
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }
}
