Shader "PuzzleApple/V5/Acacia Growth"
{
    Properties
    {
        _BaseMap("Surface", 2D) = "white" {}
        _MeadowMap("Late meadow", 2D) = "white" {}
        [Normal] _BarkNormal("Bark relief", 2D) = "bump" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        [HideInInspector] _AppliedFloorLight("Applied floor light", Float) = 0
        _GrowthFrame("Growth frame", Range(1,216)) = 1
        [HideInInspector] _Part("Growth part", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MeadowMap); SAMPLER(sampler_MeadowMap);
        TEXTURE2D(_BarkNormal); SAMPLER(sampler_BarkNormal);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _GrowthFrame, _Part;
        CBUFFER_END
        struct Vertex
        {
            float3 position : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            half4 colour : COLOR;
            float2 uv : TEXCOORD0;
            float4 originAndBirth : TEXCOORD1;
            float4 timing : TEXCOORD2;
            float3 inset : TEXCOORD3;
        };
        struct Pixel
        {
            float4 clipPosition : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            half4 tangent : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half4 colour : COLOR;
            float age : TEXCOORD4;
            half3 vertexLight : TEXCOORD5;
        };
        float smoother(float t)
        {
            t = saturate(t);
            return t*t*t*(t*(t*6-15)+10);
        }
        Pixel Grow(Vertex v)
        {
            Pixel o;
            float3 p = v.position;
            o.age = 1;
            if (_Part == 1)
            {
                o.age = _GrowthFrame - v.originAndBirth.w;
                float tip = smoother(o.age / 4.2);
                float girth = pow(smoothstep(v.timing.x,v.timing.y,_GrowthFrame),1.42);
                p = lerp(v.originAndBirth.xyz,p,tip * lerp(v.timing.z,1,girth)) + (1-tip)*v.inset;
            }
            else if (_Part == 2)
            {
                o.age = _GrowthFrame - v.originAndBirth.w;
                float bud = smoother(o.age / 13);
                p = lerp(v.originAndBirth.xyz,p,bud);
                p.y += .29 * bud * (1-bud);
            }
            else if (_Part == 3)
                p += smoothstep(122,195,_GrowthFrame) * v.inset;
            else if (_Part == 5)
            {
                o.age = _GrowthFrame - v.originAndBirth.w;
                p = lerp(v.originAndBirth.xyz,p,smoothstep(v.originAndBirth.w,v.timing.x,_GrowthFrame));
            }
            else if (_Part == 7)
                o.age = _GrowthFrame - v.originAndBirth.w;
            o.world = TransformObjectToWorld(p);
            o.clipPosition = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.tangent = half4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w * GetOddNegativeScale());
            o.uv=v.uv;
            o.colour=v.colour;
            o.vertexLight=VertexLighting(o.world,o.normal);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Grow
            #pragma fragment Shade
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SentenceGlow.hlsl"
            half4 Shade(Pixel i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                clip(i.age);
                half3 base = _BaseColor.rgb;
                half3 normal = normalize(i.normal);
                if (_Part == 0 || _Part == 2)
                    base *= i.colour.rgb;
                else if (_Part == 1)
                {
                    base *= SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * lerp(1,.77,smoothstep(124,185,_GrowthFrame));
                    half3 bump=UnpackNormalScale(SAMPLE_TEXTURE2D(_BarkNormal,sampler_BarkNormal,i.uv),.62);
                    half3 t=normalize(i.tangent.xyz);
                    normal=normalize(t*bump.x+cross(normal,t)*i.tangent.w*bump.y+normal*bump.z);
                }
                else if (_Part == 3 || _Part == 4)
                {
                    base = lerp(base * SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb,
                                SAMPLE_TEXTURE2D(_MeadowMap,sampler_MeadowMap,i.uv).rgb,
                                _Part == 3 ? smoothstep(122,182,_GrowthFrame) : 0);
                }
                else if (_Part == 5)
                {
                    half3 meadow=SAMPLE_TEXTURE2D(_MeadowMap,sampler_MeadowMap,i.uv).rgb;
                    base*=meadow+(1-meadow)*i.colour.rgb*.23;
                }
                else if (_Part == 8)
                    base=lerp(half3(.38,.65,.065),base,smoothstep(32,55,_GrowthFrame));
                if (_Part == 2 || _Part == 5 || _Part == 8)
                    normal *= IS_FRONT_VFACE(front,1,-1);
                InputData lighting=(InputData)0;
                lighting.positionWS=i.world;
                lighting.normalWS=normal;
                lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clipPosition);
                lighting.shadowCoord=TransformWorldToShadowCoord(i.world);
                lighting.bakedGI=SampleSH(normal);
                lighting.vertexLighting=i.vertexLight;
                lighting.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=base;
                surface.alpha=1;
                surface.occlusion=1;
                surface.specular=_Part==6 ? .16 : .035;
                surface.smoothness=_Part==6 ? .44 : .16;
                half4 result=UniversalFragmentBlinnPhong(lighting,surface);
                if(_Part==3)result.rgb+=FloorSentenceGlow(i.world);
                result.rgb=MixFog(result.rgb,ComputeFogFactorZ0ToFar(-TransformWorldToView(i.world).z));
                return result;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Shadow
            #pragma fragment Depth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Pixel Shadow(Vertex v)
            {
                Pixel o=Grow(v);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 light=normalize(_LightPosition-o.world);
                #else
                float3 light=_LightDirection;
                #endif
                o.clipPosition=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.world,o.normal,light)));
                return o;
            }
            half4 Depth(Pixel i):SV_Target { clip(i.age); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Grow
            #pragma fragment Depth
            half4 Depth(Pixel i):SV_Target { clip(i.age); return i.clipPosition.z; }
            ENDHLSL
        }
    }
}
