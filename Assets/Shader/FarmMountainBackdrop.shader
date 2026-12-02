Shader "Needle/Farm Mountain Backdrop"
{
    Properties { _MainTex ("Mountain texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END

            struct Input
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Output
            {
                float4 position : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Output Vert(Input input)
            {
                Output output;
                output.positionWS = TransformObjectToWorld(input.position);
                output.position = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normal);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            float NoiseHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float TerrainNoise(float2 position)
            {
                float2 cell = floor(position);
                float2 blend = frac(position);
                blend = blend * blend * (3.0 - 2.0 * blend);
                return lerp(
                    lerp(NoiseHash(cell), NoiseHash(cell + float2(1, 0)), blend.x),
                    lerp(NoiseHash(cell + float2(0, 1)), NoiseHash(cell + 1.0), blend.x),
                    blend.y);
            }

            half4 Frag(Output input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                float3 world = input.positionWS;
                float2 acrossFace = float2(world.x + world.z * 0.67, world.y);
                float mottling = TerrainNoise(acrossFace * float2(0.033, 0.025));
                float strata = TerrainNoise(float2(acrossFace.x * 0.022, (world.y + acrossFace.x * 0.22) * 0.14));
                float gullies = TerrainNoise(float2((acrossFace.x + world.y * 0.28) * 0.075, world.y * 0.019));
                half3 textureColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                half relief = dot(textureColor, half3(0.21, 0.72, 0.07));

                half3 rock = lerp(half3(0.085, 0.13, 0.17), half3(0.27, 0.34, 0.38),
                    saturate(relief * 0.52 + strata * 0.33 + mottling * 0.25));
                float snowline = 38.0 + mottling * 106.0 + gullies * 36.0;
                half elevation = smoothstep(snowline - 32.0, snowline + 74.0, world.y);
                half snow = smoothstep(0.38, 0.76, normal.y + elevation * 0.24 - gullies * 0.20);
                snow *= lerp(0.32h, 1.0h, elevation);
                half3 snowTint = lerp(half3(0.46, 0.58, 0.66), half3(0.88, 0.91, 0.91),
                    0.62h + 0.38h * relief);

                half lit = saturate(dot(normal, normalize(half3(-0.56, 0.66, -0.50))));
                half3 color = lerp(rock, snowTint, snow) * (0.47h + 0.53h * lit);
                color *= lerp(0.74h, 1.06h, gullies);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
