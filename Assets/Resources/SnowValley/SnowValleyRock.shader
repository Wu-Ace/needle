Shader "Needle/Snow Valley Rock"
{
    Properties
    {
        _RockColor ("Rock", Color) = (0.34, 0.39, 0.43, 1)
        _SnowColor ("Snow", Color) = (0.80, 0.86, 0.91, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _RockColor;
            half4 _SnowColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                float drift = sin(input.positionWS.x * 2.2 + input.positionWS.z * 1.4) * 0.08;
                half snow = smoothstep(0.46, 0.76, normal.y + drift);
                half3 surface = lerp(_RockColor.rgb, _SnowColor.rgb, snow);
                Light sun = GetMainLight();
                half3 light = 0.61h + sun.color * (0.39h * smoothstep(0.22h, 0.34h, dot(normal, sun.direction)));
                return half4(surface * light, 1);
            }
            ENDHLSL
        }
    }
}
