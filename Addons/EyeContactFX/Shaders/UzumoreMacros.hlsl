// UzumoreShader (c) 2023 sigmal00, MIT License. Adapted by nur_ieren/Unilil for ShaderComposer.
// Source: Runtime/Shaders/custom.hlsl. Hook macros are renamed UZUMORE_* so ShaderComposer can chain them
// with other modules (it defines each lilToon hook as the concatenation of the modules' macros).
// Macros that cannot be chained (function-like or pass-structure ones) are defined directly, as in the original.
#ifndef UNILIL_UZUMORE_MACROS_INCLUDED
#define UNILIL_UZUMORE_MACROS_INCLUDED

#define UZUMORE_CUSTOM_PROPERTIES \
    float _UzumoreAmount; \
    float4 _UzumoreColor; \
    float _UzumoreEdgeFadeWidth; \
    int _UzumoreCorrectNormals; \
    float _UzumoreBias;

#define UZUMORE_CUSTOM_TEXTURES \
    TEXTURE2D(_UzumoreMask); \
    SAMPLER(sampler_UzumoreMask);

// v2f members (function-like, so not chained). Nothing else in the family may define LIL_CUSTOM_V2F_MEMBER.
#if defined(UNITY_PASS_SHADOWCASTER)
// Don't use id0 because of following bug.
//   https://github.com/lilxyzw/lilToon/blob/1.4.0/Assets/lilToon/Shader/Includes/lil_pass_shadowcaster.hlsl#L44-L47
#define LIL_CUSTOM_V2F_MEMBER(id0,id1,id2,id3,id4,id5,id6,id7) \
    float3 uzumoreOrgPosition : TEXCOORD ## id1; \
    float3 uzumoreOrgNormal   : TEXCOORD ## id2;
#else
#define LIL_CUSTOM_V2F_MEMBER(id0,id1,id2,id3,id4,id5,id6,id7) \
    float3 uzumoreOrgPosition : TEXCOORD ## id0; \
    float3 uzumoreOrgNormal   : TEXCOORD ## id1;
#endif

// In the fur pass LIL_V2F_OUT_BASE is not defined and the output is v2g, so write to a dummy.
// Normal passes #undef and redefine it in lil_common_vert.hlsl, so this definition has no effect there.
#define LIL_V2F_OUT_BASE g_uzumoreDummyVertCopy

#define UZUMORE_CUSTOM_VERT_COPY \
    LIL_V2F_OUT_BASE.uzumoreOrgPosition = g_uzumoreOrgPositionOS; \
    LIL_V2F_OUT_BASE.uzumoreOrgNormal   = g_uzumoreOrgNormalOS;

// Runs after the other modules' vertex hooks (module Order), so it pushes the final position.
#define UZUMORE_CUSTOM_VERTEX_OS \
    Uzumore_ApplyVertex(positionOS.xyz, input.normalOS, uvMain);

#define UZUMORE_BEFORE_AUDIOLINK \
    Uzumore_ApplyFragmentNormal(fd, Uzumore_MakeFragInput(input.uzumoreOrgPosition, input.uzumoreOrgNormal), UZUMORE_HOOK_AUDIOLINK);
#define UZUMORE_BEFORE_MATCAP \
    Uzumore_ApplyFragmentNormal(fd, Uzumore_MakeFragInput(input.uzumoreOrgPosition, input.uzumoreOrgNormal), UZUMORE_HOOK_MATCAP); \
    Uzumore_ApplyFragmentColor(fd, Uzumore_MakeFragInput(input.uzumoreOrgPosition, input.uzumoreOrgNormal), UZUMORE_HOOK_MATCAP);
#define UZUMORE_BEFORE_FOG \
    Uzumore_ApplyFragmentColor(fd, Uzumore_MakeFragInput(input.uzumoreOrgPosition, input.uzumoreOrgNormal), UZUMORE_HOOK_FOG);

#endif
