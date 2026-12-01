Shader "BK/VegetationLeaves" {
	Properties {
		[HideInInspector] _PillsPivotOS ("Pill pulse pivot", Vector) = (0,0,0,0)
		[HideInInspector] _EmissionColor ("Emission Color", Vector) = (1,1,1,1)
		[HideInInspector] _AlphaCutoff ("Alpha Cutoff ", Range(0, 1)) = 0.5
		[Toggle(_HIDESIDES_ON)] _HideSides ("Hide Sides", Float) = 0
		_HidePower ("Hide Power", Float) = 2.5
		[Header(Main Maps)] [Space(10)] _MainColor ("Main Color", Vector) = (1,1,1,0)
		_Diffuse ("Diffuse", 2D) = "white" {}
		_Normal ("Normal", 2D) = "bump" {}
		_NormalPower ("Normal Power", Range(0, 1)) = 0.4456522
		_VertexOcclusionPower ("Vertex Occlusion Power", Range(0, 1)) = 0
		[Space(10)] [Header(Gradient Parameters)] [Space(10)] _GradientColor ("Gradient Color", Vector) = (1,1,1,0)
		_GradientFalloff ("Gradient Falloff", Range(0, 2)) = 2
		_GradientPosition ("Gradient Position", Range(0, 1)) = 0.5
		[Toggle(_INVERTGRADIENT_ON)] _InvertGradient ("Invert Gradient", Float) = 0
		[Space(10)] [Header(Color Variation)] [Space(10)] _ColorVariation ("Color Variation", Vector) = (1,0,0,0)
		_ColorVariationPower ("Color Variation Power", Range(0, 1)) = 1
		_ColorVariationNoise ("Color Variation Noise", 2D) = "white" {}
		_NoiseScale ("Noise Scale", Float) = 0.5
		[Space(10)] [Header(Multipliers)] [Space(10)] _WindMultiplier ("BaseWind Multiplier", Float) = 1
		_MicroWindMultiplier ("MicroWind Multiplier", Float) = 1
		[Space(10)] _WindTrunkPosition ("Wind Trunk Position", Float) = 0
		_WindTrunkContrast ("Wind Trunk Contrast", Float) = 10
		[HideInInspector] _texcoord ("", 2D) = "white" {}
		_TransStrength ("Strength", Range(0, 50)) = 1
		_TransNormal ("Normal Distortion", Range(0, 1)) = 0.5
		_TransScattering ("Scattering", Range(1, 50)) = 2
		_TransDirect ("Direct", Range(0, 1)) = 0.9
		_TransAmbient ("Ambient", Range(0, 1)) = 0.1
		_TransShadow ("Shadow", Range(0, 1)) = 0.5
		[ToggleOff] [HideInInspector] _SpecularHighlights ("Specular Highlights", Float) = 1
		[ToggleOff] [HideInInspector] _EnvironmentReflections ("Environment Reflections", Float) = 1
		[ToggleOff] [HideInInspector] _ReceiveShadows ("Receive Shadows", Float) = 1
		[HideInInspector] _QueueOffset ("_QueueOffset", Float) = 0
		[HideInInspector] _QueueControl ("_QueueControl", Float) = -1
		[HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
	}
	SubShader {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass {
            Name "FoliageCutout"
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Diffuse);
            SAMPLER(sampler_Diffuse);
            CBUFFER_START(UnityPerMaterial)
                float4 _Diffuse_ST;
                half4 _MainColor;
                half _AlphaCutoff;
            CBUFFER_END

            struct Attributes {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes input) {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = TRANSFORM_TEX(input.uv, _Diffuse);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target {
                half4 leaf = SAMPLE_TEXTURE2D(_Diffuse, sampler_Diffuse, input.uv);
                clip(leaf.a - _AlphaCutoff);
                return half4(leaf.rgb * _MainColor.rgb, 1);
            }
            ENDHLSL
        }
    }
}
