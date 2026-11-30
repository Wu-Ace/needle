Shader "Needle/Layered Farm Packed Hay"
{
    Properties
    {
        _HayBaseColor ("Hay base", Color) = (.72,.43,.09,1)
        _HayTipColor ("Hay tips", Color) = (1,.76,.25,1)
        _HayDarkColor ("Hay shadow", Color) = (.25,.12,.025,1)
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
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct SurfaceVertex { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                nointerpolation float shade : TEXCOORD1;
            };

            SurfaceVertex Vert(Attributes input)
            {
                SurfaceVertex output;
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

            Varyings HayVertex(float3 worldPosition, float shade)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(worldPosition);
                output.positionWS = worldPosition;
                output.shade = shade;
                return output;
            }

            [maxvertexcount(51)]
            void ScatterStraws(triangle SurfaceVertex input[3], inout TriangleStream<Varyings> stream)
            {
                float3 a = input[0].positionWS;
                float3 b = input[1].positionWS;
                float3 c = input[2].positionWS;
                stream.Append(HayVertex(a, -1));
                stream.Append(HayVertex(b, -1));
                stream.Append(HayVertex(c, -1));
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
                    float shade = StrawRandom(blade+7);
                    stream.Append(HayVertex(root-offset, shade));
                    stream.Append(HayVertex(root+offset, shade));
                    stream.Append(HayVertex(end-offset*.38, shade));
                    stream.Append(HayVertex(end+offset*.38, shade));
                    stream.RestartStrip();
                }
            }

            float Grain(float2 p)
            {
                float2 lattice = floor(p);
                float seed = frac(sin(dot(lattice, float2(127.1, 311.7))) * 43758.5453);
                float2 offset = frac(p) - float2(.5, .24 + .52 * seed);
                float slope = seed * .6 - .3;
                float band = 1.0 - smoothstep(.06, .16, abs(offset.y + offset.x * slope));
                return band * (1.0 - smoothstep(.37, .51, abs(offset.x))) * (.4 + .6 * seed);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.shade >= 0)
                    return half4(lerp(_HayBaseColor.rgb * (0.83 + input.shade * .22), _HayTipColor.rgb, input.shade * input.shade), 1);
                float3 p = input.positionWS;
                float3 dx = ddx(p);
                float3 dy = ddy(p);
                float3 normal = normalize(cross(dx, dy) + float3(0, 1e-6, 0));
                float3 weights = abs(normal);
                weights *= weights;
                weights /= max(dot(weights, float3(1,1,1)), .001);
                float grain = dot(weights, float3(Grain((p.zy+p.yz*.37) * float2(11,41)),
                    Grain((p.xz+p.zx*.43) * float2(12,42)), Grain((p.xy+p.yx*.51) * float2(13,43))));
                float footprint = max(length(dx), length(dy));
                grain = lerp(grain, .22, smoothstep(.012,.045,footprint));
                float light = .45 + .55 * saturate(dot(normal, normalize(float3(.3,.9,.45))));
                half3 body = lerp(_HayDarkColor.rgb, _HayBaseColor.rgb, .60 + .28 * light);
                return half4(lerp(body, _HayTipColor.rgb, grain * (.32 + .23 * light)), 1);
            }
            ENDHLSL
        }
    }
}
