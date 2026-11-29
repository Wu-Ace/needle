Shader "Vefects/SH_Vefects_BIRP_Wind_Dust_Specs_01_Unlit" {
	Properties {
		_EmissiveMult ("Emissive Mult", Float) = 1
		[Space(33)] [Header(LUT Texture)] [Space(13)] _LUT ("LUT", 2D) = "white" {}
		_LUTRange ("LUT Range", Float) = 1
		_LUTOffset ("LUT Offset", Float) = 0
		_LUTPan ("LUT Pan", Float) = 0
		_LUTErosion ("LUT Erosion", Float) = 1
		_EroSSSmoothness ("Ero SS Smoothness", Float) = 1
		[Space(33)] [Header(Main Texture)] [Space(13)] _MainTexture ("Main Texture", 2D) = "white" {}
		_UVPan ("UV Pan", Vector) = (0,0,0,0)
		_UVScale ("UV Scale", Vector) = (1,1,0,0)
		_UVDPan ("UV D Pan", Vector) = (0,0,0,0)
		[Space(33)] [Header(Distortion Texture)] [Space(13)] _UVDTexture ("UV D Texture", 2D) = "white" {}
		_UVDScale ("UV D Scale", Vector) = (1,1,0,0)
		_UVDScaleUniform ("UV D Scale Uniform", Float) = 1
		_UVDSpeed ("UV D Speed", Float) = 1
		_UVDStrength ("UV D Strength", Float) = 0.25
		_UVDCBSBias ("UV D CBS Bias", Float) = -0.5
		_UVDCBSScale ("UV D CBS Scale", Float) = 2
		_UVDLerp ("UV D Lerp", Float) = 0
		[Space(33)] [Header(Cutout)] [Space(13)] _Cutout ("Cutout", 2D) = "white" {}
		_CutoutRGBASelect ("Cutout RGBA Select", Vector) = (0,1,0,0)
		_CutoutEro ("Cutout Ero", Float) = 0
		_CutoutEroSSSmoothness ("Cutout Ero SS Smoothness", Float) = 1
		[Space(33)] [Header(Camera Depth Fade)] [Space(13)] _CameraDepthFadeLength ("Camera Depth Fade Length", Float) = 3
		_CameraDepthFadeOffset ("Camera Depth Fade Offset", Float) = 0
		[Space(33)] [Header(Depth Fade)] [Space(13)] _DepthFade ("Depth Fade", Float) = 1
		[Space(13)] [Header(AR)] [Space(13)] _Cull1 ("Cull", Float) = 2
		_Src1 ("Src", Float) = 5
		_Dst1 ("Dst", Float) = 10
		_ZWrite1 ("ZWrite", Float) = 0
		_ZTest1 ("ZTest", Float) = 2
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