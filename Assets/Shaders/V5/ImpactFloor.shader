Shader "PuzzleApple/V5/Impact Floor"
{
    Properties
    {
        _FloorColor("Lit surface",Color)=(1,1,1,1)
        _Brightness("Brightness",Range(0,1))=0
        _Plane("Plane: floor XZ / wall XY / wall ZY",Float)=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A{float4 positionOS:POSITION;};
            struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;};
            float4 _FloorColor,_Impacts[16];float4x4 _WorldToFloor;
            float _Brightness,_RippleDuration,_RippleSpeed,_RingCount,_RingSpacing,_RingWidth,_RippleStrength,_Plane;
            V Vert(A i){V o;o.positionWS=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);return o;}
            half4 Frag(V i):SV_Target
            {
                float3 local=mul(_WorldToFloor,float4(i.positionWS,1)).xyz;
                float2 p=_Plane<.5?local.xz:(_Plane<1.5?local.xy:local.zy);
                float ink=0;
                for(int n=0;n<16;n++)
                {
                    float age=_Time.y-_Impacts[n].z;
                    if(_Impacts[n].w<.5||age<0||age>_RippleDuration)continue;
                    float distance=length(p-_Impacts[n].xy);
                    for(int ring=0;ring<4;ring++)
                    {
                        if(ring>=_RingCount)break;
                        float radius=age*_RippleSpeed-ring*_RingSpacing;
                        if(radius<0)continue;
                        float edge=abs(distance-radius);
                        float band=1-smoothstep(_RingWidth*.5,_RingWidth+fwidth(distance),edge);
                        ink=max(ink,band*(1-smoothstep(.35*_RippleDuration,_RippleDuration,age)));
                    }
                }
                return half4(_FloorColor.rgb*_Brightness*(1-ink*_RippleStrength),1);
            }
            ENDHLSL
        }
    }
}
