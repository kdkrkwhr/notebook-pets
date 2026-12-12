using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    // World-space silhouettes stay legible when the camera orbits or zooms.
    internal sealed class PetCareEffects : MonoBehaviour
    {
        internal enum Symbol { Heart, Note, Sleep, Spark, Alert, Crumb, Coin, Question, Star, Sweat, Dot }

        private const int Capacity = 12;
        private const float Lifetime = 1.12f;

        private struct Mote
        {
            public Vector3 Origin;
            public float Age, Side;
        }

        // One draw batch per silhouette. Simulated explicitly so pausing, fast-forward
        // and ending a replay also pause, advance and clear its feedback.
        private sealed class Batch
        {
            public ParticleSystem System;
            public Mesh Mesh;
            public int Count;
            public readonly Mote[] Motes = new Mote[Capacity];
            public readonly ParticleSystem.Particle[] Particles = new ParticleSystem.Particle[Capacity];
        }

        private readonly Dictionary<Symbol, Batch> batches = new Dictionary<Symbol, Batch>();
        private Material paint;
        private int sequence;

        internal int ActiveCount(Symbol symbol) => batches.TryGetValue(symbol, out var batch) ? batch.Count : 0;

        private Batch Pool(Symbol kind, Material overlay = null)
        {
            if (batches.TryGetValue(kind, out var existing)) return existing;
            var go = new GameObject(kind.ToString()) { layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = Capacity;
            main.startSpeed = 0;
            main.startRotation3D = true;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var batch = new Batch { System = ps, Mesh = MakeSymbol(kind) };
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            // Painted already decodes sRGB. The mesh stream must be packed RGBA8 for CPU particles.
            renderer.applyActiveColorSpace = overlay != null;
            renderer.mesh = batch.Mesh;
            if (!overlay && !paint) paint = Scenery.Paint();
            renderer.sharedMaterial = overlay ? overlay : paint;
            if (overlay) renderer.sortingOrder = 101;
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play(false);
            ps.Pause(false);
            batches.Add(kind, batch);
            return batch;
        }

        public void Emit(Symbol symbol, Vector3 anchor, Camera camera, float scatter = 0, float delay = 0)
        {
            var batch = Pool(symbol);
            if (batch.Count == Capacity) return;
            Vector3 origin = anchor + camera.transform.right * scatter;
            if (symbol != Symbol.Coin && symbol != Symbol.Crumb)
                for (int i = 0; i < batch.Count; i++)
                {
                    var earlier = batch.Motes[i];
                    if (earlier.Age < .18f && (earlier.Origin - origin).sqrMagnitude < .04f) return;
                }
            batch.Motes[batch.Count++] = new Mote {
                Origin = origin, Age = -delay, Side = sequence++ % 2 == 0 ? 1f : -1f
            };
            Render(batch, symbol, 0f, camera.transform);
        }

        public void Step(float dt, Camera camera)
        {
            foreach (var pair in batches)
                if (pair.Value.Count > 0 && pair.Key != Symbol.Dot)
                    Render(pair.Value, pair.Key, dt, camera.transform);
        }

        private static void Render(Batch batch, Symbol kind, float dt, Transform view)
        {
            int visible = 0;
            for (int i = batch.Count - 1; i >= 0; i--)
            {
                var mote = batch.Motes[i];
                mote.Age += dt;
                if (mote.Age >= Lifetime)
                {
                    batch.Motes[i] = batch.Motes[--batch.Count];
                    continue;
                }
                batch.Motes[i] = mote;
                if (mote.Age < 0) continue;
                float t = mote.Age / Lifetime;
                float rise = 1f - (1f-t)*(1f-t);
                float side = mote.Side;
                float width = .38f;
                float x = side * (.29f + .28f*t + .06f*Mathf.Sin(t*7f));
                float y = .1f + .87f*t;
                float yaw = side * Mathf.Lerp(22f, -12f, t);
                float roll = side * (12f - 24f*t);
                switch (kind)
                {
                    case Symbol.Coin:
                        x = 0; y = .12f + 1.15f * rise; yaw = t*310f; roll = side*9f; width = .42f;
                        break;
                    case Symbol.Sleep:
                        x = .2f + .48f*t + .075f*Mathf.Sin(t*8f);
                        y = .08f + t; width = .17f + .27f*t; roll = 14f * Mathf.Sin(t*5f);
                        break;
                    case Symbol.Crumb:
                        x = side * .18f * rise; y = .38f * Mathf.Sin(t*Mathf.PI); width = .26f;
                        break;
                    case Symbol.Star:
                    case Symbol.Sweat:
                        x = (kind == Symbol.Star ? -1 : 1) * (.19f + .47f*rise);
                        y = .21f + .45f*rise - .68f*t*t;
                        roll = kind == Symbol.Star ? t*220f : -25f; width = kind == Symbol.Star ? .36f : .27f;
                        break;
                }
                var position = mote.Origin + view.right*x + Vector3.up*y - view.forward*.22f;
                float size = width * Mathf.SmoothStep(.35f, 1f, t*6f) * (1f - Mathf.SmoothStep(0, 1, (t-.73f)/.27f));
                batch.Particles[visible++] = Particle(position, view.rotation * Quaternion.Euler(0, yaw, roll), size, Color.white);
            }
            batch.System.SetParticles(batch.Particles, visible);
        }

        private static ParticleSystem.Particle Particle(Vector3 position, Quaternion rotation, float size, Color color) =>
            new ParticleSystem.Particle {
                position = position, rotation3D = rotation.eulerAngles, startColor = color,
                startLifetime = Lifetime, remainingLifetime = Lifetime, startSize = size
            };

        internal void ThinkingDots(Camera view, Vector3 center, float unit, float elapsed, Material paper, Color ink)
        {
            var batch = Pool(Symbol.Dot, paper);
            batch.Count = 3;
            for (int i = 0; i < batch.Count; i++)
            {
                float hop = Mathf.Max(0f, Mathf.Sin((elapsed * 1.35f - i * .16f) * 2f * Mathf.PI));
                var offset = new Vector3((i - 1) * 11f, -1.5f + 4f * hop, -1f) * unit;
                batch.Particles[i] = Particle(center + view.transform.rotation * offset,
                    view.transform.rotation, (5.2f + 1.5f * hop) * unit, ink);
            }
            batch.System.SetParticles(batch.Particles, batch.Count);
        }

        public void Clear()
        {
            foreach (var batch in batches.Values)
            {
                batch.Count = 0;
                if (batch.System) batch.System.Clear(false);
            }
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
                // CPU particles still need the vertices after the initial upload in a player.
                return coin.Bake("Gold coin", keepReadable:true);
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
            else if (kind == Symbol.Star || kind == Symbol.Sweat || kind == Symbol.Dot)
            {
                color = kind == Symbol.Star ? new Color(1f, .8f, .16f)
                    : kind == Symbol.Sweat ? new Color(.3f, .79f, 1f) : Color.white;
                int sides = kind == Symbol.Star ? 10 : 20;
                Vector2 Point(int index)
                {
                    float a = index * 2f * Mathf.PI / sides;
                    float radius = kind == Symbol.Star && index % 2 == 1 ? .24f : .5f;
                    if (kind == Symbol.Sweat)
                        return new Vector2(.35f * Mathf.Sin(a) * (1f - .58f * Mathf.Cos(a)), .55f * Mathf.Cos(a));
                    return new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius;
                }
                for (int i = 0; i < sides; i++) Face(Vector2.zero, Point(i), Point(i+1));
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
            var colors = new Color32[vertices.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = i < frontCount ? color : Color.Lerp(color, Color.black, .32f);
            mesh.colors32 = colors;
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
            foreach (var batch in batches.Values) if (batch.Mesh) Destroy(batch.Mesh);
            batches.Clear();
        }
    }
}
