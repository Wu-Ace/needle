Shader "Needle/Layered Farm Packed Hay"
{
    Properties
    {
        _HayBaseColor ("Hay base", Color) = (.72,.43,.09,1)
        _HayTipColor ("Hay tips", Color) = (1,.76,.25,1)
        _HayDarkColor ("Hay shadow", Color) = (.25,.12,.025,1)
        _HayPileHeight ("Pile height", Float) = 10
        _PhysHayStraw ("Straw dimensions", Vector) = (.16,.38,.046,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Name "PackedHay"
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex Vert
            #pragma geometry ScatterStraws
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HayBaseColor, _HayTipColor, _HayDarkColor;
                float4 _PhysHayStraw;
                float _HayPileHeight;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float depth : TEXCOORD0; };
            struct SurfaceVertex { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float depth : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float depth : TEXCOORD2;
                nointerpolation float shade : TEXCOORD1;
            };

            SurfaceVertex Vert(Attributes input)
            {
                SurfaceVertex output;
                output.depth = input.depth;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            uint StrawHash(uint value)
            {
                value ^= 0xA3C59AC3u;
                value *= 2654435769u;
                value ^= value >> 16;
                value *= 2654435769u;
                return value ^ (value >> 16);
            }

            float StrawRandom(uint value) { return StrawHash(value) / 4294967296.0; }

            Varyings HayVertex(float3 worldPosition, float shade, float depth)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(worldPosition);
                output.positionWS = worldPosition;
                output.shade = shade;
                output.depth = depth;
                return output;
            }

            [maxvertexcount(51)]
            void ScatterStraws(triangle SurfaceVertex input[3], inout TriangleStream<Varyings> stream)
            {
                float3 a = input[0].positionWS;
                float3 b = input[1].positionWS;
                float3 c = input[2].positionWS;
                stream.Append(HayVertex(a, -1, input[0].depth));
                stream.Append(HayVertex(b, -1, input[1].depth));
                stream.Append(HayVertex(c, -1, input[2].depth));
                stream.RestartStrip();

                float3 crossEdges = cross(b-a, c-a);
                float twiceArea = length(crossEdges);
                if (twiceArea < .00001) return;
                float3 normal = crossEdges / twiceArea;
                float3 center = (a+b+c) / 3;
                float3 towardCamera = _WorldSpaceCameraPos - center;
                if (dot(normal, towardCamera) <= 0) return;

                uint3 cell = asuint((int3)floor(center * 53));
                uint seed = StrawHash(cell.x ^ StrawHash(cell.y) ^ StrawHash(cell.z) ^ (uint)_PhysHayStraw.w);
                float density = lerp(630, 105, smoothstep(9, 40, length(towardCamera)));
                int count = min(12, (int)floor(twiceArea * .5 * density + StrawRandom(seed)));
                float3 tangent = normalize(cross(normal, abs(normal.z) < .95 ? float3(0,0,1) : float3(1,0,0)));
                float3 bitangent = cross(normal, tangent);
                for (int i = 0; i < count; i++)
                {
                    uint blade = StrawHash(seed + 11u * (uint)i);
                    float2 uv = float2(StrawRandom(blade+1), StrawRandom(blade+2));
                    if (uv.x + uv.y > 1) uv = 1 - uv;
                    float3 root = a + (b-a)*uv.x + (c-a)*uv.y - normal*.008;
                    float angle = StrawRandom(blade+3) * TWO_PI;
                    float3 axis = tangent*cos(angle) + bitangent*sin(angle);
                    float3 direction = normalize(axis + normal*lerp(.13,.61,StrawRandom(blade+4)));
                    float3 offset = cross(axis,normal) * (_PhysHayStraw.z * lerp(.32,.65,StrawRandom(blade+6)));
                    float3 end = root + direction * lerp(_PhysHayStraw.x,_PhysHayStraw.y,StrawRandom(blade+5));
                    float shade = StrawRandom(blade+8);
                    float depth = input[0].depth + uv.x*(input[1].depth-input[0].depth) + uv.y*(input[2].depth-input[0].depth);
                    stream.Append(HayVertex(root-offset, shade, depth));
                    stream.Append(HayVertex(root+offset, shade, depth));
                    stream.Append(HayVertex(end-offset*.38, shade, depth));
                    stream.Append(HayVertex(end+offset*.38, shade, depth));
                    stream.RestartStrip();
                }
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = lerp(_HayBaseColor.rgb, _HayTipColor.rgb, saturate(input.shade));
                float heightBlend = saturate(.34 + input.depth / max(1, _HayPileHeight));
                return half4(lerp(_HayDarkColor.rgb, colour, heightBlend), 1);
            }
            ENDHLSL
        }
    }
}
