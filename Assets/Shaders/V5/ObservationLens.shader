Shader "PuzzleApple/V5/Observation Lens"
{
    Properties
    {
        [PerRendererData] _MainTex ("World image", 2D) = "white" {}
        _LensParams ("Wave phase and focus", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize, _LensParams;
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.uv=v.uv; o.color=v.color;
                return o;
            }
            float Ease(float t)
            {
                t=saturate(t);
                return t*t*t*(10+t*(-15+6*t));
            }
            half3 SamplePair(float2 uv,float2 offset)
            {
                return SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv+offset,0).rgb
                     + SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv-offset,0).rgb;
            }
            half3 SoftWorld(float2 uv,float2 radius,half3 sharp)
            {
                // Symmetric, normalized samples from the displayed frame preserve a flat wall's luminance.
                static const float2 axes[4]={float2(1,0),float2(.707107,.707107),float2(0,1),float2(-.707107,.707107)};
                half3 inner=0,outer=0;
                [unroll] for(int k=0;k<4;k++)
                {
                    float2 a=axes[k];
                    float2 b=.923880*a+.382683*float2(-a.y,a.x);
                    inner+=SamplePair(uv,radius*(1.1*a));
                    outer+=SamplePair(uv,radius*(2.1*b));
                }
                return sharp*.125+inner*(.5625/8)+outer*(.3125/8);
            }
            // Radial displacement, softening radius and glint, in the 360p design reference.
            float3 Crest(float u,float r,float outerRadius,float border,float strength)
            {
                // With the pickup tail included, this is 94% of the visible hold bar.
                const float accelerateAt=.84;
                float finish=saturate((u-accelerateAt)/(1-accelerateAt));
                float travel=.60*u+.40*finish*finish*(1.5-.5*finish);
                float front=lerp(.22,outerRadius,travel);
                float weight=strength*Ease((r-.18)/.20);
                float z=(r-front)/(.112+.027*u);
                float relief=-8*z*exp(.5*(1-z*z))*weight*border*(1-Ease((u-.86)/.14));
                float band=(r+relief/180-front)/(.30+.12*u);
                float wave=exp(-.5*band*band);
                float wake=exp(-.5*(band+1.1)*(band+1.1));
                weight*=1-Ease((u-.90)/.10);
                return float3(relief+weight*5.8*wave,weight*(3.8*wave+.8*wake),weight*wave);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 size=_MainTex_TexelSize.zw;
                float2 pixel=rcp(size);
                float2 fromCenter=(i.uv-.5)*size;
                float distancePx=length(fromCenter);
                float r=2*distancePx/size.y;
                float2 dir=fromCenter/max(distancePx,.001);
                float u=_LensParams.x;
                float strength=Ease(_LensParams.y);
                half4 original=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,i.uv,0);
                if(r<=.18 || u>=1 || strength<=0)return original*i.color;
                float scale=size.y/360;
                float2 margin=min(i.uv,1-i.uv)*size;
                float border=Ease(min(margin.x,margin.y)/(22*scale));
                float outerRadius=length(float2(size.x/size.y,1))+.10;
                float3 crest=Crest(u,r,outerRadius,border,strength);
                float2 uv=i.uv+dir*pixel*(scale*crest.x);
                half4 world=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,0);
                float sigma=scale*crest.y;
                if(sigma>.15)world.rgb=SoftWorld(uv,pixel*sigma,world.rgb);
                float glint=crest.z;
                // Only the passing crest catches light. UI coverage stays at its original screen position.
                #if defined(UNITY_COLORSPACE_GAMMA)
                    world.rgb+=.0102*glint;
                #else
                    world.rgb+=(.0008+.018*sqrt(saturate(world.rgb)))*glint;
                #endif
                world.a=original.a;
                return world*i.color;
            }
            ENDHLSL
        }
    }
}
