Shader "Needle in a Haystack/Character Toon"
{
    Properties
    {
        [HideInInspector] _SurfaceDepthWrite("Write depth", Float) = 1
        [HideInInspector] _DigForeground("Dig foreground", Float) = 0
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 2
        [HideInInspector] _Smoothness("Smoothness", Range(0,1)) = 0
        [HideInInspector] _Metallic("Metallic", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite [_SurfaceDepthWrite]
            HLSLPROGRAM
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                half4 _EmissionColor;
                half _Cutoff;
                float _DigForeground;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float4 shadowCoord : TEXCOORD1;
                half fog : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings ToonVertex(Attributes input)
            {
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                Varyings output;
                output.positionCS = position.positionCS;
                // Reserve a thin near-depth band for flying props. Keep their own
                // depth ordering and the real world position for lighting and fog.
                if (_DigForeground > 0.5)
                {
                    float nearZ = UNITY_NEAR_CLIP_VALUE * position.positionCS.w;
                    output.positionCS.z = lerp(nearZ, position.positionCS.z, 0.025);
                }
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.shadowCoord = GetShadowCoord(position);
                output.fog = ComputeFogFactor(position.positionCS.z);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ToonFragment(Varyings input) : SV_Target
            {
                Light sun = GetMainLight(input.shadowCoord);
                half facing = dot(normalize(input.normalWS), sun.direction);
                half band = smoothstep(0.22h, 0.34h, facing) * sun.shadowAttenuation;
                half3 shade = lerp(half3(0.46h, 0.53h, 0.66h), half3(1.06h, 1.06h, 1.06h), band);
                half4 surface = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(surface.a - _Cutoff);
                #endif
                return half4(MixFog(surface.rgb * shade + _EmissionColor.rgb, input.fog), surface.a);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
