using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    // World-space silhouettes stay legible when the camera orbits or zooms.
    internal sealed class PetCareEffects : MonoBehaviour
    {
        internal enum Symbol { Heart, Note, Sleep, Spark, Alert, Crumb, Coin, Question }

        private struct Mote
        {
            public Transform Shape;
            public Vector3 Origin;
            public float Age, Side;
            public Symbol Kind;
        }
        private readonly Dictionary<Symbol,Mesh> meshes = new Dictionary<Symbol,Mesh>();
        private readonly List<Mote> motes = new List<Mote>();
        private Material paint;
        private int count;

        public void Emit(Symbol symbol, Vector3 anchor, Camera camera, float scatter=0, float delay=0)
        {
            if (symbol != Symbol.Coin && symbol != Symbol.Crumb)
                foreach (var existing in motes)
                    if (existing.Kind == symbol && existing.Age < .18f && (existing.Origin-anchor).sqrMagnitude < .04f) return;
            if (!paint) paint = Scenery.Paint();
            if (!meshes.TryGetValue(symbol, out var mesh)) meshes.Add(symbol, mesh = MakeSymbol(symbol));
            var shape = new GameObject(symbol.ToString()).transform;
            shape.SetParent(transform, false);
            shape.gameObject.layer = gameObject.layer;
            shape.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = shape.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var mote = new Mote { Origin = anchor + camera.transform.right*scatter, Shape = shape, Age = -delay,
                Kind = symbol, Side = count++ % 2 == 0 ? 1f : -1f };
            Draw(mote, camera);
            motes.Add(mote);
        }

        public void Step(float dt, Camera camera)
        {
            for (int i = motes.Count - 1; i >= 0; i--)
            {
                var mote = motes[i];
                mote.Age += dt;
                if (mote.Age >= 1.12f)
                {
                    Destroy(mote.Shape.gameObject);
                    motes.RemoveAt(i);
                    continue;
                }
                Draw(mote, camera);
                motes[i] = mote;
            }
        }

        private static void Draw(Mote mote, Camera camera)
        {
            if (mote.Age < 0) { mote.Shape.localScale = Vector3.zero; return; }
            float t = mote.Age / 1.12f;
            if (mote.Kind == Symbol.Coin)
            {
                float arc = 1f - (1f-t)*(1f-t);
                mote.Shape.position = mote.Origin + Vector3.up*(.12f + 1.15f*arc)
                    - camera.transform.forward*.25f;
                mote.Shape.rotation = camera.transform.rotation * Quaternion.Euler(0, t*310f, mote.Side*9f);
                mote.Shape.localScale = Vector3.one * (.42f * Mathf.SmoothStep(.35f, 1f, t*6f)
                    * (1f-Mathf.SmoothStep(0f, 1f, (t-.7f)/.3f)));
                return;
            }
            var right = camera.transform.right;
            mote.Shape.position = mote.Origin + right * (mote.Side * (.29f + .28f*t + .06f*Mathf.Sin(t*7f)))
                + Vector3.up * (.10f + .87f*t) - camera.transform.forward * .18f;
            mote.Shape.rotation = camera.transform.rotation * Quaternion.Euler(0, mote.Side * Mathf.Lerp(22f,-12f,t), mote.Side * (12f - 24f*t));
            float scale = .38f * Mathf.Lerp(.42f, 1f, Mathf.SmoothStep(0, 1, t * 6f));
            mote.Shape.localScale = Vector3.one * (scale * (1f - Mathf.SmoothStep(0, 1, (t - .75f) * 4f)));
        }

        public void Clear()
        {
            foreach (var mote in motes)
                if (mote.Shape) { mote.Shape.gameObject.SetActive(false); Destroy(mote.Shape.gameObject); }
            motes.Clear();
        }

        private static Mesh MakeSymbol(Symbol kind)
        {
            if (kind == Symbol.Coin)
            {
                var coin = new DungeonMesh();
                var face = Quaternion.Euler(90f,0,0);
                coin.Form(Vector3.zero, new Vector3(1f,.16f,1f), new Color32(223,139,36,255), 16, 1, 1, face);
                foreach (int side in new[]{-1,1})
                {
                    coin.Form(Vector3.forward*(side*.088f), new Vector3(.82f,.04f,.82f),
                        new Color32(255,212,68,255), 16, 1, 1, face);
                    coin.Form(Vector3.forward*(side*.116f), new Vector3(.30f,.028f,.46f),
                        new Color32(255,241,161,255), 4, 1, 1, face*Quaternion.Euler(0,45,0));
                }
                return coin.Bake("Gold coin");
            }
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Face(Vector2 a, Vector2 b, Vector2 c)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles.Add(i);
                if ((b.x - a.x)*(c.y - a.y) > (b.y - a.y)*(c.x - a.x))
                { triangles.Add(i+2); triangles.Add(i+1); }
                else { triangles.Add(i+1); triangles.Add(i+2); }
            }
            void Line(Vector2 a, Vector2 b, float width)
            {
                Vector2 normal = Vector2.Perpendicular(b-a).normalized * (width*.5f);
                Face(a-normal, a+normal, b+normal);
                Face(b+normal, b-normal, a-normal);
            }

            Color color;
            if (kind == Symbol.Heart)
            {
                color = new Color(1f,.34f,.49f);
                Vector2 Heart(float a) => new Vector2(Mathf.Pow(Mathf.Sin(a), 3)*.56f,
                    (13f*Mathf.Cos(a)-5*Mathf.Cos(2*a)-2*Mathf.Cos(3*a)-Mathf.Cos(4*a)) / 30f);
                for (int i = 0; i < 36; i++) Face(Vector2.zero, Heart(i*Mathf.PI/18), Heart((i+1)*Mathf.PI/18));
            }
            else if (kind == Symbol.Note)
            {
                color = new Color(1f,.73f,.22f);
                var head = new Vector2(-.21f,-.29f);
                Vector2 Oval(float a) => head + new Vector2(.24f*Mathf.Cos(a), .175f*Mathf.Sin(a));
                for (int i = 0; i < 20; i++) Face(head, Oval(i*Mathf.PI/10), Oval((i+1)*Mathf.PI/10));
                Line(new Vector2(-.04f,-.28f), new Vector2(-.04f,.51f), .12f);
                Face(new Vector2(-.10f,.52f), new Vector2(.34f,.31f), new Vector2(.32f,.08f));
                Face(new Vector2(.32f,.08f), new Vector2(-.10f,.32f), new Vector2(-.10f,.52f));
            }
            else if(kind==Symbol.Spark)
            {
                color=new Color(1,.84f,.33f);
                for(int i=0;i<4;i++)
                {
                    float a=i*Mathf.PI/2;
                    var tip=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.51f;
                    var side=Vector2.Perpendicular(tip)*.29f;
                    Face(tip,side,-side);
                }
            }
            else if(kind==Symbol.Question)
            {
                color = new Color(.64f,.87f,1f);
                Vector2 last = new Vector2(-.29f,.23f);
                for (int i=1;i<=16;i++)
                {
                    float angle = Mathf.Lerp(Mathf.PI, -.46f*Mathf.PI, i/16f);
                    var next = new Vector2(.29f*Mathf.Cos(angle), .23f+.27f*Mathf.Sin(angle));
                    Line(last,next,.12f);
                    last = next;
                }
                Line(last,new Vector2(0,-.20f),.12f);
                Line(new Vector2(0,-.32f),new Vector2(0,-.45f),.13f);
            }
            else if(kind==Symbol.Alert)
            {
                color=new Color(1,.53f,.24f);
                Line(new Vector2(0,.45f),new Vector2(0,-.11f),.16f);
                Line(new Vector2(0,-.24f),new Vector2(0,-.38f),.15f);
            }
            else if(kind==Symbol.Crumb)
            {
                color=new Color(.86f,.61f,.32f);
                for(int i=0;i<4;i++)
                {
                    var c=new Vector2(Mathf.Cos(i*2.4f)*.32f,Mathf.Sin(i*2.4f)*.31f);
                    Face(c+new Vector2(-.07f,-.04f),c+new Vector2(.01f,.11f),c+new Vector2(.10f,-.06f));
                }
            }
            else
            {
                color = new Color(.57f,.73f,1f);
                Line(new Vector2(-.32f,.36f), new Vector2(.32f,.36f), .14f);
                Line(new Vector2(.27f,.33f), new Vector2(-.27f,-.33f), .15f);
                Line(new Vector2(-.32f,-.36f), new Vector2(.32f,-.36f), .14f);
            }
            int frontCount = vertices.Count;
            if (kind != Symbol.Crumb) AddDepth(vertices, triangles);
            var mesh = new Mesh { name = kind.ToString() };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var colors = new Color[vertices.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = i < frontCount ? color : Color.Lerp(color, Color.black, .32f);
            mesh.colors = colors;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static void AddDepth(List<Vector3> vertices, List<int> triangles)
        {
            // Stroke triangles share positions even when their indices differ. Only outline edges need a wall.
            var outline = new Dictionary<(Vector2Int,Vector2Int),(int a,int b)>();
            Vector2Int Key(int index) => Vector2Int.RoundToInt((Vector2)vertices[index]*10000f);
            int count = vertices.Count;
            int faces = triangles.Count;
            for (int i=0;i<count;i++) vertices.Add(vertices[i]+Vector3.forward*.13f);
            for (int i=0;i<faces;i+=3)
            {
                triangles.Add(triangles[i+2]+count);
                triangles.Add(triangles[i+1]+count);
                triangles.Add(triangles[i]+count);
                for (int k=0;k<3;k++)
                {
                    int a=triangles[i+k], b=triangles[i+(k+1)%3];
                    var from=Key(a);
                    var to=Key(b);
                    if (from!=to && !outline.Remove((to,from))) outline[(from,to)]=(a,b);
                }
            }
            foreach (var edge in outline.Values)
            {
                triangles.Add(edge.a); triangles.Add(edge.a+count); triangles.Add(edge.b);
                triangles.Add(edge.b); triangles.Add(edge.a+count); triangles.Add(edge.b+count);
            }
        }

        private void OnDestroy()
        {
            if (paint) Destroy(paint);
            foreach (var mesh in meshes.Values) Destroy(mesh);
        }
    }
}
