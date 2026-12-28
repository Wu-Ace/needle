Shader "Recovery/StarshipBeamGlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float distanceFromAxis = abs(i.uv.y * 2.0 - 1.0);
                float glow = exp2(-7.0 * distanceFromAxis * distanceFromAxis)
                    * (1.0 - smoothstep(.75, 1.0, distanceFromAxis));
                float pulse = 1.0 + .05 * sin(i.uv.x * 25.0 - _Time.y * 10.0);
                return half4(i.color.rgb * (1.8 * glow * pulse), 0);
            }
            ENDHLSL
        }
    }
}
