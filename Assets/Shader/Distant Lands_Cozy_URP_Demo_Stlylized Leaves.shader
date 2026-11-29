Shader "Distant Lands/Cozy/URP/Demo/Stlylized Leaves" {
	Properties {
		[HideInInspector] _EmissionColor ("Emission Color", Vector) = (1,1,1,1)
		[HideInInspector] _AlphaCutoff ("Alpha Cutoff ", Range(0, 1)) = 0.5
		_Texture ("Texture", 2D) = "white" {}
		_Smoothness ("Smoothness", Range(0, 1)) = 0
		_AlphaClip ("Alpha Clip", Float) = 1
		[HDR] _TopColor ("Top Color", Vector) = (0,0,0,0)
		_FilterColor ("Filter Color", Vector) = (1,1,1,0)
		[HDR] _BottomColor ("Bottom Color", Vector) = (0.3614275,0.5849056,0.3748917,0)
		_WindNoiseSize ("Wind Noise Size", Float) = 0.1
		_GradientSmoothness ("Gradient Smoothness", Float) = 0
		_WindStrength ("Wind Strength", Float) = 1
		_GradientOffset ("Gradient Offset", Float) = 0
		_FlutterAmount ("Flutter Amount", Float) = 3
		_FlutterScale ("Flutter Scale", Float) = 0
		_FlutterSpeed ("Flutter Speed", Float) = 0
		_VariationScale ("Variation Scale", Float) = 10
		_VariationAmount ("Variation Amount", Float) = 10
		_AlphaVariation ("Alpha Variation", Float) = 0
		_SnowAttraction ("Snow Attraction", Range(0, 1)) = 1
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
	//CustomEditor "AmplifyShaderEditor.MaterialInspector"
}