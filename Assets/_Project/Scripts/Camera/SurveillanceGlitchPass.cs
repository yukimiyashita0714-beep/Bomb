using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 1 台のカメラの映像だけを、横にずらしたり色あせさせたりする描画の処理。
/// Renderer の設定には登録せず、<see cref="SurveillanceNoiseView"/> が使う間だけカメラに足す。
/// そのため、小窓のカメラやポーズ画面には影響しない。
/// </summary>
public class SurveillanceGlitchPass : ScriptableRenderPass
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string PASS_NAME = "SurveillanceGlitch";

    private readonly Material _material;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    public SurveillanceGlitchPass(Material material)
    {
        _material = material;
        renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

        // 画面に直接描いている途中の絵は読めないので、いったん別の場所に描いてもらう
        requiresIntermediateTexture = true;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalResourceData resources = frameData.Get<UniversalResourceData>();

        if (_material == null || resources.isActiveTargetBackBuffer)
        {
            return;
        }

        TextureHandle source = resources.activeColorTexture;
        TextureDesc description = renderGraph.GetTextureDesc(source);
        description.name = PASS_NAME;
        description.clearBuffer = false;

        TextureHandle destination = renderGraph.CreateTexture(description);
        var parameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, 0);
        renderGraph.AddBlitPass(parameters, PASS_NAME);
        resources.cameraColor = destination;
    }

    // ==========================================
    // Private Methods
    // ==========================================
}
