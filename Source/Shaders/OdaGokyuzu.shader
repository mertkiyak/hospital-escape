// Oda gökyüzü: düz, soluk zemin rengi üstünde odanın kendi açısında geniş bantlar (+ isteğe bağlı vurgu bandı ve
// yanında ince çizgi). Doku yok, zamanla hareket yok: oda görünüşünde arka plan sabit durur, YALNIZ geçişlerde kayar:
//  - Kamera döndükçe (sol/sağ oda görünüşü, odak görünüşüne iniş) bantlar kamera yaw/pitch açısıyla kayar.
//    _YawPeriods 4'ün katı olduğu için 90°'lik her dönüş tam sayıda bant kaydırır, yani her oda görünüşünde
//    bantlar aynı yerde durur; 360°'de dikişsiz kapanır.
//  - İsteğe bağlı: kameranın konumu da kaydırır (_PositionShift, varsayılan 0; açılırsa oda görünüşleri
//    birbirinden biraz farklı durur, çünkü kameralar odanın merkezi etrafında döner).
//  - Sahneye girişte RoomSkyboxIntro global _OdaGokyuzuGiris'i 1'den 0'a indirir: bantlar _IntroPeriods kadar
//    kayarak yerine oturur.
// Ortografik kamerada Unity gökyüzünü ~60° sahte perspektifle çizer; desen, yönün kamera düzlemine izdüşümünden
// (ekran düzlemi) hesaplanır, yani bantlar ekranda düz ve bozulmasız durur.
Shader "HospitalEscape/OdaGokyuzu"
{
    Properties
    {
        [Header(Renkler)]
        _BaseColor ("Zemin", Color) = (0.30, 0.29, 0.33, 1)
        _BandColor ("Bant", Color) = (0.26, 0.25, 0.29, 1)
        _AccentColor ("Vurgu bandı", Color) = (0.45, 0.42, 0.33, 1)

        [Header(Bantlar)]
        _Angle ("Açı (dikeyden, derece)", Range(-60, 60)) = 0
        _Period ("Aralık (ekran düzlemi)", Float) = 0.5
        _BandWidth ("Bant genişliği (aralığın oranı)", Range(0, 0.9)) = 0.45
        _AccentEvery ("Vurgu: kaç bantta bir (0 = yok)", Float) = 0
        _AccentWidth ("Vurgu genişliği", Range(0, 0.8)) = 0.55
        _LineWidth ("Vurgu yanındaki çizgi", Range(0, 0.2)) = 0.06
        _LineGap ("Çizgi boşluğu", Range(0, 0.2)) = 0.06

        [Header(Gecis hareketi)]
        _YawPeriods ("Tam turda kayan bant (4'ün katı)", Float) = 8
        _PitchPeriods ("Yukarı/aşağı bakışta kayma", Float) = 4
        _PositionShift ("Kamera konumuyla kayma (bant / m; 0 = oda görünüşleri aynı)", Float) = 0
        _IntroPeriods ("Sahneye girişte kayma (bant)", Float) = 3
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _BandColor, _AccentColor;
                float _Angle, _Period, _BandWidth, _AccentEvery, _AccentWidth, _LineWidth, _LineGap;
                float _YawPeriods, _PitchPeriods, _PositionShift, _IntroPeriods;
            CBUFFER_END

            // RoomSkyboxIntro'nun yazdığı giriş kayması (1 -> 0); yazılmadıysa 0
            float _OdaGokyuzuGiris;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz; // gökyüzü küresi kameranın etrafında: nesne uzayı = dünya yönü
                return o;
            }

            // f içinde [a, b) aralığı, kenarları w genişliğinde yumuşatılmış
            half Band(float f, float a, float b, float w)
            {
                return saturate((f - a) / w + 0.5) * saturate((b - f) / w + 0.5);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);

                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float3 fwd = -UNITY_MATRIX_V[2].xyz;

                // Ekran düzlemi koordinatı (kare, bozulmasız)
                float2 plane = float2(dot(d, right), dot(d, up)) / max(dot(d, fwd), 0.05);

                // Bantlara dik yön; açı dikeyden ölçülür (0 = dikey bantlar, sola/sağa kayar)
                float a = radians(_Angle);
                float2 n = float2(cos(a), sin(a));
                float s = dot(plane, n) / max(_Period, 1e-3);

                // Geçiş kayması (bant cinsinden). Yaw tam tur = 1 birim; tamsayı bant -> dikişsiz.
                float yawTurn = atan2(fwd.x, fwd.z) * INV_TWO_PI;
                float pitchTurn = asin(clamp(fwd.y, -1.0, 1.0)) * INV_TWO_PI;
                float camSide = dot(_WorldSpaceCameraPos, right);
                s += yawTurn * round(_YawPeriods)
                   + pitchTurn * _PitchPeriods
                   + camSide * _PositionShift
                   + _OdaGokyuzuGiris * _IntroPeriods;

                float w = max(fwidth(s), 1e-4) * 1.2;
                float idx = floor(s);
                float f = s - idx;

                half3 col = _BaseColor.rgb;

                float every = round(_AccentEvery);
                bool accent = every >= 1 && abs(idx - every * floor(idx / every)) < 0.5;
                if (accent)
                {
                    float h = _AccentWidth * 0.5;
                    col = lerp(col, _AccentColor.rgb, Band(f, 0.5 - h, 0.5 + h, w));
                    float l0 = 0.5 + h + _LineGap;
                    col = lerp(col, _AccentColor.rgb, Band(f, l0, l0 + _LineWidth, w));
                }
                else
                {
                    float h = _BandWidth * 0.5;
                    col = lerp(col, _BandColor.rgb, Band(f, 0.5 - h, 0.5 + h, w));
                }

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
