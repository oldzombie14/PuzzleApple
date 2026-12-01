Shader "PuzzleApple/V5/Lesson Ink"
{
    Properties
    {
        _BaseColor("Light",Color)=(1,1,1,1)
        _BaseMap("Symbol",2D)="white"{}
        _Twinkle("Constellation star phases",Float)=0
        _DrawWake("Draw star trail",Float)=0
        _StrokeSeed("Trail variation",Float)=0
        _WakeEnd("Trail mask limit",Range(0,1))=1
        _Intensity("Relative brightness",Float)=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor;
            float _Twinkle,_DrawWake,_StrokeSeed,_WakeEnd,_Intensity;
            CBUFFER_END
            struct Input { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Output { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float worldHeight:TEXCOORD1; half4 color:COLOR; };
            Output Vert(Input v){
                Output o;
                float3 positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(positionWS);
                o.worldHeight=GetAbsolutePositionWS(positionWS).y;
                o.uv=v.uv;o.color=v.color;return o;
            }
            float Noise(float seed){
                return frac(sin(seed*12.9898)*4375.3);
            }
            float StrokeCoverage(float offset,float halfWidth,float pixelWidth){
                float left=max(offset-pixelWidth*.5,-halfWidth);
                float right=min(offset+pixelWidth*.5,halfWidth);
                return saturate((right-left)/pixelWidth);
            }
            float Wake(float2 uv,float worldHeight){
                float t=saturate((1-uv.y)/max(.001,_WakeEnd));
                float x=uv.x-.5;
                float pixelWidth=max(.001,fwidth(uv.x));

                // Distance below the brush origin, in diamond heights.
                float depth=(1-uv.y)*9;
                float across=abs(x)*.8;
                float spineWidth=(.006+.036*exp(-.72*depth))*lerp(1,.35,smoothstep(.20,1,t));
                float radius=.21*exp(-1.63*depth)+.019*exp(-1.10*depth);
                float rim=across/max(radius,.0001);
                float feather=.48*exp(-1.68*depth)*exp2(-1.7*rim*rim)*(1-smoothstep(.82,1.3,rim));

                // A few softly varying longitudinal bands sampled at the passing world height.
                float phase=worldHeight*1.18+.12*sin(worldHeight*1.6+_StrokeSeed)+_StrokeSeed;
                float lanes=x*13+.25;
                float lane=floor(lanes);
                float phaseA=Noise(lane+_StrokeSeed)*6.28, phaseB=Noise(lane+1+_StrokeSeed)*6.28;
                float brush=lerp(cos(phase*6.283+phaseA),cos(phase*6.283+phaseB),smoothstep(0,1,frac(lanes)));
                feather*=1+.19*brush+.055*cos(phase*12.566+phaseA)+.06*cos(21*x+phaseA)*cos(phase*3.14);

                float softSpine=exp2(-1.55*pow(across/max(.0001,spineWidth),2));
                float spine=lerp(softSpine,StrokeCoverage(x,spineWidth/.8,pixelWidth),smoothstep(.04,.95,depth));
                float core=.74+.05*cos(worldHeight*2.4+_StrokeSeed);
                float light=lerp(feather,core,spine)*smoothstep(0,.12,depth)*(1-smoothstep(.20,1,t));

                float side=Noise(_StrokeSeed)>.5?1:-1;
                [unroll] for(int n=0;n<2;n++){
                    float seed=_StrokeSeed+n*17.3;
                    float axis=(n==0?side*.092:-side*.078)*lerp(1,.68,smoothstep(.12,.54,t));
                    float end=n==0?lerp(.54,.68,Noise(seed+2)):lerp(.32,.46,Noise(seed+2));
                    float envelope=smoothstep(0,.075,depth)*(1-smoothstep(end*.72,end,t));
                    float along=worldHeight*lerp(.54,.76,Noise(seed+3))+seed;
                    float edge=clamp(fwidth(along)*.5,.035,.15);
                    float halfDash=n==0?.26:.19;
                    float dash=1-smoothstep(halfDash-edge,halfDash+edge,abs(frac(along)-.5));
                    float nearStar=1-smoothstep(.47,1.12,depth);
                    float ink=lerp(dash,.57+.09*cos(along*6.283),nearStar);
                    float coverage=StrokeCoverage(x-axis,n==0?.0125:.010,pixelWidth);
                    light=max(light,coverage*ink*envelope*(n==0?.44:.32));
                }
                return light;
            }
            half4 Frag(Output i):SV_Target {
                half4 ink=_BaseColor*i.color;
                ink.rgb*=_Intensity;
                if(_DrawWake>.5)ink.a*=Wake(i.uv,i.worldHeight);
                else {
                    half4 shape=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*_BaseMap_ST.xy+_BaseMap_ST.zw);
                    ink.a*=shape.a;
                    // Each connected star in the inscription carries a single phase and rate in RG.
                    if(_Twinkle>.5){
                        // Phase data is padded beyond each star so the mipmapped alpha can fade as one point.
                        float2 clock=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,i.uv*_BaseMap_ST.xy+_BaseMap_ST.zw,0).rg;
                        float hold=lerp(1.25,2.75,clock.g);
                        float fadeIn=1.5, fadeOut=lerp(1.5,3,clock.g);
                        float period=2*hold+fadeIn+fadeOut;
                        float age=frac(_Time.y/period+clock.r)*period;
                        float rising=(age-hold*.5)/fadeIn;
                        float falling=(period-hold*.5-age)/fadeOut;
                        ink.a*=smoothstep(0,1,min(rising,falling));
                    }
                }
                return ink;
            }
            ENDHLSL
        }
    }
}
