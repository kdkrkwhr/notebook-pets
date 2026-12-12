#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    // Export to the capture folder only. Import the reviewed sheet as Resources/ExpeditionItems.
    internal static class ExpeditionIcons
    {
        internal static void Capture(string folder)
        {
            const int tile = 256, layer = HideoutWorld.PreviewLayer;
            var rig = new GameObject("Expedition icon studio");
            rig.transform.position = new Vector3(640, 250, 600);
            var item = new GameObject("Wearable") { layer = layer };
            item.transform.SetParent(rig.transform, false);
            var filter = item.AddComponent<MeshFilter>();
            var paint = Scenery.Paint();
            item.AddComponent<MeshRenderer>().sharedMaterial = paint;
            var camera = new GameObject("Icon").AddComponent<Camera>();
            camera.transform.SetParent(rig.transform, false);
            camera.enabled = false;
            camera.orthographic = true;
            camera.aspect = 1f;
            camera.allowHDR = false;
            camera.cullingMask = 1 << layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            var sun = HideoutWorld.MakeSun(rig.transform, 1 << layer);
            sun.color = new Color(1f, .92f, .82f);
            sun.intensity = 1.28f;

            var previousSun = RenderSettings.sun;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(tile, tile, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var atlas = new Texture2D(tile * 4, tile * 3, TextureFormat.RGBA32, false);
            try
            {
                RenderSettings.sun = sun;
                var request = new UniversalRenderPipeline.SingleCameraRequest {destination = target};
                for (int i = 0; i < EquipmentModels.ExpeditionItems.Length; ++i)
                {
                    string id = EquipmentModels.ExpeditionItems[i], slot = EquipmentModels.Slot(id);
                    var mesh = filter.sharedMesh = EquipmentModels.Build(id, keepReadable:true);
                    try
                    {
                        // Fit the actual projected silhouette, including asymmetric leaves and the wing tips.
                        var view = Quaternion.Euler(slot == "aura" ? 53 : slot == "neck" ? 24 : 14,
                                                    slot == "back" ? 169 : -13, 0);
                        var inverse = Quaternion.Inverse(view);
                        var points = mesh.vertices;
                        var box = new Bounds(inverse * points[0], Vector3.zero);
                        foreach (var p in points) box.Encapsulate(inverse * p);
                        camera.orthographicSize = Mathf.Max(box.extents.x, box.extents.y) * 1.1f;
                        camera.transform.SetPositionAndRotation(item.transform.position + view * (box.center + Vector3.back * 4), view);
                        sun.transform.rotation = view * Quaternion.LookRotation(new Vector3(.55f, -.86f, .79f));
                        RenderPipeline.SubmitRenderRequest(camera, request);
                        RenderTexture.active = target;
                        atlas.ReadPixels(new Rect(0, 0, tile, tile), i % 4 * tile, (2 - i / 4) * tile, false);
                    }
                    finally { Object.Destroy(mesh); }
                }
                atlas.Apply();
                File.WriteAllBytes(Path.Combine(folder, "ExpeditionItems.png"), atlas.EncodeToPNG());
            }
            finally
            {
                RenderSettings.sun = previousSun;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(atlas);
                Object.Destroy(paint);
                Object.Destroy(rig);
            }
        }
    }
}
#endif
