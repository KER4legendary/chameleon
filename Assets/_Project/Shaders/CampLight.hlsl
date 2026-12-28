#ifndef CHAMELEON_CAMP_LIGHT_INCLUDED
#define CHAMELEON_CAMP_LIGHT_INCLUDED

float _CampLighting;
float4 _CabinEntry; // hinge world position, opening width
float4 _CabinLeaf;  // XZ offset of the moving edge, height, unused
float4 _CampPoints[8];
float4 _CampTints[8];
float4 _PhotoBursts[5]; // One position and peak brightness per chameleon.
float _PhotoCount, _PhotoFalloff;

half CabinInterior(float3 p)
{
    // The front alcove is recessed; the fixed walls keep the room lamps off the roof.
    float distanceToWall = min(2.84 - abs(p.x), min(28.99 - p.z, 3.60 - p.y));
    return _CampLighting * smoothstep(-.075, .16, min(distanceToWall, p.z - 23.54));
}

half3 PhotoLight(float3 p, half3 normal, half room)
{
    half power = 0;
    [loop] for (int i = 0; i < (int)_PhotoCount; ++i)
    {
        float3 delta = _PhotoBursts[i].xyz - p;
        float d2 = dot(delta, delta);
        half edge = saturate(1 - d2 * _PhotoFalloff);
        half facing = .18 + .82 * saturate(dot(normal, delta) * rsqrt(.02 + d2));
        half sameRoom = 1 - abs(room - CabinInterior(_PhotoBursts[i].xyz));
        power += _PhotoBursts[i].w * edge * edge * facing * sameRoom;
    }
    return half3(.88, .96, 1) * min(power, 2);
}

half3 CabinSun(float3 p, half3 n, Light sun, half room)
{
    if (room <= 0 || _CabinLeaf.y <= 0 || sun.direction.z >= -.01) return 0;
    float3 local = p - _CabinEntry.xyz;
    // Trace towards the sun to the plane of the opening. The leaf blocks part of it.
    float2 slope = sun.direction.xy / -sun.direction.z;
    float2 atDoor = local.xy + slope * local.z;
    float edge = min(min(atDoor.x, _CabinEntry.w - atDoor.x), min(atDoor.y, _CabinLeaf.z - atDoor.y));
    float tip = _CabinLeaf.x + _CabinLeaf.y * slope.x;
    float across = atDoor.x - max(0, tip);
    float beforeLeaf = atDoor.x * _CabinLeaf.y - local.z * tip;
    half clear = smoothstep(0, .08, max(across, beforeLeaf));
    half beam = room * clear * smoothstep(0, .09, edge) * saturate(dot(n, sun.direction));
    return sun.color * (beam * sun.shadowAttenuation * sun.distanceAttenuation);
}

half3 CampLamp(int index, float3 p, half3 n)
{
    float3 d = _CampPoints[index].xyz - p;
    float d2 = dot(d,d);
    half edge = saturate(1.0 - d2 * _CampPoints[index].w);
    half incidence = .22 + .78 * saturate(dot(n,d) * rsqrt(.015 + d2));
    return _CampTints[index].rgb * (_CampTints[index].w * edge * edge * incidence / (.86 + d2));
}

half3 CampBounce(float3 p, half3 n, half room)
{
    if (_CampLighting < .5) return 0;
    half3 warm = 0;
    // The colour of the walls bounces into the shadows behind the bookcase.
    if (room > 0)
    {
        warm = (CampLamp(2,p,n) + CampLamp(3,p,n) + CampLamp(4,p,n)) * room;
        warm += half3(.12,.068,.025) * room * saturate(n.y+.35);
    }
    if (room < 1)
    {
        half3 outside = CampLamp(0,p,n) + CampLamp(1,p,n);
        outside += CampLamp(5,p,n) + CampLamp(6,p,n) + CampLamp(7,p,n);
        warm += outside * (1 - room);
    }
    return warm;
}
#endif
