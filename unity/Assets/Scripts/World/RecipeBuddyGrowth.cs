using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed partial class RecipeBuddy
    {
        private readonly Transform[] wings = new Transform[2];

        private readonly struct GrowthStyle
        {
            public readonly Color32 Color;
            // Midpoint and tip of the crest, in the plane of its silhouette.
            public readonly Vector2 Bend, Tip;
            public readonly float Width, FeatherRise;
            public readonly int Facets;

            public GrowthStyle(byte r, byte g, byte b, float x, float y, float tipX, float tipY,
                               float width, float rise, int facets = 12)
            {
                Color = new Color32(r, g, b, 255);
                Bend = new Vector2(x, y);
                Tip = new Vector2(tipX, tipY);
                Width = width;
                FeatherRise = rise;
                Facets = facets;
            }
        }

        private static GrowthStyle StyleFor(string element)
        {
            switch (element)
            {
                case "fire":    return new GrowthStyle(244, 120, 64, .09f, .11f, .045f, .28f, .062f, .29f);
                case "water":   return new GrowthStyle(74, 180, 218, .14f, .07f, .19f, .18f, .080f, .10f);
                case "thunder": return new GrowthStyle(244, 183, 48, .15f, .09f, .18f, .29f, .066f, .35f, 4);
                case "nature":  return new GrowthStyle(103, 180, 109, .09f, .12f, .13f, .28f, .054f, .19f);
                case "wind":    return new GrowthStyle(102, 203, 183, .12f, .12f, .26f, .19f, .059f, .08f);
                case "earth":   return new GrowthStyle(200, 151, 88, .07f, .14f, .075f, .20f, .091f, .18f, 5);
                case "dark":    return new GrowthStyle(157, 115, 199, .15f, .09f, .065f, .26f, .070f, .32f, 8);
                default:        return new GrowthStyle(238, 202, 116, .04f, .14f, .10f, .27f, .054f, .23f);
            }
        }

        internal static Color ElementTint(string element) => StyleFor(element).Color;

        private Joint FindGrowthJoint()
        {
            if (joints.TryGetValue("body", out var torso)) return torso;
            Joint largest = null;
            foreach (var joint in joints.Values)
                if (largest == null || joint.RestBounds.size.sqrMagnitude > largest.RestBounds.size.sqrMagnitude)
                    largest = joint;
            return largest;
        }

        // Pick attachment points on the drawn volumes, including asymmetric and stroke-only drawings.
        // Desired targets are in torso coordinates before growth. Return positions relative to its joint.
        private static Vector3[] GrowthAnchors(Joint torso)
        {
            var bounds = torso.RestBounds;
            var targets = new[] {
                new Vector3(-.46f, .99f, .03f), new Vector3(.46f, .99f, .03f),
                new Vector3(-.98f, .16f, .48f), new Vector3(.98f, .16f, .48f),
                new Vector3(0, 1f, .24f)
            };
            var closest = new Vector3[targets.Length];
            var distances = new float[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                targets[i] = bounds.center - torso.Pivot + Vector3.Scale(bounds.extents, targets[i]);
                distances[i] = float.PositiveInfinity;
            }
            foreach (Transform piece in torso.Bone)
            {
                var mesh = piece.GetComponent<MeshFilter>().sharedMesh;
                var toBone = Matrix4x4.TRS(piece.localPosition, piece.localRotation, piece.localScale);
                foreach (var vertex in mesh.vertices)
                {
                    Vector3 p = toBone.MultiplyPoint3x4(vertex);
                    for (int i = 0; i < targets.Length; i++)
                    {
                        float distance = (p - targets[i]).sqrMagnitude;
                        if (distance >= distances[i]) continue;
                        distances[i] = distance;
                        closest[i] = p;
                    }
                }
            }
            return closest;
        }

        private void Grow(Joint torso, float height, int layer)
        {
            var anchors = GrowthAnchors(torso);
            var style = StyleFor(elementKey);
            var main = enhancer.CreatePetMaterial(style.Color);
            var highlight = enhancer.CreatePetMaterial(Color.Lerp(style.Color, new Color(1f, .97f, .85f), .57f));
            owned.Add(main);
            owned.Add(highlight);
            float size = height * (.92f + (growthStage - 2) * .18f);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var crown = new GameObject("성장 장식").transform;
                crown.SetParent(torso.Bone, false);
                crown.localPosition = anchors[i];
                crown.localScale = Vector3.one * size;
                var bend = new Vector3(side * style.Bend.x, style.Bend.y, .055f);
                var tip = new Vector3(side * style.Tip.x, style.Tip.y, .105f);
                Vector3 upper = Vector3.Lerp(bend, tip, .58f);
                if (elementKey == "thunder") upper.x -= side * .085f;
                if (elementKey == "fire" || elementKey == "dark") upper.x += side * .045f;
                Blade(crown, layer, main, Vector3.down * .026f, bend, upper, tip, style.Width, .76f, style.Facets);
                if (elementKey == "nature" || elementKey == "light" || growthStage == 4)
                    Blade(crown, layer, highlight, bend * .75f, bend + new Vector3(side * .046f, .014f, .012f),
                        bend + new Vector3(side * .073f, .034f, .027f), bend + new Vector3(side * .082f, .090f, .040f),
                        style.Width * .47f, .82f, style.Facets);

                if (growthStage < 3) continue;
                var wing = new GameObject("날개").transform;
                wing.SetParent(torso.Bone, false);
                wing.localPosition = anchors[i + 2];
                wing.localScale = Vector3.one * size;
                wings[i] = wing;
                // Overlapping flight feathers form a continuous, swept three-dimensional fan.
                int count = growthStage == 4 ? 4 : 3;
                for (int j = 0; j < count; j++)
                {
                    float t = (float)j / (count - 1);
                    float outward = Mathf.Lerp(.39f, .23f, t) * (growthStage == 4 ? 1.23f : 1f);
                    var end = new Vector3(side * outward, style.FeatherRise - .28f * t, .23f + .16f * t);
                    var mid = new Vector3(side * outward * .58f, style.FeatherRise * .65f - .13f * t, .105f + .12f * t);
                    var shoulder = new Vector3(-side * .035f, -.03f * t, -.025f + .032f * t);
                    var ridge = Vector3.Lerp(mid, end, .55f) + Vector3.up * (elementKey == "dark" ? -.05f : .035f);
                    Blade(wing, layer, j % 2 == 0 ? main : highlight, shoulder, mid, ridge, end,
                        style.Width * 1.45f, .45f, style.Facets);
                }
            }
            if (growthStage == 4)
            {
                var crown = new GameObject("왕관의 중심").transform;
                crown.SetParent(torso.Bone, false);
                crown.localPosition = anchors[4];
                crown.localScale = Vector3.one * size;
                Blade(crown, layer, highlight, Vector3.down * .025f, new Vector3(0f, .09f, .035f),
                    new Vector3(0f, .16f, .07f), new Vector3(0, .24f, .10f), .07f, .82f, 6);
            }
        }

        private void Blade(Transform parent, int layer, Material material, Vector3 root, Vector3 bend,
                           Vector3 ridge, Vector3 tip, float width, float thickness, int sides)
        {
            var path = new[] {root, Vector3.Lerp(root, bend, .45f), bend, ridge, tip};
            var widths = new[] {.40f, .86f, 1f, .56f, .012f};
            var verts = new Vector3[path.Length * sides];
            var triangles = new int[(path.Length - 1) * sides * 6];
            for (int ring = 0; ring < path.Length; ring++)
            {
                var tangent = (path[Mathf.Min(ring + 1, path.Length - 1)] - path[Mathf.Max(0, ring - 1)]).normalized;
                var across = Vector3.Cross(tangent, Vector3.forward).normalized;
                var deep = Vector3.Cross(across, tangent).normalized;
                for (int i = 0; i < sides; i++)
                {
                    float theta = i * 2f * Mathf.PI / sides;
                    int a = ring * sides + i, b = ring * sides + (i + 1) % sides;
                    verts[a] = path[ring] + width * widths[ring] *
                        (across * Mathf.Cos(theta) + deep * (thickness * Mathf.Sin(theta)));
                    if (ring == path.Length - 1) continue;
                    int k = a * 6;
                    triangles[k] = a; triangles[k+1] = a+sides; triangles[k+2] = b;
                    triangles[k+3] = b; triangles[k+4] = a+sides; triangles[k+5] = b+sides;
                }
            }
            var mesh = new Mesh { name = "성장 장식", vertices = verts, triangles = triangles };
            mesh.RecalculateNormals();
            owned.Add(mesh);
            var part = new GameObject("장식 조각") { layer = layer };
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
