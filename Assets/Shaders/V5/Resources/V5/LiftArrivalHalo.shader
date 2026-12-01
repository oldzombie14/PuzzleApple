Shader "PuzzleApple/V5/Lift Arrival Halo"
{
    Properties { _Opacity("Arrival intensity", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
            CBUFFER_END
            struct Varyings { float4 positionCS:SV_POSITION; float2 disk:TEXCOORD0; half proximity:TEXCOORD1; };
            Varyings Vert(float4 positionOS:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(positionOS.xyz);
                o.disk=2*uv-1;
                o.proximity=color.a;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float radiusSq=dot(i.disk,i.disk);
                float light=_Opacity*i.proximity*exp2(-4.6*radiusSq)*(1-smoothstep(.48,1,radiusSq));
                // Soften low-level contour bands when the camera composites into an 8-bit target.
                float grain=InterleavedGradientNoise(i.positionCS.xy,0)-.5;
                light+=grain*min(2*light,1.0/255);
                return half4(light.xxx,0);
            }
            ENDHLSL
        }
    }
}
