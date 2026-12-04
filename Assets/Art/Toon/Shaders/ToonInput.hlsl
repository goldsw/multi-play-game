#ifndef MUSHROOM_TOON_INPUT_INCLUDED
#define MUSHROOM_TOON_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Every pass shares this exact buffer, which keeps the shader SRP Batcher compatible.
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _ShadowColor;
    half4 _RimColor;
    half4 _OutlineColor;
    float _Bands;
    float _ShadeThreshold;
    float _MidThreshold;
    float _BandSoftness;
    float _ShadowReceive;
    float _RimStrength;
    float _RimWidth;
    float _OutlineWidth;
    float _OutlineBox;
    float _Surface;
    float _SrcBlend;
    float _DstBlend;
    float _ZWrite;
    float _Cull;
CBUFFER_END

#endif
