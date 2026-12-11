using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal static class BuddyGeometry
    {
        private static Mesh Make(string name, List<Vector3> pos, List<Vector3> normals, List<int> faces)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(pos);
            mesh.SetNormals(normals);
            var white = new Color32[pos.Count];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(255,255,255,255);
            mesh.colors32 = white;
            mesh.SetTriangles(faces, 0);
            return mesh;
        }

        public static Mesh Solid(string kind)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            if (kind == "box")
            {
                foreach (var n in new[]{ Vector3.left, Vector3.right, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    var side = Mathf.Abs(n.y) > .5f ? Vector3.right : Vector3.up;
                    var v = Vector3.Cross(n,side);
                    int o = vertices.Count;
                    vertices.Add((n-side-v)*.5f); vertices.Add((n+side-v)*.5f);
                    vertices.Add((n+side+v)*.5f); vertices.Add((n-side+v)*.5f);
                    normals.AddRange(new[]{n,n,n,n});
                    faces.AddRange(new[]{o,o+1,o+2,o,o+2,o+3});
                }
                return Make(kind,vertices,normals,faces);
            }
            int sides = kind.StartsWith("Chibi", System.StringComparison.Ordinal) ? 48 : 32;
            int rings = sides == 48 ? 32 : 24;
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                Vector2 profile = Profile(kind,t);
                Vector2 direction = Profile(kind,Mathf.Min(1,t+.0005f)) - Profile(kind,Mathf.Max(0,t-.0005f));
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * Mathf.PI * 2 / sides;
                    var radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    vertices.Add(radial * profile.x + Vector3.up * profile.y);
                    normals.Add((radial * direction.y - Vector3.up * direction.x).normalized);
                    if (i == rings) continue;
                    int a = i*sides+j, b = i*sides+(j+1)%sides;
                    faces.AddRange(new[]{a,a+sides,b,b,a+sides,b+sides});
                }
            }
            if (kind == "cone")
            {
                int center = vertices.Count;
                vertices.Add(Vector3.down * .5f); normals.Add(Vector3.down);
                for (int j = 0; j < sides; j++)
                {
                    vertices.Add(vertices[j]); normals.Add(Vector3.down);
                    faces.AddRange(new[]{center, center+1+j, center+1+(j+1)%sides});
                }
            }
            return Make(kind,vertices,normals,faces);
        }

        private static Vector2 Profile(string kind, float t)
        {
            if (kind.StartsWith("Chibi", System.StringComparison.Ordinal))
            {
                // The cheeks and egg carry their width below the equator.
                float y = -.5f * Mathf.Cos(Mathf.PI * t);
                float r = .5f * Mathf.Sin(Mathf.PI * t);
                if (kind == "Chibi paw")
                    return new Vector2(.5f*Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI*t)),.70f)*(1f-.38f*y),y);
                float taper = kind == "Chibi egg" ? .48f : kind == "Chibi cheek" ? .23f :
                    kind == "Chibi petal" ? .96f : 0f;
                return new Vector2(r * (1f - taper * y), y);
            }
            if (kind == "oval")
                return new Vector2(.5f*Mathf.Sin(Mathf.PI*t),-.5f*Mathf.Cos(Mathf.PI*t));
            if (kind == "cone") return new Vector2(.5f*(1-t),t-.5f);
            float angle = kind == "drop" ? Mathf.Pow(t,.66f) : t;
            return new Vector2(.5f*Mathf.Sin(Mathf.PI*angle),t-.5f);
        }

        // Centripetal Catmull–Rom with extrapolated end knots, as used by the
        // prototype's TubeGeometry. Parallel-transport the frame along the curve.
        private static Vector3 Curve(Vector3[] p, int i, float t)
        {
            var p1 = p[i]; var p2 = p[i+1];
            var p0 = i == 0 ? 2*p1-p2 : p[i-1];
            var p3 = i+2 == p.Length ? 2*p2-p1 : p[i+2];
            float h0 = Mathf.Sqrt(Vector3.Distance(p0,p1)), h1 = Mathf.Sqrt(Vector3.Distance(p1,p2));
            float h2 = Mathf.Sqrt(Vector3.Distance(p2,p3));
            if (h1 < .0001f) h1 = 1;
            if (h0 < .0001f) h0 = h1;
            if (h2 < .0001f) h2 = h1;
            var m1 = h1*((p1-p0)/h0 - (p2-p0)/(h0+h1) + (p2-p1)/h1);
            var m2 = h1*((p2-p1)/h1 - (p3-p1)/(h1+h2) + (p3-p2)/h2);
            float t2 = t*t, t3 = t2*t;
            return (2*t3-3*t2+1)*p1 + (t3-2*t2+t)*m1 + (-2*t3+3*t2)*p2 + (t3-t2)*m2;
        }

        public static Mesh Stroke(Vector3[] points, float radius, int sides = 8, bool roundEnds = false, float[] widths = null)
        {
            var centers = new List<Vector3>();
            for (int i = 0; i < points.Length-1; i++)
                for (int j = 0; j < 5; j++) centers.Add(Curve(points,i,j/5f));
            centers.Add(points[points.Length-1]);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            Vector3 previous = Vector3.zero, side = Vector3.zero;
            int capRings = roundEnds && (points[0] - points[points.Length - 1]).sqrMagnitude > .000001f ? 6 : 0;
            int lastCenter = centers.Count - 1;
            for (int ring = -capRings; ring <= lastCenter + capRings; ring++)
            {
                int i = Mathf.Clamp(ring, 0, lastCenter);
                float capAngle = capRings == 0 ? 0f : (ring - i) * (.5f * Mathf.PI / capRings);
                var direction = (centers[Mathf.Min(i+1,centers.Count-1)]-centers[Mathf.Max(0,i-1)]).normalized;
                if (direction.sqrMagnitude < .5f) direction = previous.sqrMagnitude > .5f ? previous : Vector3.up;
                if (i == 0)
                    side = Vector3.Cross(direction,Mathf.Abs(direction.y) < .8f ? Vector3.up : Vector3.right).normalized;
                else side = Quaternion.FromToRotation(previous,direction) * side;
                previous = direction;
                var up = Vector3.Cross(direction,side);
                int knot = Mathf.Min(i / 5, points.Length-2);
                float t = (i-5*knot)/5f;
                float width = widths == null ? radius : Mathf.Lerp(widths[knot], widths[knot+1], t);
                float slope = widths == null ? 0f : (widths[knot+1]-widths[knot]) /
                    Mathf.Max(.001f, Vector3.Distance(points[knot+1],points[knot]));
                for (int j = 0; j < sides; j++)
                {
                    float a = 2*Mathf.PI*j/sides;
                    var radial = Mathf.Cos(a)*side + Mathf.Sin(a)*up;
                    var normal = Mathf.Cos(capAngle)*radial + Mathf.Sin(capAngle)*direction;
                    vertices.Add(centers[i] + width*normal);
                    normals.Add((normal - slope*Mathf.Cos(capAngle)*direction).normalized);
                    if (ring == lastCenter + capRings) continue;
                    int first = (ring + capRings) * sides;
                    int a0 = first+j, a1 = first+(j+1)%sides;
                    faces.AddRange(new[]{a0,a1,a0+sides,a1,a1+sides,a0+sides});
                }
            }
            return Make("stroke",vertices,normals,faces);
        }
    }
}
