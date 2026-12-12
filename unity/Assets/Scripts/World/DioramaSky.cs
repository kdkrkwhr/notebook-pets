using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    // The home camera is orthographic. A shallow dome behind the farthest scenery
    // fills even a portrait window, without changing the desktop or encounter cameras.
    [DefaultExecutionOrder(100)]
    internal sealed class DioramaSky : MonoBehaviour
    {
        private const int Rows = 128;
        private readonly Color32[] ramp = new Color32[Rows];
        private static readonly Vector2[] CloudOrigins = {
            new Vector2(-.85f,.73f), new Vector2(.86f,-.59f), new Vector2(.67f,.79f),
            new Vector2(-.34f,.84f), new Vector2(-.99f,-.81f), new Vector2(-.86f,.04f), new Vector2(.97f,.08f)
        };
        private readonly Transform[] clouds = new Transform[CloudOrigins.Length];
        private readonly Transform[] shadows = new Transform[4];
        private Camera view;
        private Transform horizon, constellation;
        private Mesh dome, cloud, shade, stars;
        private Material skyPaint, cloudPaint, shadowPaint, starlight;
        private Texture2D gradient;
        private Color top, middle, bottom;
        private AtelierDaylight daylight;
        private float drift;

        internal void Bind(Camera camera)
        {
            view = camera;
            gradient = new Texture2D(1, Rows, TextureFormat.RGBA32, false, false) {
                name = "Atelier sky ramp", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            // The built-in UI pass is unlit. Keep the gradient behind opaque scenery
            // and before translucent water, shadows, dust and the photo aperture.
            skyPaint = new Material(Graphic.defaultGraphicMaterial) {
                name = "Atelier daylight", mainTexture = gradient, renderQueue = (int)RenderQueue.AlphaTest
            };
            dome = Dome();
            horizon = Part("Sky dome", dome, skyPaint);
            // One seeded mesh, drawn behind the opaque clouds. Never advance game RNG.
            stars = Stars();
            starlight = new Material(Graphic.defaultGraphicMaterial) {
                name = "Starlight", renderQueue = (int)RenderQueue.AlphaTest + 1
            };
            constellation = Part("Night sky", stars, starlight);
            cloud = Cloud();
            cloudPaint = Scenery.Paint();
            for (int i = 0; i < clouds.Length; i++)
                clouds[i] = Part("Drifting cloud " + i, cloud, cloudPaint);
            shade = SoftRectangle();
            shadowPaint = new Material(Resources.Load<Shader>("Hideout/PetContactShadow")) {
                name = "Island contact", renderQueue = (int)RenderQueue.Transparent - 5
            };
            // The yard, gate and sloping village each have a different footprint.
            Shadow(0, -.05f, .12f, 11.1f, 8.95f);
            Shadow(1, .1f, 0, 18.9f, 13.6f);
            Shadow(2, 8.53f, -1.43f, 4.5f, 4.28f);
            Shadow(3, 20.17f, -.46f, 25.15f, 18.12f);
            SetDaylight(default);
            LateUpdate();
        }

        private Transform Part(string label, Mesh mesh, Material material)
        {
            var obj = new GameObject(label) { layer = gameObject.layer };
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return obj.transform;
        }

        private void Shadow(int index, float x, float z, float width, float depth)
        {
            var part = shadows[index] = Part("Island contact " + index, shade, shadowPaint);
            part.localScale = new Vector3(width, 1, depth);
            part.localPosition = new Vector3(x, -.04f, z);
        }

        internal void SetZone(bool outside)
        {
            for (int i=0; i<shadows.Length; i++) shadows[i].gameObject.SetActive(outside == (i > 0));
            SetDaylight(daylight);
        }

        internal void SetDaylight(AtelierDaylight value)
        {
            daylight = value;
            var page = NotebookTheme.Current.Page;
            // Keep the notebook theme visible as a tint, including the dark theme.
            var high = Color.Lerp(value.Mix(new Color32(142,164,203,255),new Color32(97,162,195,255),
                new Color32(112,105,164,255),new Color32(49,58,102,255)), page, .12f);
            var low = Color.Lerp(value.Mix(new Color32(174,168,184,255),new Color32(130,169,173,255),
                new Color32(158,98,127,255),new Color32(55,64,107,255)), page, .14f);
            var mid = Color.Lerp(value.Mix(new Color32(255,215,178,255),new Color32(202,225,212,255),
                new Color32(255,171,109,255),new Color32(99,119,166,255)), page, .11f);
            if (top == high && middle == mid && bottom == low) return;
            top = high; middle = mid; bottom = low;
            for (int y=0; y<Rows; y++)
            {
                float t = y / (Rows-1f);
                ramp[y] = t < .52f ? Color.Lerp(low, mid, Mathf.SmoothStep(0, 1, t/.52f)) :
                    Color.Lerp(mid, high, Mathf.SmoothStep(0, 1, (t-.52f)/.48f));
            }
            gradient.SetPixels32(ramp);
            gradient.Apply(false, false);
            constellation.gameObject.SetActive(value.Night > .015f);
            starlight.color = new Color(1f, .93f, .73f, value.Night*.86f);
            cloudPaint.SetColor("_Tint", value.Mix(new Color(1f,.92f,.84f),Color.white,
                new Color(1f,.88f,.87f),new Color(.63f,.67f,.87f)));
            shadowPaint.color = Color.Lerp(new Color(.18f,.21f,.29f,.37f), new Color(.06f,.08f,.18f,.56f), value.Night);
        }

        private void LateUpdate()
        {
            if (!view || !view.orthographic || !horizon) return;
            float half = view.orthographicSize;
            float wide = half * view.aspect;
            var lens = view.transform;
            horizon.SetPositionAndRotation(lens.position + lens.forward*118f, lens.rotation);
            horizon.localScale = new Vector3(wide*1.045f, half*1.045f, 1);
            if (constellation.gameObject.activeSelf)
            {
                constellation.SetPositionAndRotation(lens.position + lens.forward*94f - lens.right*lens.forward.x*.12f*half, lens.rotation);
                constellation.localScale = Vector3.one * half;
            }
            drift = Mathf.Repeat(drift + Time.deltaTime * .004f, 2.8f);
            for (int i=0; i<clouds.Length; i++)
            {
                var puff = clouds[i];
                float depth = 67f + (i%3) * 9f;
                // Wrap after parallax so even the largest puff is off screen at a seam.
                float parallax = -lens.forward.x * (.15f + .045f * (i%3));
                float x = Mathf.Repeat(CloudOrigins[i].x + 1.4f + drift + parallax, 2.8f) - 1.4f;
                float y = CloudOrigins[i].y + .055f * Mathf.Sin(i * 4.73f + drift * (4f*Mathf.PI/2.8f));
                var position = lens.position + lens.forward*depth + lens.right * (wide * x) + lens.up * (y*half);
                puff.SetPositionAndRotation(position, lens.rotation * Quaternion.Euler(-2f, 12f*(i%4) + 180f*(i%2), 0f));
                float size = Mathf.Min(wide*.18f, half*.185f) * (i%2 == 0 ? .94f : .57f);
                puff.localScale = new Vector3(1.25f, .96f + .11f*(i%3), .91f) * size;
            }
        }

        private static Mesh Dome()
        {
            const int columns = 9, rows = 7;
            var points = new Vector3[rows*columns];
            var colors = new Color32[points.Length];
            var uv = new Vector2[points.Length];
            var faces = new int[(rows-1)*(columns-1)*6];
            int edge = 0;
            for (int y=0; y<rows; y++)
                for (int x=0; x<columns; x++)
                {
                    int id = y*columns + x;
                    float u = x/(columns-1f), v = y/(rows-1f);
                    float a = 2*u-1, b = 2*v-1;
                    points[id] = new Vector3(a,b, -6f*(a*a+b*b));
                    colors[id] = Color.white;
                    uv[id] = new Vector2(.5f, v);
                    if (x == 0 || y == 0) continue;
                    faces[edge++] = id-columns-1; faces[edge++] = id-1; faces[edge++] = id;
                    faces[edge++] = id-columns-1; faces[edge++] = id; faces[edge++] = id-columns;
                }
            return new Mesh { name="Three-stop sky dome", vertices=points, colors32=colors, uv=uv, triangles=faces };
        }

        private static Mesh SoftRectangle()
        {
            var points = new Vector3[16];
            var uv = new Vector2[16];
            var faces = new int[54];
            float[] border = { -.5f, -.32f, .32f, .5f };
            float[] density = { 0, .5f, .5f, 1f };
            int edge = 0;
            for (int z=0; z<4; z++)
                for (int x=0; x<4; x++)
                {
                    int id = z*4+x;
                    points[id] = new Vector3(border[x], 0, border[z]);
                    uv[id] = new Vector2(density[x], density[z]);
                    if (x == 0 || z == 0) continue;
                    faces[edge++] = id-5; faces[edge++] = id-1; faces[edge++] = id;
                    faces[edge++] = id-5; faces[edge++] = id; faces[edge++] = id-4;
                }
            return new Mesh { name="Soft platform shadow", vertices=points, uv=uv, triangles=faces };
        }

        private static Mesh Stars()
        {
            var model = new DungeonMesh();
            var random = new System.Random(739);
            for (int i=0; i<216; i++)
            {
                float x = (float)random.NextDouble()*6f - 3f;
                float y = (float)random.NextDouble()*2f - 1f;
                Vector3 center = new Vector3(x, y, 0f);
                float radius = i%11 == 0 ? .011f : .0021f + (float)random.NextDouble()*.0028f;
                var tint = new Color32(255, 247, 221, (byte)random.Next(100,240));
                Vector3 Point(int side)
                {
                    float angle = Mathf.PI * side * .25f;
                    float scale = side%2 == 0 ? radius : radius * (i%11 == 0 ? .28f : .67f);
                    return center + new Vector3(Mathf.Cos(angle)*.8f, Mathf.Sin(angle), 0) * scale;
                }
                for (int j=0; j<8; j++) model.Face(center, Point(j+1), Point(j), tint);
            }
            return model.Bake("Atelier stars");
        }

        private static Mesh Cloud()
        {
            var model = new DungeonMesh();
            void Puff(float x, float height, float radius, float z)
            {
                Vector3 Point(int i, float r, float h)
                {
                    float angle = i * Mathf.PI / 4f;
                    return new Vector3(x + r*radius*Mathf.Cos(angle), h*height, z + r*radius*Mathf.Sin(angle));
                }
                for (int k=0; k<8; k++)
                {
                    var foot = Point(k, .92f, -.09f);
                    var next = Point(k+1, .92f, -.09f);
                    var rim = Point(k, .73f, .69f);
                    var other = Point(k+1, .73f, .69f);
                    model.Face(foot, rim, next, new Color32(213,224,235,255));
                    model.Face(next, rim, other, new Color32(233,238,243,255));
                    model.Face(rim, Point(0,0,1), other, new Color32(255,249,233,255));
                    model.Face(foot, next, Point(0,0,-.23f), new Color32(224,231,246,255));
                }
            }
            Puff(-.78f, .43f, .62f, -.02f);
            Puff(-.15f, 1.04f, .83f, .08f);
            Puff(.57f, .62f, .59f, -.15f);
            Puff(1.05f, .29f, .45f, .04f);
            return model.Bake("Low-poly cloud");
        }

        private void OnDestroy()
        {
            if (stars) Destroy(stars);
            if (starlight) Destroy(starlight);
            if (skyPaint) Destroy(skyPaint);
            if (gradient) Destroy(gradient);
            if (dome) Destroy(dome);
            if (cloudPaint) Destroy(cloudPaint);
            if (cloud) Destroy(cloud);
            if (shadowPaint) Destroy(shadowPaint);
            if (shade) Destroy(shade);
        }
    }
}
