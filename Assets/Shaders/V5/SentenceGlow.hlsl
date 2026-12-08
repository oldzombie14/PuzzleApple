#ifndef PUZZLE_APPLE_SENTENCE_GLOW
#define PUZZLE_APPLE_SENTENCE_GLOW
float4x4 _P5JourneyInverse;
float4 _P5SpaceEnds, _P5GarageEnds, _P5GardenPlane, _P5VitruvianCentre, _P5VitruvianExtents, _P5SentenceGlowBySpace[16];
float _P5ChapterMode, _P5AscentStart, _P5FloorGlowStrength;
float _AppliedFloorLight;
int SentenceSpace(float3 world)
{
    if (_P5ChapterMode > 2.5) return 10;
    if (_P5ChapterMode > 1.5 && all(abs(world-_P5VitruvianCentre.xyz)<=_P5VitruvianExtents.xyz)) return 8;
    if (_P5ChapterMode > 1.5) return dot(float4(world,1),_P5GardenPlane)<0 ? 7 : 6;
    if (_P5ChapterMode > .5) return 5;
    float z = mul(_P5JourneyInverse,float4(world,1)).z;
    if (z >= _P5AscentStart) return 9;
    if (z >= _P5GarageEnds.x && z < _P5SpaceEnds.w) return z < _P5GarageEnds.y ? 11 : 12;
    if (z >= _P5GarageEnds.z && z < _P5SpaceEnds.y) return z < _P5GarageEnds.w ? 14 : 15;
    return z < _P5SpaceEnds.x ? 0 : z < _P5SpaceEnds.y ? 1 : z < _P5SpaceEnds.z ? 2 : z < _P5SpaceEnds.w ? 3 : 4;
}
float SurfaceLightBoost(float4 levels) { return 1 + .25*smoothstep(0,1,levels.w); }
float DoorSentenceGlow(int region) {
    float4 levels = _P5SentenceGlowBySpace[region];
    return smoothstep(0,1,levels.y)*SurfaceLightBoost(levels);
}
float FloorSentenceGlowInRegion(int region) {
    float4 levels = _P5SentenceGlowBySpace[region];
    return max(.85*_AppliedFloorLight,_P5FloorGlowStrength*smoothstep(0,1,levels.z))*SurfaceLightBoost(levels);
}
float FloorSentenceGlow(float3 world) { return FloorSentenceGlowInRegion(SentenceSpace(world)); }
#endif
