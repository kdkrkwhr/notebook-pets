using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace NoteBuddy.UnityGame
{
    // URP 17.3's bundled bokeh linearizes depth as a perspective projection.
    public sealed class AtelierPhotoAperture : ScriptableRendererFeature
    {
        private sealed class AperturePass : ScriptableRenderPass
        {
            internal Material aperture;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var scene = frame.Get<UniversalResourceData>();
                if (scene.isActiveTargetBackBuffer) return;
                var source = scene.activeColorTexture;
                var desc = graph.GetTextureDesc(source);
                desc.name = "Atelier focused photo";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                var target = graph.CreateTexture(desc);
                var parameters = new RenderGraphUtils.BlitMaterialParameters(source, target, aperture, 0);
                using (var pass = graph.AddBlitPass(parameters, "Photo aperture", returnBuilder: true))
                    pass.UseTexture(scene.cameraDepthTexture, AccessFlags.Read);
                // Forward this color to bloom and grading; never read back from the texture being drawn.
                scene.cameraColor = target;
            }
        }

        private AperturePass pass;

        public override void Create()
        {
            pass = new AperturePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
                                      requiresIntermediateTexture = true };
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!renderingData.cameraData.camera.TryGetComponent<AtelierVisualMaster>(out var master)) return;
            pass.aperture = master.GetPhotoAperture();
            if (pass.aperture) renderer.EnqueuePass(pass);
        }
    }
}
