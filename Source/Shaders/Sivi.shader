// Şişe içindeki sıvı: _Center'dan geçen, (_WobbleX, _WobbleZ) kadar eğik düzlemin üstü kırpılır.
// Cull Off: düzlemin üstünden bakınca görünen arka yüzler sıvının yüzeyi gibi (_SurfaceColor) boyanır.
// Düzlem ve eğim SloshingLiquid tarafından MaterialPropertyBlock ile her karede ayarlanır.
Shader "HospitalEscape/Sivi"
{
    Properties
    {
        _Color ("Sıvı Rengi", Color) = (0.82, 0.08, 0.2, 1)
        _SurfaceColor ("Yüzey Rengi", Color) = (1, 0.35, 0.45, 1)
        _RimColor ("Kenar Parlaması", Color) = (1, 0.6, 0.65, 1)
        _RimPower ("Kenar Keskinliği", Range(0.5, 8)) = 3
        _Center ("Yüzey Merkezi (dünya)", Vector) = (0, 0, 0, 0)
        _WobbleX ("Eğim X", Float) = 0
        _WobbleZ ("Eğim Z", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Sivi"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _SurfaceColor;
                half4 _RimColor;
                half _RimPower;
                float4 _Center;
                float _WobbleX;
                float _WobbleZ;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 d = i.positionWS - _Center.xyz;
                clip(-(d.y + _WobbleX * d.x + _WobbleZ * d.z));

                Light light = GetMainLight();
                if (!front)
                {
                    // Yüzey: eğik düzlemin normaline göre hafif aydınlat
                    float3 n = normalize(float3(-_WobbleX, 1, -_WobbleZ));
                    half lit = 0.6h + 0.4h * saturate(dot(n, light.direction));
                    return half4(_SurfaceColor.rgb * lit, 1);
                }

                float3 nrm = normalize(i.normalWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half ndl = saturate(dot(nrm, light.direction));
                half3 col = _Color.rgb * (0.45h + 0.55h * ndl * light.color);
                half rim = pow(1 - saturate(dot(nrm, viewDir)), _RimPower);
                col += _RimColor.rgb * rim * 0.5h;
                return half4(col, 1);
            }
            ENDHLSL
        }

        // SSAO / derinlik ön geçişi sıvıyı (aynı kırpmayla) görsün; yoksa yüzeye arkadaki nesnenin AO'su düşer
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _SurfaceColor;
                half4 _RimColor;
                half _RimPower;
                float4 _Center;
                float _WobbleX;
                float _WobbleZ;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                float3 d = i.positionWS - _Center.xyz;
                clip(-(d.y + _WobbleX * d.x + _WobbleZ * d.z));
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _SurfaceColor;
                half4 _RimColor;
                half _RimPower;
                float4 _Center;
                float _WobbleX;
                float _WobbleZ;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 d = i.positionWS - _Center.xyz;
                clip(-(d.y + _WobbleX * d.x + _WobbleZ * d.z));
                float3 n = front ? normalize(i.normalWS) : normalize(float3(-_WobbleX, 1, -_WobbleZ));
                return half4(n, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
