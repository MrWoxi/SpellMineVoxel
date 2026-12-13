#ifndef SPELLMINE_FLOOR_TINT_INCLUDED
#define SPELLMINE_FLOOR_TINT_INCLUDED

float4 _MineBoundaries;
float4 _MineTint2, _MineTint3, _MineTint4, _MineTint5;
float _MineTintStrength;

void MineFloorTint_float(float3 Albedo, float3 WorldPosition, out float3 Tinted)
{
    float4 weights = smoothstep(-1.5, 1.5, _MineBoundaries - WorldPosition.y);
    float3 tint = lerp(1.0, _MineTint2.rgb, weights.x);
    tint = lerp(tint, _MineTint3.rgb, weights.y);
    tint = lerp(tint, _MineTint4.rgb, weights.z);
    tint = lerp(tint, _MineTint5.rgb, weights.w);
    Tinted = Albedo * lerp(1.0, tint, _MineTintStrength);
}

#endif
