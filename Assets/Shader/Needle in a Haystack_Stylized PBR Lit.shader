Shader "Needle in a Haystack/Stylized PBR Lit" {
	Properties {
		[HideInInspector] _PillsPivotOS ("Pill pulse pivot", Vector) = (0,0,0,0)
		_BaseMap ("Base Map", 2D) = "white" {}
		[Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
		_BaseColor ("Base Color", Vector) = (1,1,1,1)
		[NoScaleOffset] _CrewPartMap ("Crew Part Mask", 2D) = "black" {}
		[HideInInspector] _CrewCustomizationEnabled ("Crew Customization Enabled", Float) = 0
		[HideInInspector] _CrewPartOverride ("Crew Part Override", Float) = 0
		[HideInInspector] _CrewTopColor ("Crew Top Color", Vector) = (0.9,0.7,0.22,1)
		[HideInInspector] _CrewPantsColor ("Crew Pants Color", Vector) = (0.14,0.23,0.41,1)
		[HideInInspector] _CrewHelmetColor ("Crew Helmet Color", Vector) = (0.93,0.9,0.78,1)
		[HideInInspector] _CrewGlovesColor ("Crew Gloves Color", Vector) = (0.93,0.9,0.78,1)
		[HideInInspector] _CrewBootsColor ("Crew Boots Color", Vector) = (0.7,0.5,0.29,1)
		[HideInInspector] _CrewAccentColor ("Crew Accent Color", Vector) = (0.96,0.4,0.08,1)
		[HideInInspector] _CrewFaceEnabled ("Crew Face Enabled", Float) = 0
		[HideInInspector] _CrewFaceEyeOffset ("Crew Face Eye Offset", Vector) = (0,0,0,0)
		[HideInInspector] _CrewFaceEyeScale ("Crew Face Eye Scale", Range(0.5, 2)) = 1
		[HideInInspector] _CrewFaceMouthOpen ("Crew Face Mouth Open", Range(0, 1)) = 0
		[HideInInspector] _CrewFaceSpeaking ("Crew Face Speaking", Range(0, 1)) = 0
		[HideInInspector] _CrewFaceExpressionVisible ("Crew Face Expression Visible", Range(0, 1)) = 1
		[HideInInspector] _CrewFaceExpression ("Crew Face Expression", Float) = 0
		[HideInInspector] [HDR] _CrewFaceColor ("Crew Face Color", Vector) = (0,0,0,1)
		[HideInInspector] _CrewFaceEmission ("Crew Face Emission", Range(0, 1)) = 0
		[HideInInspector] _CrewHairEnabled ("Crew Hair Enabled", Float) = 1
		[HideInInspector] _CrewHairColor ("Crew Hair Color", Vector) = (0.105,0.055,0.035,1)
		[HideInInspector] [HDR] _HitFlashColor ("Hit Flash Color", Vector) = (0.85,0.12,0.1,1)
		[HideInInspector] _HitFlashStrength ("Hit Flash Strength", Range(0, 1)) = 0
		[HideInInspector] _SkinJumpsuit ("Skin Jumpsuit", Vector) = (0,0,0,0)
		[HideInInspector] _SkinGloves ("Skin Gloves", Vector) = (0,0,0,0)
		[HideInInspector] _SkinBoots ("Skin Boots", Vector) = (0,0,0,0)
		[HideInInspector] _SkinStrap ("Skin Strap", Vector) = (0,0,0,0)
		[HideInInspector] _SkinHair ("Skin Hair", Vector) = (0,0,0,0)
		[HideInInspector] _SkinTool ("Skin Tool", Vector) = (0,0,0,0)
		[HideInInspector] _SkinSurfaceMode ("Skin Surface Mode", Float) = 0
		[HideInInspector] _SkinOriginalTint ("Original Pigment", Vector) = (1,1,1,1)
		[Normal] _NormalMap ("Normal Map", 2D) = "bump" {}
		_NormalScale ("Normal Strength", Range(0, 2)) = 1
		[NoScaleOffset] _MaskMap ("Mask Map (R Metal, G AO, B Macro, A Smooth)", 2D) = "white" {}
		_Metallic ("Metallic", Range(0, 1)) = 0
		_Smoothness ("Smoothness", Range(0, 1)) = 0.5
		_OcclusionStrength ("Ambient Occlusion Strength", Range(0, 1)) = 1
		_SpecularStrength ("Specular Strength", Range(0, 2)) = 1
		[HDR] _SpecularTint ("Specular Tint", Vector) = (1,1,1,1)
		[NoScaleOffset] _EmissionMap ("Emission Map", 2D) = "white" {}
		[HDR] _EmissionColor ("Emission Color", Vector) = (0,0,0,0)
		[Toggle(_STYLIZED_DIFFUSE)] _StylizedDiffuse ("Stylized Diffuse", Float) = 1
		_StylizeStrength ("Diffuse Stylization", Range(0, 1)) = 0.68
		_BandThreshold ("Light Band Threshold", Range(0, 1)) = 0.42
		_BandSoftness ("Light Band Softness", Range(0.01, 0.5)) = 0.12
		[HDR] _ShadowTint ("Diffuse Shadow Tint", Vector) = (0.48,0.68,0.76,1)
		[HDR] _HighlightTint ("Diffuse Highlight Tint", Vector) = (1.12,0.94,0.72,1)
		_IndirectFloor ("Colored Indirect Floor", Range(0, 0.5)) = 0.32
		[HDR] _UpwardTint ("Upward Facing Tint", Vector) = (0.82,0.94,1.04,1)
		_UpwardStrength ("Upward Tint Strength", Range(0, 0.4)) = 0.1
		_WorldVariationScale ("World Variation Scale", Range(0.002, 0.1)) = 0.018
		_WorldVariationStrength ("World Variation Strength", Range(0, 0.2)) = 0.12
		[Toggle(_MACRODETAIL)] _MacroDetailEnabled ("Triplanar Macro Detail", Float) = 0
		_MacroDetailMap ("Macro Detail", 2D) = "gray" {}
		_MacroScale ("Macro Repeats Per Metre", Range(0.02, 8)) = 0.45
		_MacroStrength ("Macro Albedo Strength", Range(0, 1)) = 0.12
		[Toggle(_MACRONORMAL)] _MacroNormalEnabled ("Triplanar Macro Normal", Float) = 0
		[Normal] _MacroNormalMap ("Macro Normal", 2D) = "bump" {}
		_MacroNormalStrength ("Macro Normal Strength", Range(0, 1)) = 0.18
		[HideInInspector] _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
		[HideInInspector] _AddPrecomputedVelocity ("Add Precomputed Velocity", Float) = 0
		[HideInInspector] _XRMotionVectorsPass ("XR Motion Vectors Pass", Float) = 1
		[HideInInspector] _FogExempt ("Fog Exempt", Float) = 0
	}
	//DummyShaderTextExporter
	SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Cull [_Cull]
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseMap_ST; float4 _BaseColor;
 CBUFFER_END
 struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
 struct V {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float2 uv:TEXCOORD1;};
 V vert(A a) {V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(a.normalOS);o.uv=a.uv*_BaseMap_ST.xy+_BaseMap_ST.zw;return o;}
 half4 frag(V i):SV_Target {half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;half l=.4+.6*saturate(dot(normalize(i.normalWS),normalize(float3(.35,.8,.3))));return half4(c.rgb*l,c.a);}
 ENDHLSL
 }
 }
}