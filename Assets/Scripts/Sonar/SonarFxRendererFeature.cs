using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace SilentWorld.Sonar
{
    /// <summary>
    /// URP 17 RenderGraph-compatible ScriptableRendererFeature adapting Keijiro's SonarFx
    /// into a lightweight full-screen depth/normal world-space pulse pass.
    /// Zero GPU cost when no sonar pulse is active.
    /// </summary>
    public class SonarFxRendererFeature : ScriptableRendererFeature
    {
        [Header("SonarFx URP Settings")]
        public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;
        public Material sonarMaterial;

        private SonarFxRenderPass sonarPass;

        public override void Create()
        {
            sonarPass = new SonarFxRenderPass(name);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (renderingData.cameraData.cameraType == CameraType.Preview ||
                renderingData.cameraData.cameraType == CameraType.Reflection ||
                UniversalRenderer.IsOffscreenDepthTexture(ref renderingData.cameraData))
            {
                return;
            }

            if (!SonarFxURPDriver.IsEffectActive || renderingData.cameraData.cameraType != CameraType.Game)
            {
                return;
            }

            if (sonarMaterial == null)
            {
                Shader shader = Shader.Find("Hidden/SilentWorld/SonarFxURP");
                if (shader == null) return;
                sonarMaterial = CoreUtils.CreateEngineMaterial(shader);
            }

            sonarPass.renderPassEvent = injectionPoint;
            sonarPass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            sonarPass.Setup(sonarMaterial);
            renderer.EnqueuePass(sonarPass);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }

        private class SonarFxRenderPass : ScriptableRenderPass
        {
            private Material material;

            public SonarFxRenderPass(string passName)
            {
                profilingSampler = new ProfilingSampler(passName);
            }

            public void Setup(Material mat)
            {
                material = mat;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (material == null) return;

                UniversalResourceData resourcesData = frameData.Get<UniversalResourceData>();

                if (!resourcesData.activeColorTexture.IsValid()) return;

                using (var builder = renderGraph.AddRasterRenderPass<PassData>(passName, out var passData, profilingSampler))
                {
                    passData.material = material;

                    if (resourcesData.cameraDepthTexture.IsValid())
                        builder.UseTexture(resourcesData.cameraDepthTexture, AccessFlags.Read);

                    if (resourcesData.cameraNormalsTexture.IsValid())
                        builder.UseTexture(resourcesData.cameraNormalsTexture, AccessFlags.Read);

                    builder.SetRenderAttachment(resourcesData.activeColorTexture, 0, AccessFlags.Write);

                    builder.SetRenderFunc(static (PassData data, RasterGraphContext rgContext) =>
                    {
                        // Official URP 17 Blitter fullscreen pass — 100% compatible with D3D11 and WebGL2 (OpenGL ES 3.0)
                        Blitter.BlitTexture(rgContext.cmd, new Vector4(1f, 1f, 0f, 0f), data.material, 0);
                    });
                }
            }

            private class PassData
            {
                internal Material material;
            }
        }
    }
}
