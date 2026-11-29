Shader "Vefects/SH_Vefects_BIRP_VFX_Wind_Flows_01_Unlit" {
	Properties {
		_EmissionMultiply ("Emission Multiply", Float) = 1
		_TextureColorMult ("Texture Color Mult", Float) = 0
		_TextureColorRealMult ("Texture Color Real Mult", Float) = 0
		[Space(33)] [Header(Opacity Texture)] [Space(13)] _OpacityTexture ("Opacity Texture", 2D) = "white" {}
		_OpacityTextureChannel ("Opacity Texture Channel", Vector) = (0,1,0,0)
		_OpacityTextureUVS ("Opacity Texture UV S", Vector) = (1,1,0,0)
		[Space(33)] [Header(Cutout)] [Space(13)] _CutoutTexture ("Cutout Texture", 2D) = "white" {}
		_CutoutTextureChannel ("Cutout Texture Channel", Vector) = (0,1,0,0)
		_CutoutTextureUVS ("Cutout Texture UV S", Vector) = (1,1,0,0)
		_CutoutTextureUVP ("Cutout Texture UV P", Vector) = (0,0,0,0)
		[Space(33)] [Header(Distortion)] [Space(13)] _DistortionTexture ("Distortion Texture", 2D) = "white" {}
		_DistortionTextureChannel ("Distortion Texture Channel", Vector) = (0,1,0,0)
		_DistortionTextureUVP ("Distortion Texture UV P", Vector) = (0,0,0,0)
		_DistortionTextureUVS ("Distortion Texture UV S", Vector) = (1,1,0,0)
		_DistortionLerp ("Distortion Lerp", Float) = 0
		_ErosionSmoothness ("Erosion Smoothness", Float) = 1
		_ErosionCutoutSmoothness ("Erosion Cutout Smoothness", Float) = 1
		[Space(33)] [Header(Fresnel)] [Space(13)] _FrScale ("Fr Scale", Float) = 1
		_FrPower ("Fr Power", Float) = 1
		_FrBias ("Fr Bias", Float) = 0
		[Space(33)] [Header(Depth Fade)] [Space(13)] _DepthFade ("Depth Fade", Float) = 1
		[Space(33)] [Header(Camera Depth Fade)] [Space(13)] _CameraDepthFadeLength ("Camera Depth Fade Length", Float) = 3
		_CameraDepthFadeOffset ("Camera Depth Fade Offset", Float) = 0
		[Space(13)] [Header(AR)] [Space(13)] _Cull ("Cull", Float) = 2
		_Src ("Src", Float) = 5
		_Dst ("Dst", Float) = 10
		_ZWrite ("Z Write", Float) = 0
		_ZTest ("Z Test", Float) = 2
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