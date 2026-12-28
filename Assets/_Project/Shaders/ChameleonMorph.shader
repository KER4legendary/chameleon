Shader "Chameleon/URP/Mask Morph"
{
    Properties
    {
        [MainTexture] _BaseMap("Base map", 2D) = "white" {}
        [MainColor] _BaseColor("Base color", Color) = (1,1,1,1)
        _MaskMap("Mask map", 2D) = "white" {}
        _MaskColor("Mask color", Color) = (1,1,1,1)
        [HideInInspector] _Adapt("Colour wave", Vector) = (0,0,0,0)
        _Reveal("Revealed", Range(0,1)) = 0
        _MorphBlend("Morph blend", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CampLight.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _MaskMap_ST;
                half4 _BaseColor, _MaskColor;
                half _MorphBlend, _Reveal;
                float4 _Adapt;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half t = saturate(_MorphBlend);
                half3 baseMap = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(i.uv, _BaseMap)).rgb;
                half3 maskMap = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, TRANSFORM_TEX(i.uv, _MaskMap)).rgb;
                half3 albedo = lerp(_BaseColor.rgb, _MaskColor.rgb, t) * lerp(baseMap, maskMap, t);
                if (_Adapt.x > .5)
                {
                    // Travel up the skinned mesh in world metres. Retain pigment contrast and base markings.
                    float y = saturate((i.positionWS.y - _Adapt.z) / .76);
                    float wave = smoothstep(y - .13, y + .13, _Adapt.y * 1.28 - .14);
                    half detail = dot(_BaseColor.rgb * baseMap, half3(.21,.72,.07));
                    half3 hue = _MaskColor.rgb * lerp(.74, 1.16, detail);
                    albedo = lerp(_BaseColor.rgb * baseMap, hue, wave*t);
                }
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS, false), true, false);
                half3 diffuse = max(0, SampleSH(n)) + sun.color * (saturate(dot(n, sun.direction)) * sun.distanceAttenuation * sun.shadowAttenuation);
                half room = CabinInterior(i.positionWS);
                diffuse = lerp(diffuse, half3(.48,.42,.417),room) + .72 * CampBounce(i.positionWS,n,room);
                diffuse += CabinSun(i.positionWS, n, sun, room);
                half rim = 1 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.positionWS)));
                albedo += _Adapt.x * t * .045 * rim*rim;
                half3 glow = half3(1.0, .35, .045) * (.45 + 1.65 * rim * rim);
                half3 flash = (albedo + .12) * PhotoLight(i.positionWS, n, room);
                return half4(albedo * diffuse + flash + _Reveal * glow, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
