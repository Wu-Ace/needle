Shader "Needle/SlingshotModel" {
 Properties { _MainTex("Base Color",2D)="white" {} }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _MainTex;

   struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; float3 normal:NORMAL; };
   struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; };
   Output vert(Input v){
    Output o;
    float4 world=mul(unity_ObjectToWorld,v.vertex);
    o.pos=mul(UNITY_MATRIX_VP,world);
    o.uv=v.uv;
    o.normal=UnityObjectToWorldNormal(v.normal);
    return o;
   }
   fixed4 frag(Output i):SV_Target{
    float light=.70+.30*saturate(dot(normalize(i.normal),normalize(float3(.35,.85,.4))));
    return fixed4(tex2D(_MainTex,i.uv).rgb*light,1);
   }
   ENDCG
  }
 }
}
