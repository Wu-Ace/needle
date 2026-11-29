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
	//DummyShaderTextExporter
	SubShader{
		Tags { "RenderType" = "Opaque" }
		LOD 200

		Pass
		{
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float4x4 unity_ObjectToWorld;
			float4x4 unity_MatrixVP;

			struct Vertex_Stage_Input
			{
				float4 pos : POSITION;
			};

			struct Vertex_Stage_Output
			{
				float4 pos : SV_POSITION;
			};

			Vertex_Stage_Output vert(Vertex_Stage_Input input)
			{
				Vertex_Stage_Output output;
				output.pos = mul(unity_MatrixVP, mul(unity_ObjectToWorld, input.pos));
				return output;
			}

			float4 frag(Vertex_Stage_Output input) : SV_TARGET
			{
				return float4(1.0, 1.0, 1.0, 1.0); // RGBA
			}

			ENDHLSL
		}
	}
	Fallback "Hidden/Shader Graph/FallbackError"
	//CustomEditor "UnityEditor.ShaderGraphLitGUI"
}