Shader "OSR/Catacomb"
{
    Properties
    {
        _Mineral("Mineral relief", 2D) = "gray" {}
        _Schist("Stone fractures", 2D) = "gray" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Glow("Flame", Float) = 1
        _Scenery("Scenery", Float) = 1
        _Lower("Lower obstructions", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Mineral);
        TEXTURE2D(_Schist);
        SAMPLER(sampler_Mineral);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BoardEdges;
            float _Glow, _Scenery, _Lower;
        CBUFFER_END
        float4 _CryptFocus; // XYZ is the player pivot. W advances only with travel and orbit.

        float BrokenEdge(float2 coord)
        {
            float2 uv = coord * .19 + _CryptFocus.w;
            float broad = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral, uv, 3).a;
            float chips = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral, coord * .64 - _CryptFocus.w, 2).a;
            return clamp((broad - .5) * 1.35 + (chips - .5) * .68, -1, 1);
        }

        struct Vertex
        {
            float4 pos : POSITION;
            float3 normal : NORMAL;
            half4 color : COLOR;
            float2 anchor : TEXCOORD0;
        };
        struct Pixel
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 normal : TEXCOORD1;
            half4 color : TEXCOORD2;
            float3 original : TEXCOORD3;
        };

        // Sink the rock along the sightline. Retain the chipped crest above the floor.
        // The unmodified shadow pass keeps the walls solid for the lantern.
        Pixel StoneVertex(Vertex v)
        {
            Pixel o;
            o.original = TransformObjectToWorld(v.pos.xyz);
            o.world = o.original;
            if (_Lower > 0)
            {
                // UV0 stores offsets from cell zero in board coordinates.
                float2 anchor = TransformObjectToWorld(float3(0,0,0)).xy + v.anchor;
                float2 delta = anchor - _CryptFocus.xy;
                float front = dot(delta, normalize(UNITY_MATRIX_V[2].xy));
                float side = abs(dot(delta, UNITY_MATRIX_V[0].xy));
                // Open a wider view on the perimeter. Preserve side walls beside doors.
                float2 edge = min(anchor - _BoardEdges.xy, _BoardEdges.zw - anchor);
                float inside = smoothstep(.46, 1.64, min(edge.x, edge.y));
                float roughness = BrokenEdge(anchor);
                float width = lerp(2.42, .78, inside) + roughness * .27;
                front += roughness * .19;
                float opening = (1 - smoothstep(width, width + 1.48, side))
                    * smoothstep(lerp(-1.48, -.82, inside), lerp(.06, .48, inside), front);
                float exposed = max(.32, front * .84 - 1.86) + roughness * .21;
                float sink = max(0, 3.74 - exposed) * opening;
                // Keep relief on the rim while leaving the carvings at their original scale.
                float crest = smoothstep(2.85, 3.55, -o.original.z);
                o.world.z += sink + crest * (-o.original.z - 3.74) * sink * .20;
            }
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.clipPos = TransformWorldToHClip(o.world);
            o.color = v.color;
            return o;
        }

        // A final view-space capsule handles door lintels, corners and projecting ledges.
        // All distances are in world units, independent of resolution and zoom.
        void ClearSight(Pixel i)
        {
            if (_Lower > 0) clip(.19 - i.world.z);
            if (_Scenery < .5 || (_Lower == 0 && i.world.z >= -.012)) return;
            float3 delta = i.world - _CryptFocus.xyz;
            float3 eye = mul((float3x3)UNITY_MATRIX_V, delta);
            // Project the head and feet separately. A wall alongside the player can
            // intersect a shoulder even when its pivot is behind the foot position.
            float3 head = mul((float3x3)UNITY_MATRIX_V, float3(0,0,-.87));
            float3 axis = head * saturate(dot(eye.xy, head.xy) / max(.001, dot(head.xy,head.xy)));
            if (eye.z < axis.z - .43) return;
            float d = length(eye.xy - axis.xy);
            // Distort only the outer edge, leaving a guaranteed clear core.
            if (d > .70) return;
            float radius = .50 + .13 * clamp(BrokenEdge(eye.xy * 2.4) * 1.6, -1, 1);
            float grain = frac(52.982 * frac(dot(floor(i.clipPos.xy),float2(.06711, .005837))));
            clip(d - radius - grain * .055);
        }
        ENDHLSL

        Pass
        {
            Name "Catacomb"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StoneVertex
            #pragma fragment Shade
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 Shade(Pixel i) : SV_Target
            {
                ClearSight(i);
                float3 n = normalize(i.normal);
                float3 w = pow(abs(n), 5);
                w /= max(.001, w.x+w.y+w.z);
                float3 p = i.world * .42;
                float4 a = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.yz);
                float4 b = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.xz);
                float4 c = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.xy);
                float4 grit = a*w.x+b*w.y+c*w.z;
                float3 bump = float3(0,a.gb-.5)*w.x + float3(b.g-.5,0,b.b-.5)*w.y + float3(c.gb-.5,0)*w.z;
                float3 albedo = pow(abs(i.color.rgb),2.2);
                // Accumulate ochre dust in irregular patches near the bottoms of stones.
                float dirt = smoothstep(.62,.85, grit.a + grit.r*.24) * (1-smoothstep(.04,.39,-i.original.z));
                albedo = lerp(albedo, float3(.29,.175,.085), dirt*_Scenery*.84);
                float scale = lerp(.19,1,_Scenery);
                if (_Lower > 0)
                {
                    // Broken vertical washes and ochre seams in cooler slate.
                    float2 cut = abs(n.z) > .67 ? i.world.xy : float2(i.world.x + i.world.y, i.world.z);
                    cut.x += cut.y * .17 + grit.a * .045;
                    float4 wash = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,cut*float2(.92,.24));
                    float vein = wash.a + (wash.r-.5)*.24 + grit.r*.14;
                    float4 stone = SAMPLE_TEXTURE2D(_Schist,sampler_Mineral,cut*float2(.45,.32));
                    float rust = smoothstep(.62,.68,vein + stone.a*.1);
                    albedo *= lerp(float3(.76,.84,.89), float3(1.035,.94,.84), rust);
                    albedo *= .73 + .24*smoothstep(.33,.37,vein) + .28*smoothstep(.72,.76,vein);
                    albedo *= .73 + stone.b*.31 + stone.a*.26;
                    albedo *= 1 - stone.r*.83 + stone.g*1.72;
                    albedo *= 1 + .48*smoothstep(.32,.68,-n.z);
                    scale = .56;
                }
                float2 plane = i.world.xy + i.world.z * float2(.43, .73);
                float4 detail = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,plane * 1.75);
                float mineral = smoothstep(.40,.79,grit.a + detail.r*.18);
                albedo *= lerp(1, .49 + detail.r*1.12, scale);
                albedo *= lerp(1, clamp(.21 + grit.r*1.63,.18,1.58),scale);
                albedo *= lerp(1, float3(1.12,.84,.61), mineral*scale);
                albedo *= lerp(1, .52+.48*smoothstep(.04,.45,-i.world.z), (1-abs(n.z))*_Scenery);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.positionCS = i.clipPos;
                inputData.normalWS = normalize(n + bump * scale * 1.45);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.world);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                inputData.shadowMask = 1;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo * _BaseColor.rgb;
                surface.alpha = 1;
                surface.occlusion = 1;
                surface.smoothness = .17 + grit.r*.27;
                surface.emission = float3(9,3.8,.72) * (1-i.color.a) * _Glow;
                half3 lit = UniversalFragmentPBR(inputData,surface).rgb;
                // Cold skylight grazes the high ledges above the warmer play area.
                float mist = smoothstep(.63,3.25,-i.world.z);
                lit += mist * (.21+.79*saturate(-n.z)) * (.3+grit.r) * float3(.057,.086,.093);
                if (_Scenery < .5)
                    lit += albedo * half3(.43,.34,.23) * (.44 + .56*saturate(-n.z));
                lit += .011 * _Scenery * min(1, max(0, -i.world.z)) * float3(.55,.69,.76);
                lit *= 1 - .59 * smoothstep(2.45,5.25,length(i.world.xy-_CryptFocus.xy));
                return half4(lit,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StoneVertex
            #pragma fragment Normals
            half4 Normals(Pixel i) : SV_Target { ClearSight(i); return half4(normalize(i.normal),0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StoneVertex
            #pragma fragment Depth
            half4 Depth(Pixel i) : SV_Target { ClearSight(i); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
