Shader "PuzzleApple/V5/Floor Portal"
{
    Properties
    {
        _BaseMap("Playground view", 2D) = "black" {}
        _Shimmer("Air refraction", Range(0,1)) = 0
        _FrameHaze("Receive outdoor haze", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float _Shimmer, _FrameHaze;
            struct Varyings { float4 positionCS : SV_POSITION; float4 screen : TEXCOORD0; float2 aperture : TEXCOORD1; float depth : TEXCOORD2; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.screen = ComputeScreenPos(o.positionCS);
                o.aperture = uv;
                o.depth = -TransformWorldToView(TransformObjectToWorld(positionOS)).z;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                float2 p = i.aperture * 2 - 1;
                float rim = smoothstep(.5, .95, max(abs(p.x), abs(p.y)));
                uv += .002 * _Shimmer * rim * sin(p.yx * 9 + _Time.y * 7);
                half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(uv));
                color.rgb = lerp(color.rgb, MixFog(color.rgb, ComputeFogFactorZ0ToFar(i.depth)), _FrameHaze);
                return color;
            }
            ENDHLSL
        }
    }
}
