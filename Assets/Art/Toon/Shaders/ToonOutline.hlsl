#ifndef MUSHROOM_TOON_OUTLINE_INCLUDED
#define MUSHROOM_TOON_OUTLINE_INCLUDED

// Inverted hull: the back faces of a slightly larger copy of the mesh show around its silhouette.
#include "ToonInput.hlsl"

struct OutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float fogFactor : TEXCOORD0;
};

float3 OutlineAxis(float3 axisOS)
{
    return normalize(TransformObjectToWorldDir(axisOS, false));
}

OutlineVaryings OutlineVert(OutlineAttributes input)
{
    OutlineVaryings output = (OutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    // A zero position collapses every triangle, which switches the outline off.
    if (_OutlineWidth <= 0)
        return output;

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float4 positionCS = TransformWorldToHClip(positionWS);
    // World size of one pixel of a 1080 pixel high view at this depth (perspective and orthographic).
    float width = _OutlineWidth * 2.0 * abs(positionCS.w) / (1080.0 * abs(UNITY_MATRIX_P._m11));

    float3 offset;
    if (_OutlineBox > 0.5)
    {
        // A cube has split normals at its corners, so pushing along them would tear the hull open. Instead
        // grow the box itself: every corner moves outwards along the three object axes.
        float3 side = sign(input.positionOS.xyz);
        offset = OutlineAxis(float3(1, 0, 0)) * side.x + OutlineAxis(float3(0, 1, 0)) * side.y
            + OutlineAxis(float3(0, 0, 1)) * side.z;
        // The grown bottom sinks into the floor the box stands on. Pulling those corners towards the camera
        // keeps the line around the base visible without moving it on screen.
        if (side.y < 0)
            offset += GetWorldSpaceNormalizeViewDir(positionWS) * 4.0;
    }
    else
    {
        offset = normalize(TransformObjectToWorldNormal(input.normalOS));
    }

    output.positionCS = TransformWorldToHClip(positionWS + offset * width);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

half4 OutlineFrag(OutlineVaryings input) : SV_Target
{
    // A faded (invisible skill) character must not keep a solid silhouette.
    clip(_BaseColor.a - 0.999);
    return half4(MixFog(_OutlineColor.rgb, input.fogFactor), 1);
}

#endif
