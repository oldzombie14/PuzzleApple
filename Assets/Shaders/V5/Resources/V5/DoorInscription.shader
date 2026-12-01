Shader "PuzzleApple/V5/Carved Door Inscription"
{
    Properties { [HDR] _GlyphEmission("Charged inscription", Color)=(0,0,0,0) _MainTex("Word mask",2D)="white"{} [HideInInspector] _ExposureGain("Stone exposure compensation",Float)=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+1" }
        Pass
        {
            Cull Back ZWrite Off Offset -1,-1
            // Add the lit engraving while retaining the uncharged cut in the stone.
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _ExposureGain, _PocketTop;
            float4 _MainTex_TexelSize;
            float4 _GlyphEmission;
            struct Input { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Output { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float worldY:TEXCOORD1; };
            Output Vert(Input i){Output o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;o.worldY=TransformObjectToWorld(i.positionOS.xyz).y;return o;}
            half4 Frag(Output i):SV_Target
            {
                clip(_PocketTop-i.worldY);
                half mask=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
                float2 bevel=max(_MainTex_TexelSize.xy,fwidth(i.uv));
                half edge=saturate(mask-SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+bevel).a);
                return half4(_GlyphEmission.rgb*mask+.045h*_ExposureGain*edge,lerp(1,.18h*_ExposureGain,mask));
            }
            ENDHLSL
        }
    }
}
