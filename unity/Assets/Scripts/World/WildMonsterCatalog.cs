using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    internal sealed class WildMonsterCatalog : MonoBehaviour
    {
        private readonly Transform[] motes = new Transform[5];
        private Mesh bodyMesh, badgeMesh;
        private Material bodyPaint, enamel;
        private Texture2D portrait;
        internal float Height { get; private set; }
        internal Transform Figure { get; private set; }
        internal string Element { get; private set; }
        internal string Species { get; private set; }
        internal string SourceHash { get; private set; }

        internal static WildMonsterCatalog Create(Transform parent, int layer, string species, string element)
        {
            string key = species + "_" + element + "_stage1";
            var asset = Resources.Load<TextAsset>("WildReferences/" + key);
            if (!asset) throw new InvalidDataException("Missing wild reference: " + key);

            var root = new GameObject(key) { layer = layer };
            root.transform.SetParent(parent, false);
            var model = root.AddComponent<WildMonsterCatalog>();
            model.Species = species;
            model.Element = element;
            try { model.Build(asset); }
            catch { Destroy(root); throw; }
            return model;
        }

        private void Build(TextAsset asset)
        {
            using (var reader = new BinaryReader(new MemoryStream(asset.bytes, false)))
            {
                // NWF1 stores the original SHA-256, the painted texture and a closed 3D surface.
                if (reader.ReadUInt32() != 0x3146574E) throw new InvalidDataException(asset.name);
                SourceHash = BitConverter.ToString(reader.ReadBytes(32)).Replace("-", "").ToLowerInvariant();
                int jpegSize = reader.ReadInt32();
                int vertexCount = reader.ReadInt32();
                int indexCount = reader.ReadInt32();
                long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
                if (jpegSize < 1 || vertexCount < 3 || vertexCount > 65535 || indexCount < 3 || indexCount % 3 != 0 ||
                    remaining != jpegSize + vertexCount * 10L + indexCount * 2L)
                    throw new InvalidDataException("Invalid reference geometry: " + asset.name);

                portrait = new Texture2D(2, 2, TextureFormat.RGB24, true, false)
                    { name = asset.name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                if (!ImageConversion.LoadImage(portrait, reader.ReadBytes(jpegSize), true))
                    throw new InvalidDataException("Invalid reference paint: " + asset.name);

                const float scale = 1.40f;
                var points = new Vector3[vertexCount];
                var uv = new Vector2[vertexCount];
                var colors = new Color32[vertexCount];
                float bottom = float.PositiveInfinity;
                for (int i = 0; i < vertexCount; i++)
                {
                    float u = reader.ReadUInt16() / 65535f;
                    float v = reader.ReadUInt16() / 65535f;
                    float depth = reader.ReadInt16() / 32767f;
                    points[i] = new Vector3(u - .5f, v, depth) * scale;
                    bottom = Mathf.Min(bottom, points[i].y);
                    uv[i] = new Vector2(u, v);
                    colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                }
                for (int i = 0; i < points.Length; i++) points[i].y -= bottom;
                var faces = new int[indexCount];
                for (int i = 0; i < faces.Length; i++) faces[i] = reader.ReadUInt16();

                bodyMesh = new Mesh { name = asset.name, vertices = points, uv = uv, colors32 = colors, triangles = faces };
                bodyMesh.RecalculateNormals();
                bodyMesh.RecalculateBounds();
                bodyMesh.UploadMeshData(true);
            }
            bodyPaint = new Material(Resources.Load<Shader>("Hideout/WildFigure")) { mainTexture = portrait };
            Figure = Display("Figure", bodyMesh, bodyPaint, transform);
            Figure.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            Height = bodyMesh.bounds.max.y;
            badgeMesh = ModularOrnaments.ElementBadge(Element);
            enamel = EncounterStyle.Material(RecipeBuddy.ElementTint(Element));
            for (int i = 0; i < motes.Length; i++)
                motes[i] = Display("Element mote", badgeMesh, enamel, transform);
        }

        private Transform Display(string label, Mesh mesh, Material paint, Transform parent)
        {
            var obj = new GameObject(label) { layer = gameObject.layer };
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return obj.transform;
        }

        internal void AddLabelBadge(Transform hud)
        {
            var icon = Display("Element icon", badgeMesh, enamel, hud);
            icon.localPosition = new Vector3(-122,18,-6);
            icon.localScale = Vector3.one * 195f;
        }

        internal void Drift(Camera camera, float elapsed)
        {
            for (int i = 0; i < motes.Length; i++)
            {
                float t = Mathf.Repeat(elapsed * .33f + i / (float)motes.Length, 1);
                float angle = i * 2.39996f + elapsed * (Element == "wind" ? 1.5f : .55f);
                motes[i].localPosition = new Vector3(Mathf.Cos(angle)*.70f, .13f+t*(Height+.22f), Mathf.Sin(angle)*.55f);
                motes[i].rotation = camera.transform.rotation * Quaternion.Euler(0, 0, Mathf.Sin(angle)*23);
                motes[i].localScale = Vector3.one * (1.22f * Mathf.Sin(t*Mathf.PI));
            }
        }

        private void OnDestroy()
        {
            if (bodyMesh) Destroy(bodyMesh);
            if (portrait) Destroy(portrait);
            if (bodyPaint) Destroy(bodyPaint);
            if (badgeMesh) Destroy(badgeMesh);
            if (enamel) Destroy(enamel);
        }
    }
}
