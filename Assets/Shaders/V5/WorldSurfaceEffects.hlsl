// Existing Toon Passage door and Impact Floor effects, kept on the shared surface.
// Their coordinates, timing and property names remain compatible with the controllers.
float _SurfaceMode,_FrontWhite,_Dissolve,_IsDoorLeaf,_TwoSidedDoor,_DoorBackBrightness;
float _CorridorFill;
float4 _ShadeColor,_ShadowColor,_DoorBackColor;
float4 _FloorColor,_Impacts[16],_RoomBounds;
float4x4 _WorldToFloor;
float _Brightness,_RippleDuration,_RippleSpeed,_RingCount,_RingSpacing,_RingWidth,_RippleStrength,_Plane;
float _RoomOpeningWidth,_RoomExitWidth;
float4 _RippleTaper;
float _ImpactScales[16];
float _LightSteps,_LightStepBlend,_LightBandEdge,_CorridorPureWhite;
float _RoundOutline;

float RoomPerimeterDistance(float3 positionWS)
{
    float3 local=mul(_WorldToFloor,float4(positionWS,1)).xyz;
    float3 edge=float3(_RoomBounds.x-abs(local.x),min(local.y,_RoomBounds.y-local.y),
        min(local.z-_RoomBounds.z,_RoomBounds.z+_RoomBounds.w-local.z));
    if(_Plane<.5&&local.y<.5)
    {
        // Distance to the two front-wall segments, including their doorway endpoints.
        float front=length(float2(max(0,_RoomOpeningWidth*.5-abs(local.x)),local.z-_RoomBounds.z));
        float farZ=_RoomBounds.z+_RoomBounds.w-local.z;
        float back=_RoomExitWidth>0?length(float2(max(0,_RoomExitWidth*.5-abs(local.x)),farZ)):farZ;
        edge.z=min(front,back);
    }
    return _Plane<.5?min(edge.x,edge.z):(_Plane<1.5?min(edge.x,edge.y):min(edge.z,edge.y));
}
float ContactRipple(float3 local)
{
    float ink=0;
    for(int n=0;n<16;n++)
    {
        float age=_Time.y-_Impacts[n].w;
        float scale=max(1,_ImpactScales[n]);
        float duration=_RippleDuration*sqrt(scale);
        if(age<0||age>duration)continue;
        float distance=length(local-_Impacts[n].xyz)/scale;
        float pixelWidth=max(.0001,fwidth(distance));
        float fade=1-smoothstep(.35*duration,duration,age);
        for(int ring=0;ring<4;ring++)
        {
            if(ring>=_RingCount)break;
            float radius=age*_RippleSpeed/sqrt(scale)-ring*_RingSpacing;
            if(radius<0)continue;
            float taper=smoothstep(_RippleTaper.x,_RippleTaper.x+max(.01,_RippleTaper.y),radius);
            float innerWeight=_RingCount>1 ? ring/(_RingCount-1) : 1;
            float width=_RingWidth*lerp(.72,1,innerWeight)*lerp(1,_RippleTaper.z,taper);
            // Fraction of the radial pixel footprint covered by this stroke.
            float offset=distance-radius;
            float outer=saturate(.5+(.5*width-offset)/pixelWidth);
            float inner=saturate(.5+(-.5*width-offset)/pixelWidth);
            float onset=smoothstep(0,.07,radius);
            ink=max(ink,(outer-inner)*onset*fade*lerp(.42,1,innerWeight));
        }
    }
    return 1-ink*_RippleStrength;
}
float3 RoomSurfaceEffects(float3 positionWS)
{
    float3 local=mul(_WorldToFloor,float4(positionWS,1)).xyz;
    return ContactRipple(local);
}
