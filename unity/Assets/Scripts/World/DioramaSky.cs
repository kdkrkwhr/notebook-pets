using System.Collections.Generic;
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
            vistaInk = SkyInk("Distant terrain", 2);
            ornamentInk = SkyInk("Celestial accents", 3);
            vista = Part("Far shore", null, vistaInk);
            ornament = Part("Celestial detail", null, ornamentInk);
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
        }

        // Only the current pair of renderers is visible. Each backdrop is built
        // once, on first selection, and is owned by this camera's stage.
        private readonly Dictionary<string, Mesh> vistas = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, Mesh> ornaments = new Dictionary<string, Mesh>();
        private Transform vista, ornament;
        private Material vistaInk, ornamentInk;
        private string sceneId;
        private float entrance;
        internal string SceneId => sceneId;
        internal bool HasCrescent => sceneId == "night" && ornament.gameObject.activeSelf;

        private Material SkyInk(string label, int order) => new Material(Graphic.defaultGraphicMaterial) {
            name = label, renderQueue = (int)RenderQueue.AlphaTest + order
        };

        internal void ApplyTheme(AtelierWorldTheme theme)
        {
            var value = daylight = theme.Light;
            bool changed = sceneId != theme.Id;
            if (changed)
            {
                entrance = sceneId == null ? -1f : Time.unscaledTime;
                sceneId = theme.Id;
                if (!vistas.TryGetValue(sceneId, out var art))
                {
                    vistas.Add(sceneId, art = SkyDrawing.Landscape(sceneId));
                    ornaments.Add(sceneId, SkyDrawing.Emblem(sceneId));
                }
                vista.GetComponent<MeshFilter>().sharedMesh = art;
                ornament.GetComponent<MeshFilter>().sharedMesh = ornaments[sceneId];
                // These scenes have their own clouds of mist, steam or light.
                for (int i=0; i<clouds.Length; i++)
                    clouds[i].gameObject.SetActive(sceneId == "notebook" ||
                        ((sceneId == "night" || sceneId == "icekingdom") && i % 2 == 1));
            }

            if (changed || top != theme.High || middle != theme.Middle || bottom != theme.Low)
            {
                top = theme.High;
                middle = theme.Middle;
                bottom = theme.Low;
                for (int y=0; y<Rows; y++)
                {
                    float t = y / (Rows-1f);
                    ramp[y] = t < .52f ? Color.Lerp(bottom, middle, Mathf.SmoothStep(0, 1, t/.52f)) :
                        Color.Lerp(middle, top, Mathf.SmoothStep(0, 1, (t-.52f)/.48f));
                }
                gradient.SetPixels32(ramp);
                gradient.Apply(false, false);
            }

            bool starsVisible = value.Night > .015f && sceneId != "sunkenpalace" && sceneId != "hellgate";
            constellation.gameObject.SetActive(starsVisible);
            starlight.color = new Color(1f, .96f, .85f, value.Night*.92f);
            bool show = sceneId == "night" ? starsVisible : sceneId == "hellgate" || sceneId == "clockworkcity";
            ornament.gameObject.SetActive(show);
            cloudPaint.SetColor("_Tint", value.Mix(new Color(1f,.92f,.84f),Color.white,
                new Color(1f,.88f,.87f),new Color(.66f,.72f,.93f)));
            shadowPaint.color = Color.Lerp(new Color(.18f,.21f,.29f,.37f), new Color(.06f,.08f,.18f,.56f), value.Night);
            FadeIllustration();
        }

        private void FadeIllustration()
        {
            float a = entrance < 0 ? 1f : Mathf.SmoothStep(0, 1, (Time.unscaledTime - entrance) / .65f);
            if (a >= 1) entrance = -1;
            var ink = Color.Lerp(Color.white, new Color(.84f,.81f,.96f), daylight.Night);
            ink.a = a;
            vistaInk.color = ink;
            ornamentInk.color = sceneId == "night"
                ? new Color(1.59f,1.32f,1.09f,a*daylight.Night)
                : new Color(1,1,1,a);
        }

        private void LateUpdate()
        {
            if (!view || !view.orthographic || !horizon) return;
            float half = view.orthographicSize;
            float wide = half * view.aspect;
            var lens = view.transform;
            horizon.SetPositionAndRotation(lens.position + lens.forward*118f, lens.rotation);
            // The diary can render a wider target between frames. Extend only the vertical
            // gradient, leaving camera framing, the moon and moving clouds at window scale.
            float skyWidth = Mathf.Max(wide, half * HideoutWorld.DiaryAspect);
            horizon.localScale = new Vector3(skyWidth*1.045f, half*1.045f, 1);
            if (constellation.gameObject.activeSelf)
            {
                constellation.SetPositionAndRotation(lens.position + lens.forward*94f - lens.right*lens.forward.x*.12f*half, lens.rotation);
                constellation.localScale = Vector3.one * half;
            }
            if (entrance >= 0) FadeIllustration();
            // Build in units of half the viewport height so circles stay round
            // through zoom, roll and aspect changes. The moon sits below the HUD.
            vista.SetPositionAndRotation(lens.position + lens.forward * 88f -
                lens.right * (.15f * lens.forward.x * half), lens.rotation);
            vista.localScale = Vector3.one * half;
            if (ornament.gameObject.activeSelf)
            {
                float offset = Mathf.Lerp(.68f, .49f, Mathf.InverseLerp(1f,1.8f,view.aspect));
                float roll = sceneId == "clockworkcity" ? -Time.time * 2.6f : 0;
                ornament.SetPositionAndRotation(lens.position + lens.forward * 84f +
                    lens.right * (offset * wide) + lens.up * (.635f * half), lens.rotation * Quaternion.Euler(0,0,roll));
                ornament.localScale = Vector3.one * Mathf.Min(half, wide);
            }
            drift = Mathf.Repeat(drift + Time.deltaTime * .004f, 2.8f);
            for (int i=0; i<clouds.Length; i++)
            {
                var puff = clouds[i];
                if (!puff.gameObject.activeSelf) continue;
                float depth = 67f + (i%3) * 9f;
                // Wrap after parallax so even the largest puff is off screen at a seam.
                float parallax = -lens.forward.x * (.15f + .045f * (i%3));
                float x = Mathf.Repeat(CloudOrigins[i].x + 1.4f + drift + parallax, 2.8f) - 1.4f;
                float y = CloudOrigins[i].y + .055f * Mathf.Sin(i * 4.73f + drift * (4f*Mathf.PI/2.8f));
                var position = lens.position + lens.forward*depth + lens.right * (wide * x) + lens.up * (y*half);
                puff.SetPositionAndRotation(position, lens.rotation * Quaternion.Euler(-2f, 12f*(i%4) + 180f*(i%2), 0f));
                float size = Mathf.Min(wide*.18f, half*.185f) * (i%2 == 0 ? .94f : .57f);
                float cover = sceneId == "notebook" ? 1f : .62f;
                if (sceneId == "night" && y > .35f)
                    cover *= Mathf.SmoothStep(0,1,(Mathf.Abs(x-.5f) - .16f) * 7f);
                puff.localScale = new Vector3(1.25f, .96f + .11f*(i%3), .91f) * (size * cover);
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

        // Painted paper cut-outs. Vertex colors are linear because this mesh
        // uses the unlit UI pass outside a Canvas, in a linear URP camera.
        private sealed class SkyDrawing
        {
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<Color32> colors = new List<Color32>();
            private readonly List<int> faces = new List<int>();
            private readonly System.Random rng = new System.Random(279);
            private float Pick(float low, float high) => Mathf.Lerp(low,high,(float)rng.NextDouble());
            private static Vector2 P(float x, float y) => new Vector2(x,y);
            private static Vector2 Unit(float a) => P(Mathf.Cos(a),Mathf.Sin(a));
            private static Color Ink(uint hex, float alpha=1f)
            {
                Color c = new Color32((byte)(hex>>16), (byte)(hex>>8), (byte)hex, 255);
                c.a = alpha;
                return c.linear;
            }

            private Mesh Bake(string name)
            {
                var mesh = new Mesh { name = name };
                if (points.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetTriangles(faces, 0);
                mesh.UploadMeshData(true);
                return mesh;
            }

            private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
            {
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
                faces.Add(i); faces.Add(i+1); faces.Add(i+2);
            }

            // A and B share the first color, C and D the second.
            private void Band(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color start, Color end)
            {
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                colors.Add(start); colors.Add(start); colors.Add(end); colors.Add(end);
                faces.Add(i); faces.Add(i+1); faces.Add(i+2);
                faces.Add(i); faces.Add(i+2); faces.Add(i+3);
            }

            private void Line(Vector2 a, Vector2 b, float width, Color color)
            {
                var edge = Vector2.Perpendicular(b-a).normalized * (width*.5f);
                Band(a-edge,a+edge,b+edge,b-edge,color,color);
            }

            private void Ring(Vector2 pos, float r, float width, Color color)
            {
                for (int i=0; i<64; i++)
                {
                    Vector2 a=Unit(i*Mathf.PI/32), b=Unit((i+1)*Mathf.PI/32);
                    Band(pos+a*r,pos+b*r,pos+b*(r-width),pos+a*(r-width),color,color);
                }
            }

            private void Halo(Vector2 pos, float r, Color color)
            {
                var fade = color;
                fade.a = 0;
                for (int i=0; i<36; i++)
                    Band(pos+Unit(i*Mathf.PI/18)*r,pos+Unit((i+1)*Mathf.PI/18)*r,pos,pos,fade,color);
            }

            private void Star(Vector2 p, float size, Color tint)
            {
                for (int i=0; i<4; i++)
                {
                    var ray=Unit(i*Mathf.PI*.5f);
                    Vector2 edge=Vector2.Perpendicular(ray)*size*.19f;
                    Triangle(p+edge,p+ray*(i%2 == 0 ? size*.72f : size),p-edge,tint);
                }
            }

            private void Moon()
            {
                var center=Vector2.zero;
                var light=Ink(0xffedb2);
                Halo(center,.38f,Ink(0xa8d6ff,.20f));
                Halo(center,.19f,Ink(0xffda7e,.29f));
                Ring(center,.178f,.0018f,Ink(0xffedb2,.43f));
                Ring(center,.156f,.003f,Ink(0xc6e8ff,.22f));
                // Pair two circular arcs that meet at the horns. The open part
                // shows the actual sky gradient, including through a time blend.
                Vector2 Arc(float t, bool inner)
                {
                    float a=t*(inner ? 1.22f : Mathf.PI-1.22f);
                    var v=P((inner ? 2*Mathf.Cos(1.22f) : 0)-Mathf.Cos(a), Mathf.Sin(a))*.118f;
                    return P(.84f*v.x-.54f*v.y,.54f*v.x+.84f*v.y);
                }
                for (int i=0;i<48;i++)
                {
                    float t=i/24f-1, u=(i+1)/24f-1;
                    Band(Arc(t,false),Arc(u,false),Arc(u,true),Arc(t,true),light,Ink(0xffcc77));
                }
                Star(P(.05f,.029f),.031f,light);
                Star(P(.156f,.086f),.022f,light);
                Star(P(-.127f,-.121f),.018f,light);
                foreach (var chain in new[] {
                    new[] { P(-2.27f,-.27f),P(-2.15f,-.18f),P(-2.02f,-.23f),P(-1.92f,-.08f),P(-1.79f,-.1f) },
                    new[] { P(.25f,-.23f),P(.41f,-.18f),P(.47f,-.04f),P(.59f,-.17f),P(.71f,-.13f) } })
                {
                    for(int i=0;i<chain.Length;i++)
                    {
                        if (i > 0) Line(chain[i-1],chain[i],.0022f,Ink(0xb1d5ff,.46f));
                        Halo(chain[i],.031f,Ink(0xffda94,.4f));
                        Star(chain[i], i%2==0 ? .015f : .009f,light);
                    }
                }
            }

            internal static Mesh Emblem(string id)
            {
                if (id != "night" && id != "hellgate" && id != "clockworkcity") return null;
                var s = new SkyDrawing();
                if (id == "night") s.Moon();
                else if (id == "hellgate")
                {
                    s.Halo(Vector2.zero,.38f,Ink(0xff6232,.68f));
                    s.Halo(Vector2.zero,.225f,Ink(0xffb339,.96f));
                    s.Ring(Vector2.zero,.122f,.122f,Ink(0x36172d));
                    s.Ring(Vector2.zero,.128f,.007f,Ink(0xffd777));
                    s.Ring(Vector2.zero,.164f,.0018f,Ink(0xff9163,.66f));
                    s.Star(P(-.079f,-.094f),.037f,Ink(0xffeaab));
                }
                else s.Gear();
                return s.Bake("Sky emblem " + id);
            }

            private void Gear()
            {
                Color brass=Ink(0xac662f,.86f), gold=Ink(0xffdf91);
                Halo(Vector2.zero,.34f,Ink(0xffc35c,.56f));
                for(int i=0;i<18;i++)
                {
                    float a=i*Mathf.PI/9;
                    Band(Unit(a-.094f)*.153f,Unit(a+.094f)*.153f,
                        Unit(a+.073f)*.181f,Unit(a-.073f)*.181f,brass,brass);
                    if (i%3==0) Line(Vector2.zero,Unit(a)*.142f,.017f,brass);
                }
                Ring(Vector2.zero,.156f,.027f,brass);
                Ring(Vector2.zero,.149f,.004f,gold);
                Ring(Vector2.zero,.040f,.040f,brass);
                Ring(Vector2.zero,.025f,.009f,gold);
            }

            private void Aurora()
            {
                for(int layer=0; layer<2; layer++)
                {
                    Vector2 Ribbon(float x) => P(x,.56f + layer*.13f +
                        .094f*Mathf.Sin(x*4.4f+layer*.85f) + .049f*Mathf.Sin(x*8.1f));
                    for(int i=-100;i<100;i++)
                    {
                        var p=Ribbon(i*.034f);
                        var q=Ribbon((i+1)*.034f);
                        Color edge=Ink(layer==0 ? 0x8affeeu : 0xd5bcffu,.26f+.08f*Mathf.Sin(p.x*5));
                        Band(p,q,q+P(.20f,.38f),p+P(.20f,.38f),edge,Color.clear);
                        Band(p,q,q-P(.02f,.036f),p-P(.02f,.036f),edge,Color.clear);
                        if (i%3!=0) Band(p,p+P(.008f,.001f),p+P(.107f,.18f),p+P(.09f,.18f),
                            Ink(0xefffff,.11f),Color.clear);
                    }
                }
            }

            private void Mountains(bool ice)
            {
                for(int i=-9;i<=9;i++)
                {
                    float x=i*.38f+Pick(-.10f,.10f), y=Pick(.19f,.51f);
                    var peak=P(x,y);
                    var left=P(x-Pick(.29f,.59f),-.15f);
                    var right=P(x+Pick(.33f,.58f),-.15f);
                    var ridge=P(x+.065f,-.15f);
                    Triangle(left,peak,ridge,Ink(ice ? 0x8fc4dcu : 0x844054u));
                    Triangle(ridge,peak,right,Ink(ice ? 0xafd8e8u : 0x5c3050u));
                    if (ice)
                    {
                        var tip=Vector2.Lerp(peak,ridge,.43f);
                        Triangle(peak,Vector2.Lerp(peak,left,.31f),tip,Ink(0xd3f4ff));
                        Triangle(peak,Vector2.Lerp(peak,right,.29f),tip,Ink(0xf2ffff));
                        Triangle(peak,Vector2.Lerp(peak,right,.2f),
                            Vector2.Lerp(peak,(ridge+right)*.5f,.39f),Ink(0xf2ffff));
                    }
                    else
                    {
                        var point=peak;
                        for(int j=0;j<5;j++)
                        {
                            var next=point+P(Pick(-.064f,.022f),-.066f);
                            Line(point,next,.005f,Ink(0xff864d,.8f));
                            point=next;
                        }
                        Halo(peak,.09f,Ink(0xff6644,.29f));
                    }
                }
            }

            private void Hills(Color far, Color near, bool trees, bool lights)
            {
                // Fade a ridge back into the sky below the horizon. No straight
                // lower cut edge should be visible around the floating island.
                for(int layer=0;layer<2;layer++)
                {
                    Vector2 Ridge(float x) => P(x,.08f-layer*.18f+.082f*Mathf.Sin(x*3+layer*4)
                        +.033f*Mathf.Cos(x*7.4f)+.011f*Mathf.Cos(x*18+layer));
                    var ink=layer==0 ? far : near;
                    for (int i=-74;i<74;i++)
                    {
                        var p=Ridge(i*.046f);
                        var q=Ridge((i+1)*.046f);
                        var faint=ink;
                        faint.a=0;
                        float veil=layer==0 ? -.17f : -.33f;
                        Band(p,q,P(q.x,veil),P(p.x,veil),ink,ink);
                        Band(P(p.x,veil),P(q.x,veil),P(q.x,-.74f),P(p.x,-.74f),ink,faint);
                        if (trees)
                        {
                            float h=Pick(.029f,.098f), w=h*.31f;
                            for (int crown=0;crown<3;crown++)
                            {
                                var basePoint=p+P(0,crown*h*.24f-.009f);
                                float r=w*(1-.21f*crown);
                                Triangle(basePoint-P(r,0),basePoint+P(0,h*.58f),basePoint+P(r,0),ink);
                            }
                        }
                        if (lights && i%3==0)
                        {
                            var spot=p+P(0,Pick(-.046f,.016f));
                            Halo(spot,.013f,Ink(0xffbc72,.32f));
                            Star(spot,.006f,Ink(0xffda93));
                        }
                    }
                }
            }

            private void Forest()
            {
                // Stagger two layers of trunks in the mist. Irregular leaf
                // clusters and dangling flowers break up the round canopies.
                for(int layer=0;layer<2;layer++) for(int i=-12;i<=12;i++)
                {
                    float x=i*.28f+layer*.14f, height=Pick(.28f,.64f)-layer*.164f;
                    var p=P(x,height);
                    var trunk=Ink(0x486979,.71f);
                    var crown=Ink(layer==0 ? 0x9691bbu : 0x477584u,.66f);
                    Band(p-P(.012f,0),p+P(.012f,0),P(x+.046f,-.21f),P(x-.033f,-.21f),trunk,Color.clear);
                    for (int j=-1;j<=1;j++)
                    {
                        var q=p+P(j*.109f,j==0 ? .055f : -.043f);
                        Line(p-P(0,.14f),q,.014f,trunk);
                        float r=Pick(.104f,.16f);
                        for(int k=0;k<13;k++)
                        {
                            Vector2 Leaf(int n)
                            {
                                float a=n*2*Mathf.PI/13;
                                return q+Unit(a)*r*(1+.10f*Mathf.Cos(5*a+x));
                            }
                            Triangle(q,Leaf(k),Leaf(k+1),crown);
                        }
                        if (layer==0) continue;
                        var foot=q-P(.027f,r*1.47f);
                        Line(q,foot,.003f,Ink(0x86c1af,.67f));
                        Halo(foot,.023f,Ink(0xb0ffae,.44f));
                        Star(foot,.008f,Ink(0xedffb8));
                    }
                }
            }

            private void Towers(bool sea)
            {
                var stone = Ink(sea ? 0x165870u : 0x935539u,.82f);
                var gold = Ink(sea ? 0xc1c994u : 0xffce7cu,.84f);
                for(int i=-18;i<=18;i++)
                {
                    float x=i*.177f, h=Pick(.08f,.42f), w=Pick(.042f,.086f);
                    if (sea)
                    {
                        if(i%4 == 0) continue;
                        w = .032f;
                        h = i%4 == 1 ? .25f : .31f;
                        if(i%4 == 2)
                        {
                            var center=P(x+.0885f,h);
                            for(int k=0;k<16;k++)
                            {
                                Vector2 a=Unit(k*Mathf.PI/16), b=Unit((k+1)*Mathf.PI/16);
                                Band(center+a*.126f,center+b*.126f,center+b*.062f,center+a*.062f,stone,stone);
                            }
                        }
                    }
                    Band(P(x-w,h),P(x+w,h),P(x+w,-.28f),P(x-w,-.28f),stone,Color.clear);
                    Line(P(x-w-.012f,h),P(x+w+.012f,h),.018f,stone);
                    Line(P(x-w,h-.022f),P(x+w,h-.022f),.007f,gold);
                    if (sea) continue;
                    Triangle(P(x-w,h),P(x+.005f,h+.085f),P(x+w,h),stone);
                    if(i%3==0)
                    {
                        Line(P(x,h),P(x,h+.14f),.008f,stone);
                        var clock=P(x,h-.086f);
                        Ring(clock,w*.73f,.007f,gold);
                        Line(clock,clock+P(.015f,.023f),.006f,gold);
                        Line(clock,clock-P(.024f,0),.006f,gold);
                    }
                    else for(int j=0;j<3;j++)
                    {
                        var win=P(x-w*.4f,h-.063f-j*.046f);
                        Line(win, win+P(0,.019f),.014f,gold);
                        Line(win+P(w*.8f,0),win+P(w*.8f,.019f),.014f,gold);
                    }
                }
                if (!sea) return;
                for(int i=0;i<25;i++)
                {
                    float x=Pick(-3,3);
                    Band(P(x,1.05f),P(x+Pick(.01f,.18f),1.05f),P(x-.36f,-.36f),P(x-.64f,-.36f),
                        Ink(0xa8fff5,Pick(.06f,.25f)),Color.clear);
                }
                for(int i=0;i<56;i++)
                {
                    var p=P(Pick(-2.5f,2.5f),Pick(-.5f,.89f));
                    float size=Pick(.009f,.029f);
                    if(i%3==0) Ring(p,size,.002f,Ink(0xa3eeff,.4f));
                    else
                    {
                        Band(p-P(size,0),p+P(0,size*.49f),p+P(size*.8f,0),p-P(0,size*.43f),stone,stone);
                        Triangle(p-P(size*.45f,0),p+P(size*.26f,size*.65f),p+P(size*.15f,0),stone);
                        Triangle(p+P(size*.7f,0),p+P(size*1.5f,size*.52f),p+P(size*1.5f,-size*.52f),stone);
                    }
                }
            }

            internal static Mesh Landscape(string id)
            {
                var s = new SkyDrawing();
                switch(id)
                {
                    case "night": s.Hills(Ink(0x6d86b8), Ink(0x465b8d),true,true); break;
                    case "icekingdom":
                        s.Aurora();
                        s.Mountains(true);
                        s.Hills(Ink(0xabdef0),Ink(0x72a7c5),true,false);
                        break;
                    case "hellgate":
                        s.Mountains(false);
                        s.Hills(Ink(0x632e42),Ink(0x3a2034),false,true);
                        break;
                    case "dreamforest":
                        s.Forest();
                        s.Hills(Ink(0x619494,.85f),Ink(0x315d63),true,true);
                        break;
                    case "sunkenpalace":
                        s.Towers(true);
                        s.Hills(Ink(0x235576),Ink(0x14435f),false,false);
                        break;
                    case "clockworkcity":
                        s.Towers(false);
                        s.Hills(Ink(0xa86242),Ink(0x653d36),false,true);
                        break;
                    default: s.Hills(Ink(0xd4c9a4),Ink(0x99af8c),true,false); break;
                }
                return s.Bake("Distant cut-outs " + id);
            }
        }

#if UNITY_EDITOR
        internal void CollectAssets(List<Object> assets)
        {
            assets.AddRange(vistas.Values);
            foreach (var mesh in ornaments.Values) if (mesh) assets.Add(mesh);
            assets.Add(vistaInk);
            assets.Add(ornamentInk);
        }
#endif

        private void OnDestroy()
        {
            foreach (var mesh in vistas.Values) if (mesh) Destroy(mesh);
            foreach (var mesh in ornaments.Values) if (mesh) Destroy(mesh);
            if (vistaInk) Destroy(vistaInk);
            if (ornamentInk) Destroy(ornamentInk);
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
