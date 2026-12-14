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
        private readonly float[] centersX;
        private readonly JToken profile;
        internal readonly JObject Body;
        internal readonly string BodyId, Head, Back, Tail, Marking;
        internal readonly Color Primary, Accent, Detail, Iris, MarkColor;
        internal readonly string Face, Fringe, Whiskers, Posture;
        internal readonly bool HasLikeness;
        internal readonly ReferenceFit Fit;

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
            // Manual species changes use the new species' anatomy. Returning restores the AI's profile.
            var likeness = preset == null ? design["likeness"] : null;
            HasLikeness = likeness != null;
            Posture = (string)likeness?["posture"] ?? "Compact";
            Face = (string)likeness?["face"] ?? "Soft";
            Fringe = (string)likeness?["fringe"] ?? "None";
            Whiskers = (string)likeness?["whiskers"] ?? "None";
            Iris = HasLikeness ? Paint((string)likeness["irisColor"]) : Accent;
            Detail = HasLikeness ? Paint((string)likeness["detailColor"]) : Accent;
            MarkColor = HasLikeness ? Paint((string)likeness["markColor"]) : Accent;
            Fit = new ReferenceFit(design, Primary, Iris);
            Head = Fit.Choice(library,"headPart",Head);
            Back = Fit.Choice(library,"backPart",Back);
            Tail = Fit.Choice(library,"tailPart",Tail);
            Marking = Fit.Choice(library,"marking",Marking);
            var shapes = library["postureProfiles"];
            profile = Posture == "UprightCoil" ? shapes["UprightCoil"] :
                HasLikeness && BodyId == "QuadrupedCute" ? shapes["CompactQuadruped"] : Body;
            var rows = (JArray)profile["rings"];
            centersX = new float[rows.Count];
            rings = new Vector4[rows.Count];
            for (int i = 0; i < rings.Length; i++)
            {
                var row = (JArray)rows[i];
                rings[i] = new Vector4((float)row[0], (float)row[1], (float)row[2], (float)row[3]);
                centersX[i] = row.Count > 4 ? (float)row[4] : 0f;
                float t = Mathf.InverseLerp((float)rows[0][0],(float)rows[rows.Count-1][0],rings[i].x);
                rings[i].y *= Fit.Breadth(t);
                rings[i].z *= Fit.Depth;
                rings[i].w *= Fit.Depth;
                if (Posture == "LowSlung")
                {
                    rings[i].z *= 1.24f;
                    rings[i].w *= 1.24f;
                }
            }
        }

        private static Color Paint(string value) => ColorUtility.TryParseHtmlString(value, out var c)
            ? c : throw new FormatException("Invalid figurine pigment.");

        internal static Vector3 Point(JToken v) => new Vector3((float)v[0], (float)v[1], (float)v[2]);
        internal Vector3 Socket(string name)
        {
            if (name == "head")
            {
                var root = Point(profile[name]);
                root.z *= Fit.Depth;
                return root;
            }
            // Fit the root to the actual silhouette at this height, including deep four-legged bodies.
            float y = (float)profile[name];
            return Surface(180f,y) + Vector3.back * (name == "back" ? .074f : .043f);
        }
        internal float EyeY => (float)profile["eyeY"];
        internal bool Hovers => (string)Body["gait"] == "hover";

        // A single Hermite surface joins the belly, neck and cheeks without intersecting shells.
        private Vector4 Section(float y, out float x, out float slope)
        {
            int last = rings.Length - 1, i = 0;
            while (i < last - 1 && rings[i + 1].x < y) i++;
            Vector4 a = rings[i], b = rings[i+1], before = rings[Mathf.Max(0,i-1)], after = rings[Mathf.Min(last,i+2)];
            float h = b.x - a.x, t = Mathf.Clamp01((y-a.x)/h), u = 1f-t;
            var m0 = (b-before) * (h/(b.x-before.x));
            var m1 = (after-a) * (h/(after.x-a.x));
            float dx0 = (centersX[i+1]-centersX[Mathf.Max(0,i-1)]) * h/(b.x-before.x);
            float dx1 = (centersX[Mathf.Min(last,i+2)]-centersX[i]) * h/(after.x-a.x);
            slope = (6*t*u*(centersX[i+1]-centersX[i]) + (1-4*t+3*t*t)*dx0 + (3*t*t-2*t)*dx1)/h;
            x = u*u*(1f+2f*t)*centersX[i] + t*u*u*dx0 + t*t*(3f-2f*t)*centersX[i+1] - t*t*u*dx1;
            return u*u*(1f+2f*t)*a + t*u*u*m0 + t*t*(3f-2f*t)*b - t*t*u*m1;
        }

        internal Vector3 Surface(float angle, float y)
        {
            var s = Section(y, out float centerX, out float slope);
            float a = angle*Mathf.Deg2Rad;
            float front = Mathf.Max(0, Mathf.Cos(a));
            float depth = Face == "LongMuzzle" ? .21f : Face == "ShortMuzzle" ? .072f : 0f;
            float distance = (y - EyeY + .115f) / (Face == "LongMuzzle" ? .128f : .109f);
            float bridge = depth == 0 ? 0 : depth * Mathf.Exp(-distance*distance) * Mathf.Pow(front, 6);
            float horizontal = s.y*Mathf.Sin(a);
            if (Posture == "UprightCoil")
            {
                // Bank each cross-section across the spine. Horizontal slices otherwise flatten
                // a bend into a ribbon and leave paws suspended beside its center line.
                float blend = Mathf.InverseLerp(.11f,.24f,y) * (1-Mathf.InverseLerp(.94f,1.115f,y));
                float tilt = Mathf.Clamp(Mathf.Atan(slope),-.87f,.87f)*blend;
                y -= Mathf.Sin(tilt)*horizontal;
                horizontal *= Mathf.Cos(tilt);
            }
            return new Vector3(centerX+horizontal, y, s.w-s.z*Mathf.Cos(a)-bridge);
        }

        // Emboss the painted eye directly on the head. Every layer follows the cheek curvature
        // even at the edge, so the pupil and catchlights also read from a three-quarter view.
        internal Mesh EyePatch(float angle, float y, float across, float height, float lift, float bulge)
        {
            const int loops = 7, sides = 40;
            var center = Surface(angle,y);
            var vertices = new List<Vector3> { Outward(angle,y)*(lift+bulge) };
            var normals = new List<Vector3> { Outward(angle,y) };
            var triangles = new List<int>();
            for (int ring=1;ring<=loops;ring++)
            {
                float radius = ring/(float)loops;
                for (int j=0;j<sides;j++)
                {
                    float theta = 2*Mathf.PI*j/sides;
                    float dx = Mathf.Cos(theta)*radius;
                    float dy = Mathf.Sin(theta)*radius*(1-(Fit.Field==null ? .23f : .05f)*Mathf.Abs(dx));
                    float a = angle+dx*across, h = y+dy*height + dx*height*.12f*Mathf.Sign(angle);
                    var n = Outward(a,h);
                    vertices.Add(Surface(a,h)-center + n*(lift+bulge*(1-radius*radius)));
                    normals.Add(n);
                    int k = 1+(ring-1)*sides+j, next = 1+(ring-1)*sides+(j+1)%sides;
                    if (ring==1) triangles.AddRange(new[]{0,next,k});
                    else triangles.AddRange(new[]{k-sides,next,k,next-sides,next,k-sides});
                }
            }
            var mesh = new Mesh {name="Embossed eye"};
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTriangles(triangles,0);
            return mesh;
        }

        internal Vector3 LimbCenter(JToken limb)
        {
            var p = Point(limb["p"]);
            p.x *= Fit.Breadth(HeightFraction(p.y));
            p.z *= Fit.Depth;
            if (((string)limb["joint"]).StartsWith("leg")) p.y *= Fit.Legs;
            if (Posture == "LowSlung") p.z *= 1.24f;
            if (Posture != "UprightCoil") return p;
            bool fore = ((string)limb["joint"]).StartsWith("arm") || ((string)limb["joint"]).StartsWith("legF");
            var anchor = Surface(Mathf.Sign(p.x)*78f, fore ? .74f : .23f);
            return anchor + new Vector3(Mathf.Sign(p.x)*.055f,-.083f,-.035f);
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
                vertices.Add(new Vector3(centersX[end*(rings.Length-1)],ring.x,ring.w));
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
