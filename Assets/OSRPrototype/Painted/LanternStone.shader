Shader "OSR/Lantern Stone"
{
    Properties
    {
        _MainTex ("Stone", 2D) = "white" {}
        _NormalMap ("Relief", 2D) = "bump" {}
        _MaskTex ("Light mask", 2D) = "white" {}
        [Toggle(_BEDROCK)] _Floor ("Continuous floor", Float) = 0
        _Rim ("Warm edge response", Range(0, 3)) = 0.83
        [HideInInspector] _Lantern ("Position, radius, intensity", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Lantern;
            half _Floor;
            half _Rim;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex StoneVertex
            #pragma fragment StoneFragment
            #pragma shader_feature_local_fragment _BEDROCK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };
            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                float2 world : TEXCOORD4;
            };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            Varyings StoneVertex(Attributes v)
            {
                Varyings o = CommonLitVertex(v);
                o.world = TransformObjectToWorld(v.positionOS).xy;
                o.color = v.color * unity_SpriteColor;
                return o;
            }

            half4 StoneFragment(Varyings i) : SV_Target
            {
                half4 stone = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                #if defined(_BEDROCK)
                // Bring up the brush strokes in warm light and leave the crevices cool.
                half4 floorLight = CommonLitFragment(i, i.color);
                half ridge = smoothstep(.079h, .265h, stone.r);
                half amber = smoothstep(.22h, .58h, floorLight.r);
                half3 pigment = lerp(half3(.54h, .56h, .85h), half3(1.42h, 1.26h, 1.08h), ridge);
                floorLight.rgb *= pigment * lerp(half3(.85h, .92h, 1.08h), half3(1.08h, 1.26h, .86h), amber);
                return floorLight;
                #else
                half3 n = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv));
                // Determine which cut facets face the flame, including rotated wall sprites.
                float2 delta = _Lantern.xy - i.world;
                float d = length(delta);
                float2 direction = delta / max(d, .001);
                float2 uvRay = ddx(i.uv) * dot(normalize(ddx(i.world)), direction)
                             + ddy(i.uv) * dot(normalize(ddy(i.world)), direction);
                half slope = dot(n.xy, normalize(uvRay + 1e-8));
                half bevel = smoothstep(.11h, .53h, stone.r);
                half relief = saturate(.48h + .78h * slope);
                half proximity = saturate(1 - d / max(_Lantern.z, .001));
                half response = _Rim * saturate(_Lantern.w) * smoothstep(0, .33, proximity);
                half polish = bevel * (.44h + relief) * response;

                // Both the reflected gold and the violet recesses inherit URP's shadow mask
                // and the line-of-sight tint from WallVisibility. There is no emissive pass.
                half4 lit = CommonLitFragment(i, i.color);
                half irradiance = lit.r / max(stone.r, .025h);
                half3 bounce = half3(1, .415h, .081h) * polish * irradiance;
                half3 base = lit.rgb * lerp(half3(.76h,.75h,.92h), half3(1.22h,1.12h,1.04h), bevel);
                // Roll off near the lamp so bright mortar still has visible brushwork.
                bounce *= (.75h + .43h * proximity);
                lit.rgb = base + bounce / (1.0h + .86h * bounce.r);
                return lit;
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="NormalsRendering" }
            HLSLPROGRAM
            #pragma vertex ReliefVertex
            #pragma fragment ReliefFragment
            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                half4 color : COLOR;
            };
            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4 color : COLOR;
            };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"
            Varyings ReliefVertex(Attributes v)
            {
                Varyings o = CommonNormalsVertex(v);
                o.color = v.color * unity_SpriteColor;
                return o;
            }
            half4 ReliefFragment(Varyings i) : SV_Target
            {
                return CommonNormalsFragment(i, i.color);
            }
            ENDHLSL
        }
    }
}
