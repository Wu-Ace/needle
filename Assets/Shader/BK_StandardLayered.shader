Shader "BK/StandardLayered" {
	Properties {
		[HideInInspector] _PillsPivotOS ("Pill pulse pivot", Vector) = (0,0,0,0)
		[Toggle(_NEEDLE_DISTANT_MOUNTAIN_FOG)] _NeedleDistantMountainFog ("Neutral Mountain Haze", Float) = 0
		[HideInInspector] _EmissionColor ("Emission Color", Vector) = (1,1,1,1)
		[HideInInspector] _AlphaCutoff ("Alpha Cutoff ", Range(0, 1)) = 0.5
		[Header(Mesh Maps)] [Space(10)] _Color ("Main Color", Vector) = (1,1,1,1)
		_MainTex ("Albedo", 2D) = "white" {}
		_BumpMap ("Normal", 2D) = "bump" {}
		_NormalPower ("Normal Power", Range(0, 1)) = 1
		_MetallicGlossMap ("Metallic (R) Occlusion (G) Smoothness (A)", 2D) = "black" {}
		_MetallicPower ("Metallic Power", Range(0, 1)) = 0
		_SmoothnessPower ("Smoothness Power", Range(0, 1)) = 0
		_OcclusionPower ("Occlusion Power", Range(0, 1)) = 0
		[Space(10)] [Header(Second Maps)] [Space(10)] _LayerAlbedo ("Albedo", 2D) = "white" {}
		_LayerNormalMap ("Normal", 2D) = "bump" {}
		_SecondNormalPower ("Normal Power", Range(0, 1)) = 1
		_LayerMetallicGlossMap ("Metallic (R) Occlusion (G) Smoothness (A)", 2D) = "bump" {}
		_Tiling2 ("Tiling", Float) = 1
		[Space(10)] [Header(Layer)] [Space(10)] [Toggle] _UseVertexColor ("Use Vertex Color", Float) = 0
		[KeywordEnum(R,G,B,A)] _VertexColorChannel ("Vertex Color Channel", Float) = 2
		[Space(10)] _LayerPower ("Layer Power", Range(0, 1)) = 0.5
		_LayerThreshold ("Layer Threshold", Range(0, 50)) = 50
		_LayerPosition ("Layer Position", Float) = 0
		_LayerContrast ("Layer Contrast", Float) = 0
		[Space(10)] [Header(Layer Maps)] [Space(10)] _2ndColor ("Color", Vector) = (1,1,1,1)
		_DetailAlbedo ("Albedo", 2D) = "white" {}
		_DetailNormalMap ("Normal", 2D) = "bump" {}
		_2ndNormalPower ("Normal Power", Range(0, 1)) = 1
		_BlendPower ("BlendPower", Range(0, 1)) = 0.2
		_DetailMetallicGlossMap ("Metallic (R) Occlusion (G) Smoothness (A)", 2D) = "black" {}
		_Tiling ("Tiling", Float) = 1
		[HideInInspector] _texcoord ("", 2D) = "white" {}
		[ToggleOff] [HideInInspector] _SpecularHighlights ("Specular Highlights", Float) = 1
		[ToggleOff] [HideInInspector] _EnvironmentReflections ("Environment Reflections", Float) = 1
		[ToggleOff] [HideInInspector] _ReceiveShadows ("Receive Shadows", Float) = 1
		[HideInInspector] _QueueOffset ("_QueueOffset", Float) = 0
		[HideInInspector] _QueueControl ("_QueueControl", Float) = -1
		[HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
	}
	//DummyShaderTextExporter
	SubShader{
		Tags { "RenderType"="Opaque" }
		LOD 200

		Pass
		{
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float4x4 unity_ObjectToWorld;
			float4x4 unity_MatrixVP;
			float4 _MainTex_ST;

			struct Vertex_Stage_Input
			{
				float4 pos : POSITION;
				float2 uv : TEXCOORD0;
			};

			struct Vertex_Stage_Output
			{
				float2 uv : TEXCOORD0;
				float4 pos : SV_POSITION;
			};

			Vertex_Stage_Output vert(Vertex_Stage_Input input)
			{
				Vertex_Stage_Output output;
				output.uv = (input.uv.xy * _MainTex_ST.xy) + _MainTex_ST.zw;
				output.pos = mul(unity_MatrixVP, mul(unity_ObjectToWorld, input.pos));
				return output;
			}

			Texture2D<float4> _MainTex;
			SamplerState sampler_MainTex;
			float4 _Color;

			struct Fragment_Stage_Input
			{
				float2 uv : TEXCOORD0;
			};

			float4 frag(Fragment_Stage_Input input) : SV_TARGET
			{
				return _MainTex.Sample(sampler_MainTex, input.uv.xy) * _Color;
			}

			ENDHLSL
		}
	}
	Fallback "Hidden/Shader Graph/FallbackError"
	//CustomEditor "UnityEditor.ShaderGraphLitGUI"
}