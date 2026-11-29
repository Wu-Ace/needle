Shader "Needle in a Haystack/Toon Water" {
	Properties {
		_BaseColor ("Water Tint", Vector) = (1,1,1,1)
		_ShallowColor ("Shallow Water", Vector) = (0.075,0.43,0.56,1)
		_DeepColor ("Deep Water", Vector) = (0.025,0.16,0.27,1)
		[HDR] _FoamColor ("Shoreline And Specks", Vector) = (1,1,1,1)
		_Opacity ("Tint Opacity", Range(0, 1)) = 0.46
		_DepthFadeDistance ("Depth Color Distance", Range(0.05, 8)) = 1.4
		_ShoreDistance ("Contact Outline Distance", Range(0.002, 0.5)) = 0.025
		_ShoreSoftness ("Contact Outline Softness", Range(0.001, 0.25)) = 0.025
		_VertexShoreStrength ("Authored Edge Outline", Range(0, 1)) = 0
		_VertexShoreStart ("Authored Edge Start", Range(0, 1)) = 0.87
		_WaveScale ("Movement Scale", Range(0.05, 8)) = 1.15
		_WaveSpeed ("Movement Directions", Vector) = (0.55,0.38,-0.31,0.44)
		_WaveBanding ("Color Banding", Range(0, 1)) = 1
		_WaveStrength ("Color Movement", Range(0, 0.35)) = 0.11
		_WaveHeight ("Surface Movement", Range(0, 0.12)) = 0.008
		_RefractionStrength ("Refraction", Range(0, 0.05)) = 0.008
		_SpeckScale ("White Speck Scale", Range(0.1, 12)) = 2.5
		_SpeckSpeed ("White Speck Speed", Range(0, 2)) = 0.22
		_SpeckDensity ("White Speck Amount", Range(0, 1)) = 0.24
		_SpeckSize ("White Speck Size", Range(0.015, 0.4)) = 0.105
		_SpeckStrength ("White Speck Brightness", Range(0, 1)) = 0.88
		_LightResponse ("Sun And Sky Lighting", Range(0, 1)) = 0
		_SkyReflection ("Sky Reflection At Grazing Angles", Range(0, 1)) = 0
		_ClearShallows ("Clear Shallows Depth", Range(0, 4)) = 0
		_ShallowOpacity ("Shallows Opacity", Range(0, 1)) = 1
		_FoamOpacity ("Shoreline Opacity", Range(0, 1)) = 1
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
}