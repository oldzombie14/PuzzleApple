Shader "PuzzleApple/V5/Soft Corridor Star"
{
    Properties
    {
        _BaseColor("Visibility", Color) = (0,0,0,1)
        [HDR] _EmissionColor("Emission", Color) = (1,1,1,1)
        _CoreFalloff("Core falloff (stops per squared radius)", Range(0,8)) = 1.8
        _HaloFalloff("Halo falloff (stops per squared radius)", Range(0,8)) = 3.2
        _HaloRadius("Halo extent", Float) = 1.7
        _HaloIntensity("Halo intensity", Range(0,1)) = 0.035
        _CorridorAxis("Depth plane", Vector) = (0,0,0,0)
        _CorridorLength("Length", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off ZTest LEqual Cull Off
            Blend One One
            BlendOp Max
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _STAR_AFTERIMAGE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EmissionColor, _CorridorAxis;
                float _CoreFalloff, _HaloFalloff, _HaloRadius, _HaloIntensity, _CorridorLength;
            CBUFFER_END
            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 star : TEXCOORD0;
                float depth : TEXCOORD1;
                #ifdef _STAR_AFTERIMAGE
                float2 afterimage : TEXCOORD2; // world height, layer brightness
                #endif
            };
            Varyings vert(float3 positionOS : POSITION, float4 layer : TEXCOORD0)
            {
                Varyings o;
                // The expanded mesh must enclose the rounded light falloff between its tips.
                positionOS.xy *= _HaloRadius * sqrt(2.0);
                o.star = 2.0 * positionOS.xy * float2(sqrt(3.0), 1.0);
                #ifdef _STAR_AFTERIMAGE
                positionOS.xy *= layer.xy;
                positionOS.y += layer.z;
                #endif
                float3 world = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(world);
                #ifdef _STAR_AFTERIMAGE
                o.afterimage = float2(GetAbsolutePositionWS(world).y,layer.w);
                #endif
                o.depth = dot(world, _CorridorAxis.xyz) + _CorridorAxis.w;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(min(i.depth, _CorridorLength - i.depth));
                float2 edges = abs(float2(i.star.x + i.star.y, i.star.x - i.star.y));
                float2 coverage = smoothstep(0.0, 0.29, 1.0 - edges);
                float core = coverage.x * coverage.y;

                float2 squared = i.star * i.star;
                const float rounding = 0.38;
                float2 sides = sqrt(squared + rounding * rounding * squared.yx);
                float radius = (sides.x + sides.y) / (1.0 + rounding);
                float radiusSq = radius * radius;
                float falloff = _CoreFalloff;
                float weight = _BaseColor.a;
                #ifdef _STAR_AFTERIMAGE
                if (i.afterimage.y < 1.0) {
                    float lane = i.star.x * 2.2;
                    float height = i.afterimage.x;
                    float brush = .16*cos(height*6.7+1.8*sin(lane*1.7))+.06*cos(height*11.6-lane*1.4);
                    weight *= i.afterimage.y * (1.0 + brush);
                    falloff = 2.7;
                }
                #endif
                float coreRadiance = exp2(-falloff * radiusSq);
                float halo = _HaloIntensity * exp2(-_HaloFalloff * radiusSq);
                halo *= 1.0 - smoothstep(0.82, 1.0, radius / _HaloRadius);
                float brightness = lerp(halo, coreRadiance, core) * weight;
                return half4(_EmissionColor.rgb * brightness, 1.0);
            }
            ENDHLSL
        }
    }
}
