using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed partial class RecipeBuddy
    {
        private static float JuvenileEyeHeight(string species) => species == "plant" ? 1.116f : 1.047f;
        private static readonly Vector3 BabyHeadCenter = new Vector3(0f, 1.055f, -.055f);
        private static readonly Vector3 BabyHeadSize = new Vector3(1.04f, .78f, .82f);
        private static readonly Vector3 BabyBodyCenter = new Vector3(0f, .455f, .025f);
        private static readonly Vector3 BabyBodySize = new Vector3(.75f, .91f, .69f);
        private static readonly Color Pearl = new Color32(255, 247, 229, 255);
        private static readonly Color Ink = new Color32(37, 31, 49, 255);

        private static bool Named(RecipePiece p, params string[] words)
        {
            foreach (var word in words)
                if (p.Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // Recipes need not use any particular language or include a named torso. In that case
        // take the color from the largest body volume before considering strokes and ornaments.
        private static RecipePiece LargestPiece(List<RecipePiece> pieces, Predicate<RecipePiece> matches)
        {
            RecipePiece best = null;
            float bestVolume = -1f;
            foreach (var p in pieces)
            {
                if (!matches(p)) continue;
                float volume = p.Shape == "stroke" ? Mathf.Pow(p.Radius, 3) : p.Size.x * p.Size.y * p.Size.z;
                if (volume <= bestVolume) continue;
                best = p;
                bestVolume = volume;
            }
            return best;
        }

        private static RecipePiece Feature(List<RecipePiece> pieces, params string[] words) =>
            LargestPiece(pieces, p => Named(p, words));

        private Transform BabyPart(int layer, string name, string bone, Color color, Vector3 center, Vector3 size,
                                   string shape = "Chibi oval", float roll = 0f, float yaw = 0f, float pitch = 0f)
        {
            return BuildPart(new RecipePiece {
                Name = name, Bone = bone, Shape = shape, Color = color, Position = center, Size = size,
                Rotation = Quaternion.Euler(pitch, yaw, roll)
            }, layer);
        }

        private List<Transform> BuildJuvenile(List<RecipePiece> drawing, string species, int layer)
        {
            var body = LargestPiece(drawing, p => p.Bone == "body" && Named(p, "torso", "body", "몸", "몸통", "가슴"))
                       ?? LargestPiece(drawing, p => p.Bone == "body") ?? LargestPiece(drawing, p => true);
            var head = LargestPiece(drawing, p => PetSegmentRig.IsHead(p.Name)) ?? body;
            Color fur = body.Color, face = head.Color;
            var belly = Feature(drawing, "bib", "belly", "tummy", "chest patch", "배색", "배 무늬");
            Color bib = belly?.Color ?? Color.Lerp(fur, Pearl, .54f);
            BabyPart(layer, "Baby body", "body", fur, BabyBodyCenter, BabyBodySize, "Chibi egg");
            var skull = BabyPart(layer, "Baby head", "body", face, BabyHeadCenter, BabyHeadSize, "Chibi cheek");
            BabyPart(layer, "Tummy bib", "body", bib, new Vector3(0f,.435f,-.274f),
                new Vector3(.47f,.51f,.164f), "Chibi egg", pitch: -6f);

            // Keep the existing mesh hierarchy through bounds and socket fitting.
            // A spot high on the back can be above the chin, so retain its original assignment.
            var features = new List<Transform>(24) { skull };
            BuildBabyMarkings(drawing, body, head, layer, features);
            var frame = skull.parent;
            int firstFeature = frame.childCount;
            BuildBabyFace(drawing, species, face, layer);
            BuildBabyCrown(drawing, species, face, layer);
            for (int i = firstFeature; i < frame.childCount; ++i) features.Add(frame.GetChild(i));
            BuildBabyLimbs(drawing, species, fur, layer);
            var tail = LargestPiece(drawing, p => p.Bone == "tail" || Named(p, "tail", "꼬리"));
            if (tail != null || species == "dragon" || species == "reptile")
            {
                Color tailColor = tail?.Color ?? fur;
                Color tip = Feature(drawing, "tail tip", "tailend", "꼬리끝", "꼬리 끝")?.Color ?? tailColor;
                // Short overlapping sections form one tapered sweep. Only these sections wobble.
                BabyPart(layer, "Tail root", "tail", tailColor, new Vector3(.14f,.32f,.33f),
                    new Vector3(.23f,.23f,.31f), yaw: 37f);
                BabyPart(layer, "Tail bend", "tail", tailColor, new Vector3(.25f,.346f,.443f),
                    new Vector3(.177f,.181f,.26f), yaw: 53f, pitch: -19f);
                BabyPart(layer, "Tail tip", "tail", tip, new Vector3(.354f,.401f,.496f),
                    new Vector3(.119f,.121f,.22f), "Chibi petal", yaw: 66f, pitch: -32f);
            }
            return features;
        }

        // Intersect the rounded head profile in a horizontal direction. Every facial layer uses
        // this surface and its outward tangent plane, so the rear is bare in the turntable.
        private static Vector3 CheekSurface(float azimuth, float height)
        {
            float y = (height - BabyHeadCenter.y) / BabyHeadSize.y;
            float r = Mathf.Sqrt(Mathf.Max(0f, .25f - y*y)) * (1f - .23f * y);
            float a = azimuth * Mathf.Deg2Rad;
            return BabyHeadCenter + new Vector3(r * BabyHeadSize.x * Mathf.Sin(a), y * BabyHeadSize.y,
                                                -r * BabyHeadSize.z * Mathf.Cos(a));
        }

        private void BuildBabyFace(List<RecipePiece> drawing, string species, Color face, int layer)
        {
            Color eyeColor = Feature(drawing, "iris", "홍채", "pupil", "eye", "눈동자", "눈")?.Color ?? Ink;
            Color ink = Color.Lerp(Ink, eyeColor, .16f);
            var iris = Color.Lerp(eyeColor, new Color32(139, 114, 163, 255), .57f);
            Color pink = Color.Lerp(new Color32(248, 151, 160, 255), face, .16f);
            bool sprout = species == "plant";
            float eyeHeight = JuvenileEyeHeight(species);
            foreach (int side in new[] { -1, 1 })
            {
                float azimuth = side * 23f;
                // The tangent normal of an ellipsoid differs slightly from its radial direction.
                float yaw = -side * 19f;
                // The upper cheek tilts out toward the overhead camera. Keep all five layers
                // tangent to it, including the two glints that follow the pupil during a blink.
                float pitch = sprout ? 15f : 0f;
                var plane = Quaternion.Euler(pitch, yaw, 0f);
                var center = CheekSurface(azimuth, eyeHeight);
                string eye = side == -1 ? "Eye L " : "Eye R ";
                void EyeLayer(string label, Color paint, Vector3 offset, Vector3 size)
                {
                    BabyPart(layer, eye + label, "body", paint, center + plane * offset, size, yaw: yaw, pitch: pitch);
                }
                if (sprout)
                {
                    var honey = Color.Lerp(eyeColor, new Color32(248,174,87,255), .57f);
                    EyeLayer("rim", ink, new Vector3(0,0,-.006f), new Vector3(.202f,.237f,.064f));
                    EyeLayer("iris", honey, new Vector3(0,-.013f,-.031f), new Vector3(.162f,.185f,.036f));
                    EyeLayer("pupil", ink, new Vector3(-side*.004f,.012f,-.046f), new Vector3(.150f,.162f,.031f));
                    EyeLayer("catchlight", Color.white, new Vector3(-.029f,.052f,-.062f), new Vector3(.064f,.066f,.021f));
                    EyeLayer("spark", Pearl, new Vector3(.039f,-.039f,-.057f), new Vector3(.029f,.028f,.013f));
                    BabyPart(layer, side < 0 ? "Left blush" : "Right blush", "body", pink,
                        CheekSurface(side*41f,eyeHeight-.106f), new Vector3(.163f,.076f,.049f),
                        roll: side*9f, yaw: -side*36f);
                    continue;
                }
                EyeLayer("rim", ink, new Vector3(0f,0f,-.009f), new Vector3(.177f,.225f,.057f));
                EyeLayer("iris", iris, new Vector3(0f,-.015f,-.032f), new Vector3(.145f,.177f,.032f));
                EyeLayer("pupil", ink, new Vector3(0f,.013f,-.045f), new Vector3(.111f,.137f,.022f));
                EyeLayer("catchlight", Color.white, new Vector3(-.032f,.052f,-.055f), new Vector3(.044f,.048f,.014f));
                EyeLayer("spark", Pearl, new Vector3(.036f,-.039f,-.049f), new Vector3(.022f,.021f,.012f));
                var blush = CheekSurface(side * 40f,.948f);
                BabyPart(layer, side < 0 ? "Left blush" : "Right blush", "body", pink, blush,
                    new Vector3(.148f,.065f,.036f), roll: side * 7f, yaw: -side * 36f);
            }

            var nose = CheekSurface(0f, .982f);
            if (species == "bird" || Feature(drawing, "beak", "부리") != null)
            {
                Color beak = Feature(drawing, "beak", "부리")?.Color ?? new Color32(245, 181, 100, 255);
                BabyPart(layer, "Small beak", "body", beak, nose, new Vector3(.149f,.088f,.151f), "Chibi egg");
            }
            else
            {
                var mouth = CheekSurface(0f,eyeHeight-.123f) + Vector3.back * .009f;
                if (sprout)
                {
                    var smile = new[] { new Vector3(-.062f,.017f,.003f), new Vector3(-.024f,-.009f,0),
                        new Vector3(.019f,-.011f,0), new Vector3(.062f,.017f,.003f) };
                    Sculpt(layer,"Smile","body",ink,BuddyGeometry.Stroke(smile,.012f,24,true),mouth);
                }
                else BuildPart(new RecipePiece { Name = "Smile", Bone = "body", Shape = "stroke", Color = ink,
                    Points = new[] { mouth + new Vector3(-.042f,.009f,.002f), mouth + Vector3.down * .006f,
                                     mouth + new Vector3(.042f,.009f,.002f) }, Radius = .009f }, layer);
                if (species == "mammal" || Feature(drawing, "nose", "코끝", "콧") != null)
                    BabyPart(layer, "Button nose", "body", Color.Lerp(ink,pink,.24f), nose,
                        new Vector3(.106f,.058f,.051f), "Chibi egg", roll: 180f);
            }
        }

        private void BuildBabyCrown(List<RecipePiece> drawing, string species, Color face, int layer)
        {
            var ears = Feature(drawing, "ear", "귀");
            var horns = Feature(drawing, "horn", "뿔");
            var tuft = Feature(drawing, "sprout", "leaf", "feather", "crest", "quill", "새싹", "잎", "깃", "갈기", "볏")
                       ?? drawing.Find(p => p.Bone == "crest" && !Named(p,"ear","horn","귀","뿔"));
            foreach (int side in new[] { -1, 1 })
            {
                if (ears != null || species == "mammal")
                {
                    Color outer = ears?.Color ?? face;
                    var center = new Vector3(side*.371f,1.323f,-.012f);
                    BabyPart(layer, "Round ear", "crest", outer, center, new Vector3(.246f,.30f,.185f),
                        "Chibi petal", roll: -side * 29f);
                    BabyPart(layer, "Ear lining", "crest", Color.Lerp(outer, new Color32(251,173,173,255),.65f),
                        center + new Vector3(side*.008f,.012f,-.063f), new Vector3(.148f,.208f,.079f),
                        "Chibi petal", roll: -side * 29f);
                }
                if (horns != null || species == "dragon" || species == "monster")
                {
                    Color horn = horns?.Color ?? Color.Lerp(Pearl, face, .18f);
                    BabyPart(layer, "Milk horn", "crest", horn, new Vector3(side*.268f,1.387f,.002f),
                        new Vector3(.141f,.234f,.134f), "Chibi petal", roll: -side * 18f, pitch: 13f);
                }
                if (species == "machine")
                {
                    BabyPart(layer, "Receiver", "body", Color.Lerp(face, Ink, .3f), new Vector3(side*.484f,1.09f,-.006f),
                        new Vector3(.118f,.266f,.226f));
                    BabyPart(layer, "Receiver cap", "body", face, new Vector3(side*.530f,1.09f,-.006f),
                        new Vector3(.066f,.173f,.151f));
                }
                if (species == "reptile" && horns == null)
                    BabyPart(layer, "Temple fin", "body", Color.Lerp(face,Pearl,.24f), new Vector3(side*.43f,1.23f,.063f),
                        new Vector3(.115f,.206f,.13f), "Chibi petal", roll: -side*52f);
            }
            if (tuft == null && species != "plant" && species != "bird" && species != "ghost") return;
            Color crest = tuft?.Color ?? (species == "plant" ? Color.Lerp(face,new Color32(96,166,99,255),.52f) : face);
            if (species == "plant")
            {
                // Sweep back over the scalp to open the silhouette without changing normalized height.
                var root = new Vector3(0,1.418f,.015f);
                Sculpt(layer,"Crown bud","crest",Color.white,ModularOrnaments.SproutBlade(crest,
                    new Vector3(.362f,.071f,.215f),.125f),root,true);
                Sculpt(layer,"Side bud","crest",Color.white,ModularOrnaments.SproutBlade(Color.Lerp(crest,Pearl,.16f),
                    new Vector3(-.312f,.055f,.154f),.112f),root,true);
                return;
            }
            BabyPart(layer, "Crown bud", "crest", crest, new Vector3(.047f,1.425f,.016f),
                new Vector3(.131f,.219f,.114f), "Chibi petal", roll: -39f, pitch: 12f);
            if (species == "bird")
                BabyPart(layer, "Side bud", "crest", Color.Lerp(crest,Pearl,.23f), new Vector3(-.059f,1.41f,.023f),
                    new Vector3(.107f,.181f,.091f), "Chibi petal", roll: 56f, pitch: 8f);
        }

        private void BuildBabyLimbs(List<RecipePiece> drawing, string species, Color fur, int layer)
        {
            var wing = Feature(drawing, "wing", "날개");
            foreach (int side in new[] { -1, 1 })
            {
                string suffix = side < 0 ? "L" : "R";
                string armBone = "arm" + suffix;
                var arm = LargestPiece(drawing, p => p.Bone == armBone);
                bool wingArm = arm != null && (species == "bird" || Named(arm,"wing","날개"));
                if (arm != null && !wingArm)
                    BabyPart(layer, "Soft hand", armBone, arm.Color, new Vector3(side*.354f,.525f,-.062f),
                        new Vector3(.206f,.316f,.218f), "Chibi egg", roll: side * 18f);
                if (wingArm || wing != null || species == "bird" || species == "fairy" || species == "dragon")
                {
                    // Ornamental wings on limbless drawings never create wearable hand sockets.
                    string bone = wingArm ? armBone : "body";
                    Color color = (wingArm ? arm : wing)?.Color ?? Color.Lerp(fur,Pearl,.38f);
                    var center = new Vector3(side*.36f,.601f,.168f);
                    BabyPart(layer, "Wing bud", bone, color, center, new Vector3(.195f,.355f,.163f),
                        "Chibi petal", roll: -side*39f, pitch: 27f);
                    BabyPart(layer, "Wing feather", bone, Color.Lerp(color,Pearl,.22f),
                        center + new Vector3(side*.034f,-.058f,.015f), new Vector3(.145f,.279f,.157f),
                        "Chibi petal", roll: -side*59f, pitch: 30f);
                }
                foreach (string pair in new[] {"F", "B"})
                {
                    string legBone = "leg" + pair + suffix;
                    var leg = LargestPiece(drawing, p => p.Bone == legBone);
                    if (leg == null) continue;
                    float z = pair == "B" ? .192f : -.117f;
                    BabyPart(layer, "Baby foot", legBone, leg.Color, new Vector3(side*.212f,.126f,z),
                        new Vector3(.242f,.252f,.302f), "Chibi egg");
                }
            }
        }

        private void BuildBabyMarkings(List<RecipePiece> drawing, RecipePiece body, RecipePiece head, int layer,
                                       List<Transform> features)
        {
            int count = 0;
            foreach (var p in drawing)
            {
                if (p.Bone != "body" || !Named(p, "spot", "stripe", "patch", "mark", "반점", "줄무늬", "무늬", "얼룩") ||
                    Named(p,"eye","belly","chest","눈","배 무늬") || p == head || p == body) continue;
                Vector3 center = p.Points == null ? p.Position : p.Points[p.Points.Length / 2];
                bool onHead = Named(p,"head","forehead","face","머리","이마","얼굴") ||
                    head != body && Vector3.Distance(center, head.Position) < Vector3.Distance(center, body.Position);
                var source = onHead ? head : body;
                Vector3 delta = center - source.Position;
                float angle = Mathf.Atan2(delta.x, -delta.z) * Mathf.Rad2Deg;
                float y = Mathf.Clamp(delta.y / Mathf.Max(.01f,source.Size.y), -.38f, .38f);
                // Keep distinguishing marks clear of the eyes and smile on the new, smaller face.
                Vector3 position;
                if (onHead)
                {
                    if (Mathf.Abs(angle) < 63f) y = Mathf.Max(y, .27f);
                    position = CheekSurface(angle, BabyHeadCenter.y + y * BabyHeadSize.y);
                }
                else
                {
                    float r = Mathf.Sqrt(.25f-y*y) * (1f-.48f*y);
                    position = BabyBodyCenter + Vector3.Scale(BabyBodySize, new Vector3(
                        Mathf.Sin(angle*Mathf.Deg2Rad)*r, y, -Mathf.Cos(angle*Mathf.Deg2Rad)*r));
                }
                bool stripe = Named(p,"stripe","줄무늬") || p.Shape == "stroke";
                var mark = BabyPart(layer, "Drawing marking " + count, "body", p.Color, position,
                    new Vector3(stripe ? .17f : .092f,stripe ? .046f : .078f,.039f), yaw: -angle);
                if (onHead) features.Add(mark);
                if (++count == 5) return;
            }
        }

        // Only the built-in baby has this known head and cheek geometry. Keep
        // its face, crest and hat together while the collar stays on the torso.
        private Transform BindJuvenileHead(Joint body, List<Transform> features)
        {
            var neck = new GameObject("Neck").transform;
            neck.SetParent(body.Bone, false);
            neck.localPosition = BabyHeadCenter - Vector3.up * .16f - body.Pivot;
            foreach (var part in features) part.SetParent(neck, true);
            var hat = body.Bone.Find("HeadSocket");
            if (hat) hat.SetParent(neck, true);
            if (joints.TryGetValue("crest", out var crown)) crown.Bone.SetParent(neck, true);
            return neck;
        }

        // Blink scales each eye around one center so both catchlights and the pupil close with it.
        private static void GroupJuvenileEyes(Transform body)
        {
            foreach (string name in new[] { "Eye L", "Eye R" })
            {
                var group = new GameObject(name).transform;
                group.SetParent(body, false);
                group.localPosition = body.Find(name + " rim").localPosition;
                for (int i = body.childCount - 1; i >= 0; i--)
                {
                    var child = body.GetChild(i);
                    if (child.name.StartsWith(name + " ", StringComparison.Ordinal)) child.SetParent(group, true);
                }
            }
        }
    }
}
