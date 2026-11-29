Shader "Needle in a Haystack/PillsGltfSpecularGlossiness" {
	Properties {
		diffuseFactor ("Diffuse", Vector) = (1,1,1,1)
		[NoScaleOffset] diffuseTexture ("Diffuse Tex", 2D) = "white" {}
		diffuseTexture_ST ("Diffuse Tex ST", Vector) = (1,1,0,0)
		diffuseTexture_Rotation ("Diffuse Tex Rotation", Vector) = (0,0,0,0)
		diffuseTexture_texCoord ("Diffuse Tex UV", Float) = 0
		[NoScaleOffset] [Normal] normalTexture ("Normal Tex", 2D) = "bump" {}
		normalTexture_ST ("Normal Tex ST", Vector) = (1,1,0,0)
		normalTexture_Rotation ("Normal Tex Rotation", Vector) = (0,0,0,0)
		normalTexture_texCoord ("Normal Tex UV", Float) = 0
		normalTexture_scale ("Normal Scale", Float) = 1
		[NoScaleOffset] occlusionTexture ("Occlusion Tex", 2D) = "white" {}
		occlusionTexture_ST ("Occlusion Tex ST", Vector) = (1,1,0,0)
		occlusionTexture_Rotation ("Occlusion Tex Rotation", Vector) = (0,0,0,0)
		occlusionTexture_texCoord ("Occlusion Tex UV", Float) = 0
		occlusionTexture_strength ("Occlusion Strength", Range(0, 1)) = 1
		specularFactor ("Specular", Vector) = (1,1,1,1)
		glossinessFactor ("Glossiness", Range(0, 1)) = 1
		[NoScaleOffset] specularGlossinessTexture ("Specular-Glossiness Tex", 2D) = "white" {}
		specularGlossinessTexture_ST ("Specular-Glossiness Tex ST", Vector) = (1,1,0,0)
		specularGlossinessTexture_Rotation ("Specular-Glossiness Tex Rotation", Vector) = (0,0,0,0)
		specularGlossinessTexture_texCoord ("Specular-Glossiness Tex UV", Float) = 0
		[HDR] emissiveFactor ("Emissive", Vector) = (0,0,0,1)
		[NoScaleOffset] emissiveTexture ("Emissive Tex", 2D) = "white" {}
		emissiveTexture_ST ("Emissive Tex ST", Vector) = (1,1,0,0)
		emissiveTexture_Rotation ("Emissive Tex Rotation", Vector) = (0,0,0,0)
		emissiveTexture_texCoord ("Emissive Tex UV", Float) = 0
		emissiveExposureWeight ("Emissive Exposure Weight", Float) = 0
		alphaCutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
		_PillsPivotOS ("Pills Pivot", Vector) = (0,0,0,0)
		[HideInInspector] _WorkflowMode ("_WorkflowMode", Float) = 0
		[HideInInspector] _CastShadows ("_CastShadows", Float) = 1
		[HideInInspector] _ReceiveShadows ("_ReceiveShadows", Float) = 1
		[HideInInspector] _Surface ("_Surface", Float) = 0
		[HideInInspector] _Blend ("_Blend", Float) = 0
		[HideInInspector] _AlphaClip ("_AlphaClip", Float) = 0
		[HideInInspector] _BlendModePreserveSpecular ("_BlendModePreserveSpecular", Float) = 0
		[HideInInspector] _SrcBlend ("_SrcBlend", Float) = 1
		[HideInInspector] _DstBlend ("_DstBlend", Float) = 0
		[HideInInspector] _SrcBlendAlpha ("_SrcBlendAlpha", Float) = 1
		[HideInInspector] _DstBlendAlpha ("_DstBlendAlpha", Float) = 0
		[ToggleUI] [HideInInspector] _ZWrite ("_ZWrite", Float) = 1
		[HideInInspector] _ZWriteControl ("_ZWriteControl", Float) = 0
		[HideInInspector] _ZTest ("_ZTest", Float) = 4
		[HideInInspector] _Cull ("_Cull", Float) = 2
		[HideInInspector] _AlphaToMask ("_AlphaToMask", Float) = 0
		[HideInInspector] _QueueOffset ("_QueueOffset", Float) = 0
		[HideInInspector] _QueueControl ("_QueueControl", Float) = -1
		[HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
		[HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
		[HideInInspector] _BUILTIN_Surface ("Float", Float) = 0
		[HideInInspector] _BUILTIN_Blend ("Float", Float) = 0
		[HideInInspector] _BUILTIN_AlphaClip ("Float", Float) = 0
		[HideInInspector] _BUILTIN_SrcBlend ("Float", Float) = 1
		[HideInInspector] _BUILTIN_DstBlend ("Float", Float) = 0
		[HideInInspector] _BUILTIN_ZWrite ("Float", Float) = 1
		[HideInInspector] _BUILTIN_ZWriteControl ("Float", Float) = 0
		[HideInInspector] _BUILTIN_ZTest ("Float", Float) = 4
		[HideInInspector] _BUILTIN_CullMode ("Float", Float) = 2
		[HideInInspector] _BUILTIN_QueueOffset ("Float", Float) = 0
		[HideInInspector] _BUILTIN_QueueControl ("Float", Float) = -1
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
	//CustomEditor "UnityEditor.ShaderGraph.GenericShaderGraphMaterialGUI"
}