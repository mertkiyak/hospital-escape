using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// "Kapının arkası" nesnelerini (koridor duvarları, zemini, kapı kanadı, pencere arkasındaki oda) yalnızca
/// kapı/pencere boşluğundaki PortalMaske'nin stencil'e yazdığı yerde çizer. Ortografik köşe görünüşlerinde
/// odanın köşesine yakın bir kapının arkasındaki koridor oda siluetinin dışına taşar; maske onu boşluğa kırpar.
///
/// Kurulum: katman renderer'ın Opaque ve Transparent Layer Mask'larından çıkarılır (yoksa nesneler bir de
/// maskesiz çizilir), bu özellik o katmanın opaklarını opaklardan sonra, saydamlarını (tüp sıvısı vb.) odanın
/// saydamlarından önce stencil testiyle çizer; böylece önündeki pencere camı onların üstüne biner.
/// Scene görünümünde maske uygulanmaz, koridor düzenlenebilsin diye normal çizilir.
/// </summary>
public class PortalRenderFeature : ScriptableRendererFeature
{
    [Tooltip("Sadece kapı boşluğundan görünecek nesnelerin katmanı. Renderer'ın Opaque ve Transparent Layer Mask'larından çıkarılmalı.")]
    public LayerMask layer;

    [Tooltip("PortalMaske malzemesinin _StencilRef değeriyle aynı olmalı (URP kullanıcı bitleri: 1-15).")]
    [Range(1, 15)] public int stencilRef = 1;

    public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingOpaques;

    [Tooltip("Katmanın saydam nesnelerinin çizildiği an (odanın saydamlarından önce).")]
    public RenderPassEvent transparentPassEvent = RenderPassEvent.BeforeRenderingTransparents;

    private RenderObjectsPass maskedPass;
    private RenderObjectsPass plainPass;
    private RenderObjectsPass maskedTransparentPass;
    private RenderObjectsPass plainTransparentPass;

    public override void Create()
    {
        var cameraSettings = new RenderObjects.CustomCameraSettings();
        maskedPass = new RenderObjectsPass("KapiArkasi (maskeli)", passEvent, null, RenderQueueType.Opaque, layer, cameraSettings);
        maskedPass.SetStencilState(stencilRef, CompareFunction.Equal, StencilOp.Keep, StencilOp.Keep, StencilOp.Keep);
        plainPass = new RenderObjectsPass("KapiArkasi (Scene)", passEvent, null, RenderQueueType.Opaque, layer, cameraSettings);

        maskedTransparentPass = new RenderObjectsPass("KapiArkasi saydam (maskeli)", transparentPassEvent, null,
                                                      RenderQueueType.Transparent, layer, cameraSettings);
        maskedTransparentPass.SetStencilState(stencilRef, CompareFunction.Equal, StencilOp.Keep, StencilOp.Keep, StencilOp.Keep);
        plainTransparentPass = new RenderObjectsPass("KapiArkasi saydam (Scene)", transparentPassEvent, null,
                                                     RenderQueueType.Transparent, layer, cameraSettings);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (layer.value == 0) return;
        switch (renderingData.cameraData.cameraType)
        {
            case CameraType.Game:
                renderer.EnqueuePass(maskedPass);
                renderer.EnqueuePass(maskedTransparentPass);
                break;
            case CameraType.SceneView:
                renderer.EnqueuePass(plainPass);
                renderer.EnqueuePass(plainTransparentPass);
                break;
            // Preview / Reflection: çizme
        }
    }
}
