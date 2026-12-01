Shader "PuzzleApple/V5/Star Halo"
{
    Properties {
        _Opacity("Opacity",Range(0,1))=.06
        _DiamondCore("Diamond core (fraction of halo height)",Range(0,1))=0
        _BaseColor("Visibility",Color)=(0,0,0,1)
        _EmissionColor("Emission",Color)=(1,1,1,1)
        _CorridorAxis("Depth plane",Vector)=(0,0,0,0)
        _CorridorLength("Length",Float)=1
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass {
            ZWrite Off Cull Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor,_EmissionColor,_CorridorAxis;
                float _Opacity,_CorridorLength,_DiamondCore;
            CBUFFER_END
            struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float depth:TEXCOORD1;};
            Varyings vert(float4 p:POSITION,float2 uv:TEXCOORD0) {
                Varyings o;float3 world=TransformObjectToWorld(p.xyz);
                o.positionCS=TransformWorldToHClip(world);o.uv=uv*2-1;
                o.depth=dot(world,_CorridorAxis.xyz)+_CorridorAxis.w;return o;
            }
            half4 frag(Varyings i):SV_Target {
                clip(min(i.depth,_CorridorLength-i.depth));
                float a;
                if (_DiamondCore > 0) {
                    // Measure from the centre in units of the emitting diamond's half-axes.
                    float2 p = i.uv * float2(sqrt(3.0), 1.0) / _DiamondCore;
                    float2 squared = p * p;
                    const float rounding = 0.15;
                    float2 sides = sqrt(squared + rounding * rounding * squared.yx);
                    float radius = (sides.x + sides.y) / (1.0 + rounding);
                    // Gaussian falloff also crosses the core edge, so there is no flat halo band.
                    a = exp2(-1.6 * radius * radius);
                    a *= 1.0 - smoothstep(0.85, 1.0, radius * _DiamondCore);
                } else {
                    float r = length(i.uv);
                    a = pow(saturate(1-r*r),3);
                }
                return half4(_EmissionColor.rgb,_BaseColor.a*_Opacity*a);
            }
            ENDHLSL
        }
    }
}
