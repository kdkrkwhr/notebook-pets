using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    internal sealed class Scenery : MonoBehaviour
    {
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly List<MeshCollider> floors = new List<MeshCollider>();
        internal readonly List<Material> WorkshopSurfaces = new List<Material>();
        private Material portraitPaint, signPaint;
        private Texture koreanSign, englishSign;
        private Transform portraitSurface;
        public Bounds DoorBounds { get; private set; }
        public MemoryFrameInteractable MemoryFrame { get; private set; }

        private void OnEnable()
        {
            GameLanguage.Changed += UpdateSignLanguage;
            UpdateSignLanguage();
        }

        private void OnDisable() => GameLanguage.Changed -= UpdateSignLanguage;

        private void UpdateSignLanguage()
        {
            if (signPaint) signPaint.mainTexture = GameLanguage.English ? englishSign : koreanSign;
        }

        internal static Material Paint()
        {
            return new Material(Resources.Load<Shader>("Hideout/Painted"));
        }

        internal static void Transparent(Material material)
        {
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        internal AtelierThemeScenery Themes { get; private set; }

        public void Load(string zone)
        {
            if (zone == "yard") Themes = gameObject.AddComponent<AtelierThemeScenery>();
            var asset = Resources.Load<TextAsset>("Hideout/" + zone);
            if (!asset) throw new InvalidDataException(GameLanguage.Text("은신처 리소스를 찾을 수 없습니다: ", "Couldn't find the hideout assets for ") + zone);
            var timber = StorybookScenery.Surface(StorybookScenery.Finish.Timber, owned);
            var paving = zone == "yard" ? StorybookScenery.Surface(StorybookScenery.Finish.Paving, owned) : null;
            using (var reader = new BinaryReader(new MemoryStream(asset.bytes, false)))
            {
                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "NBW1")
                    throw new InvalidDataException(GameLanguage.Text("은신처 메시 형식을 읽을 수 없습니다.", "Couldn't read the hideout mesh."));
                var textures = new Texture2D[reader.ReadInt32()];
                for (int i = 0; i < textures.Length; i++)
                {
                    bool repeat = reader.ReadBoolean();
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
                    owned.Add(texture);
                    if (!texture.LoadImage(reader.ReadBytes(reader.ReadInt32()), true))
                        throw new InvalidDataException(GameLanguage.Text("은신처의 그림을 읽을 수 없습니다.", "Couldn't read the hideout artwork."));
                    texture.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    texture.filterMode = FilterMode.Trilinear;
                    texture.anisoLevel = 4;
                    textures[i] = texture;
                }
                var materials = new Material[reader.ReadInt32()];
                for (int i = 0; i < materials.Length; i++)
                {
                    int texture = reader.ReadInt32();
                    byte alphaMode = reader.ReadByte();
                    float cutoff = reader.ReadSingle();
                    Material material;
                    if (texture < 0 && alphaMode == 0) material = timber;
                    else if (zone == "yard" && alphaMode == 1)
                        material = StorybookScenery.Surface(StorybookScenery.Finish.Meadow, owned);
                    else { material = Paint(); owned.Add(material); }
                    if (texture >= 0) material.mainTexture = textures[texture];
                    if (alphaMode == 1)
                    {
                        material.SetFloat("_Cutoff", cutoff);
                        material.renderQueue = (int)RenderQueue.AlphaTest;
                    }
                    if (alphaMode == 2) Transparent(material);
                    materials[i] = material;
                }
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    string path = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                    var material = materials[reader.ReadInt32()];
                    bool portrait = reader.ReadBoolean();
                    int vertices = reader.ReadInt32(), corners = reader.ReadInt32();
                    var mesh = new Mesh { name = path };
                    owned.Add(mesh);
                    var positions = ReadVectors(reader, vertices);
                    var normals = ReadVectors(reader, vertices);
                    if (zone == "room") AtelierRoom.Arrange(path,positions,normals);
                    mesh.vertices = positions;
                    mesh.normals = normals;
                    var uvs = new Vector2[vertices];
                    for (int j = 0; j < vertices; j++)
                    {
                        float u = reader.ReadSingle(), v = reader.ReadSingle();
                        // The frame's authored UVs orient a glTF texture. A
                        // player's PNG comes directly from Unity's drawing page.
                        uvs[j] = new Vector2(u, portrait ? 1f - v : v);
                    }
                    if (zone == "room" && material == timber) AtelierRoom.MarkLamps(path, positions, uvs);
                    mesh.uv = uvs;
                    var bytes = reader.ReadBytes(vertices * 4);
                    var colors = new Color32[vertices];
                    for (int j = 0; j < vertices; j++)
                        colors[j] = new Color32(bytes[j*4], bytes[j*4+1], bytes[j*4+2], bytes[j*4+3]);
                    mesh.colors32 = colors;
                    var triangles = new int[corners];
                    for (int j = 0; j < corners; j++) triangles[j] = reader.ReadUInt16();
                    mesh.triangles = triangles;
                    if (Themes) Themes.ReadSurface(path, positions, normals, colors, triangles);
                    var obj = new GameObject(path.Substring(path.LastIndexOf('/') + 1));
                    obj.transform.SetParent(transform, false);
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = obj.AddComponent<MeshRenderer>();
                    if (path.Contains("/디딤돌/")) material = paving;
                    if (path.Contains("/물가와 돌다리/")) StorybookScenery.Creek(transform, owned, positions, colors);
                    renderer.sharedMaterial = material;
                    // The baked room shares one local coordinate system. Leave the
                    // player's framed drawing and the transparent floor shadow alone.
                    if (zone == "room" && !portrait && path != "room" && !WorkshopSurfaces.Contains(material))
                        WorkshopSurfaces.Add(material);
                    if (path.Contains("/디딤돌/") || path.Contains("/물가와 돌다리/") ||
                        path.Contains("/현관 매트/") || path.EndsWith("/직조 러그", StringComparison.Ordinal))
                    {
                        var floor = obj.AddComponent<MeshCollider>();
                        floor.sharedMesh = mesh;
                        floors.Add(floor);
                    }
                    if (material.renderQueue == (int)RenderQueue.Transparent)
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    if (path.Contains("/현관/") || path.Contains("/현관 매트/"))
                        DoorBounds = mesh.bounds;
                    if (path == "garden/나무 문패" && material.mainTexture)
                    {
                        signPaint = material;
                        koreanSign = material.mainTexture;
                        englishSign = Resources.Load<Texture2D>("Hideout/BookmarkHouseEn");
                        UpdateSignLanguage();
                    }
                    if (portrait)
                    {
                        MemoryFrame = obj.AddComponent<MemoryFrameInteractable>();
                        portraitPaint = material;
                        portraitSurface = obj.transform;
                        Transparent(portraitPaint);
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    mesh.UploadMeshData(true);
                }
            }
            Resources.UnloadAsset(asset);
            if (zone == "yard") StorybookScenery.PlantYard(transform, owned, timber);
            else StorybookScenery.Cabin(transform, owned, timber);
        }

        private MeshCollider villageFloor;
        internal void AddVillageFloor(MeshCollider surface)
        {
            villageFloor = surface;
            floors.Add(surface);
        }

        internal void IgnoreSampledFloors(CharacterController controller)
        {
            // SampleFloor already includes these meshes in the target height. Their vertical
            // edges (in particular individual bridge planks) aren't walls in the route data.
            foreach (var surface in floors) Physics.IgnoreCollision(controller, surface);
        }

        // The route supplies the nominal floor and bridge height. Sample just the
        // walkable dressing so a foot or blob lands on top of a stone, mat or plank.
        public Vector3 SampleFloor(Vector3 nominal, out Vector3 normal)
        {
            normal = Vector3.up;
            var ray = new Ray(transform.TransformPoint(nominal + Vector3.up * .16f), -transform.up);
            float nearest = .26f;
            var floor = nominal;
            foreach (var surface in floors)
            {
                if (!surface.Raycast(ray, out var hit, nearest) || Vector3.Dot(hit.normal, transform.up) < .65f) continue;
                nearest = hit.distance;
                floor.y = transform.InverseTransformPoint(hit.point).y;
                if (surface == villageFloor) floor.y += VillageLayout.PavingRise(new Vector2(floor.x, -floor.z));
                normal = transform.InverseTransformDirection(hit.normal);
            }
            return floor;
        }

        public void SetPortrait(Texture2D picture)
        {
            if (!portraitSurface) return;
            portraitSurface.gameObject.SetActive(picture != null);
            if (!picture) return;
            portraitPaint.mainTexture = picture;
            // Vertices were baked into world coordinates. Scale the square
            // around its center, keeping the drawing's original aspect ratio.
            var center = portraitSurface.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            float longest = Mathf.Max(picture.width, picture.height);
            var scale = new Vector3(picture.width / longest, picture.height / longest, 1);
            portraitSurface.localScale = scale;
            portraitSurface.localPosition = center - Vector3.Scale(center, scale);
        }

        private static Vector3[] ReadVectors(BinaryReader reader, int count)
        {
            var vectors = new Vector3[count];
            for (int i = 0; i < count; i++)
                vectors[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return vectors;
        }

        private void OnDestroy()
        {
            foreach (var item in owned) if (item) Destroy(item);
        }
    }
}
