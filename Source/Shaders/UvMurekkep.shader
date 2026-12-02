// UV mürekkebi: yalnız UV lambası yanarken ve onun ışık alanında görünen, floresan parlayan çizimler (UvLamp).
// Doku önceden çarpılmış alfayla çizilir (renk doygun kalır, _Intensity > 1 bloom'la parlar); _Reveal 0 iken hiç görünmez.
// Parlaklık lambadan (_UvPos) uzaklaştıkça _UvRange'e kadar azalır. Değerler UvLamp tarafından
// MaterialPropertyBlock ile ayarlanır.
Shader "HospitalEscape/UvMurekkep"
{
    Properties
    {
        _BaseMap ("Çizim (RGBA)", 2D) = "black" {}
        _Intensity ("Parlaklık", Float) = 1.6
        _Reveal ("Görünürlük (0..1)", Range(0, 1)) = 0
        _UvPos ("UV Lambası Konumu (dünya)", Vector) = (0, 0, 0, 0)
        _UvRange ("UV Işığı Menzili (m)", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "UvMurekkep"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Intensity;
                float _Reveal;
                float4 _UvPos;
                float _UvRange;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float d = distance(i.positionWS, _UvPos.xyz);
                float falloff = saturate(1.0 - d / max(_UvRange, 0.01));
                falloff = 0.25 + 0.75 * falloff * falloff * (3.0 - 2.0 * falloff);
                // Önceden çarpılmış alfa: duvarın üstünde renk doygun kalır, _Intensity > 1 parlatır
                half k = _Reveal * falloff;
                half3 c = tex.rgb * tex.a * (_Intensity * k);
                return half4(c, saturate(tex.a * k));
            }
            ENDHLSL
        }
    }
}
