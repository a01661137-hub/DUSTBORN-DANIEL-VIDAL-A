Shader "Custom/PastoViento"
{
    // Pasto para URP con viento por vértice: la base se queda quieta y las puntas se mueven.
    // Cada hoja se mueve distinto según su posición en el mundo.
    Properties
    {
        [MainTexture] _BaseMap ("Textura (Base Map)", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
        _Cutoff ("Recorte de transparencia (Alpha Cutoff)", Range(0,1)) = 0

        [Header(Viento)]
        _WindStrength ("Fuerza (metros)", Float) = 0.25
        _WindSpeed ("Velocidad", Float) = 1.2
        _WindDirection ("Dirección (grados)", Float) = 45
        _WindScale ("Tamaño de las olas de viento (más bajo = olas más grandes)", Float) = 0.3
        _Flutter ("Temblor de hojas (metros)", Float) = 0.04
        _FlutterSpeed ("Velocidad del temblor", Float) = 4

        [Header(Altura de la malla (en unidades del modelo))]
        _HeightMin ("Altura donde NO se mueve (la base)", Float) = 0
        _HeightMax ("Altura donde se mueve al máximo (las puntas)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            float _WindStrength;
            float _WindSpeed;
            float _WindDirection;
            float _WindScale;
            float _Flutter;
            float _FlutterSpeed;
            float _HeightMin;
            float _HeightMax;
        CBUFFER_END

        // Mueve un vértice con el viento. Más arriba en la malla = se mueve más.
        float3 ApplyWind(float3 posWS, float3 posOS)
        {
            float h = saturate((posOS.y - _HeightMin) / max(0.0001, _HeightMax - _HeightMin));
            h = h * h; // la base casi no se mueve, las puntas sí

            float rad = radians(_WindDirection);
            float2 dir = float2(sin(rad), cos(rad));

            // Olas de viento que cruzan el campo.
            float phase = dot(posWS.xz, dir) * _WindScale - _Time.y * _WindSpeed;
            float gust = sin(phase) * 0.6 + sin(phase * 2.17 + 1.3) * 0.3 + 0.4;

            // Temblor rápido distinto en cada hoja.
            float flutter = sin(_Time.y * _FlutterSpeed + posWS.x * 3.1 + posWS.z * 2.3 + posOS.y * 4.0);

            float amount = (gust * _WindStrength + flutter * _Flutter) * h;
            posWS.xz += dir * amount;
            posWS.y -= abs(amount) * 0.3; // al doblarse baja un poco, para que no se estire
            return posWS;
        }
        ENDHLSL

        // ---------- Pasada principal ----------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyWind(posWS, IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);

                float3 n = normalize(IN.normalWS);
                n = IS_FRONT_VFACE(facing, n, -n); // las hojas se iluminan por los dos lados

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half ndl = saturate(dot(n, mainLight.direction) * 0.5 + 0.5); // luz suave en las hojas
                half3 light = mainLight.color * ndl * mainLight.distanceAttenuation * mainLight.shadowAttenuation
                              + SampleSH(n);

                return half4(tex.rgb * light, 1);
            }
            ENDHLSL
        }

        // ---------- Sombra (también con viento, para que la sombra se mueva igual) ----------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyWind(posWS, IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - posWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                OUT.positionCS = positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        // ---------- Profundidad ----------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyWind(posWS, IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                clip(tex.a - _Cutoff);
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }
}