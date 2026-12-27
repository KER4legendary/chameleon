Shader "Chameleon/URP/Camp Landscape"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [ToggleUI] _Water("Stream", Float) = 0
        [ToggleUI] _Grass("Ground", Float) = 0
        [HideInInspector] _Gesture("Reaction", Vector) = (0,0,0,0)
        _Wind("Motion", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Painted"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CampLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Gesture;
                half _Water, _Grass, _Wind;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 paint : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 paint : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 p = v.positionOS;
                if (_Gesture.x == 3 && p.y > .388 && p.y < .54 && abs(p.x) < .20)
                    p.y += .034 * abs(_Gesture.y);
                if (_Gesture.x == 6 && p.z < -.116) p.y += .059 * abs(_Gesture.y);
                if (_Gesture.x == 9 && p.y > .395) p.y += .076 * _Gesture.z * saturate(.5-p.z);
                if (_Gesture.x == 14 && p.z > .19) p.z += .059 * _Gesture.y;
                o.world = TransformObjectToWorld(p);
                float phase = dot(o.world.xz, float2(.88,.58)) + _Time.y*1.65;
                float breeze = sin(phase) + .36*sin(phase*1.7 + _Time.y);
                if (_Wind == 1) o.world.xz += float2(.043,.024)*breeze;
                if (_Wind == 2) o.world.xz += float2(.09,.045)*breeze*saturate(v.positionOS.y*.21);
                if (_Wind == 3) o.world.z += .11*breeze*saturate(2.35-v.positionOS.y)*step(.35,v.positionOS.y);
                if (_Wind == 4 || _Water > .5) o.world.y += .018*breeze;
                if (_Wind == 5) o.world.y += .08*sin(phase*5)*v.paint.a*saturate(v.positionOS.y);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.paint = v.paint;
                return o;
            }

            float CampHash(float2 p)
            {
                float3 v = frac(float3(p.xyx) * .1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x+v.y)*v.z);
            }

            float CampNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(CampHash(i),CampHash(i+float2(1,0)),f.x),
                            lerp(CampHash(i+float2(0,1)),CampHash(i+1),f.x),f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.world.xz;
                half3 n = normalize(i.normal);
                half3 albedo = i.paint.rgb;
                float time = _Time.y;
                float2 grainUV = uv + i.world.y * float2(.56,1.3);
                half grain = CampNoise(grainUV*3.1) - .5;
                half fine = CampNoise(grainUV*15.0) - .5;
                albedo *= 1 + (.057 + _Grass*.11)*grain + .061*fine;
                if (_Water > .5)
                {
                    float wave = CampNoise(uv * float2(.74, 3.1) + float2(time*.31, time*.42));
                    float swell = CampNoise(uv * float2(.42, 2.6) - float2(0, time*.39));
                    n = normalize(n + half3((wave-.5)*.24,0,(swell-.5)*.32));
                    half3 sky = lerp(half3(.2,.48,.54), half3(.88,.89,.72),
                        smoothstep(.47,.67, wave + .19*swell));
                    albedo = lerp(albedo,sky,.18);
                    albedo += .078*(swell+wave-1) + .32*smoothstep(.78,.93,wave*swell);
                    albedo += half3(.06,.14,.12)*pow(1-saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.world))), 3);
                }

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world, false), true, false);
                half key = smoothstep(-.26,1,dot(n,sun.direction));
                half room = CabinInterior(i.world);
                half3 fill = lerp(half3(.366,.292,.296),half3(.551,.632,.731),saturate(n.y*.5+.5));
                // Ground alpha stores a blurred projection of the landscape's shadow casters.
                // Blend it in as realtime shadows end, including in the elevated overview.
                half farView = smoothstep(40, 56, distance(_WorldSpaceCameraPos, i.world));
                half shadow = lerp(sun.shadowAttenuation, 1 - .84*i.paint.a, farView*_Grass);
                half3 day = fill + half3(.74,.67,.56)*key*shadow*sun.color;
                half3 lighting = lerp(day, half3(.538,.445,.425) + n.y*.076, room);
                lighting += .79 * CampBounce(i.world, n, room) + .89 * CabinSun(i.world, n, sun, room);
                // Keep detail in nearby wood and metal even directly under a lamp.
                lighting = min(lighting, 1.0) + .66 * (1.0 - rcp(1.0 + max(0,lighting - 1.0)));
                half3 col = albedo*lighting;
                // On props alpha marks fire and illuminated glass.
                half flicker = .93 + .07*sin(time*8.6+i.world.x*2.7) + .035*sin(time*13.4);
                col = lerp(col, albedo*(1.55*flicker), i.paint.a*(1-_Grass));
                // Only the two switched glass shades dim. Stove embers stay lit.
                if (room > .5 && i.paint.a > .2 && _CampTints[3].w == 0 &&
                    (distance(i.world, _CampPoints[3].xyz) < .49 || distance(i.world, _CampPoints[4].xyz) < .49))
                    col *= .31;
                if (_Gesture.x == 7 && i.paint.a > .2)
                    col *= lerp(.28, 1.65, _Gesture.w);
                float3 fire = i.world - float3(0,1.07,18);
                col += half3(1,.38,.07) * (.16*flicker / (1 + dot(fire,fire))) * saturate(n.y+.15);
                #ifndef UNITY_COLORSPACE_GAMMA
                    col = SRGBToLinear(col);
                #endif
                return half4(BlendDistanceFog(col*_BaseColor.rgb, i.positionCS), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
