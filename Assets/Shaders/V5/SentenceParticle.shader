Shader "PuzzleApple/V5/SentenceParticle"
{
    Properties
    {
        _MainTex("Particle texture",2D)="white" {}
        [Toggle(_RIPPLE_LINE)] _RippleLine("Subpixel ripple edge", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _RIPPLE_LINE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings vert(Attributes i){Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;o.color=i.color;return o;}
            half4 frag(Varyings i):SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv) * i.color;
                #if defined(_RIPPLE_LINE)
                    // UV.y crosses the ribbon. Its outer half-pixel on each side carries fractional coverage.
                    float edge = 0.5 - abs(i.uv.y - 0.5);
                    color.a *= saturate(edge / max(fwidth(i.uv.y), 0.00001));
                #endif
                return color;
            }
            ENDHLSL
        }
    }
}
