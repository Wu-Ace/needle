Shader "Needle in a Haystack/Animated Conveyor Belt" {
	Properties {
		[HideInInspector] _PillsPivotOS ("Pill pulse pivot", Vector) = (0,0,0,0)
		_BaseColor ("Rubber Color", Vector) = (0.035,0.045,0.055,1)
		_GrooveColor ("Groove Color", Vector) = (0.012,0.016,0.02,1)
		_GrooveCount ("Slats Along Belt", Range(4, 96)) = 34
		_GrooveWidth ("Groove Width", Range(0.005, 0.2)) = 0.055
		_ScrollSpeed ("Forward Scroll Speed", Range(-8, 8)) = 1.45
		_Smoothness ("Rubber Smoothness", Range(0, 1)) = 0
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
	Fallback "Hidden/Universal Render Pipeline/FallbackError"
}