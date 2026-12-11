using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // All coordinates in the catalog use Unity's visual rest frame (the face points towards -Z).
    internal sealed class ModularBuddyCatalog
    {
        private static JObject library;
        private readonly Vector4[] rings;
        internal readonly JObject Body;
        internal readonly string BodyId, Head, Back, Tail, Marking;
        internal readonly Color Primary, Accent;

        internal ModularBuddyCatalog(JToken design, string species)
        {
            if (library == null)
                library = JObject.Parse(Resources.Load<TextAsset>("ModularBuddyCatalog").text);
            var preset = species != null && species != (string)design["sourceSpecies"] ? library["presets"][species] : null;
            BodyId = (string)(preset?[0] ?? design["baseBody"]);
            Head = (string)(preset?[1] ?? design["headPart"]);
            Back = (string)(preset?[2] ?? design["backPart"]);
            Tail = (string)(preset?[3] ?? design["tailPart"]);
            Body = (JObject)library["bodies"][BodyId];
            if (Body == null) throw new FormatException("Unknown figurine body.");
            Marking = (string)design["marking"];
            Primary = Paint((string)design["primaryColor"]);
            Accent = Paint((string)design["accentColor"]);
            var rows = (JArray)Body["rings"];
            rings = new Vector4[rows.Count];
            for (int i = 0; i < rings.Length; i++)
                rings[i] = new Vector4((float)rows[i][0], (float)rows[i][1], (float)rows[i][2], (float)rows[i][3]);
        }

        private static Color Paint(string value) => ColorUtility.TryParseHtmlString(value, out var c)
            ? c : throw new FormatException("Invalid figurine pigment.");

        internal static Vector3 Point(JToken v) => new Vector3((float)v[0], (float)v[1], (float)v[2]);
        internal Vector3 Socket(string name)
        {
            if (name == "head") return Point(Body[name]);
            // Fit the root to the actual silhouette at this height, including deep four-legged bodies.
            float y = (float)Body[name];
            return Surface(180f,y) + Vector3.back * (name == "back" ? .074f : .043f);
        }
        internal float EyeY => (float)Body["eyeY"];
        internal bool Hovers => (string)Body["gait"] == "hover";

        // A single Hermite surface joins the belly, neck and cheeks without intersecting shells.
        private Vector4 Section(float y)
        {
            int last = rings.Length - 1, i = 0;
            while (i < last - 1 && rings[i + 1].x < y) i++;
            Vector4 a = rings[i], b = rings[i+1], before = rings[Mathf.Max(0,i-1)], after = rings[Mathf.Min(last,i+2)];
            float h = b.x - a.x, t = Mathf.Clamp01((y-a.x)/h), u = 1f-t;
            var m0 = (b-before) * (h/(b.x-before.x));
            var m1 = (after-a) * (h/(after.x-a.x));
            return u*u*(1f+2f*t)*a + t*u*u*m0 + t*t*(3f-2f*t)*b - t*t*u*m1;
        }

        internal Vector3 Surface(float angle, float y)
        {
            var s = Section(y);
            float a = angle*Mathf.Deg2Rad;
            return new Vector3(s.y*Mathf.Sin(a), y, s.w-s.z*Mathf.Cos(a));
        }

        internal Vector3 Outward(float angle,float y) => Vector3.Cross(
            (Surface(angle,y+.002f)-Surface(angle,y-.002f)).normalized,
            (Surface(angle+.3f,y)-Surface(angle-.3f,y)).normalized).normalized;

        internal float HeightFraction(float y) => Mathf.InverseLerp(rings[0].x,rings[rings.Length-1].x,y);

        internal Mesh Skin()
        {
            const int steps = 64;
            int rows = (rings.Length - 1) * 7;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            float bottom = rings[0].x, top = rings[rings.Length-1].x;
            for (int r = 0; r <= rows; r++)
            {
                float y = Mathf.Lerp(bottom, top, r/(float)rows);
                for (int j = 0; j <= steps; j++)
                {
                    float fraction = j/(float)steps, a = -180f + fraction*360f;
                    var v = Surface(a,y);
                    var up = Surface(a,Mathf.Min(top,y+.001f)) - Surface(a,Mathf.Max(bottom,y-.001f));
                    var side = Surface(a+.1f,y) - Surface(a-.1f,y);
                    vertices.Add(v);
                    normals.Add(Vector3.Cross(up.normalized,side.normalized).normalized);
                    uv.Add(new Vector2(fraction, (y-bottom)/(top-bottom)));
                    if (j == steps || r == rows) continue;
                    int k = r*(steps+1)+j, n = k+steps+1;
                    triangles.AddRange(new[]{k,n,k+1,k+1,n,n+1});
                }
            }
            for (int end = 0; end < 2; end++)
            {
                int index = vertices.Count, start = end*rows*(steps+1);
                var ring = rings[end*(rings.Length-1)];
                vertices.Add(new Vector3(0,ring.x,ring.w));
                normals.Add(end == 0 ? Vector3.down : Vector3.up);
                uv.Add(new Vector2(.5f,end));
                for (int j=0; j<steps; j++)
                {
                    triangles.Add(index);
                    triangles.Add(start+j+(end==0 ? 0 : 1));
                    triangles.Add(start+j+(end==0 ? 1 : 0));
                }
            }
            var mesh = new Mesh { name = BodyId + " continuous skin" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            return mesh;
        }
    }
}
