using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

public class ScreenSpaceOutlineFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class OutlineSettings
    {
        public Material outlineMaterial;
        public Material blitCopyMaterial;
        public RenderPassEvent renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }

    public OutlineSettings settings = new OutlineSettings();
    private ScreenSpaceOutlinePass _pass;
    public static ScreenSpaceOutlineFeature Instance { get; private set; }

    public override void Create()
    {
        Instance = this;
        _pass = new ScreenSpaceOutlinePass(settings);
        _pass.renderPassEvent = settings.renderPassEvent;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (!isActive) return;
        if (settings.outlineMaterial == null) return;
        if (renderingData.cameraData.cameraType != CameraType.Game) return;

        _pass.ConfigureInput(ScriptableRenderPassInput.Normal | ScriptableRenderPassInput.Depth);
        renderer.EnqueuePass(_pass);
    }

    class ScreenSpaceOutlinePass : ScriptableRenderPass
    {
        private OutlineSettings _settings;
        private RTHandle _tempRT;
        private const string PassName = "ScreenSpaceOutline";

        public ScreenSpaceOutlinePass(OutlineSettings settings)
        {
            _settings = settings;
            profilingSampler = new ProfilingSampler(PassName);
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData) { }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (_settings.outlineMaterial == null) return;

            var resourceData = frameData.Get<UniversalResourceData>();
            var cameraData   = frameData.Get<UniversalCameraData>();
            if (resourceData.isActiveTargetBackBuffer) return;

            var desc = cameraData.cameraTargetDescriptor;
            desc.depthBufferBits = 0;
            desc.msaaSamples     = 1;

            TextureHandle activeColor = resourceData.activeColorTexture;
            TextureHandle temp = UniversalRenderer.CreateRenderGraphTexture(
                renderGraph, desc, "_OutlineTemp", false);

            using (var builder = renderGraph.AddUnsafePass<PassData>(PassName, out var passData))
            {
                passData.outlineMaterial = _settings.outlineMaterial;
                passData.source          = activeColor;
                passData.temp            = temp;

                builder.UseTexture(activeColor, AccessFlags.ReadWrite);
                builder.UseTexture(temp,        AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);

                builder.SetRenderFunc(static (PassData data, UnsafeGraphContext ctx) =>
                {
                    CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(ctx.cmd);

                    cmd.Blit(data.source, data.temp);

                    cmd.Blit(data.temp, data.source, data.outlineMaterial, 0);
                });
            }
        }

        public void Dispose()
        {
            _tempRT?.Release();
        }
    }

    private class PassData
    {
        public Material outlineMaterial;
        public TextureHandle source;
        public TextureHandle temp;
    }

    protected override void Dispose(bool disposing)
    {
        _pass?.Dispose();
    }
}