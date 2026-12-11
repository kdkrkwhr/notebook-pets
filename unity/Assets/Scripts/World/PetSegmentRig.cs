using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // All measurements are in the drawing's rest frame, before any motion or growth animation.
    internal sealed class PetSegmentRig
    {
        internal sealed class Link
        {
            public Transform Pivot;
            public Vector3 Center, Offset, Side, BendAxis;
            public Bounds Skin;
            public Vector3 FilteredLeader;
            public float FollowYaw;
        }

        private sealed class Part
        {
            public Transform Mesh;
            public Bounds Bounds;
            public string Label;
            public bool Tail, Stroke, Eye, Face, Detail;
            public int Order, Number;
            public float Size => Bounds.size.magnitude;
        }

        private readonly List<Part> parts = new List<Part>();
        private readonly List<Part> spine = new List<Part>();
        internal readonly List<Link> Links = new List<Link>();
        internal Quaternion FrontCorrection { get; private set; } = Quaternion.identity;

        private static bool Has(string label, params string[] terms)
        {
            foreach (string term in terms)
                if (label.Contains(term)) return true;
            return false;
        }

        internal static bool IsHead(string name)
        {
            string text = name.ToLowerInvariant();
            return Has(text, "머리", "head", "얼굴", "face") &&
                   !Has(text, "hair", "mark", "outline", "spot", "band", "머리카락", "무늬", "윤곽", "장식");
        }

        private static int SegmentNumber(string name)
        {
            if (!Has(name, "segment", "coil", "tail", "마디", "분절", "꼬리")) return -1;
            for (int i = 0; i < name.Length; i++)
            {
                if (name[i] < '0' || name[i] > '9') continue;
                int end = i + 1;
                while (end < name.Length && name[end] >= '0' && name[end] <= '9') end++;
                if (int.TryParse(name.Substring(i, end - i), out int number)) return number;
            }
            return -1;
        }

        private static Bounds Measure(MeshFilter filter, Transform frame)
        {
            Matrix4x4 toFrame = frame.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var vertices = filter.sharedMesh.vertices;
            var bounds = new Bounds(toFrame.MultiplyPoint3x4(vertices[0]), Vector3.zero);
            for (int i = 1; i < vertices.Length; i++) bounds.Encapsulate(toFrame.MultiplyPoint3x4(vertices[i]));
            return bounds;
        }

        internal PetSegmentRig() { }

        // Juveniles have a stationary egg torso and a separately articulated, three-piece tail.
        // The drawing rig below still fits its pivots to recorded segments at later stages.
        internal void BindJuvenileTail(Transform frame, Transform tail)
        {
            foreach (var part in tail.GetComponentsInChildren<MeshFilter>())
            {
                Bounds bounds = Measure(part, frame);
                var link = AddLink(frame, bounds, part.name + " pivot");
                part.transform.SetParent(link.Pivot, true);
            }
        }

        private Link AddLink(Transform frame, Bounds bounds, string name)
        {
            var center = bounds.center;
            var offset = Links.Count == 0 ? Vector3.zero : center - Links[Links.Count - 1].Center;
            var side = Vector3.Cross(Vector3.up, offset.normalized);
            if (side.sqrMagnitude < .01f) side = Vector3.right;
            side.Normalize();
            var pivot = new GameObject(name).transform;
            pivot.SetParent(frame, false);
            pivot.localPosition = center;
            var link = new Link { Pivot = pivot, Center = center, Offset = offset, Side = side,
                BendAxis = Vector3.Cross(offset.normalized, side).normalized,
                Skin = new Bounds(Vector3.zero, bounds.size) };
            Links.Add(link);
            return link;
        }

        internal PetSegmentRig(Transform frame, Transform body, Transform tail, MeshFilter[] original)
        {
            foreach (var filter in original)
            {
                var mesh = filter.transform;
                bool onTail = tail && mesh.IsChildOf(tail);
                if (!onTail && (!body || !mesh.IsChildOf(body))) continue;
                string name = mesh.name.ToLowerInvariant();
                bool eye = PetBlinkController.IsEyeName(name);
                bool face = eye || Has(name, "snout", "muzzle", "jaw", "mouth", "brow", "fang", "nose", "nostril",
                    "입", "코끝", "콧", "주둥", "턱", "송곳니", "부리", "beak");
                bool detail = face || Has(name, "outline", "mark", "stripe", "spot", "rim", "scale pattern",
                    "highlight", "무늬", "윤곽", "테두리", "반점", "장식");
                bool end = Has(name, "tip", "tailend", "tail end", "꼬리끝", "꼬리 끝");
                bool tailPart = onTail || Has(name, "tail", "꼬리");
                int order = tailPart ? (end ? 4 : 3) : Has(name, "neck", "목마디", "목", "목덜미") ? 1 : 2;
                parts.Add(new Part { Mesh = mesh, Bounds = Measure(filter, frame), Label = name, Tail = tailPart,
                    Stroke = filter.sharedMesh.name == "stroke", Eye = eye, Face = face, Detail = detail, Order = order,
                    Number = SegmentNumber(name) });
            }
            if (parts.Count == 0) return;
            Vector3 features = Vector3.zero;
            int count = 0;
            foreach (var p in parts) if (p.Eye) { features += p.Bounds.center; count++; }
            if (count == 0)
                foreach (var p in parts)
                    if (Has(p.Label, "snout", "muzzle", "beak", "nose", "주둥", "부리", "코끝"))
                    { features += p.Bounds.center; count++; }
            if (count > 0) features /= count;
            var head = FindHead(features, count > 0);
            if (head == null) return;
            bool faceKnown = false;
            if (count > 0)
            {
                Vector3 face = Vector3.ProjectOnPlane(features - head.Bounds.center, Vector3.up);
                if (face.magnitude > .07f * head.Size)
                {
                    CorrectEyeLine(frame, original, head, face.normalized);
                    FrontCorrection = Quaternion.AngleAxis(Vector3.SignedAngle(face, Vector3.back, Vector3.up), Vector3.up);
                    faceKnown = true;
                }
            }

            spine.Add(head);
            var remaining = new List<Part>();
            var unnamed = new List<Part>();
            foreach (var p in parts)
            {
                if (p == head || p.Detail || (p.Stroke && !p.Tail)) continue;
                if (p.Tail || p.Order == 1 || Has(p.Label, "segment", "coil", "torso", "abdomen", "body",
                        "몸", "마디", "체절", "가슴", "허리", "분절"))
                    remaining.Add(p);
                else if (!p.Stroke && p.Size >= .52f * head.Size &&
                         !Has(p.Label, "hood", "ear", "wing", "horn", "fin", "귀", "뿔", "날개", "지느러미"))
                    unnamed.Add(p);
            }
            // Without labels, require a run of substantial, separated volumes.
            if (unnamed.Count >= 2 || (unnamed.Count > 0 && remaining.Count > 0)) remaining.AddRange(unnamed);
            while (remaining.Count > 0)
            {
                var previous = spine[spine.Count - 1];
                int best = 0;
                for (int i = 1; i < remaining.Count; i++)
                {
                    var a = remaining[i];
                    var b = remaining[best];
                    bool numbered = a.Number >= 0 && b.Number >= 0 && a.Number != b.Number;
                    bool earlier = numbered ? a.Number < b.Number :
                        (a.Bounds.center - previous.Bounds.center).sqrMagnitude < (b.Bounds.center - previous.Bounds.center).sqrMagnitude;
                    if (a.Order < b.Order || (a.Order == b.Order && earlier))
                        best = i;
                }
                var next = remaining[best];
                remaining.RemoveAt(best);
                bool coincident = spine.Exists(p => Vector3.Distance(p.Bounds.center, next.Bounds.center) <
                                                    .16f * Mathf.Min(p.Size, next.Size));
                if (!coincident) spine.Add(next);
            }
            if (!faceKnown && spine.Count > 1 && IsHead(head.Label))
            {
                var neckToHead = head.Bounds.center - spine[1].Bounds.center;
                var flat = Vector3.ProjectOnPlane(neckToHead, Vector3.up);
                if (flat.sqrMagnitude > .6f * neckToHead.sqrMagnitude)
                    FrontCorrection = Quaternion.AngleAxis(Vector3.SignedAngle(flat, Vector3.back, Vector3.up), Vector3.up);
            }
        }

        // A strongly tilted eye pair is evidence of a side-lying drawing. Ignore small
        // asymmetries and pupil/highlight layers on the same eye. Mesh data stays untouched.
        private void CorrectEyeLine(Transform frame, MeshFilter[] original, Part head, Vector3 face)
        {
            Vector3 right = Vector3.Cross(face, Vector3.up);
            Vector3 baseline = Vector3.zero;
            bool labeledPair = false;
            foreach (var a in parts)
            {
                if (!a.Eye) continue;
                foreach (var b in parts)
                {
                    if (!b.Eye) continue;
                    var line = Vector3.ProjectOnPlane(b.Bounds.center - a.Bounds.center, face);
                    bool leftRight = (Has(a.Label, "left", "왼") || a.Label.EndsWith("l", StringComparison.Ordinal)) &&
                                     (Has(b.Label, "right", "오른") || b.Label.EndsWith("r", StringComparison.Ordinal));
                    if ((!labeledPair && leftRight) || (labeledPair == leftRight && line.sqrMagnitude > baseline.sqrMagnitude))
                    { baseline = line; labeledPair = leftRight; }
                }
            }
            if (baseline.magnitude < .18f * head.Size) return;
            if (!labeledPair && Vector3.Dot(baseline, right) < 0f) baseline = -baseline;
            float roll = Vector3.SignedAngle(baseline, right, face);
            if (Mathf.Abs(roll) < 35f) return;
            var correction = Quaternion.AngleAxis(roll, face);
            // BuildPart has emitted one mesh per child under identity joint transforms.
            // Apply the static roll before measuring feet, equipment and the growth anchors.
            foreach (var f in original)
            {
                f.transform.localPosition = correction * f.transform.localPosition;
                f.transform.localRotation = correction * f.transform.localRotation;
            }
            foreach (var p in parts) p.Bounds = Measure(p.Mesh.GetComponent<MeshFilter>(), frame);
        }

        internal void BindLinks(Transform frame, Transform body, Transform tail)
        {
            if (spine.Count < 2) return;
            foreach (var p in spine)
            {
                int i = Links.Count;
                AddLink(frame, p.Bounds, i == 0 ? "Head" : i == spine.Count - 1 ? "TailEnd" : "Segment " + i);
            }
            foreach (var p in parts)
            {
                int i = spine.IndexOf(p);
                if (i < 0) i = p.Face ? 0 : Closest(p.Bounds.center, p.Tail);
                var link = Links[i];
                link.Skin.Encapsulate(new Bounds(p.Bounds.center - link.Center, p.Bounds.size));
                p.Mesh.SetParent(link.Pivot, true);
            }
            // Sockets and grown ornaments were fitted to the untouched drawing before binding.
            AttachChildren(frame, body);
            AttachChildren(frame, tail);
        }

        private Part FindHead(Vector3 eyes, bool hasEyes)
        {
            Part best = null;
            float bestScore = float.NegativeInfinity;
            bool named = false;
            foreach (var p in parts)
            {
                if (p.Detail || p.Stroke || p.Tail) continue;
                bool isHead = IsHead(p.Label);
                if (named && !isHead) continue;
                float score = hasEyes ? -Vector3.Distance(eyes, p.Bounds.center) / Mathf.Max(.001f, p.Size) :
                    -p.Bounds.center.z + p.Size * .25f;
                if (best == null || (isHead && !named) || score > bestScore)
                { best = p; bestScore = score; named = isHead; }
            }
            return best ?? parts.Find(p => !p.Tail) ?? parts[0];
        }

        private int Closest(Vector3 point, bool preferTail)
        {
            int best = 0;
            float distance = float.PositiveInfinity;
            bool tailAvailable = preferTail && spine.Exists(p => p.Tail);
            for (int i = 0; i < spine.Count; i++)
            {
                if (tailAvailable && !spine[i].Tail) continue;
                float next = (point - spine[i].Bounds.center).sqrMagnitude;
                if (next < distance) { best = i; distance = next; }
            }
            return best;
        }

        private void AttachChildren(Transform frame, Transform bone)
        {
            if (!bone) return;
            for (int i = bone.childCount - 1; i >= 0; i--)
            {
                var part = bone.GetChild(i);
                Attach(frame, part, part.name == "HeadSocket");
            }
        }

        internal void Attach(Transform frame, Transform part, bool toHead)
        {
            if (Links.Count == 0) return;
            int i = toHead ? 0 : Closest(frame.InverseTransformPoint(part.position), false);
            part.SetParent(Links[i].Pivot, true);
        }
    }
}
