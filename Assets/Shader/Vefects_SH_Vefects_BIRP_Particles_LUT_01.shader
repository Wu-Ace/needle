Shader "Vefects/SH_Vefects_BIRP_Particles_LUT_01" {
	Properties {
		[Space(33)] [Header(LUT)] [Space(13)] _LUT ("LUT", 2D) = "white" {}
		_LUTAmplitude ("LUT Amplitude", Float) = 1
		_LUTOffset ("LUT Offset", Float) = 0
		_LUTOffsetRandomness ("LUT Offset Randomness", Float) = 0
		_LUTPanSpeed ("LUT Pan Speed", Vector) = (0,0,0,0)
		[Space(33)] [Header(Main Texture)] [Space(13)] _MainTexture ("Main Texture", 2D) = "white" {}
		_Tint ("Tint", Vector) = (1,1,1,0)
		_EmissionIntensity ("Emission Intensity", Float) = 1
		_UVPan ("UV Pan", Vector) = (0,0,0,0)
		_UVScale ("UV Scale", Vector) = (1,1,0,0)
		[Space(33)] [Header(Distortion Texture)] [Space(13)] _MainTexture1 ("UVD Tex", 2D) = "white" {}
		_UVDPan ("UVD Pan", Vector) = (0,0,0,0)
		_UVDScale ("UVD Scale", Vector) = (1,1,0,0)
		_UVDLerp ("UVD Lerp", Float) = 0
		[Space(33)] [Header(Mask Texture)] [Space(13)] _MaskTexture ("Mask Texture", 2D) = "white" {}
		[Space(33)] [Header(Depth Fade)] [Space(13)] _DepthFade ("Depth Fade", Float) = 0
		[Space(33)] [Header(Camera Depth Fade)] [Space(13)] _CameraDepthFadeLength ("Camera Depth Fade Length", Float) = 3
		_CameraDepthFadeOffset ("Camera Depth Fade Offset", Float) = 0
		_Cull1 ("Cull", Float) = 2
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