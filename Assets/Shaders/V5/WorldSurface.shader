Shader "PuzzleApple/V5/World Surface"
{
    Properties
    {
        _BaseMap("Surface",2D)="white"{}
        [HideInInspector] _SrcBlend("Source blend",Float)=1
        [HideInInspector] _DstBlend("Destination blend",Float)=0
        [HideInInspector] _ZWrite("Depth write",Float)=1
        _BaseColor("Surface color",Color)=(1,1,1,1)
        _Smoothness("Smoothness",Range(0,1))=0
        [Toggle(_WAXED_WOOD)] _WaxedWood("Waxed wood highlights",Float)=0
        [Toggle] _RoughPlaster("Diffuse plaster",Float)=0
        _Metallic("Metallic",Range(0,1))=0
        _SculptureRelief("Plaster relief shading",Range(0,1))=0
        _EdgeWidth("Black edge width in pixels",Range(0,3))=0
        [HideInInspector] _LongitudinalAxisWidth("Longitudinal symmetry line width (metres)",Float)=0
        [HideInInspector] _SymmetryPlaneNormal("Symmetry plane normal",Vector)=(0,0,1,0)
        [HideInInspector] _UniformShellLight("Uniform diffuse shell lighting",Float)=-1
        [HideInInspector] _UseInkRoomBounds("Shared inner ink boundary",Float)=0
        [HideInInspector] _InkRoomMin("Inner ink minimum",Vector)=(0,0,0,0)
        [HideInInspector] _InkRoomMax("Inner ink maximum",Vector)=(0,0,0,0)
        [HideInInspector] _InkDoorway("Floor doorway axis and half-width",Vector)=(0,0,0,0)
        [HideInInspector] _HandledDoorFloor("Doorway floor half-width and inner lip (local)",Vector)=(0,0,0,0)
        [HideInInspector] _DoorLining("Door jamb or lintel",Float)=0
        [HideInInspector] _HandledDoorMouth("Door opening half-width and lintel (local)",Vector)=(0,0,0,0)
        [HideInInspector] _HingeWallCut("Jamb normal and hinge axis offset",Vector)=(0,0,0,0)
        _InkColor("Edge ink multiplier",Color)=(0,0,0,1)
        [Enum(Scene surface,0,Corridor surface,1,Room effects,2)] _SurfaceMode("Surface effects",Float)=0
        [HideInInspector] _PlatformPathWeight("Platform in corridor",Float)=0
        [HideInInspector] _PlatformPathLevel("Platform path brightness",Float)=1
        [HideInInspector] _PlatformFloorGlow("Whole platform illumination",Float)=0
        [HideInInspector] _PlayableFloor("Floor illumination (1 top, 2 whole platform)",Float)=0
        [HideInInspector] _AppliedFloorLight("Applied floor light",Float)=0
        [HideInInspector] _FloorSentenceRegion("Platform sentence region",Float)=-1
        [HideInInspector] _MirrorFrameGlow("Mirror frame emission",Float)=0
        _CorridorFill("Corridor visibility fill",Range(0,1))=.35
        _CorridorLight("Corridor lighting",Range(0,1))=1
        [HideInInspector] _PassageFloorBlend("Open end reaches, floor length and wall depth (metres)",Vector)=(0,0,0,0)
        [HideInInspector] _StairBlendAxis("Distance from first tread",Vector)=(0,0,0,0)
        [HideInInspector] _StairBlendLength("Stair to path transition (metres)",Float)=0
        [HideInInspector] _StairRoomSample("Room lighting at the stair opening",Vector)=(0,0,0,0)
        [HideInInspector] _JoinedTread("Back edge continues into the landing",Float)=0
        _CorridorPureWhite("Pure white corridor trial",Range(0,1))=0
        _LightSteps("Room lighting bands",Range(2,8))=4
        _LightStepBlend("Room lighting band strength",Range(0,1))=0
        _LightBandEdge("Outer light band limit",Range(.1,.8))=.45
        _ShadeColor("Secondary face",Color)=(.72,.72,.72,1)
        _ShadowColor("Dark face",Color)=(.42,.42,.42,1)
        _FrontWhite("White front faces",Range(0,1))=1
        _FloorColor("Room surface",Color)=(1,1,1,1)
        _Brightness("Room brightness",Range(0,1))=0
        _Plane("Room plane XZ / XY / ZY",Float)=0
        [NoScaleOffset] _MuralNormal("Carving normal RGB / cavity A",2D)="bump"{}
        [NoScaleOffset] _HintLight("Light hint",2D)="black"{}
        [NoScaleOffset] _HintFloor("Floor hint",2D)="black"{}
        [NoScaleOffset] _HintMove("Move hint",2D)="black"{}
        _MuralEnabled("Mural enabled",Float)=0
        [HideInInspector] _Dissolve("Surface fade",Range(0,1))=0
        [HideInInspector] _RoomExitWidth("Far doorway opening",Float)=0
        [HideInInspector] _ChargeDoorEmission("Charge door emission",Float)=0
        _ChargeDoorEmissionTint("Lit charge door tint",Color)=(1,1,1,1)
        [HideInInspector] _HandledDoorRegions("Handled door adjacent regions",Vector)=(1,2,0,0)
        [HideInInspector] _DoorPathPlane("Closed doorway plane toward passage, in mesh space",Vector)=(0,0,0,0)
        [HideInInspector] _DoorDiffuseFill("Door diffuse fill",Range(0,1))=0
        [HideInInspector] _NicheFillAnchor("Room-side fill sample",Vector)=(0,0,0,0)
        [HideInInspector] _IsDoorLeaf("Door leaf",Float)=0
        [HideInInspector] _TwoSidedDoor("Matching door faces",Float)=0
        [HideInInspector] _DoorBackBrightness("Room-side brightness",Float)=0
        [HideInInspector] _DoorBackColor("Room-side wall color",Color)=(1,1,1,1)
        [HideInInspector] _SpecColor("Specular",Color)=(.2,.2,.2,1)
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _Cutoff("Cutoff",Float)=.5
        [HideInInspector] _Surface("Surface type",Float)=0
        [HideInInspector] _BumpScale("Normal scale",Float)=1
        [HideInInspector] _OcclusionStrength("Occlusion",Float)=1
        [HideInInspector] _LiningShade("Passage lining shade",Range(0,1))=0
        [HideInInspector] _BlackExitSill("Track exit in floor coordinates",Vector)=(0,0,0,0)
        [HideInInspector] _BracketWhiteInk("Black bracket with white lines",Float)=0
        [HideInInspector] _BracketNotch("Bracket inside elbow",Vector)=(0,0,0,0)
        [HideInInspector] _RoomShellInward("Room interior face",Vector)=(0,0,0,0)
        [HideInInspector] _FogFreeInterior("Exclude corridor fog on room faces",Float)=0
        [HideInInspector] _PassageCover("Fading aperture cover",Float)=0
        [HideInInspector] _ObservationEye("Wall observation eye",2D)="white"{}
        [HideInInspector] _PassageOpacity("Aperture opacity",Range(0,1))=1
        [HideInInspector] _InteriorNormal("Local inward face",Vector)=(0,1,0,0)
        [HideInInspector] _PanelSize("Panel size",Vector)=(6,.1,6,0)
        [HideInInspector] _InteriorEdgeMin("Visible inner edge minimum",Vector)=(-.5,-.5,-.5,0)
        [HideInInspector] _InteriorEdgeMax("Visible inner edge maximum",Vector)=(.5,.5,.5,0)
        [HideInInspector] _ClosedWeight("Interior override",Float)=0
        [HideInInspector] _DarkLevel("Dark level",Float)=.006
        [HideInInspector] _SeamCore("Core brightness",Float)=.09
        [HideInInspector] _CoreWidthPixels("Inner edge half-width in pixels",Float)=.75
        [HideInInspector] _InteriorTint("Interior tint",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
        Pass
        {
            Name "ForwardLit"
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Back ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment InteriorFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #pragma shader_feature_local_fragment _WAXED_WOOD
            #if !defined(_WAXED_WOOD)
            #define _SPECULARHIGHLIGHTS_OFF
            #endif
            #define _ENVIRONMENTREFLECTIONS_OFF
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            float4 _BlackExitSill,_BracketNotch;
            float _BracketWhiteInk;
            float4 _RoomShellInward,_InteriorNormal,_PanelSize,_InteriorTint,_InteriorEdgeMin,_InteriorEdgeMax;
            float _ClosedWeight,_DarkLevel,_SeamCore,_CoreWidthPixels;
            #include "SentenceGlow.hlsl"
            float _LiningShade,_PlayableFloor,_MirrorFrameGlow,_FogFreeInterior,_FloorSentenceRegion;
            float _EdgeWidth,_SculptureRelief,_RoughPlaster;
            float _UseInkRoomBounds,_LongitudinalAxisWidth,_UniformShellLight;
            float4 _SymmetryPlaneNormal;
            float4 _HandledDoorFloor,_HandledDoorMouth,_HingeWallCut;
            float _DoorLining;
            float _PassageCover,_PassageOpacity,_CorridorLight;
            float4 _PassageOrigin,_PassageRight,_PassageUp,_PassageSize;
            float4 _PassageFloorBlend;
            float4 _ObservationMark,_ObservationArc,_ObservationEyeUV;
            float _ObservationProgress,_ObservationTrackAlpha,_ObservationOpacity;
            TEXTURE2D(_ObservationEye); SAMPLER(sampler_ObservationEye);

            float ObservationArc(float2 q,float start,float sweep,float halfWidth,float pixel)
            {
                float angle=atan2(q.x,q.y);
                if(angle<start)angle+=TWO_PI;
                float end=start+sweep;
                float distance=abs(length(q)-1);
                if(angle>end)distance=min(length(q-float2(sin(start),cos(start))),length(q-float2(sin(end),cos(end))));
                return saturate((halfWidth-distance)/pixel+.5);
            }
            half3 ObservationInk(half3 wall,float2 q)
            {
                float pixel=max(length(fwidth(q))*.7,.001);
                float sweep=TWO_PI-2*_ObservationArc.x;
                float track=ObservationArc(q,_ObservationArc.x,sweep,_ObservationArc.y,pixel);
                float progress=_ObservationProgress;
                float alpha=track*(progress>0?_ObservationTrackAlpha:_ObservationArc.w);
                if(progress>0)alpha=max(alpha,ObservationArc(q,_ObservationArc.x,sweep*progress,_ObservationArc.z,pixel));
                float2 uv=_ObservationEyeUV.xy+q*_ObservationEyeUV.zw;
                float eye=SAMPLE_TEXTURE2D(_ObservationEye,sampler_ObservationEye,uv).a;
                alpha=max(alpha,eye);
                // Keep the pale ink readable in shadow, with its brightness tied to the lit wall.
                half luminance=dot(wall,half3(.2126,.7152,.0722));
                half3 ink=saturate(4*wall)*(1-smoothstep(.12,.24,luminance));
                return lerp(wall,ink,alpha*(progress>0?.88:.52)*_ObservationOpacity);
            }
            float4 _StairBlendAxis,_StairRoomSample;
            float _JoinedTread,_StairBlendLength;
            float4 _InkRoomMin,_InkRoomMax,_InkDoorway;
            float4 _InkColor,_NicheFillAnchor;
            half4 _ChargeDoorEmissionTint;
            float _ChargeDoorEmission,_DoorDiffuseFill,_PlatformPathWeight,_PlatformPathLevel,_PlatformFloorGlow;
            // Per-room diffuse fill from RoomLightBalance (world AABBs, linear colour).
            float4 _HandledDoorRegions,_DoorPathPlane;
            float4 _IndoorFillBoundsMin[5],_IndoorFillBoundsMax[5],_IndoorFillColors[5];
            float _RoomFillCount;
            void ApplyRoomFill(float3 positionWS,inout InputData lighting)
            {
                [unroll]for(int i=0;i<5;i++)
                    if(i<(int)_RoomFillCount&&all(positionWS>=_IndoorFillBoundsMin[i].xyz)&&all(positionWS<=_IndoorFillBoundsMax[i].xyz))
                    {lighting.bakedGI=_IndoorFillColors[i].rgb;return;}
            }
            #include "WorldSurfaceEffects.hlsl"
            #include "BoxImmersionRipple.hlsl"
            #include "SurfaceInk.hlsl"
            float PlasterGrain(float2 cell)
            {
                float3 p=frac(float3(cell.xyx)*float3(.1031,.1030,.0973));
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float PlasterVariation(float2 uv)
            {
                float2 cell=floor(uv);
                float2 t=frac(uv);
                t=t*t*(3-2*t);
                float grain=lerp(lerp(PlasterGrain(cell),PlasterGrain(cell+float2(1,0)),t.x),
                                 lerp(PlasterGrain(cell+float2(0,1)),PlasterGrain(cell+1),t.x),t.y);
                float2 footprint=fwidth(uv);
                return (grain-.5)*saturate(1-max(footprint.x,footprint.y));
            }
            half3 MatteLighting(InputData lighting, SurfaceData surface)
            {
                half3 color;
                if(_RoughPlaster>.5)
                {
                    float3 n=abs(lighting.normalWS);
                    float3 pos=lighting.positionWS;
                    float2 uv=n.y>max(n.x,n.z)?pos.xz:(n.x>n.z?pos.zy:pos.xy);
                    surface.albedo*=1+.105*PlasterVariation(uv*2.6)+.07*PlasterVariation(uv*39);
                    surface.specular=0;
                    color=UniversalFragmentBlinnPhong(lighting,surface).rgb;
                }
                else color=UniversalFragmentPBR(lighting,surface).rgb;
                float peak=max(color.r,max(color.g,color.b));
                if(peak>.65)color*=(.65+.3*(1-exp(-(peak-.65)/.3)))/peak;
                return color;
            }
            float HingeInk(float3 p, float3 normalOS, float3 positionWS)
            {
                // The caps meet the side of Unity's cylinder at local y = +/-1.
                float capRim=InkDistancePx(.5-length(p.xz));
                float end=InkDistancePx(1-abs(p.y));
                float3 viewOS=TransformWorldToObjectDir(GetWorldSpaceViewDir(positionWS),false);
                float facing=dot(normalOS.xz,viewOS.xz)/max(length(viewOS.xz),1e-6);
                float contour=InkDistancePx(facing*facing);
                // Ink the line where the fixed cylinder enters the jamb.
                float3 fromAxis=positionWS-TransformObjectToWorld(float3(0,p.y,0));
                contour=min(contour,InkDistancePx(dot(fromAxis,_HingeWallCut.xyz)+_HingeWallCut.w));
                return SurfaceStroke(abs(normalOS.y)>.5 ? capRim : min(end,contour),_EdgeWidth);
            }
            void InteriorFragment(Varyings input,out half4 result:SV_Target)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if(_PassageCover>.5 && _PassageCover<1.5)
                {
                    float3 offset=input.positionWS-_PassageOrigin.xyz;
                    float x=dot(offset,_PassageRight.xyz),y=dot(offset,_PassageUp.xyz);
                    clip(min(_PassageSize.x*.5-abs(x),min(y,_PassageSize.y-y)));
                }
                float3 p=TransformWorldToObject(input.positionWS);
                if(_BlackExitSill.x>0 && abs(p.x)<=_BlackExitSill.x && p.z>=_BlackExitSill.y){
                    result=half4(0,0,0,1);
                    return;
                }
                float3 normalOS=TransformWorldToObjectNormal(input.normalWS);
                // Exterior and thickness faces occlude the interior just like the black corridor surround.
                if(dot(_RoomShellInward.xyz,_RoomShellInward.xyz)>.5 && dot(normalOS,_RoomShellInward.xyz)<.5)
                {
                    result=half4(0,0,0,_PassageCover>.5?_PassageOpacity:1);
                    return;
                }
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv,surface);
                bool handledDoor=any(_DoorPathPlane.xyz!=0);
                bool roomFace=handledDoor ? dot(float4(p,1),_DoorPathPlane)<0 :
                    _SurfaceMode==1&&_IsDoorLeaf==1&&_TwoSidedDoor<.5&&normalOS.z>.5;
                if(_SurfaceMode==1 && !roomFace)
                {
                    float light=dot(normalize(normalOS),normalize(float3(-.35,.8,-.48)));
                    float3 tone=lerp(_ShadowColor.rgb,_ShadeColor.rgb,step(.18,light));
                    tone=lerp(tone,_BaseColor.rgb,max(step(.65,light),_FrontWhite*step(.45,light)));
                    surface.emission=tone*_CorridorFill;
                }
                else if(roomFace && !handledDoor)surface.albedo=_DoorBackColor.rgb*_DoorBackBrightness;
                else if(_SurfaceMode==2)surface.albedo*=_FloorColor.rgb*_Brightness;
                InputData lighting;
                InitializeInputData(input,surface.normalTS,lighting);
                InitializeBakedGIData(input,lighting);
                ApplyRoomFill(_NicheFillAnchor.w>.5?_NicheFillAnchor.xyz:input.positionWS,lighting);
                lighting.bakedGI+=_DoorDiffuseFill;
                bool whitePath=_SurfaceMode==1&&!roomFace&&_CorridorPureWhite>.5;
                result=half4(1,1,1,1);
                if(_UniformShellLight>=0)result.rgb=surface.albedo*_UniformShellLight;
                else if(!whitePath)result.rgb=MatteLighting(lighting,surface);
                if(_LiningShade>0)result.rgb=(result.rgb+FloorSentenceGlow(input.positionWS))*_LiningShade;
                if(_SurfaceMode!=1 && (dot(_RoomShellInward.xyz,_RoomShellInward.xyz)>.5||_PlayableFloor>.5)&&input.normalWS.y>.9)result.rgb+=FloorSentenceGlow(input.positionWS);
                if(_SurfaceMode==2||roomFace)
                {
                    float luminance=dot(result.rgb,float3(.2126,.7152,.0722));
                    float limit=max(.1,_LightBandEdge);
                    float steps=max(2,_LightSteps), scaled=saturate(luminance/limit)*steps;
                    float aa=max(.008,fwidth(scaled));
                    float band=(floor(scaled)+smoothstep(.5-aa,.5+aa,frac(scaled)))*limit/steps;
                    // Keep the broad bright core smooth; banding fades in only at its dim rim.
                    float edgeWeight=1-smoothstep(limit*.65,limit,luminance);
                    result.rgb=lerp(result.rgb,result.rgb*(band/max(.0001,luminance)),_LightStepBlend*edgeWeight);
                    // Ink and carving stay crisp instead of being swallowed by lighting bands.
                    if(_SurfaceMode==2)result.rgb*=RoomSurfaceEffects(input.positionWS);
                }
                float pathLight=_CorridorLight;
                float roomWeight=0;
                float3 roomFloorSample=input.positionWS;
                bool passageFloor=_SurfaceMode==1 && _PlayableFloor>.5 && normalOS.y>.9 && _PassageFloorBlend.z>0;
                float stairDistance=dot(input.positionWS,_StairBlendAxis.xyz)+_StairBlendAxis.w;
                if(_StairBlendLength>0 && _PlayableFloor>.5 && input.normalWS.y>.9 && stairDistance<_StairBlendLength && (_SurfaceMode!=1 || passageFloor))
                {
                    half3 pathFinish=result.rgb;
                    if(_SurfaceMode!=1)
                    {
                        pathFinish=1;
                        if(_CorridorPureWhite<.5)
                        {
                            surface.emission=_CorridorFill;
                            pathFinish=MatteLighting(lighting,surface);
                        }
                    }
                    roomFloorSample=_StairRoomSample.xyz;
                    ApplyRoomFill(roomFloorSample,lighting);
                    surface.emission=0;
                    half3 roomFloor=MatteLighting(lighting,surface);
                    roomWeight=1-smoothstep(0,_StairBlendLength,stairDistance);
                    result.rgb=lerp(pathFinish*pathLight,roomFloor,roomWeight);
                    if(_SurfaceMode!=1 && input.normalWS.y>.9)result.rgb+=FloorSentenceGlow(input.positionWS);
                    pathLight=1;
                }
                else if(passageFloor)
                {
                    bool nearStart=p.z<0;
                    float reach=nearStart?_PassageFloorBlend.x:_PassageFloorBlend.y;
                    float distance=(.5-abs(p.z))*_PassageFloorBlend.z;
                    if(reach>0 && distance<reach)
                    {
                        // Sample the same room fill across the mouth, keeping direct lights at the actual floor pixel.
                        float3 axis=TransformObjectToWorldDir(float3(0,0,nearStart?-1:1));
                        roomFloorSample=input.positionWS+axis*(distance+_PassageFloorBlend.w);
                        ApplyRoomFill(roomFloorSample,lighting);
                        surface.emission=0;
                        half3 roomFloor=MatteLighting(lighting,surface);
                        roomWeight=1-smoothstep(0,reach,distance);
                        result.rgb=lerp(result.rgb*pathLight,roomFloor,roomWeight);
                        pathLight=1;
                    }
                }
                if(_RoundOutline>.5 && _RoundOutline<1.5)
                {
                    float key=dot(normalize(normalOS),normalize(float3(-.55,.75,-.38)));
                    // The handle has exactly two tones with a hard light/shadow boundary.
                    result.rgb*=step(0,key);
                }
                if(handledDoor && !roomFace){result.rgb*=pathLight;pathLight=1;}
                if(_IsDoorLeaf>1.5)result.rgb+=.60*max(DoorSentenceGlow(3), DoorSentenceGlow(4));
                else if(_IsDoorLeaf>.5)result.rgb+=2.25*max(DoorSentenceGlow((int)_HandledDoorRegions.x),DoorSentenceGlow((int)_HandledDoorRegions.y));
                if(_PlatformPathWeight>0)result.rgb=lerp(result.rgb,_PlatformPathLevel.xxx,_PlatformPathWeight);
                result.rgb+=_P5FloorGlowStrength*_PlatformFloorGlow;
                float3 inward=TransformObjectToWorldNormal(_InteriorNormal.xyz);
                float interior=step(.99,dot(normalize(input.normalWS),normalize(inward)));
                // Cube object coordinates travel with each folding panel. Distances are metres,
                // so nonuniform panel scaling does not widen the light into a blurry wash.
                // Reuse Toon Passage's cube-face ink edge while retaining native Lit lighting.
                // Disabled by default so folding panels keep their existing seam treatment.
                float3 face=abs(normalOS);
                float2 q=face.y>.5?p.xz:(face.x>.5?p.zy:p.xy);
                float d=min(.5-abs(q.x),.5-abs(q.y));
                // The walking surface continues through the opening without a transverse seam.
                if(passageFloor && ((p.z<0?_PassageFloorBlend.x:_PassageFloorBlend.y)>0 || (p.z<0 && _StairBlendLength>0)))d=.5-abs(q.x);
                // The back of the top tread and the sill share a plane. Keep its front and side edges.
                if(_JoinedTread>.5 && face.y>.5 && p.z>0)
                    d=.5-abs(q.x);
                if(_SculptureRelief>0){
                    float key=dot(normalize(normalOS),normalize(float3(-.48,.72,.5)));
                    result.rgb*=lerp(1,lerp(.36,1.4,smoothstep(-.85,.8,key)),_SculptureRelief);
                }
                if(_RoundOutline>.5 || _SculptureRelief>0)
                {
                    float facing=saturate(dot(normalize(input.normalWS),GetWorldSpaceNormalizeViewDir(input.positionWS)));
                    d=facing*facing;
                }
                // Use the whole room's perimeter, not each doorway collision section.
                // This avoids drawing false seams that reveal the concealed room-side door.
                if(_SurfaceMode==2 && _NicheFillAnchor.w<.5)d=RoomPerimeterDistance(input.positionWS);
                if(_UseInkRoomBounds>.5)
                {
                    if(_RippleStrength>0)result.rgb*=ContactRipple(input.positionWS);
                    float3 boundary=min(input.positionWS-_InkRoomMin.xyz,_InkRoomMax.xyz-input.positionWS);
                    float3 n=abs(normalize(input.normalWS));
                    d=n.y>.5?min(boundary.x,boundary.z):(n.x>.5?min(boundary.y,boundary.z):min(boundary.x,boundary.y));
                    if(n.y>.5 && _InkDoorway.w>0){
                        float3 offset=input.positionWS-(_InkRoomMin.xyz+_InkRoomMax.xyz)*.5;
                        d=max(d,_InkDoorway.w-abs(dot(offset,_InkDoorway.xyz)));
                    }
                }
                // Each adjacent face supplies half the total screen-space stroke.
                float ink=SurfaceStroke(InkDistancePx(d),.5*_EdgeWidth);
                if(dot(_HingeWallCut.xyz,_HingeWallCut.xyz)>.5)ink=HingeInk(p,normalOS,input.positionWS);
                else if((_IsDoorLeaf==1 && _RoundOutline<.5) || _DoorLining>0)
                {
                    float edge=min(InkDistancePx(.5-abs(q.x)),InkDistancePx(.5-abs(q.y)));
                    ink=face.z>.5 ? SurfaceStroke(edge,_DoorLining>0 ? .5*_EdgeWidth : _EdgeWidth) : 0;
                }
                else if(_HandledDoorMouth.x>0 && face.z>.5){
                    // At an oblique view the room face may completely occlude one face of the lining.
                    float2 pixel=InkPixelSize(p.xy);
                    float2 beyond=float2(abs(p.x)-_HandledDoorMouth.x,p.y-_HandledDoorMouth.y);
                    ink=max(ink,SurfaceStroke(length(max(beyond/pixel,0)),.65*_EdgeWidth));
                }
                else if(_HandledDoorFloor.x>0 && face.y>.5){
                    float jamb=abs(p.x)-_HandledDoorFloor.x;
                    float jambPx=InkDistancePx(jamb);
                    if(_UseInkRoomBounds>.5 && p.z<0){
                        // Floor-wall ink turns into the cut and follows each jamb to the recessed door.
                        if(jamb<0)ink=0;
                        if(p.z<=_HandledDoorFloor.y && jamb<=0)ink=max(ink,SurfaceStroke(jambPx,.65*_EdgeWidth));
                    }
                    if(_SurfaceMode==1 && p.z>0)
                        ink=SurfaceStroke(InkDistancePx(.5-abs(q.x)),.5*_EdgeWidth);
                }
                else if(_IsDoorLeaf>1.5 && normalOS.z<-.5)
                {
                    // A continuous hairline where the slab meets the reveal, including at oblique angles.
                    float2 pixels=(.5-abs(q))/InkPixelSize(q);
                    float width=1.8*_ScaledScreenParams.y/720;
                    ink=.7*SurfaceStroke(min(pixels.x,pixels.y),width);
                }
                if(_UseInkRoomBounds>.5 && _LongitudinalAxisWidth>0){
                    float3 offset=input.positionWS-(_InkRoomMin.xyz+_InkRoomMax.xyz)*.5;
                    float centreDistance=dot(offset,_SymmetryPlaneNormal.xyz);
                    float pixel=max(length(float2(ddx(centreDistance),ddy(centreDistance))),1e-6);
                    float halfWidth=max(1.5,.5*_LongitudinalAxisWidth/pixel);
                    float axisStroke=SurfaceStroke(abs(centreDistance)/pixel,halfWidth);
                    half axisInk=SymmetryInk(dot(result.rgb,half3(.2126,.7152,.0722)));
                    result.rgb=lerp(result.rgb,axisInk.xxx,axisStroke);
                }
                if(_BracketNotch.w>0 && face.x>.5){
                    // On the broad L-shaped sides, outline the two real edges of the inside elbow.
                    float2 pixel=InkPixelSize(p.yz);
                    float outer=min((.5-abs(p.y))/pixel.x,(.5-abs(p.z))/pixel.y);
                    float inner=length(max(float2(p.y-_BracketNotch.x,_BracketNotch.y-p.z)/pixel,0));
                    ink=SurfaceStroke(min(outer,inner),.5*_EdgeWidth);
                }
                if(_BracketWhiteInk>.5)result.rgb=ink.xxx;
                else if(handledDoor || !roomFace)result.rgb*=lerp(float3(1,1,1),_InkColor.rgb,ink);
                if(!whitePath && (_FogFreeInterior<.5 || (handledDoor && !roomFace)))
                    result.rgb=MixFog(result.rgb,lighting.fogCoord);
                result.rgb+=_ChargeDoorEmission*_ChargeDoorEmissionTint.rgb;
                result.rgb+=_MirrorFrameGlow;
                float3 edges=min(p-_InteriorEdgeMin.xyz,_InteriorEdgeMax.xyz-p)*_PanelSize.xyz;
                float3 axis=abs(_InteriorNormal.xyz);
                float distance=axis.x>.5?min(edges.y,edges.z):(axis.y>.5?min(edges.x,edges.z):min(edges.x,edges.y));
                // Uniform narrow light edge, with pixel coverage only at its boundary.
                // No surface-space gradient or artificial glow tail.
                // Isotropic screen-space width: perspective and diagonal edges must not
                // turn the same seam into a broad strip. Each face supplies half the line.
                float pixelWidth=max(.000001,length(float2(ddx(distance),ddy(distance))));
                float core=saturate(_CoreWidthPixels+.5-abs(distance)/pixelWidth);
                float3 localLight=_InteriorTint.rgb*(_DarkLevel+_SeamCore*core);
                // Replace interior scene lighting while closed, rather than adding emission
                // over its existing hard shadow boundaries. The exterior always stays Lit.
                result.rgb=lerp(result.rgb,localLight,saturate(_ClosedWeight)*interior);
                if(input.normalWS.y>.9 && abs(input.positionWS.y-_P5BoxWavePhase.y)<.18)
                    result.rgb=BoxImmersionRipple(result.rgb,input.positionWS.xz);
                if(_SurfaceMode==1&&!roomFace){
                    result.rgb*=pathLight;
                    if(_IsDoorLeaf<.5 && _PlayableFloor>.5 && (normalOS.y>.9 || _PlayableFloor>1.5)){
                        int region=_FloorSentenceRegion>=0 ? (int)_FloorSentenceRegion : SentenceSpace(input.positionWS);
                        float glow=FloorSentenceGlowInRegion(region);
                        if(roomWeight>0)glow=lerp(glow,FloorSentenceGlow(roomFloorSample),roomWeight);
                        result.rgb+=glow*lerp(1,_InkColor.rgb,ink);
                    }
                }
                result.a=saturate(1-_Dissolve);
                if(_ObservationMark.z>0 && normalOS.z<-.5){
                    float2 mark=(p.xy-_ObservationMark.xy)*_ObservationMark.zw;
                    if(all(abs(mark)<1.18))result.rgb=ObservationInk(result.rgb,mark);
                }
                if(_PassageCover>.5)result.a*=_PassageOpacity;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags {"LightMode"="ShadowCaster"}
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SurfaceShadowVertex
            #pragma fragment SurfaceShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "WorldSurfaceEffects.hlsl"
            struct SurfaceShadowVaryings
            {
                float4 positionCS:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 world:TEXCOORD1;
                float3 normalOS:TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            SurfaceShadowVaryings SurfaceShadowVertex(Attributes input)
            {
                SurfaceShadowVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input,output);
                output.positionCS=GetShadowPositionHClip(input);
                output.local=input.positionOS.xyz;
                output.world=TransformObjectToWorld(input.positionOS.xyz);
                output.normalOS=input.normalOS;
                return output;
            }
            half4 SurfaceShadowFragment(SurfaceShadowVaryings input):SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_Dissolve > 0)
                    clip(InterleavedGradientNoise(input.positionCS.xy, 0) - _Dissolve);

                if(_SurfaceMode==2&&_Hole.w>.5)
                {
                    float3 local=mul(_WorldToFloor,float4(input.world,1)).xyz;
                    float2 p=_Plane<.5?local.xz:(_Plane<1.5?local.xy:local.zy);
                    clip(max(abs(p.x-_Hole.x),abs(p.y-_Hole.y))-_Hole.z);
                }
                return 0;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
