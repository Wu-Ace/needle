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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END
            struct Input { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; half shade : TEXCOORD0; float2 uv : TEXCOORD1; };
            Output Vert(Input v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.shade = saturate(dot(TransformObjectToWorldNormal(v.normal), normalize(float3(-0.4,0.8,-0.3))));
                o.uv = TRANSFORM_TEX(v.uv,_MainTex);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half3 rock = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                half3 ridge = lerp(half3(.12,.20,.25),half3(.44,.56,.58),i.shade);
                return half4(ridge * lerp(.75,1.1,dot(rock,half3(.21,.72,.07))),1);
            }
            ENDHLSL
        }
    }
}
