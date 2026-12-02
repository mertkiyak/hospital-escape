// Lazarus monitörünün hafıza ekranı (MemorySlideshow). İki kare yan yana durur: _Split kadar sola kaymış
// _TexA'nın sağından _TexB girer, yani parmakla sürüklerken iki fotoğraf ekranın kenarında kırpılarak kayar.
// Üstüne eski monitör görünümü: tarama çizgileri, aşağı akan parlak şerit, hafif titreme, kenar kararması;
// _Static açılış/kapanış ve geçişlerdeki parazit, _Brightness parlama (03:17) için.
// Değerler MemorySlideshow tarafından MaterialPropertyBlock ile her karede ayarlanır.
Shader "HospitalEscape/AniEkrani"
{
    Properties
    {
        _TexA ("Kare A", 2D) = "black" {}
        _TexB ("Kare B", 2D) = "black" {}
        _Split ("Kayma (0..1)", Range(0, 1)) = 0
        _Brightness ("Parlaklık", Float) = 1
        _Static ("Parazit", Range(0, 1)) = 0
        _Tint ("Ekran Rengi", Color) = (0.92, 1.0, 0.98, 1)
        _ScanLines ("Tarama Çizgisi Sayısı", Float) = 240
        _ScanStrength ("Tarama Çizgisi Gücü", Range(0, 1)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "AniEkrani"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TexA); SAMPLER(sampler_TexA);
            TEXTURE2D(_TexB); SAMPLER(sampler_TexB);

            CBUFFER_START(UnityPerMaterial)
                float4 _TexA_ST;
                float4 _TexB_ST;
                float _Split;
                half _Brightness;
                half _Static;
                half4 _Tint;
                float _ScanLines;
                half _ScanStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;

                // parazitliyken satırlar yana kayar
                float row = floor(uv.y * 90.0);
                float jitter = (hash(float2(row, floor(t * 24.0))) - 0.5) * 0.06 * _Static;
                float x = uv.x + _Split + jitter;

                half3 col;
                if (x < 1.0)
                    col = SAMPLE_TEXTURE2D(_TexA, sampler_TexA, float2(saturate(x), uv.y)).rgb;
                else
                    col = SAMPLE_TEXTURE2D(_TexB, sampler_TexB, float2(saturate(x - 1.0), uv.y)).rgb;

                // iki karenin birleştiği yerde ince koyu çizgi
                float seam = abs(x - 1.0);
                col *= (_Split > 0.001 && _Split < 0.999) ? lerp(0.35, 1.0, saturate(seam * 160.0)) : 1.0;

                // tarama çizgileri + aşağı akan parlak şerit + titreme
                half scan = 1.0 - _ScanStrength * (0.5 + 0.5 * sin(uv.y * _ScanLines * 6.2832));
                half band = 1.0 + 0.10 * saturate(1.0 - abs(frac(uv.y + t * 0.12) - 0.5) * 14.0);
                half flick = 1.0 + 0.025 * sin(t * 61.0) + 0.02 * sin(t * 13.7);
                col *= scan * band * flick;

                // parazit
                half n = hash(uv * float2(320.0, 210.0) + floor(t * 30.0));
                col = lerp(col, half3(n, n, n) * 0.85, _Static);

                // kenar kararması (tüp ekran)
                float2 c = uv - 0.5;
                half vig = saturate(1.0 - dot(c * float2(1.1, 1.5), c * float2(1.1, 1.5)) * 1.3);
                col *= lerp(0.55, 1.0, vig);

                col *= _Tint.rgb * _Brightness;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
