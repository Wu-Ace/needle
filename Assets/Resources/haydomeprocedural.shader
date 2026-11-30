Shader "Needle in a Haystack/Hay Dome Procedural" {
	Properties {
		_HayBaseColor ("Hay Base", Vector) = (0.72,0.43,0.09,1)
		_HayTipColor ("Hay Tips", Vector) = (1,0.76,0.25,1)
		_HayDarkColor ("Hay Shadow", Vector) = (0.25,0.12,0.025,1)
		[HideInInspector] _HayRarityThresholds ("Rare Hay Thresholds", Vector) = (10,50,250,1000000)
		[HideInInspector] _HayGoldColor ("Gold Hay", Vector) = (1,0.69,0.08,1)
		[HideInInspector] _HayLapisColor ("Lapis Hay", Vector) = (0.08,0.3,0.88,1)
		[HideInInspector] _HayDiamondColor ("Diamond Hay", Vector) = (0.36,0.95,1,1)
		[HideInInspector] _HayNeedleLogicalIndex ("Needle Logical Index", Float) = -1
		[HideInInspector] _HayGuaranteedGoldLogicalIndex ("Guaranteed Gold Logical Index", Float) = -1
		[HideInInspector] _HayGuaranteedLapisLogicalIndex ("Guaranteed Lapis Logical Index", Float) = -1
		[HideInInspector] _HayGuaranteedDiamondLogicalIndex ("Guaranteed Diamond Logical Index", Float) = -1
		[HideInInspector] _HayTriangleMode ("Three-Point Hay", Float) = 1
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