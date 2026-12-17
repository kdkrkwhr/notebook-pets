using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace NoteBuddy.UnityGame
{
    public sealed partial class DungeonGenerator3D : MonoBehaviour
    {
        internal sealed class Theme
        {
            public readonly Color floor, wall, edge, accent, light, haze;
            public Theme(string floor, string wall, string edge, string accent, string light, string haze)
            {
                this.floor = BookInk.Hex(floor); this.wall = BookInk.Hex(wall);
                this.edge = BookInk.Hex(edge); this.accent = BookInk.Hex(accent);
                this.light = BookInk.Hex(light); this.haze = BookInk.Hex(haze);
            }
        }

        private static readonly Dictionary<string,Theme> Themes = new Dictionary<string,Theme> {
            {"hellgate", new Theme("765854","3E3446","AF795F","FF9B46","FFCEA1","82404A")},
            {"icekingdom", new Theme("64899D","375871","A9DEE7","D9F7FF","C4F3FF","9CD5E5")},
            {"dreamforest", new Theme("66816D","384E50","98AF79","DAA7F1","DDDFB5","907EBA")},
            {"sunkenpalace", new Theme("50878A","2B5469","85C9BE","FFC985","9EF5EB","5CAFB8")},
            {"clockworkcity", new Theme("8B755B","4B4543","D4A453","A3E8F1","FFE2A7","A79781")},
            {"forestruins", new Theme("A9AD79","516E56","E3D6A7","FFD167","FFF2CE","BDCB82")},
            {"abandonedlab", new Theme("465976","252E50","87B6C8","66F9D5","D6ECFF","788FD8")},
            {"dragonnest", new Theme("635281","32254B","C39372","FFCE76","F2DEFF","BF90DC")}
        };

        private readonly List<Object> owned = new List<Object>();
        private readonly List<ParticleSystem> emitters = new List<ParticleSystem>();
        private readonly List<Transform> mists = new List<Transform>();
        private Transform scene, chest, lid, treasure;
        private Material paint, mistPaint, enemyPaint, lavaGlow;
        private DungeonEnemyCatalog catalog;
        private float buddyHeight;
        private Mesh mote;
        private Theme theme;
        private string region;
        private int sceneLayer;
        private float effectTime;
        private Vector3[] centers;
        private Vector3[][] routes;
        private Transform[] enemies, rooms;
        private Transform[,] eventMarkers;
        private static readonly Vector3 StartPoint = new Vector3(0,0,-6.4f);

        public Vector3 Entrance => transform.TransformPoint(StartPoint);
        public Transform Guardian { get; private set; }
        internal Transform Chest => chest;
        public Vector3 RoomCenter(int index) => transform.TransformPoint(centers[index]);
        public Transform RoomEnemy(int index) => enemies[index];
        public Vector3[] RouteToRoom(int index) => Array.ConvertAll(routes[index], transform.TransformPoint);

        public void ShowRoomEvent(int index, string eventName)
        {
            int kind = eventName == "sanctuary" ? 0 : eventName == "trap" ? 1 :
                eventName == "fork" || eventName == "crossroads" ? 2 : -1;
            SetVisibleMarker(index,kind);
            if (enemies[index]) enemies[index].gameObject.SetActive(enemies[index] == Guardian);
        }

        private void SetVisibleMarker(int index, int kind)
        {
            if (kind >= 0 && !eventMarkers[index,kind])
            {
                var marker = BuildMarker(rooms[index],kind);
                if (enemies[index] == Guardian && Guardian) marker.localPosition += Vector3.left*1.55f;
                eventMarkers[index,kind] = marker;
            }
            for (int i=0;i<eventMarkers.GetLength(1);i++)
                if (eventMarkers[index,i]) eventMarkers[index,i].gameObject.SetActive(i == kind);
        }

        public Transform SetRoomEnemy(int index, string enemyKind)
        {
            bool resting = enemyKind == "rest" || string.IsNullOrEmpty(enemyKind);
            SetVisibleMarker(index,resting ? 0 : -1);
            var actor = enemyKind == "guardian" ? Guardian : enemies[index];
            if (actor) actor.gameObject.SetActive(!resting);
            return resting ? null : actor;
        }

        // Stable across processes, unlike string.GetHashCode on some Mono/.NET runtimes.
        private static int Seed(string text)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in text) h = (h ^ c) * 16777619;
                return (int)h;
            }
        }

        private Random Initialize(string dungeonId, string seed, int layer, float measuredBuddyHeight)
        {
            if (!Themes.TryGetValue(dungeonId, out var palette)) throw new ArgumentException(GameLanguage.Text("알 수 없는 던전", "Unknown dungeon"), nameof(dungeonId));
            if (layer < 0 || layer > 31) throw new ArgumentOutOfRangeException(nameof(layer));
            Release();
            region = dungeonId; theme = palette; sceneLayer = layer;
            buddyHeight = Mathf.Max(.1f, measuredBuddyHeight);
            catalog = new DungeonEnemyCatalog(region, theme);
            enemyPaint = EncounterStyle.Material(Color.white, vertexPaint:true);
            owned.Add(enemyPaint);
            if (region == "hellgate")
            {
                lavaGlow = new Material(Resources.Load<Shader>("Hideout/EvolutionGlow"));
                owned.Add(lavaGlow);
            }
            scene = Node("던전 · " + region, transform, Vector3.zero);
            var rng = new Random(Seed(region + ":" + seed));
            paint = Scenery.Paint(); mistPaint = Scenery.Paint();
            owned.Add(paint); owned.Add(mistPaint);
            Scenery.Transparent(mistPaint);
            var particle = new DungeonMesh();
            MakeMote(particle);
            mote = particle.Bake("던전 입자",keepReadable:true); owned.Add(mote);
            var sun = HideoutWorld.MakeSun(scene, 1 << layer);
            sun.gameObject.layer = layer;
            sun.color = theme.light;
            sun.transform.localRotation = Quaternion.Euler(48,-22,0);
            return rng;
        }

        public void Build(string dungeonId, int roomCount, string seed, int layer, float measuredBuddyHeight = 1.36f)
        {
            if (roomCount < 3 || roomCount > 6) throw new ArgumentOutOfRangeException(nameof(roomCount));
            var rng = Initialize(dungeonId,seed,layer,measuredBuddyHeight);
            centers = new Vector3[roomCount]; routes = new Vector3[roomCount][]; enemies = new Transform[roomCount];
            rooms = new Transform[roomCount]; eventMarkers = new Transform[roomCount,3];
            for (int i = 1; i < roomCount; i++)
            {
                float x = (rng.Next(2) == 0 ? -1 : 1) * rng.Next(3,7);
                centers[i] = centers[i-1] + new Vector3(x, 0, rng.Next(11,14));
            }
            for (int i = 0; i < roomCount; i++)
            {
                var room = rooms[i] = Node("방 " + (i+1), scene, centers[i]);
                bool final = i == roomCount-1;
                float halfWidth = final ? 4.35f : (float)(3.55 + rng.NextDouble()*.5);
                BuildRoom(room, halfWidth, rng, final);
                BuildPassage(i);
                AddAtmosphere(room, rng);
                if (final)
                {
                    Guardian = BuildEnemy(room, true);
                    enemies[i] = Guardian;
                    BuildChest(room);
                }
                else enemies[i] = BuildEnemy(room, false);
            }
        }

        private Transform Node(string name, Transform parent, Vector3 position)
        {
            var root = new GameObject(name) {layer = sceneLayer};
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            return root.transform;
        }

        private void Attach(Transform node, DungeonMesh geometry, Material material)
        {
            var mesh = geometry.Bake(node.name);
            owned.Add(mesh);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Transform BuildEnemy(Transform room, bool guardian)
        {
            var body = new DungeonMesh();
            var detail = new DungeonMesh();
            string title = catalog.Draw(guardian, body, detail, out var pivot, out var part);
            var root = Node(title, room, new Vector3(0, .035f, guardian ? 2.05f : 1.55f));
            var model = Node("Figure", root, Vector3.zero);
            Attach(model, body, enemyPaint);
            var moving = Node(part, model, pivot);
            Attach(moving, detail, region == "hellgate" && guardian ? lavaGlow : enemyPaint);
            var actor = root.gameObject.AddComponent<DungeonEnemyActor>();
            actor.Bind(model, moving, guardian, region, buddyHeight, title, sceneLayer);
            root.gameObject.SetActive(false);
            return root;
        }

        private void BuildRoom(Transform room, float w, Random random, bool final)
        {
            var g = new DungeonMesh();
            if (region == "forestruins" || region == "abandonedlab" || region == "dragonnest")
            {
                BuildExpeditionRoom(g, w, final, random);
                Attach(room, g, paint);
                return;
            }
            const float d = 3.35f;
            g.Block(new Vector3(0,-.33f,0), w*2+.24f, .6f, d*2+.24f, theme.wall);
            g.Block(new Vector3(0,-.065f,0), w*2, .13f, d*2, theme.floor);
            // Joints, contrasting tiles and inlaid border are part of a single floor mesh.
            int cols = 6, rows = 5;
            for (int row = 0; row < rows; ++row)
                for (int col = 0; col < cols; ++col)
                {
                    var p = new Vector3(-w + (col+.5f)*w*2/cols, .003f, -d + (row+.5f)*d*2/rows);
                    Color tile = Color.Lerp(theme.floor, theme.edge, (float)random.NextDouble()*.19f);
                    g.Block(p, w*2/cols-.035f, .016f, d*2/rows-.035f, tile);
                }
            foreach (int side in new[]{-1,1})
            {
                float wallX = side*w, border = (w-1.12f);
                g.Block(new Vector3(wallX,.23f,0), .24f,.50f,d*2+.12f, theme.wall);
                g.Block(new Vector3(wallX,.51f,0), .35f,.10f,d*2+.22f, theme.edge);
                foreach (int end in new[]{-1,1})
                {
                    Vector3 p = new Vector3(side*(1.12f + border/2), .20f, end*d);
                    g.Block(p, border,.45f,.25f,theme.wall);
                    g.Block(p+Vector3.up*.265f,border+.10f,.1f,.33f,theme.edge);
                }
                g.Block(new Vector3(side*(w-.48f),.02f,0),.075f,.03f,d*2-.6f, theme.edge);
                Vector3 landmark = new Vector3(side*(w-.72f),0,d-.74f);
                BuildLandmark(g, landmark, side);
                BuildSmallProp(g, new Vector3(side*(w-.7f),0,-d+1f), side);
            }
            Attach(room, g, paint);
        }

        private void BuildPassage(int index)
        {
            Vector3 point = centers[index];
            var g = new DungeonMesh();
            if (index == 0)
            {
                routes[0] = new[]{StartPoint, point};
                PassageStrip(g, StartPoint, point + Vector3.back * 3.34f);
            }
            else
            {
                Vector3 prev = centers[index-1];
                float z = (prev.z + point.z)*.5f;
                Vector3 first = new Vector3(prev.x,0,z), second = new Vector3(point.x,0,z);
                routes[index] = new[]{prev,first,second,point};
                PassageStrip(g, prev+Vector3.forward*3.34f, first);
                PassageStrip(g, first, second);
                PassageStrip(g, second, point+Vector3.back*3.34f);
            }
            Attach(Node("연결 통로 " + (index+1), scene, Vector3.zero),g,paint);
        }

        private void PassageStrip(DungeonMesh g, Vector3 a, Vector3 b)
        {
            Vector3 delta = b-a, mid = (a+b)*.5f;
            float length = delta.magnitude, yaw = Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            // Square landings overlap at bends; no rail or pillar obstructs a turn.
            g.Block(mid+Vector3.down*.18f,2.22f,.32f,length+1.95f,theme.wall,yaw);
            g.Block(mid+Vector3.down*.03f,2.10f,.07f,length+1.92f,theme.floor,yaw);
            int stones = Mathf.CeilToInt(length/.74f);
            for (int i=0; i<stones; ++i)
            {
                var p = Vector3.Lerp(a,b,(i+.5f)/stones);
                g.Block(p+Vector3.up*.016f,1.83f,.025f,length/stones-.045f,Color.Lerp(theme.floor,theme.edge,.24f),yaw);
            }
        }

        private Transform BuildMarker(Transform room, int kind)
        {
            var g = new DungeonMesh();
            if (kind == 0)
            {
                g.Prism(P(0,.15f,0),1.63f,.30f,1.63f,theme.edge,12);
                g.Prism(P(0,.307f,0),1.38f,.025f,1.38f,BookInk.Hex("4AB8CC"),12);
                g.Prism(P(-.10f,.325f,-.08f),.81f,.013f,.63f,BookInk.Hex("81E2DC"),12);
                g.Limb(P(0,.34f,.12f),P(0,.63f,.12f),.10f,.66f,BookInk.Hex("B8FFFF"));
                g.Gem(P(0,.72f,.12f),.14f,.23f,.14f,BookInk.Hex("CCFFFF"));
            }
            else if (kind == 1)
            {
                g.Block(P(0,.065f,0),1.35f,.13f,1.08f,theme.wall);
                for (int i=-1;i<=1;i++)
                    for (int j=-1;j<=1;j++)
                        g.Prism(P(i*.38f,.32f,j*.28f),.20f,.41f,.20f,BookInk.Hex("D98B66"),4,0);
            }
            else
            {
                g.Prism(P(0,.11f,0),.64f,.22f,.64f,theme.edge,6);
                g.Block(P(0,.68f,0),.14f,1.19f,.16f,theme.wall);
                for (int s=-1;s<=1;s+=2)
                {
                    var pos = P(s*.21f,.94f+s*.16f,0);
                    g.Block(pos,.65f,.22f,.12f,theme.edge);
                    g.Form(pos+P(s*.37f,0,0),P(.28f,.23f,.13f),theme.accent,4,1,0,
                        Quaternion.Euler(0,0,-90*s));
                }
            }
            var marker = Node(kind == 0 ? "회복의 샘" : kind == 1 ? "가시 함정" : "갈림길 이정표",room,P(0,0,1.55f));
            Attach(marker,g,paint);
            return marker;
        }

        private void MakeMote(DungeonMesh g)
        {
            switch (region)
            {
                case "hellgate": g.Gem(Vector3.zero,.53f,1.25f,.53f,theme.accent); break;
                case "icekingdom":
                    for (int i=0;i<3;i++) g.Form(Vector3.zero,new Vector3(.18f,1,.18f),theme.accent,
                        4,1,1,Quaternion.Euler(0,0,60*i));
                    break;
                case "dreamforest":
                    g.Gem(P(0,0,.16f),.64f,.54f,.82f,BookInk.Hex("FFF19E"));
                    g.Gem(P(0,0,-.20f),.37f,.38f,.48f,theme.wall);
                    for (int s=-1;s<=1;s+=2)
                        g.Gem(P(s*.31f,.10f,-.04f),.52f,.12f,.63f,theme.light);
                    break;
                case "sunkenpalace": g.Gem(Vector3.zero,.8f,1,.8f,theme.light); break;
                case "forestruins":
                    g.Leaf(P(-.42f,-.22f,0), P(.51f,.32f,0), P(-.13f,.25f,0), P(0,0,-.15f), theme.accent, theme.light);
                    break;
                case "abandonedlab":
                    g.Block(Vector3.zero,.46f,.46f,.46f,theme.accent,30);
                    g.Block(P(.38f,-.40f,0),.22f,.22f,.22f,theme.light);
                    break;
                case "dragonnest":
                    g.Gem(Vector3.zero,.35f,1.36f,.35f,theme.light);
                    g.Gem(Vector3.zero,1.12f,.28f,.32f,theme.accent);
                    break;
                default: Wheel(g, Vector3.zero, .54f, theme.edge, theme); break;
            }
        }

        private void AddAtmosphere(Transform room, Random rng, float opacity=.105f)
        {
            var fog = new DungeonMesh();
            var pale = theme.haze; pale.a = opacity;
            for (int i=0;i<4;i++)
            {
                float side = i%2 == 0 ? -1 : 1;
                fog.Gem(new Vector3(side*(3.4f+(float)rng.NextDouble()), .22f+(float)rng.NextDouble()*.28f,
                    (i/2-.5f)*2.5f), 2.4f,.36f,2.6f,pale);
            }
            var mist = Node("옅은 안개", room, Vector3.zero);
            Attach(mist,fog,mistPaint);
            mists.Add(mist);

            bool falling = region == "icekingdom" || region == "forestruins";
            var cloud = Node("공중 입자", room, Vector3.up*(falling ? 2.9f : .25f));
            var particles = cloud.gameObject.AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.useAutoRandomSeed = false;
            particles.randomSeed = (uint)rng.Next(1,int.MaxValue);
            var main = particles.main;
            main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 45; main.startSpeed = 0; main.startLifetime = new ParticleSystem.MinMaxCurve(2f,4.2f);
            main.startSize = region == "clockworkcity" || region == "forestruins" ? new ParticleSystem.MinMaxCurve(.13f,.23f) :
                new ParticleSystem.MinMaxCurve(.055f,region == "dreamforest" ? .15f : .12f);
            if (region == "clockworkcity" || region == "forestruins")
            {
                var rotation = particles.rotationOverLifetime;
                rotation.enabled = true; rotation.separateAxes = true;
                rotation.x = new ParticleSystem.MinMaxCurve(-.5f,.5f);
                rotation.y = new ParticleSystem.MinMaxCurve(.3f,1.0f);
                rotation.z = new ParticleSystem.MinMaxCurve(1.3f,3.1f);
            }
            if (region == "dreamforest")
            {
                // Fireflies brighten and fade while curving through the canopy.
                var glow = particles.sizeOverLifetime;
                glow.enabled = true;
                glow.size = new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
                    new Keyframe(0,.35f),new Keyframe(.30f,1),new Keyframe(.52f,.62f),
                    new Keyframe(.75f,1),new Keyframe(1,0)));
                var noise = particles.noise;
                noise.enabled = true; noise.strength = .42f; noise.frequency = .55f;
            }
            var shape = particles.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(7,.8f,6);
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-.10f,.18f);
            velocity.y = falling ? new ParticleSystem.MinMaxCurve(-.95f,-.50f) : new ParticleSystem.MinMaxCurve(.35f,.8f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.07f,.1f);
            var emission = particles.emission; emission.rateOverTime = region == "icekingdom" ? 9 : 5;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = mote;
            renderer.sharedMaterial = paint; renderer.shadowCastingMode = ShadowCastingMode.Off;
            particles.Simulate(3,true,true,false);
            emitters.Add(particles);
        }

        public void StepEffects(float dt)
        {
            if (dt <= 0) return;
            effectTime += dt;
            foreach (var particles in emitters) particles.Simulate(dt,false,false,false);
            for (int i=0; i<mists.Count; ++i)
                mists[i].localPosition = new Vector3(Mathf.Sin(effectTime*.32f+i)*.26f,
                    Mathf.Sin(effectTime*.63f+i)*.06f,0);
        }

        public void OpenChest(float t)
        {
            if (!chest) return;
            t = Mathf.Clamp01(t);
            chest.gameObject.SetActive(true);
            lid.localRotation = Quaternion.AngleAxis(98f * Mathf.SmoothStep(0,1,t), Vector3.right);
            treasure.gameObject.SetActive(t > .25f);
            treasure.localPosition = Vector3.up * (.26f + t*.32f);
        }

        private void BuildChest(Transform room)
        {
            chest = Node("수호자의 보물 상자",room,new Vector3(1.55f,0,.85f));
            chest.localRotation = Quaternion.Euler(0,-21,0);
            var baseMesh = new DungeonMesh();
            Color gold = BookInk.Hex("F8C55C"), wood = BookInk.Hex("9B614A");
            baseMesh.Block(new Vector3(0,.27f,0),.91f,.48f,.61f,wood);
            foreach (var x in new[]{-.32f,.32f}) baseMesh.Block(new Vector3(x,.27f,0),.09f,.50f,.64f,gold);
            baseMesh.Block(new Vector3(0,.48f,0),.85f,.03f,.55f,theme.wall);
            Attach(chest,baseMesh,paint);
            lid = Node("경첩",chest,new Vector3(0,.50f,.30f));
            var top = new DungeonMesh();
            top.Block(new Vector3(0,.08f,-.30f),.95f,.19f,.65f,wood);
            foreach (var x in new[]{-.32f,.32f}) top.Block(new Vector3(x,.08f,-.30f),.095f,.21f,.67f,gold);
            top.Block(new Vector3(0,.025f,-.64f),.15f,.14f,.055f,gold);
            Attach(lid,top,paint);
            treasure = Node("상자 속 보물",chest,Vector3.zero);
            var gems = new DungeonMesh();
            gems.Gem(Vector3.zero,.36f,.48f,.32f,theme.accent);
            gems.Gem(new Vector3(-.24f,-.08f,0),.20f,.26f,.18f,gold);
            Attach(treasure,gems,paint);
            chest.gameObject.SetActive(false);
        }

        private void Release()
        {
            if (scene) { scene.gameObject.SetActive(false); Discard(scene.gameObject); }
            foreach (var asset in owned) if (asset) Discard(asset);
            owned.Clear(); emitters.Clear(); mists.Clear();
            scene = chest = lid = treasure = Guardian = null;
            spring = closedGate = exitSigil = null;
            effectTime = 0;
        }

        private static void Discard(Object item)
        {
            if (Application.isPlaying) Destroy(item); else DestroyImmediate(item);
        }

        private void OnDestroy() => Release();
    }
}
