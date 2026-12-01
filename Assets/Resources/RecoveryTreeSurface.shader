Shader "Recovery/Tree Surface"
{
    Properties
    {
        _BaseMap ("Bark or needles", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        _Cutoff ("Leaf cutoff", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor;
            float _Cutoff, _BumpScale;
            CBUFFER_END
            struct Input { float4 position : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 tangent : TEXCOORD2; float3 bitangent : TEXCOORD3; float fog : TEXCOORD4; };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                VertexNormalInputs n = GetVertexNormalInputs(v.normal, v.tangent);
                o.normal = n.normalWS; o.tangent = n.tangentWS; o.bitangent = n.bitangentWS;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - _Cutoff);
                half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 n = SafeNormalize(i.normal * detail.z + i.tangent * detail.x + i.bitangent * detail.y);
                Light sun = GetMainLight();
                half3 base = tex.rgb * _BaseColor.rgb;
                half3 lit = base * (0.46h + 0.68h * saturate(dot(n, sun.direction)) * sun.color);
                return half4(lerp(lit, MixFog(lit, i.fog), 0.30h), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
