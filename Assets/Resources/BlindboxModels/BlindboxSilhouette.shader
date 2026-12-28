Shader "Needle/Blindbox Silhouette"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" }
        Pass
        {
            ZWrite Off
            // Old instances can survive a script reload during play.
            ColorMask 0
            ZTest Never
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float3 position : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(position);
            }
            half4 Frag() : SV_Target
            {
                return half4(0.20, 0.11, 0.055, 0.13);
            }
            ENDHLSL
        }
    }
}
