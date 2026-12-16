Shader "OSR/Catacomb"
{
    Properties
    {
        _Mineral("Mineral relief", 2D) = "gray" {}
        _Schist("Stone fractures", 2D) = "gray" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Glow("Flame", Float) = 1
        _Scenery("Scenery", Float) = 1
        _Wall("Stone (1 wall, 2 frame)", Float) = 0
        _Paving("Flagstones", Float) = 0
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
            float _Glow, _Scenery, _Wall, _Paving;
        CBUFFER_END
        TEXTURE2D_FLOAT(_SightRects);
        int _SightWallCount;
        int _SightCount;
        float _CarriedFlame;
        float _FlameRadius;
        float4 _CryptLantern;
        float4 _CryptFocus; // Player pivot in world space.

        float BrokenEdge(float2 coord)
        {
            float2 uv = coord * .19;
            float broad = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral, uv, 3).a;
            float chips = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral, coord * .64, 2).a;
            return clamp((broad - .5) * 1.35 + (chips - .5) * .68, -1, 1);
        }

        struct Vertex
        {
            float4 pos : POSITION;
            float3 normal : NORMAL;
            half4 color : COLOR;
            float2 finish : TEXCOORD0;
        };
        struct Pixel
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 normal : TEXCOORD1;
            half4 color : TEXCOORD2;
            half2 finish : TEXCOORD3;
        };

        Pixel StoneVertex(Vertex v)
        {
            Pixel o;
            o.world = TransformObjectToWorld(v.pos.xyz);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.color = v.color;
            o.finish = v.finish;
            if (_Scenery < .5 && v.color.a < .5)
            {
                // Heat travels up the tongue. Keep the root attached to the wick.
                float h = v.finish.x;
                if (v.finish.y > 0)
                {
                    float seed = v.finish.y;
                    float age = frac(_Time.y * (.93 + .69*seed) + seed);
                    float3 baseWS = TransformObjectToWorld(float3(0,0,0));
                    float spread = .04 + .122*age;
                    float2 drift = float2(sin(29*seed + 4*age),cos(13*seed + 3*age));
                    o.world = baseWS + (o.world - baseWS) * (1.52 - age)
                        + float3(drift*spread, -.30 - .53*age);
                    o.finish.x = age;
                }
                else
                {
                    float wave = 12*_Time.y - 7*h;
                    float flutter = sin(wave*1.73 + v.pos.x*21);
                    o.world.xy += h*float2(.046*sin(wave) + .029*flutter,
                        .023*cos(wave*1.35) + .166*h);
                    o.world.z -= h*(.041*sin(_Time.y*17 - 3*h) + .023*flutter);
                }
            }
            o.clipPos = TransformWorldToHClip(o.world);
            return o;
        }

        // A negative margin is fully occluded. A near miss fades towards the
        // tangent from the delver to the corner, only on the visible side.
        float SightMargin(float2 delta, bool feather, out float3 wallFace)
        {
            wallFace = 0;
            float2 ray = lerp(float2(1e-6,1e-6), delta, step(1e-6, abs(delta)));
            float2 inv = rcp(ray);
            float distanceToPixel = length(ray);
            float2 direction = ray / distanceToPixel;
            float margin = 1;
            [loop] for (int k = 0; k < _SightCount; k++)
            {
                float4 box = LOAD_TEXTURE2D(_SightRects, int2(k & 255, k >> 8));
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
                    float width = min(1.52, .58 + past * .35) * smoothstep(0, .52, past);
                    if (_Wall > 0) width *= smoothstep(.44, .85, past);
                    margin = min(margin, gap * distanceToPixel / max(.0001, along * width));
                    continue;
                }
                if (last < 0 || first >= 1) continue;

                // A visible slab can show its entire cut edge. Keep sampling
                // on the near side so light from a hidden room cannot bleed in.
                // Joined rectangles share their corner. Keep the whole first
                // half-metre of the slab even if the ray crosses a join.
                float insetMax = (1 - first) * max(abs(delta.x), abs(delta.y));
                bool slab = k < _SightWallCount && ((1 - last) * distanceToPixel <= .045 || insetMax <= .545);
                // Only the lintel itself may extend over the closed leaf.
                bool frame = k >= _SightWallCount && _Wall > 1.5 && insetMax <= .30;
                if (_Wall > 0 && (slab || frame))
                {
                    float2 normal = entry.x > entry.y ? float2(-sign(ray.x),0) : float2(0,-sign(ray.y));
                    float inset = (1 - first) * abs(dot(delta, normal));
                    if (inset > wallFace.z)
                        wallFace = float3(_CryptFocus.xy + first * delta + normal * .09, inset);
                    continue;
                }
                return -1;
            }
            return margin;
        }

        float SightFade(float3 world, float margin)
        {
            if (margin >= 1) return 1;
            // Keep the edge fixed to the stone as the traveller moves.
            float2 uv = world.xy + world.z * float2(.43, .73);
            float variation = .29 * BrokenEdge(uv);
            float edge = smoothstep(.075, .94, margin + variation * (4 * margin * (1 - margin)));
            return edge * edge;
        }

        float ClearSight(Pixel i, bool feather, out float3 wallFace)
        {
            // Hidden surfaces must also be absent from depth and normals.
            // Their physical shadows still use the complete mesh.
            float margin = SightMargin(i.world.xy - _CryptFocus.xy, feather, wallFace);
            clip(margin);
            return margin;
        }
        ENDHLSL

        Pass
        {
            Name "Catacomb"
            // Bit zero identifies visible scenery. The traveller clears it to
            // prevent a hidden arm from tracing a line across a visible coat.
            Stencil { Ref [_Scenery] WriteMask 1 Comp Always Pass Replace }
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

            // Sample the lamp shadow across the receiver plane. Each offset
            // chooses its own cube face so the penumbra survives atlas seams.
            half LampShadow(uint index, float3 surface, half centre)
            {
                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                    #if !USE_CLUSTER_LIGHT_LOOP
                        index = GetPerObjectLightIndex(index);
                    #endif
                    half4 settings = GetAdditionalLightShadowParams(index);
                    if (settings.w < 0 || !settings.z) return centre;
                    ShadowSamplingData sampling = GetAdditionalLightShadowSamplingData(index);
                    settings.y = 0; // A single comparison per tap, not a nested soft filter.
                    float d = length(surface.xy - _CryptLantern.xy);
                    float radius = lerp(.035, .21, smoothstep(.16, 1.94, d));
                    // Break up repeated shadow contours without temporal jitter.
                    float rotation = 6.283185 * frac(52.982 * frac(dot(floor(surface.xy*145),
                        float2(.06711056,.00583715))));
                    float2 axis = float2(cos(rotation),sin(rotation));
                    half sum = centre;
                    [unroll] for (int j = 0; j < 12; ++j)
                    {
                        float angle = j * 2.39996;
                        float2 offset = float2(cos(angle),sin(angle)) * sqrt((j+.5)/12);
                        offset = offset.x*axis + offset.y*float2(-axis.y,axis.x);
                        float3 receiver = surface + float3(offset * radius, 0);
                        half3 dir = normalize(_CryptLantern.xyz - receiver);
                        sum += AdditionalLightRealtimeShadow(index, receiver, dir, settings, sampling);
                    }
                    return sum / 13;
                #else
                    return centre;
                #endif
            }

            half4 Shade(Pixel i) : SV_Target
            {
                float3 wallFace;
                float margin = ClearSight(i, true, wallFace);
                float3 n = normalize(i.normal);
                if (_Scenery < .5 && i.color.a < .5)
                {
                    // A white-hot heart, amber tips and short-lived drifting sparks.
                    float facing = saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.world)));
                    float swirl = sin(_Time.y*14 - i.finish.x*11 + n.x*2.7);
                    float heat = smoothstep(.04,.68, facing*.33 + .80 - i.finish.x + .072*swirl);
                    half3 fire = lerp(half3(4.5,.235,.018),half3(6,1.09,.21),smoothstep(0,.52,heat));
                    fire = lerp(fire,half3(10,8.4,4.7),smoothstep(.45,.87,heat));
                    if (i.finish.y > 0)
                        fire = half3(5,.83,.082) * (1-smoothstep(.54,1,i.finish.x));
                    return half4(fire * SightFade(i.world,margin) * _Glow, 1);
                }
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
                // Weather the timber, leather and cloth towards a shared slate palette.
                albedo = lerp(dot(albedo, float3(.21,.72,.07)).xxx, albedo, _Scenery < .5 ? .52 : .72);
                // Accumulate ochre dust in irregular patches near the bottoms of stones.
                float dirt = smoothstep(.62,.85, grit.a + grit.r*.24) * (1-smoothstep(.04,.39,-i.world.z));
                albedo = lerp(albedo, float3(.22,.16,.098), dirt*_Scenery*.39);
                float scale = lerp(.47, .78, _Scenery);
                float polish = 0;
                if (_Paving > 0)
                {
                    // UV0 covers one slab. Wear follows its bevel while dust and
                    // hairline cracks are sampled in metres across the whole room.
                    float2 local = abs(i.finish - .5);
                    float edge = .5 - max(local.x, local.y);
                    float4 split = SAMPLE_TEXTURE2D(_Schist,sampler_Mineral,i.world.xy * .47);
                    float4 scuff = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,i.world.xy * 1.17);
                    float wear = edge + (scuff.a - .5)*.069 + (split.a - .5)*.032;
                    float joint = 1 - smoothstep(.002,.021,wear);
                    float lip = 1 - smoothstep(.005,.037,abs(wear - .029));
                    float vein = smoothstep(.28,.65,grit.a);
                    float erosion = smoothstep(.28,.83,scuff.a + .18*split.a);
                    float grey = dot(albedo,float3(.21,.72,.07));
                    albedo = lerp(float3(.092,.10,.111), grey.xxx, .61)
                        * lerp(float3(.81,.915,1.03),float3(1,.95,.83),vein);
                    albedo *= .83 + .23*split.b + .11*split.a - .41*split.r
                        + .72*split.g - joint*.21 + lip*(.18+.47*erosion);
                    // Damp patches cross tile boundaries. Dust collects in the
                    // recesses while foot traffic polishes the raised centres.
                    float4 deposit = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,i.world.xy * .166 + .37);
                    float basin = .56*deposit.a + .27*grit.a + .13*scuff.r + .04*split.a;
                    float wet = smoothstep(.58,.68,basin + .036*joint);
                    float dust = saturate((1-smoothstep(.29,.49,basin)) + .72*joint)
                        * smoothstep(.25,.65,scuff.a*.68 + split.a*.32);
                    float traffic = smoothstep(.06,.32,edge)*(1-erosion);
                    float gritSpots = smoothstep(.64,.81,scuff.r)*smoothstep(.38,.75,split.a);
                    albedo = lerp(albedo, float3(.185,.126,.069), dust*.7);
                    albedo *= lerp(1, float3(.51,.61,.68),wet) * (1 + .21*traffic);
                    albedo *= 1 + gritSpots*(.75*dust-.27);
                    bump.xy += (scuff.gb-.5)*.57;
                    bump.xy *= 1 - .55*wet - .21*traffic;
                    polish = (.14*traffic + .26*wet) * (1-.78*dust);
                    scale = .55;
                }
                if (_Wall > 0)
                {
                    // Continuous stone grain across the shared faces and bevels.
                    float2 cut = abs(n.z) > .67 ? i.world.xy : float2(i.world.x + i.world.y, i.world.z);
                    float4 weather = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,cut*.49);
                    float2 skew = float2(dot(cut,float2(.32,.08)),dot(cut,float2(-.071,.29)));
                    float4 stone = SAMPLE_TEXTURE2D(_Schist,sampler_Mineral,skew + .024*weather.ar);
                    float4 flecks = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,cut*1.53);
                    albedo = lerp(float3(.113,.123,.134),float3(.167,.157,.142),weather.a);
                    albedo *= .44 + weather.r*.83 + flecks.r*.37;
                    bump = float3(weather.g-.5,weather.b-.5,flecks.g-.5)*.51;
                    // Interrupt shallow bedding planes before they form regular courses.
                    float bed = -i.world.z*2.15 + .145*weather.a + .055*sin(2.6*cut.x);
                    float offset = frac(bed + .5) - .5;
                    float strata = smoothstep(.32,.68,weather.a*.69 + stone.b*.42)
                        * (1 - smoothstep(.38,.86,abs(n.z)));
                    float seam = 1 - smoothstep(.004,.039,abs(offset));
                    float ridge = 1 - smoothstep(.002,.044,abs(offset-.042));
                    albedo *= .83 + stone.b*.19 + stone.a*.1 - stone.r*.72 + stone.g*.72;
                    albedo *= 1 + strata*(.29*ridge - .65*seam);
                    // Small mineral inclusions fracture along the exposed lip.
                    float flake = smoothstep(.52,.81,flecks.a+.24*stone.a-.11);
                    float scar = smoothstep(.61,.8,flecks.r + .18*stone.r);
                    float rimWear = smoothstep(2.48,2.73,-i.world.z);
                    albedo *= 1 + (.56 + .44*rimWear) * (flake*.27 - scar*.44);
                    albedo *= 1 + rimWear * (1 - abs(n.z)) * (.19 + flake*.33);
                    albedo *= lerp(.88,1.14,smoothstep(.27,.65,i.color.r));
                    bump.z += strata*(ridge-seam)*.29;
                    bump.xy += (flecks.gb-.5)*(.21+.55*rimWear);
                    scale = .18;
                }
                float2 plane = pigment.xy + pigment.z * float2(.43, .73);
                float4 detail = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,plane * 1.75);
                float mineral = smoothstep(.40,.79,grit.a + detail.r*.18);
                albedo *= lerp(1, .49 + detail.r*1.12, scale);
                albedo *= lerp(1, clamp(.21 + grit.r*1.63,.18,1.58),scale);
                albedo *= lerp(1, float3(1.08,.91,.77), mineral*scale);
                albedo *= lerp(1, .52+.48*smoothstep(.04,.45,-i.world.z), (1-abs(n.z))*_Scenery);
                InputData inputData = (InputData)0;
                // Let the exposed rock reflect some of the light falling on
                // its near face. Use the same light list, radius and shadow maps.
                float rim = _Wall > 0 ? smoothstep(.015, .05, wallFace.z) : 0;
                // The exterior face below the crest recedes into darkness.
                float crest = smoothstep(2.40, 2.71, -i.world.z);

                inputData.positionWS = lerp(i.world, float3(wallFace.xy, -2.02), rim);
                inputData.positionCS = i.clipPos;
                inputData.normalWS = normalize(n + bump * (_Wall > 0 ? 1 : scale * 1.45));
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                inputData.shadowMask = 1;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo * _BaseColor.rgb;
                surface.alpha = 1;
                surface.occlusion = 1;
                surface.smoothness = .17 + grit.r*.27 + polish;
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
                    // Keep the packing roll, coat and hood distinct under the flame.
                    albedo *= lerp(half3(.59,.63,.69),half3(.83,.79,.73),hide);
                    surface.albedo = albedo * _BaseColor.rgb;
                }
                surface.emission = float3(9,3.8,.72) * (1-i.color.a) * _Glow;
                // Only local lights can reveal the room. Keep some diffuse colour
                // on grazing facets, with the same range and shadow cutoff as direct light.
                BRDFData brdf;
                InitializeBRDFData(surface, brdf);
                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
                half3 lit = surface.emission;
                half irradiance = 0;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light source = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, ao);
                    if (_Paving > 0 && _CryptLantern.w > 0 && source.distanceAttenuation > 0)
                    {
                        source.shadowAttenuation = LampShadow(lightIndex, i.world, source.shadowAttenuation);
                        // Preserve the texture beneath the wick when set down.
                        source.distanceAttenuation = min(source.distanceAttenuation, 3.2);
                    }
                    // The wick sits centimetres from the brim. Compress the highlights
                    // on the wearer without dimming the pool on the flagstones.
                    if (_Scenery < .5)
                        source.distanceAttenuation = min(.235, source.distanceAttenuation);
                    // A lit surface stays out of the mist even when its pigment
                    // is dark, or a facet faces away from the source.
                    irradiance += dot(source.color, half3(.21,.72,.07)) * source.distanceAttenuation
                        * source.shadowAttenuation;
                    half3 direct = LightingPhysicallyBased(brdf, source, inputData.normalWS, inputData.viewDirectionWS);
                    half3 reflected = brdf.diffuse * source.color * source.shadowAttenuation
                        * min(.48, source.distanceAttenuation) * lerp(.15, .043, saturate(wallFace.z * 2));
                    lit += lerp(direct, reflected * half3(.61,.84,1.12) * crest, rim);
                    half grazing = 1 - saturate(dot(inputData.normalWS, source.direction));
                    lit += brdf.diffuse * source.color * (.061 * (1-rim) * grazing * source.shadowAttenuation
                        * min(1.5, source.distanceAttenuation));
                LIGHT_LOOP_END
                // Approximate warm bounce on the carrier's shadowed side only.
                // Dropping the lamp leaves the traveller subject to the same shadows as the room.
                if (_Scenery < .5)
                {
                    float proximity = 1 - smoothstep(.61, .91, length(i.world.xy - _CryptFocus.xy));
                    half clothRim = pow(1 - saturate(dot(n, inputData.viewDirectionWS)), 3);
                    half bounce = .5 + .66*saturate(-n.z) + .36*clothRim;
                    lit += albedo * half3(.051,.044,.035) * (_CarriedFlame * proximity) * bounce;
                }
                lit *= smoothstep(.00035, .005, Max3(lit.r, lit.g, lit.b));
                lit *= 1 - .59 * smoothstep(2.45,5.25,length(i.world.xy-_CryptFocus.xy));
                // Soft reflected light follows the carried flame's actual reach.
                // With no flame only surfaces lit by other sources can emerge.
                float distanceToPlayer = length(i.world.xy - _CryptFocus.xy);
                float nearby = saturate(_CarriedFlame) * (1 - smoothstep(.83, 1.47,
                    distanceToPlayer / max(.001, _FlameRadius)));
                float exposure = max(nearby, smoothstep(.012, .18, irradiance));
                if (_Paving > 0)
                {
                    // A trace of cool fill picks out the seams. The lantern and
                    // all direct light still obey sight, range and shadows.
                    float upward = saturate(-n.z);
                    half3 stone = lerp(dot(albedo,half3(.21,.72,.07)).xxx, albedo, .28);
                    lit += stone * half3(.09,.097,.11) * (.50 + .50 * upward)
                        * exposure * ao.indirectAmbientOcclusion;
                }
                if (_Wall > 0)
                {
                    // Pick up cool light on the lip of the first visible slab.
                    float top = smoothstep(.1,.94,-n.z);
                    float chip = saturate(dot(inputData.normalWS, normalize(float3(-.6,.6,-.52))));
                    half3 slate = half3(.14,.155,.18);
                    float edge = (.83 + chip*.5) * (.25 + .75 * top) * crest;
                    float side = .088 + .25 * smoothstep(.1,2.4,-i.world.z);
                    lit += albedo * slate * exposure * (edge + side);
                    // Let the lip catch a little of the same cool reflected light
                    // as its face without sampling the space behind the wall.
                    lit += half3(.018,.031,.045) * top * crest * exposure
                        * smoothstep(.01,.08,lit.b) * (1 - smoothstep(.06,.41,wallFace.z));
                }
                else if (_Paving == 0)
                {
                    // Soften the silhouettes of objects against the dim floor.
                    // Hidden objects have already been discarded by ClearSight.
                    lit += albedo * half3(.048,.051,.056) * exposure;
                }
                // Keep the traveller legible after burnout without illuminating
                // adjacent props or a dropped light. Avoid mist in local shadows.
                float self = _Scenery < .5 ? 1 - smoothstep(.44, .7, distanceToPlayer) : 0;
                lit += self * (.013 + albedo * half3(.105,.13,.17))
                    * (1 - .85*saturate(_CarriedFlame));
                lit += half3(.006,.006,.007) * exposure;
                if (_Paving > 0)
                {
                    float d = length(i.world.xy - _CryptLantern.xy);
                    // Cool reflected light in the soft part of the carrier's shadow.
                    lit += half3(.019,.026,.034) * nearby * (1 - smoothstep(.4,2.1,d))
                        * (1 - smoothstep(.018,.115,lit.r)) * ao.indirectAmbientOcclusion;
                }
                // Fade the whole surface near a tangent, including highlights
                // on individual rungs and bright metal fittings.
                float fade = SightFade(i.world, margin);
                return half4(lerp(min(lit, .043), lit, fade) * fade, 1);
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
            half4 Normals(Pixel i) : SV_Target { float3 unused; ClearSight(i, false, unused); return half4(normalize(i.normal),0); }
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
            half4 Depth(Pixel i) : SV_Target { float3 unused; ClearSight(i, false, unused); return 0; }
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
