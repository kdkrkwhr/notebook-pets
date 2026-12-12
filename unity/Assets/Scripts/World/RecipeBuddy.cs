using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed partial class RecipeBuddy : MonoBehaviour
    {
        private sealed class Joint
        {
            public Transform Bone;
            public Vector3 Pivot, Foot, RestLocalPosition;
            public Bounds RestBounds;
            public bool Leg, Arm, Crest, Tail, Body;
            public int Side, Diagonal;
        }

        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly Dictionary<string,Joint> joints = new Dictionary<string,Joint>();
        private readonly Dictionary<string,Mesh> solids = new Dictionary<string,Mesh>();
        private readonly Dictionary<string,Material> paints = new Dictionary<string,Material>();
        private sealed class HitMesh
        {
            public Vector3[] Vertices;
            public int[] Triangles;
        }
        private readonly Dictionary<Mesh,HitMesh> hitMeshes = new Dictionary<Mesh,HitMesh>();
        private Transform motion, presentation;
        private string recipeJson, speciesKey, elementKey;
        private int growthStage;
        private bool aiDesign;
        private ModularBuddyCatalog modular;
        private float presentationLift;
        public float BodyHeight { get; private set; }
        public float FaceHeight { get; private set; }
        private MeshRenderer[] partRenderers;
        public PetProceduralAnimator Animator { get; private set; }
        internal PetSegmentWaveAnimator Segments { get; private set; }
        private Vector3 groundNormal = Vector3.up;
        private PetVisualEnhancer enhancer;
        internal PetEquipmentManager Equipment { get; private set; }
        private bool hover;
        internal bool Hovers => hover;
        private float stride, scale, idlePhase, effort;
        public float Speed { get; private set; }
        public float FeedingReach { get; private set; }
        private static readonly HashSet<string> ValidJoints = new HashSet<string> {
            "body", "crest", "tail", "armL", "armR", "legFL", "legFR", "legBL", "legBR"
        };
        private static readonly HashSet<string> ValidShapes = new HashSet<string> {
            "oval", "box", "cone", "leaf", "drop", "stroke"
        };

        private static FormatException Invalid() => new FormatException(GameLanguage.Text("버디의 3D 도안을 읽을 수 없습니다.", "Couldn't read your buddy's 3D design."));

        private static Vector3 ReadVector(JToken value, float limit, bool positive = false)
        {
            if (!(value is JArray array) || array.Count != 3) throw Invalid();
            var result = new Vector3();
            for (int i = 0; i < 3; i++)
            {
                if (array[i].Type != JTokenType.Float && array[i].Type != JTokenType.Integer) throw Invalid();
                float x = (float)array[i];
                if (!(Mathf.Abs(x) <= limit) || (positive && x <= 0)) throw Invalid();
                result[i] = x;
            }
            return result;
        }

        private static Vector3 Mirror(Vector3 xyz) => new Vector3(xyz.x,xyz.y,-xyz.z);

        public static RecipeBuddy Spawn(Transform parent, string json, string species, int layer, bool showShadow)
            => Spawn(parent, json, species, layer, showShadow, 1, null);

        internal bool Matches(string recipe, string species, int stage, string element) =>
            recipeJson == recipe && speciesKey == species && growthStage == Mathf.Clamp(stage, 1, 4) &&
            ((growthStage == 1 && modular == null) || elementKey == element);

        public static RecipeBuddy Spawn(Transform parent, string json, string species, int layer, bool showShadow,
                                        int stage, string element)
            => SpawnModel(parent, json, species, layer, showShadow, Mathf.Clamp(stage, 1, 4), element);

        internal static RecipeBuddy SpawnAlbumEgg(Transform parent, string json, int layer, string element)
            => SpawnModel(parent, json, null, layer, false, 0, element);

        private static RecipeBuddy SpawnModel(Transform parent, string json, string species, int layer, bool showShadow,
                                              int stage, string element)
        {
            var prefab = Resources.Load<GameObject>("RecipeBuddy");
            var root = Instantiate(prefab, parent, false);
            try
            {
                var actor = root.GetComponent<RecipeBuddy>();
                actor.growthStage = stage;
                actor.recipeJson = json;
                actor.speciesKey = species;
                actor.elementKey = element;
                actor.Build(json, species, layer, showShadow);
                return actor;
            }
            catch
            {
                root.SetActive(false);
                Destroy(root);
                throw;
            }
        }

        private void Build(string json, string species, int layer, bool showShadow)
        {
            JObject document;
            try { document = JObject.Parse(json ?? ""); }
            catch (JsonException e) { throw new FormatException(GameLanguage.Text("버디의 3D 도안을 읽을 수 없습니다.", "Couldn't read your buddy's 3D design."),e); }
            var recipe = document["recipe"] ?? document;
            var parts = recipe["parts"] as JArray;
            string gait = (string)recipe["gait"];
            if (parts == null || parts.Count < 1 || parts.Count > 60 ||
                (gait != "hover" && gait != "biped" && gait != "quadruped")) throw Invalid();
            // Preserve the appearance of older notebooks. New designs already contain the AI's baby geometry.
            aiDesign = (string)recipe["designSource"] == "ai-reference-v1";
            if ((string)recipe["designSource"] == "modular-v1")
            {
                modular = new ModularBuddyCatalog(recipe["modular"], species);
                if (string.IsNullOrEmpty(elementKey)) elementKey = (string)recipe["modular"]["sourceElement"];
            }
            bool legacyFigurine = growthStage == 1 && !aiDesign && modular == null;
            hover = modular != null ? modular.Hovers : gait == "hover" || legacyFigurine && (species == "ghost" || species == "fairy");
            presentation = new GameObject("Presentation").transform;
            presentation.SetParent(transform, false);
            var visual = new GameObject("Visual Root").transform;
            visual.SetParent(presentation, false);
            motion = new GameObject("보행").transform;
            motion.SetParent(visual,false);
            enhancer = GetComponent<PetVisualEnhancer>();
            Animator = GetComponent<PetProceduralAnimator>();
            var drawing = new List<RecipePiece>(parts.Count);
            foreach (JToken part in parts) drawing.Add(ReadPiece(part));
            List<Transform> juvenileFace = null;
            if (modular != null) BuildModular(layer);
            else if (legacyFigurine) juvenileFace = BuildJuvenile(drawing, species, layer);
            else foreach (var part in drawing) BuildPart(part, layer);
            joints.TryGetValue("body", out var body);
            joints.TryGetValue("tail", out var tail);
            var rig = legacyFigurine || modular != null ? new PetSegmentRig() :
                new PetSegmentRig(motion, body?.Bone, tail?.Bone, motion.GetComponentsInChildren<MeshFilter>());

            var all = new Bounds();
            bool firstJoint = true;
            float shortest = 10;
            foreach (var entry in joints)
            {
                var joint = entry.Value;
                bool firstPoint = true;
                var bounds = new Bounds();
                foreach (Transform piece in joint.Bone)
                {
                    foreach (var vertex in piece.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        Vector3 p = piece.localPosition + piece.localRotation * Vector3.Scale(piece.localScale,vertex);
                        if (firstPoint) { bounds = new Bounds(p,Vector3.zero); joint.Foot = p; firstPoint = false; }
                        else bounds.Encapsulate(p);
                        if (p.y < joint.Foot.y) joint.Foot = p;
                    }
                }
                if (firstJoint) { all = bounds; firstJoint = false; } else all.Encapsulate(bounds);
                joint.Pivot = bounds.center;
                joint.RestBounds = bounds;
                if (joint.Leg || joint.Arm) joint.Pivot.y = bounds.max.y;
                if (joint.Crest) joint.Pivot.y = bounds.min.y;
                if (joint.Leg) shortest = Mathf.Min(shortest, joint.Pivot.y - joint.Foot.y);
                joint.Bone.localPosition = joint.Pivot;
                foreach (Transform piece in joint.Bone) piece.localPosition -= joint.Pivot;
            }
            float baseScale = 1.36f / Mathf.Max(.02f,all.size.y);
            scale = baseScale * (1f + .105f * Mathf.Max(0, growthStage - 1));
            BodyHeight = all.size.y * scale;
            var torso = FindGrowthJoint();
            FaceHeight = Mathf.Clamp((torso.RestBounds.center.y + torso.RestBounds.extents.y * .36f - all.min.y) * scale,
                BodyHeight * .3f, BodyHeight * .93f);
            if (legacyFigurine) FaceHeight = (JuvenileEyeHeight(species) - all.min.y) * scale;
            if (modular != null) FaceHeight = (modular.EyeY-all.min.y)*scale;
            if (growthStage > 1) Grow(torso, all.size.y, layer);
            FeedingReach = Mathf.Clamp(all.extents.z * scale + .16f, .55f, 1.5f);
            motion.localPosition = new Vector3(-all.center.x, -all.min.y, -all.center.z) * scale;
            motion.localScale = Vector3.one * scale;
            stride = Mathf.Clamp(1.5f*shortest,.34f,1);
            Speed = hover || shortest >= 10 ? 1.6f : stride * baseScale / .84f * 2.35f;
            partRenderers = motion.GetComponentsInChildren<MeshRenderer>();
            Equipment = gameObject.AddComponent<PetEquipmentManager>();
            bool wearsBodyItems = drawing.Exists(part => part.Bone == "body");
            if (!wearsBodyItems) Equipment.BindMissingBody(motion, all);
            foreach (var joint in joints.Values)
            {
                if (joint.Body && wearsBodyItems) Equipment.BindBody(joint.Bone, joint.RestBounds, joint.Pivot);
                if (joint.Leg || joint.Arm)
                    Equipment.BindLimb(joint.Bone, joint.Foot - joint.Pivot, joint.RestBounds.size);
            }
            // Grown wings are animated separately and never double as hands or feet.
            var visualBounds = new Bounds();
            for (int i = 0; i < partRenderers.Length; i++)
            {
                var part = partRenderers[i];
                var local = motion.worldToLocalMatrix * part.localToWorldMatrix;
                var bounds = part.localBounds;
                for (int j = 0; j < 8; j++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((j & 1) == 0 ? -1 : 1, (j & 2) == 0 ? -1 : 1, (j & 4) == 0 ? -1 : 1));
                    var point = local.MultiplyPoint3x4(corner);
                    if (i == 0 && j == 0) visualBounds = new Bounds(point, Vector3.zero);
                    else visualBounds.Encapsulate(point);
                }
            }
            Equipment.BindAura(motion, visualBounds);
            Transform neck = null;
            if (legacyFigurine)
            {
                neck = BindJuvenileHead(body, juvenileFace);
                GroupJuvenileEyes(neck);
                if (tail != null) rig.BindJuvenileTail(motion, tail.Bone);
            }
            else if (modular != null)
            {
                GroupJuvenileEyes(body.Bone);
                BindModuleSockets();
            }
            else rig.BindLinks(motion, body?.Bone, tail?.Bone);
            foreach (var joint in joints.Values)
            {
                if (modular == null && !legacyFigurine && (joint.Leg || joint.Arm || joint.Crest))
                    rig.Attach(motion, joint.Bone, joint.Crest);
                joint.RestLocalPosition = joint.Bone.localPosition;
            }
            motion.localRotation = rig.FrontCorrection;
            motion.localPosition = rig.FrontCorrection * motion.localPosition;
            Segments = GetComponent<PetSegmentWaveAnimator>();
            Segments.Bind(motion, rig);
            Animator.Bind(visual, hover, species == "slime", neck);
            GetComponent<PetBlinkController>().Bind(visual);
            enhancer.Bind(all.size.x * scale, all.size.z * scale, layer, showShadow);
            Pose(0, Vector3.zero);
        }

        public void SetGround(Vector3 position, Vector3 normal)
        {
            transform.localPosition = position;
            SetGroundNormal(normal);
        }

        internal void SetGroundNormal(Vector3 normal)
        {
            groundNormal = (transform.parent ? transform.parent.TransformDirection(normal) : normal).normalized;
            if (groundNormal.sqrMagnitude < .5f) groundNormal = Vector3.up;
            enhancer.SetGroundNormal(normal);
        }

        // The root and contact shadow always stay on the sampled ground, including during a reveal.
        internal void SetPresentation(float lift, float turn)
        {
            presentationLift = lift;
            presentation.localPosition = Vector3.up * lift;
            presentation.localRotation = Quaternion.Euler(0f, turn, 0f);
            enhancer.SetHeight(Animator.HeightAboveGround + lift);
        }

        internal Bounds VisibleBounds()
        {
            var bounds = partRenderers[0].bounds;
            for (int i = 1; i < partRenderers.Length; i++) bounds.Encapsulate(partRenderers[i].bounds);
            Equipment.Encapsulate(ref bounds);
            return bounds;
        }

        internal int RenderLayer => partRenderers[0].gameObject.layer;

        internal void SetRenderLayer(int layer)
        {
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
                renderer.gameObject.layer = layer;
        }

        public bool HitBy(Ray ray, bool precise = false)
        {
            foreach (var part in partRenderers)
            {
                if (!part.bounds.IntersectRay(ray)) continue;
                if (!precise) return true;
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                if (!hitMeshes.TryGetValue(mesh, out var shape))
                {
                    shape = new HitMesh { Vertices = mesh.vertices, Triangles = mesh.triangles };
                    hitMeshes.Add(mesh, shape);
                }
                // Local mesh vertices stay valid as the animated limbs move.
                // Test both triangle windings and exclude hits behind the ray.
                Matrix4x4 inverse = part.transform.worldToLocalMatrix;
                var origin = inverse.MultiplyPoint3x4(ray.origin);
                var direction = inverse.MultiplyVector(ray.direction).normalized;
                var triangles = shape.Triangles;
                var vertices = shape.Vertices;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = vertices[triangles[i]];
                    var ab = vertices[triangles[i+1]] - a;
                    var ac = vertices[triangles[i+2]] - a;
                    var p = Vector3.Cross(direction, ac);
                    float determinant = Vector3.Dot(ab, p);
                    if (Mathf.Abs(determinant) < .0000001f) continue;
                    var relative = origin - a;
                    float u = Vector3.Dot(relative, p) / determinant;
                    if (u < 0 || u > 1) continue;
                    var q = Vector3.Cross(relative, ab);
                    float v = Vector3.Dot(direction, q) / determinant;
                    if (v >= 0 && u + v <= 1 && Vector3.Dot(ac, q) / determinant >= 0) return true;
                }
            }
            return false;
        }

        private sealed class RecipePiece
        {
            public string Name, Bone, Shape;
            public Mesh Geometry;
            public bool VertexPaint;
            public Color Color;
            public Vector3 Position, Size;
            public Quaternion Rotation;
            public Vector3[] Points;
            public float Radius;
        }

        private static RecipePiece ReadPiece(JToken part)
        {
            if (!(part is JObject)) throw Invalid();
            string boneName = (string)part["joint"], kind = (string)part["shape"], hex = (string)part["color"];
            if (!ValidJoints.Contains(boneName) || !ValidShapes.Contains(kind) || hex == null || hex.Length != 7 ||
                hex[0] != '#' || !ColorUtility.TryParseHtmlString(hex, out var color)) throw Invalid();
            var piece = new RecipePiece { Name = (string)part["name"] ?? kind, Bone = boneName, Shape = kind, Color = color };
            if (kind == "stroke")
            {
                if (!(part["points"] is JArray coords) || coords.Count < 2 || coords.Count > 12) throw Invalid();
                piece.Points = new Vector3[coords.Count];
                for (int i = 0; i < coords.Count; i++) piece.Points[i] = Mirror(ReadVector(coords[i], 5));
                piece.Radius = (float?)part["radius"] ?? 0;
                if (!(piece.Radius > 0 && piece.Radius <= 1)) throw Invalid();
            }
            else
            {
                piece.Position = Mirror(ReadVector(part["p"], 5));
                piece.Size = ReadVector(part["s"], 5, true);
                Vector3 rot = part["r"] == null ? Vector3.zero : ReadVector(part["r"], 360);
                piece.Rotation = Quaternion.AngleAxis(-rot.x, Vector3.right) *
                    Quaternion.AngleAxis(-rot.y, Vector3.up) * Quaternion.AngleAxis(rot.z, Vector3.forward);
            }
            return piece;
        }

        private Transform BuildPart(RecipePiece piece, int layer)
        {
            string boneName = piece.Bone, kind = piece.Shape;
            if (!joints.TryGetValue(boneName,out var joint))
            {
                var bone = new GameObject(boneName).transform;
                bone.SetParent(motion,false);
                int side = boneName.EndsWith("L",StringComparison.Ordinal) ? -1 : 1;
                joint = new Joint { Bone = bone, Leg = boneName.StartsWith("leg",StringComparison.Ordinal),
                    Arm = boneName.StartsWith("arm",StringComparison.Ordinal), Side = side,
                    Diagonal = boneName.Contains("B") ? -side : side,
                    Crest = boneName == "crest", Tail = boneName == "tail", Body = boneName == "body" };
                joints.Add(boneName,joint);
            }
            var obj = new GameObject(piece.Name) { layer = layer };
            obj.transform.SetParent(joint.Bone, false);
            string hex = ColorUtility.ToHtmlStringRGB(piece.Color);
            if (piece.VertexPaint) hex = "mesh:" + hex;
            if (!paints.TryGetValue(hex, out var paint))
            {
                paint = enhancer.CreatePetMaterial(piece.Color, growthStage == 1 || modular != null);
                if (piece.VertexPaint) paint.SetFloat("_VertexPigment",1f);
                if (speciesKey == "plant" && !aiDesign && (growthStage == 1 || modular != null))
                    paint.SetFloat("_Satin",1f);
                if (modular != null) paint.SetFloat("_OutlinePixels", .72f);
                paints.Add(hex, paint);
                owned.Add(paint);
            }
            Mesh mesh;
            if (kind == "stroke")
            {
                mesh = BuddyGeometry.Stroke(piece.Points, piece.Radius, growthStage == 1 ? 32 : 8, roundEnds: aiDesign);
                owned.Add(mesh);
            }
            else
            {
                if (piece.Geometry != null)
                {
                    mesh = piece.Geometry;
                    owned.Add(mesh);
                }
                else if (!solids.TryGetValue(kind, out mesh))
                {
                    mesh = BuddyGeometry.Solid(kind);
                    solids.Add(kind, mesh);
                    owned.Add(mesh);
                }
                obj.transform.localPosition = piece.Position;
                obj.transform.localScale = piece.Size;
                obj.transform.localRotation = piece.Rotation;
            }
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return obj.transform;
        }

        public void Pose(float dt, Vector3 planarVelocity, Camera idleView = null)
        {
            Equipment.Advance(dt);
            if (idleView && planarVelocity.sqrMagnitude < .000001f)
                Animator.Face(transform.InverseTransformDirection(-idleView.transform.forward), dt);
            Animator.Step(dt, planarVelocity, Speed, stride * scale);
            enhancer.SetHeight(Animator.HeightAboveGround + presentationLift);
            effort = Mathf.MoveTowards(effort, Mathf.Clamp01(planarVelocity.magnitude / Speed), dt * 7);
            idlePhase = Mathf.Repeat(idlePhase + dt * (hover ? .56f : .38f), 1);
            float phase = Animator.StridePhase;
            float angle = phase*2*Mathf.PI, wave = Mathf.Sin(angle);
            float idle = idlePhase * 2 * Mathf.PI;
            if (wings[0])
            {
                float flap = 3f * Mathf.Sin(idle) + 7f * wave * effort;
                wings[0].localRotation = Quaternion.Euler(0f, 0f, flap);
                wings[1].localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
            foreach (var joint in joints.Values)
            {
                float pitch = joint.Leg ? -.42f*joint.Diagonal*wave*effort : 0;
                if (joint.Arm) pitch = Mathf.Lerp(.035f*Mathf.Sin(idle),.20f*wave,effort)*joint.Side + Animator.WorkReach;
                float roll = 0;
                if (joint.Crest)
                {
                    roll = Mathf.Lerp(.035f*Mathf.Sin(idle-.7f),.085f*Mathf.Sin(angle-.7f),effort);
                    if (speciesKey == "plant" || modular?.Head == "SproutLeaf")
                    {
                        pitch = Animator.LeafBend * Mathf.Deg2Rad;
                        roll += pitch * .65f;
                    }
                }
                if (Segments.SegmentCount == 0 && joint.Tail) roll = Mathf.Lerp(.065f*Mathf.Sin(idle-.4f),.13f*Mathf.Sin(angle-.4f),effort);
                if (Segments.SegmentCount == 0 && hover && joint.Body) roll = .025f*Mathf.Sin(idle);
                var rotation = Quaternion.AngleAxis(pitch*Mathf.Rad2Deg,Vector3.right) *
                               Quaternion.AngleAxis(roll*Mathf.Rad2Deg,Vector3.forward);
                joint.Bone.localRotation = rotation;
                if (!joint.Leg) continue;
                float u = Mathf.Repeat(phase + (joint.Diagonal < 0 ? .5f : 0),1);
                float swing = Mathf.Max(0,2*u-1), smooth = swing*swing*(3-2*swing);
                float travel = stride*(.25f-u+smooth);
                float lift = Mathf.Min(.13f,stride*.19f)*Mathf.Pow(Mathf.Sin(Mathf.PI*swing),2);
                Vector3 foot = joint.Foot + new Vector3(0,lift,-travel);
                joint.Bone.localPosition = joint.RestLocalPosition + (foot - joint.Pivot - rotation*(joint.Foot-joint.Pivot)) * effort;
            }
            Segments.Step(dt, effort, Animator.FacingYaw, planarVelocity, groundNormal);
        }

        private void OnDestroy()
        {
            foreach (var item in owned) if (item) Destroy(item);
        }
    }
}
