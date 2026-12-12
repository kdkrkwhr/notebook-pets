using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    // Each room or moving figure is one flat-shaded vertex-painted mesh.
    internal sealed class DungeonMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();

        public void Face(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            normal.Normalize();
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            for (int i = 0; i < 3; i++)
            {
                normals.Add(normal); colors.Add(color); triangles.Add(start + i);
            }
        }

        // diameters are measured across the X and Z axes; a four-sided profile is an exact box.
        public void Form(Vector3 pos, Vector3 size, Color tint, int sides, float bottom, float top,
            Quaternion rotation)
        {
            float phase = sides == 4 ? Mathf.PI / 4 : 0;
            float radius = sides == 4 ? .7071068f : .5f;
            Vector3 lowCenter = pos + rotation * new Vector3(0, -size.y / 2, 0);
            Vector3 highCenter = pos + rotation * new Vector3(0, size.y / 2, 0);
            for (int i = 0; i < sides; i++)
            {
                float a = phase + i * Mathf.PI * 2 / sides, b = a + Mathf.PI * 2 / sides;
                Vector3 v = rotation * new Vector3(Mathf.Sin(a) * size.x * radius, 0, Mathf.Cos(a) * size.z * radius);
                Vector3 w = rotation * new Vector3(Mathf.Sin(b) * size.x * radius, 0, Mathf.Cos(b) * size.z * radius);
                var lo = lowCenter + v * bottom;
                var nextLo = lowCenter + w * bottom;
                var hi = highCenter + v * top;
                var nextHi = highCenter + w * top;
                Face(lo, nextLo, nextHi, tint);
                Face(lo, nextHi, hi, tint);
                Face(highCenter, hi, nextHi, tint);
                Face(lowCenter, nextLo, lo, tint);
            }
        }

        public void Block(Vector3 p, float x, float y, float z, Color color, float yaw = 0)
            => Form(p, new Vector3(x,y,z), color, 4, 1, 1, Quaternion.Euler(0,yaw,0));

        public void Prism(Vector3 p, float x, float y, float z, Color color, int sides = 8, float top = 1)
            => Form(p, new Vector3(x,y,z), color, sides, 1, top, Quaternion.identity);

        public void Limb(Vector3 a, Vector3 b, float width, float tip, Color color, int sides = 6)
        {
            Vector3 delta = b - a;
            if (delta.sqrMagnitude < 1e-8f) return;
            Form((a+b)/2, new Vector3(width,delta.magnitude,width), color, sides, 1, tip,
                Quaternion.FromToRotation(Vector3.up, delta));
        }

        public void Gem(Vector3 p, float x, float y, float z, Color color)
        {
            Vector3 d = new Vector3(x, y*.5f, z);
            Form(p - Vector3.up*y*.25f, d, color, 8, .32f, 1, Quaternion.identity);
            Form(p + Vector3.up*y*.25f, d, color, 8, 1, .24f, Quaternion.identity);
        }

        // Closed clay-like profiles. Unlike a stack of prisms, adjacent bands have no interior caps.
        public void Oval(Vector3 center, Vector3 size, Color tint, int sides = 12, float taper = 0)
        {
            Vector3 Point(int row, int column)
            {
                float angle = row * Mathf.PI / 7f, turn = column * 2f * Mathf.PI / sides;
                float y = -Mathf.Cos(angle), r = Mathf.Sin(angle) * (1f - taper*y);
                return center + Vector3.Scale(size, new Vector3(Mathf.Sin(turn)*r, y, Mathf.Cos(turn)*r))*.5f;
            }
            for (int row=0; row<7; ++row)
            {
                var a = Point(row,0);
                var b = Point(row+1,0);
                for (int col=1; col<=sides; ++col)
                {
                    var c = Point(row,col);
                    var d = Point(row+1,col);
                    if (row != 0) Face(a,c,d,tint);
                    if (row != 6) Face(a,d,b,tint);
                    a=c; b=d;
                }
            }
        }

        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            Face(a,b,c,color);
            Face(c,b,a,color);
        }

        public void Leaf(Vector3 root, Vector3 tip, Vector3 halfWidth, Vector3 ridge, Color light, Color shade)
        {
            var mid = Vector3.Lerp(root,tip,.46f);
            var peak = mid + ridge;
            Sheet(root, mid-halfWidth, peak, light);
            Sheet(peak, mid-halfWidth, tip, light);
            Sheet(tip, mid+halfWidth, peak, shade);
            Sheet(peak, mid+halfWidth, root, shade);
        }

        // The nest guardian and its wearable mantle share the same scalloped wing structure.
        public void Wing(Vector3 shoulder, int side, float span, Color bone, Color fabric, Color lining)
        {
            Vector3 At(float x,float y,float z) => shoulder + new Vector3(x*side,y,z)*span;
            var wrist = At(.49f,.54f,.20f);
            var tip = At(1,.72f,.35f);
            Limb(shoulder,wrist,.122f*span,.79f,bone);
            Limb(wrist,tip,.097f*span,.06f,bone);
            Limb(wrist,At(.52f,.71f,.19f),.089f*span,.02f,bone);
            var edge = new[] { shoulder, At(.08f,-.30f,.12f), At(.38f,-.35f,.26f),
                               At(.73f,-.13f,.42f), At(.89f,.23f,.39f), tip };
            for (int i=1;i<edge.Length;i++)
            {
                var a = edge[i-1];
                var b = edge[i];
                var scallop = Vector3.Lerp((a+b)*.5f,wrist,.18f) + Vector3.forward*(span*.04f);
                Sheet(wrist,a,scallop,fabric);
                Sheet(wrist,scallop,b,lining);
                if (i<edge.Length-1) Limb(wrist,b,.058f*span,.32f,bone,5);
            }
        }

        public Mesh Bake(string name, bool keepReadable = false)
        {
            var mesh = new Mesh {name = name};
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(!keepReadable);
            return mesh;
        }
    }
}
