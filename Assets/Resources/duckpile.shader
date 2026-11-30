Shader "Needle in a Haystack/Duck Pile" {
	Properties {
		_BaseMap ("Duck texture", 2D) = "white" {}
		_FeatureMap ("Original duck eye mapping", 2D) = "white" {}
		_Goose ("White goose", Float) = 0
		_BaseColor ("Piece color", Vector) = (1,1,1,1)
		_Style ("Surface style", Float) = 0
		_Rarity ("Piece rarity", Float) = 0
		[HideInInspector] _NeedleRibbon ("Camera-facing distant needle", Float) = 0
		[HideInInspector] _ZWrite ("Depth write", Float) = 1
		[HideInInspector] _ZTest ("Depth test", Float) = 4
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