using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Sockets are local to the original articulated recipe. A worn object has one mesh and
    // follows the same transforms as that part through squash, locomotion and evolution.
    [DisallowMultipleComponent]
    internal sealed class PetEquipmentManager : MonoBehaviour
    {
        private sealed class Socket
        {
            public Transform Anchor;
            public MeshRenderer Renderer;
            public Mesh Model;
            public string Equipped;
            public bool CanWear;
        }

        private readonly Dictionary<string, Socket> sockets = new Dictionary<string, Socket>();
        private string[] lastIds = Array.Empty<string>();
        private Material paint;
        private float orbitAngle;

        private void Bind(string slot, string name, Transform bone, Vector3 position, Vector3 size, bool canWear = true)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(bone, false);
            anchor.localPosition = position;
            anchor.localScale = new Vector3(Mathf.Max(.001f, size.x), Mathf.Max(.001f, size.y), Mathf.Max(.001f, size.z));
            sockets.Add(slot, new Socket { Anchor = anchor, CanWear = canWear });
        }

        internal void BindMissingBody(Transform motion, Bounds bounds)
        {
            Bind("head", "HeadSocket", motion, bounds.center + Vector3.up * bounds.extents.y, bounds.size, false);
            Bind("neck", "NeckSocket", motion, bounds.center, bounds.size, false);
            Bind("back", "BackSocket", motion, bounds.center + Vector3.forward * bounds.extents.z, bounds.size, false);
        }

        internal void BindLimb(Transform bone, Vector3 tip, Vector3 size)
        {
            bool wing = bone.name.StartsWith("arm", StringComparison.Ordinal);
            foreach (Transform part in bone)
                if (part.GetComponent<MeshFilter>() && part.name.IndexOf("wing", StringComparison.OrdinalIgnoreCase) < 0 &&
                    !part.name.Contains("날개"))
                    wing = false;
            bool left = bone.name.EndsWith("L", StringComparison.Ordinal);
            string name = wing ? (left ? "LeftWing" : "RightWing") :
                bone.name.StartsWith("arm", StringComparison.Ordinal) ? (left ? "LeftHand" : "RightHand") : bone.name;
            Bind(bone.name, name + "Socket", bone, tip, size);
        }

        internal void BindAura(Transform motion, Bounds bounds)
        {
            float height = bounds.size.y;
            Bind("aura", "AuraSocket", motion, bounds.center,
                new Vector3(Mathf.Max(bounds.size.x, height * .64f) + height * .47f, height,
                            Mathf.Max(bounds.size.z, height * .48f) + height * .42f));
        }

        // Measure each fitting plane on the drawn surface. A bevelled box needs more
        // circumference than an ellipsoid of the same width; a tapered top needs less.
        private static Bounds Section(List<Vector3> vertices, Bounds volume, float y)
        {
            float band = Mathf.Max(.001f, volume.size.y * .075f);
            var bounds = new Bounds();
            bool found = false;
            foreach (var v in vertices)
            {
                if (Mathf.Abs(v.y - y) > band) continue;
                if (found) bounds.Encapsulate(v);
                else { found = true; bounds = new Bounds(v, Vector3.zero); }
            }
            if (!found || bounds.size.x < .001f || bounds.size.z < .001f) bounds = volume;
            float dx = Mathf.Max(volume.size.x * .13f, bounds.extents.x);
            float dz = Mathf.Max(volume.size.z * .13f, bounds.extents.z);
            float fit = 1f;
            foreach (var v in vertices)
            {
                if (Mathf.Abs(v.y - y) > band && found) continue;
                var delta = v - bounds.center;
                fit = Mathf.Max(fit, new Vector2(delta.x / dx, delta.z / dz).magnitude);
            }
            return new Bounds(new Vector3(bounds.center.x, y, bounds.center.z),
                new Vector3(dx * fit * 2, volume.size.y, dz * fit * 2));
        }

        internal void BindBody(Transform bone, Bounds recipeBounds, Vector3 pivot)
        {
            var body = new Bounds(recipeBounds.center - pivot, recipeBounds.size);
            var surface = new List<Vector3>();
            var headSurface = new List<Vector3>();
            Bounds head = body;
            float best = -1f;
            bool namedHead = false;
            foreach (Transform part in bone)
            {
                var filter = part.GetComponent<MeshFilter>();
                if (!filter) continue; // Growth ornaments are separate children.
                var points = filter.sharedMesh.vertices;
                var matrix = Matrix4x4.TRS(part.localPosition, part.localRotation, part.localScale);
                var bounds = new Bounds();
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = matrix.MultiplyPoint3x4(points[i]);
                    if (i == 0) bounds = new Bounds(points[i], Vector3.zero);
                    else bounds.Encapsulate(points[i]);
                }
                surface.AddRange(points);
                var s = bounds.size;
                float volume = s.x * s.y * s.z;
                bool isHead = part.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                    part.name.EndsWith(" head", StringComparison.OrdinalIgnoreCase) || part.name.EndsWith("머리", StringComparison.Ordinal);
                if (namedHead && !isHead || namedHead == isHead && volume <= best) continue;
                namedHead = isHead;
                best = volume;
                head = bounds;
                headSurface.Clear();
                headSurface.AddRange(points);
            }
            var hat = Section(headSurface, head, head.max.y - .105f * head.size.y);
            float decorationHeight = Mathf.Min(head.size.y, Mathf.Max(hat.size.x, hat.size.z));
            Bind("head", "HeadSocket", bone, hat.center, new Vector3(hat.size.x, decorationHeight, hat.size.z));
            float neckY = namedHead ? head.min.y + .13f * head.size.y : body.min.y + .34f * body.size.y;
            var collar = Section(surface, body, neckY);
            Bind("neck", "NeckSocket", bone, collar.center,
                new Vector3(collar.size.x * 1.03f, Mathf.Min(body.size.y, collar.size.x), collar.size.z * 1.03f));
            var shoulders = Section(surface, body, body.center.y);
            Bind("back", "BackSocket", bone, new Vector3(shoulders.center.x, body.center.y + .22f * body.size.y, shoulders.center.z),
                new Vector3(Mathf.Max(body.size.x, shoulders.size.x), body.size.y, Mathf.Max(body.size.z, shoulders.size.z)));
        }

        // Repaint callbacks can supply a fresh array. Only regenerate a slot when its ID changes.
        internal bool Apply(string[] ids, int layer)
        {
            ids = ids ?? Array.Empty<string>();
            bool same = lastIds.Length == ids.Length;
            for (int i = 0; same && i < ids.Length; i++) same = lastIds[i] == ids[i];
            if (same) return false;
            lastIds = (string[])ids.Clone();
            bool changed = false;
            foreach (var entry in sockets)
            {
                var socket = entry.Value;
                if (!socket.CanWear) continue;
                string wanted = null;
                foreach (string id in ids)
                    if (EquipmentModels.Slot(id) == entry.Key) wanted = id;
                if (wanted == socket.Equipped) continue;
                if (socket.Renderer)
                {
                    socket.Renderer.gameObject.SetActive(false);
                    Destroy(socket.Renderer.gameObject);
                    Destroy(socket.Model);
                    socket.Renderer = null;
                    socket.Model = null;
                }
                socket.Equipped = wanted;
                changed = true;
                if (wanted == null) continue;
                if (!paint) paint = Scenery.Paint();
                var item = new GameObject(wanted) { layer = layer };
                item.transform.SetParent(socket.Anchor, false);
                socket.Model = EquipmentModels.Build(wanted);
                item.AddComponent<MeshFilter>().sharedMesh = socket.Model;
                socket.Renderer = item.AddComponent<MeshRenderer>();
                socket.Renderer.sharedMaterial = paint;
            }
            return changed;
        }

        internal void Advance(float dt)
        {
            if (dt <= 0f || !sockets.TryGetValue("aura", out var aura) || !aura.Renderer) return;
            orbitAngle = Mathf.Repeat(orbitAngle + dt * 19f, 360f);
            aura.Renderer.transform.localRotation = Quaternion.Euler(0f, orbitAngle, 0f);
        }

        internal void Encapsulate(ref Bounds bounds)
        {
            foreach (var socket in sockets.Values)
                if (socket.Renderer) bounds.Encapsulate(socket.Renderer.bounds);
        }

        private void OnDestroy()
        {
            foreach (var socket in sockets.Values)
                if (socket.Model) Destroy(socket.Model);
            if (paint) Destroy(paint);
        }
    }
}
