Shader "PuzzleApple/V5/DaySky"
{
    Properties
    {
        _Zenith("Upper sky", Color) = (.48,.61,.67,1)
        _Horizon("Horizon", Color) = (.80,.84,.82,1)
        _SunDirection("Sun direction", Vector) = (.35,.65,.67,0)
        _SunStrength("Sun disc and glow", Range(0,1)) = 1
        [Toggle(_SKY_CLOUDS)] _SkyClouds("High clouds", Float) = 0
        _CloudMask("Cloud opacity", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SKY_CLOUDS
            #include "UnityCG.cginc"
            struct v2f { float4 position:SV_POSITION; float3 direction:TEXCOORD0; };
            float4 _Zenith, _Horizon, _SunDirection;
            float _SunStrength;
            sampler2D _CloudMask;
            v2f vert(float4 vertex:POSITION)
            {
                v2f o; o.position=UnityObjectToClipPos(vertex); o.direction=vertex.xyz; return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float3 d=normalize(i.direction);
                float3 sky=lerp(_Horizon.rgb,_Zenith.rgb,pow(saturate(d.y),.55));
                float sun=dot(d,normalize(_SunDirection.xyz));
                sky+=_SunStrength*float3(1,.95,.80)*(pow(saturate(sun),32)*.07+smoothstep(.9995,.9998,sun)*.65);
                #if defined(_SKY_CLOUDS)
                // View rays intersect a distant cloud layer. It compresses into haze at the horizon.
                float2 uv=d.xz*(.14/max(.08,d.y+.12))+float2(.31,.63);
                float cloud=tex2D(_CloudMask,uv).a;
                float detail=tex2D(_CloudMask,uv*2.7+float2(.23,.47)).a;
                float veil=smoothstep(.18,.86,.76*cloud+.24*detail)*smoothstep(.015,.38,d.y);
                sky=lerp(sky,lerp(_Horizon.rgb,float3(.91,.93,.96),cloud),veil*.53);
                #endif
                return float4(sky,1);
            }
            ENDCG
        }
    }
}
