Shader "PuzzleApple/V5/Floor Selection"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                // Screen-space strokes keep the selected surface legible up to the horizon.
                float2 pixel = positionCS.xy * (1080.0 / _ScaledScreenParams.y);
                float diagonal = dot(pixel, float2(0.7071, 0.7071));
                float offset = (frac(diagonal / 24.0 + 0.5) - 0.5) * 24.0;
                float dark = 0.38 * (1.0 - smoothstep(0.35, 1.2, abs(offset)));
                float pale = 0.26 * (1.0 - smoothstep(0.25, 1.15, abs(offset - 1.5)));
                float alpha = dark + pale;
                float gray = (0.012 * dark + 0.55 * pale) / max(alpha, 0.001);
                return half4(gray, gray, gray, alpha);
            }
            ENDHLSL
        }
    }
}
