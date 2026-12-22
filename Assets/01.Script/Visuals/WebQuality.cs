using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace BeforeTheTide.Visuals
{
    /// <summary>The web build runs the Mobile pipeline asset, which draws at 0.8 scale without MSAA. This small scene can afford both.</summary>
    public static class WebQuality
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            urp.renderScale = 1f;
            urp.msaaSampleCount = 4;
#endif
        }
    }
}
