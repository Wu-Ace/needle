Shader "/_Vefects_/SH_Vefects_Grid_01_BIRP" {
	Properties {
		_Masks ("Masks", 2D) = "white" {}
		_Texture ("Texture", 2D) = "white" {}
		_TileOverall ("Tile Overall", Float) = 200
		_TileX ("Tile X", Float) = 1
		_TileY ("Tile Y", Float) = 1
		_ParallaxScale ("Parallax Scale", Float) = 1
		_TextureTileOverall ("Texture Tile Overall", Float) = 1
		_Normal ("Normal", 2D) = "bump" {}
		_NormalIntensity ("Normal Intensity", Float) = 1
		_RoughnessMin ("Roughness Min", Float) = 0
		_RoughnessMax ("Roughness Max", Float) = 1
		_Specular ("Specular", Float) = 0.01
		_ColorOverall ("Color Overall", Vector) = (1,1,1,0)
		_Color01 ("Color 01", Vector) = (1,1,1,0)
		_Color02 ("Color 02", Vector) = (1,1,1,0)
		_MasksTileOverall ("Masks Tile Overall", Float) = 1
		_RandomTileColorsMax ("Random Tile Colors Max", Float) = 1
		[HideInInspector] _texcoord ("", 2D) = "white" {}
		[HideInInspector] __dirty ("", Float) = 1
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
	//CustomEditor "AmplifyShaderEditor.MaterialInspector"
}