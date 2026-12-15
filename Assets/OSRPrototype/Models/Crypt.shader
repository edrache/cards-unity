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
        float4 _SightRects[32];
        int _SightCount;
        float _CarriedFlame;
        float4 _CryptFocus; // XYZ is the player pivot. W advances only with travel and orbit.

        float BrokenEdge(float2 coord, float phase)
        {
            float2 uv = coord * .19 + phase;
            float broad = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral, uv, 3).a;
            float chips = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral, coord * .64 - phase, 2).a;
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
            half2 finish : TEXCOORD4;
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
                float roughness = BrokenEdge(anchor, _CryptFocus.w);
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
            o.finish = v.anchor;
            return o;
        }

        // A negative margin is fully occluded. A near miss fades towards the
        // tangent from the delver to the corner, only on the visible side.
        float SightMargin(float2 delta, bool feather)
        {
            float2 ray = lerp(float2(1e-6,1e-6), delta, step(1e-6, abs(delta)));
            float2 inv = rcp(ray);
            float distanceToPixel = length(ray);
            float2 direction = ray / distanceToPixel;
            float margin = 1;
            [loop] for (int k = 0; k < _SightCount; k++)
            {
                float4 box = _SightRects[k];
                float2 a = (box.xy - _CryptFocus.xy) * inv;
                float2 b = (box.zw - _CryptFocus.xy) * inv;
                float2 entry = min(a,b);
                float2 leave = max(a,b);
                float first = max(entry.x, entry.y);
                float last = min(leave.x, leave.y);
                if (last < first)
                {
                    if (!feather) continue;
                    // The missed corner combines the later entry and earlier exit.
                    float2 corner = ray * (entry.x > entry.y ? float2(first,last) : float2(last,first));
                    float along = dot(corner, direction);
                    float past = distanceToPixel - along;
                    if (along <= 0 || past <= 0) continue;

                    // Project the gap onto the surface and widen the fade in world units.
                    float gap = abs(dot(corner, float2(-direction.y, direction.x)));
                    float width = min(.95, .30 + past * .22) * smoothstep(0, .35, past);
                    margin = min(margin, gap * distanceToPixel / max(.0001, along * width));
                    continue;
                }
                if (last < 0 || first >= 1) continue;

                // Allow the near rock face and recessed niches inside their own
                // wall cell. Never extend this allowance to the floor or props.
                float penetration = (1 - first) * abs(entry.x > entry.y ? delta.x : delta.y);
                if (_Lower > 0 && last >= 1 && penetration < .28) continue;
                return -1;
            }
            return margin;
        }

        float SightFade(float3 world, float margin)
        {
            if (margin >= 1) return 1;
            // Keep the edge fixed to the stone through camera turns.
            float2 uv = world.xy + world.z * float2(.43, .73);
            float variation = .38 * BrokenEdge(uv, 0);
            float edge = smoothstep(.075, .94, margin + variation * (4 * margin * (1 - margin)));
            return edge * edge;
        }

        // A final view-space capsule handles door lintels, corners and projecting ledges.
        // All distances are in world units, independent of resolution and zoom.
        float ClearSight(Pixel i, bool feather)
        {
            if (_Lower > 0) clip(.19 - i.world.z);
            float3 delta = i.world - _CryptFocus.xyz;
            // Hidden props must not leave a silhouette. The rock shell itself
            // stays solid in depth, including the back of a wall facing the camera.
            float margin = (feather || _Lower == 0) ? SightMargin(delta.xy, feather) : 1;
            if (_Lower == 0) clip(margin);
            if (_Scenery < .5 || (_Lower == 0 && i.world.z >= -.012)) return margin;
            float3 eye = mul((float3x3)UNITY_MATRIX_V, delta);
            // Project the head and feet separately. A wall alongside the player can
            // intersect a shoulder even when its pivot is behind the foot position.
            float3 head = mul((float3x3)UNITY_MATRIX_V, float3(0,0,-1.86));
            float3 axis = head * saturate(dot(eye.xy, head.xy) / max(.001, dot(head.xy,head.xy)));
            if (eye.z < axis.z - .43) return margin;
            float d = length(eye.xy - axis.xy);
            // Distort only the outer edge, leaving a guaranteed clear core.
            if (d > .70) return margin;
            float radius = .50 + .13 * clamp(BrokenEdge(eye.xy * 2.4, _CryptFocus.w) * 1.6, -1, 1);
            float grain = frac(52.982 * frac(dot(floor(i.clipPos.xy),float2(.06711, .005837))));
            clip(d - radius - grain * .055);
            return margin;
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 Shade(Pixel i) : SV_Target
            {
                float margin = ClearSight(i, true);
                if (margin <= 0) return half4(0,0,0,1);
                float3 n = normalize(i.normal);
                float3 w = pow(abs(n), 5);
                w /= max(.001, w.x+w.y+w.z);
                // Keep wear on the moving cloth and leather anchored to each joint.
                float3 pigment = _Scenery < .5 ? TransformWorldToObject(i.world) * 2.1 : i.world;
                float3 p = pigment * .42;
                if (_Scenery < .5)
                {
                    // Object-space projections keep the weave fixed while the joints turn.
                    w = pow(abs(TransformWorldToObjectDir(n)), 4);
                    w /= max(.001, w.x+w.y+w.z);
                }
                float4 a = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.yz);
                float4 b = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.xz);
                float4 c = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.xy);
                float4 grit = a*w.x+b*w.y+c*w.z;
                float3 bump = float3(0,a.gb-.5)*w.x + float3(b.g-.5,0,b.b-.5)*w.y + float3(c.gb-.5,0)*w.z;
                if (_Scenery < .5) bump = TransformObjectToWorldDir(bump, false);
                float3 albedo = pow(abs(i.color.rgb),2.2);
                // Accumulate ochre dust in irregular patches near the bottoms of stones.
                float dirt = smoothstep(.62,.85, grit.a + grit.r*.24) * (1-smoothstep(.04,.39,-i.original.z));
                albedo = lerp(albedo, float3(.29,.175,.085), dirt*_Scenery*.84);
                float scale = lerp(.47,1,_Scenery);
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
                float2 plane = pigment.xy + pigment.z * float2(.43, .73);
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
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                inputData.shadowMask = 1;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo * _BaseColor.rgb;
                surface.alpha = 1;
                surface.occlusion = 1;
                surface.smoothness = .17 + grit.r*.27;
                if (_Scenery < .5)
                {
                    // UV0 distinguishes battered metal, oiled hide and dusty cloth.
                    half iron = saturate(2*i.finish.x - 1);
                    half hide = saturate(1 - abs(2*i.finish.x - 1));
                    half cloth = i.finish.y;
                    half worn = smoothstep(.47, .77, detail.a*.53 + grit.a*.47);
                    surface.metallic = iron * (.55 - .32*worn);
                    surface.smoothness = .24 + iron*.35 + hide*.19 - cloth*.14 - worn*.08;
                    half fuzz = pow(1-saturate(dot(n,inputData.viewDirectionWS)), 2);
                    albedo *= 1 + .48*cloth*fuzz + (.37*worn-.14)*(cloth+hide);
                    albedo += (iron*.16 + hide*.058 + cloth*.031)*smoothstep(.59,.77,detail.r);
                    surface.albedo = albedo * _BaseColor.rgb;
                }
                surface.emission = float3(9,3.8,.72) * (1-i.color.a) * _Glow;
                // Only local lights can reveal the room. Keep some diffuse colour
                // on grazing facets, with the same range and shadow cutoff as direct light.
                BRDFData brdf;
                InitializeBRDFData(surface, brdf);
                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
                half3 lit = surface.emission;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light source = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, ao);
                    // The wick sits centimetres from the brim. Compress the highlights
                    // on the wearer without dimming the pool on the flagstones.
                    if (_Scenery < .5)
                        source.distanceAttenuation = min(1.15, source.distanceAttenuation);
                    lit += LightingPhysicallyBased(brdf, source, inputData.normalWS, inputData.viewDirectionWS);
                    half grazing = 1 - saturate(dot(inputData.normalWS, source.direction));
                    lit += brdf.diffuse * source.color * (.061 * grazing * source.shadowAttenuation
                        * min(1.5, source.distanceAttenuation));
                LIGHT_LOOP_END
                // Approximate warm bounce on the carrier's shadowed side only.
                // Dropping the lamp leaves the traveller subject to the same shadows as the room.
                if (_Scenery < .5)
                {
                    float proximity = 1 - smoothstep(.61, .91, length(i.world.xy - _CryptFocus.xy));
                    half rim = pow(1 - saturate(dot(n, inputData.viewDirectionWS)), 3);
                    half bounce = .5 + .66*saturate(-n.z) + .36*rim;
                    lit += albedo * half3(.23,.18,.13) * (_CarriedFlame * proximity) * bounce;
                }
                lit *= smoothstep(.00035, .005, Max3(lit.r, lit.g, lit.b));
                lit *= 1 - .59 * smoothstep(2.45,5.25,length(i.world.xy-_CryptFocus.xy));
                return half4(lit * SightFade(i.world, margin),1);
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
            half4 Normals(Pixel i) : SV_Target { ClearSight(i, false); return half4(normalize(i.normal),0); }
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
            half4 Depth(Pixel i) : SV_Target { ClearSight(i, false); return 0; }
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
