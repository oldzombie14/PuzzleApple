#ifndef P5_SURFACE_INK_INCLUDED
#define P5_SURFACE_INK_INCLUDED

// Distances are measured perpendicular to the edge, in screen pixels.
float InkDistancePx(float distanceToEdge)
{
    return abs(distanceToEdge) / max(length(float2(ddx(distanceToEdge), ddy(distanceToEdge))), 1e-6);
}

float2 InkPixelSize(float2 coordinates)
{
    float2 dx = ddx(coordinates), dy = ddy(coordinates);
    return max(sqrt(dx * dx + dy * dy), 1e-6);
}

float SurfaceStroke(float distancePx, float widthPx)
{
    return widthPx > 0 ? 1 - smoothstep(-.5, .5, distancePx - widthPx) : 0;
}

// Independent of perimeter ink. A lit floor can carry a graphite mark while its dark walls carry white.
half SymmetryInk(half surfaceLight)
{
    return lerp(1.0h, .085h, smoothstep(.08h, .9h, surfaceLight));
}

#endif
