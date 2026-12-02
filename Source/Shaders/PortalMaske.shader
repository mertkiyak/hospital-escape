// Kapı boşluğu maskesi: görünmez, sadece stencil'e yazar.
// PortalRenderFeature, "KapiArkasi" katmanındaki nesneleri (kapının arkasındaki koridor vb.) yalnızca
// bu maskenin ekrandaki izdüşümünde çizer; böylece koridor sadece kapıdan bakınca görünür, odanın
// köşesinden dışarı taşmaz. Maske kapı boşluğunu (duvar kalınlığı + kapının oda tarafı) saran bir kutudur.
Shader "HospitalEscape/PortalMaske"
{
    Properties
    {
        [IntRange] _StencilRef ("Stencil Ref", Range(1, 15)) = 1
    }

    SubShader
    {
        // Opak nesnelerden önce çizilsin; koridor daha sonra (AfterRenderingOpaques) stencil'e bakar
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-1" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "PortalMaske"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ColorMask 0
            ZWrite Off
            // Derinliğe bakmaz: önünde bir şey varsa koridor zaten o nesnenin derinliğine takılır
            ZTest Always
            Cull Off

            Stencil
            {
                Ref [_StencilRef]
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
