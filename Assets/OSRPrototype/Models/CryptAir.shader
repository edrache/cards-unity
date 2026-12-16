Shader "OSR/Catacomb air"
{
    Properties
    {
        _Mineral ("Dust", 2D) = "gray" {}
        _MistSpeed ("Mist drift (metres per second)", Range(0, .2)) = .058
    }
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Quad
            #pragma fragment Air
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_Mineral);
            SAMPLER(sampler_Mineral);
            CBUFFER_START(UnityPerMaterial)
                float _MistSpeed;
            CBUFFER_END
            float4 _CryptFocus;
            float4 _CryptLantern;
            float4 _Shafts[3];
            float _SouthEdge;

            float4 Quad(float4 position : POSITION) : SV_POSITION
            {
                return float4(position.xy * 2, 0, 1);
            }

            // Integrate a soft column of light, bounded by the first visible surface.
            float Shaft(float3 ground, float3 towardCamera, float4 source)
            {
                float2 slope = float2(.10,.18);
                float2 delta = ground.xy + ground.z*slope - source.xy;
                float2 dir = towardCamera.xy + towardCamera.z*slope;
                float timeAtAxis = -dot(delta,dir)/dot(dir,dir);
                float2 radial = delta + timeAtAxis*dir;
                float height = -ground.z - timeAtAxis*towardCamera.z;
                float width = max(.26, source.z - height*.092);
                float weight = exp2(-dot(radial,radial)*2.1/(width*width));
                weight *= smoothstep(-.8,.72,timeAtAxis) * smoothstep(-.7,.76,height)
                       * (1-smoothstep(2.6,4.2,height));
                // Measure across the shaft in the current view.
                float across = dot(radial, normalize(float2(-dir.y, dir.x)));
                float2 uv = float2(across, height*.059 + _Time.y*.012);
                float wisps = SAMPLE_TEXTURE2D(_Mineral,sampler_Mineral,uv*.45).r;
                float2 cell = float2(across, height)*23;
                cell.y -= _Time.y*.85;
                cell.x += .38*sin(_Time.y*.71+cell.y*.21);
                float3 hash = frac(floor(cell).xyx * float3(.1031,.103,.0973));
                hash += dot(hash,hash.yzx + 33.33);
                float speck = frac((hash.x+hash.y)*hash.z);
                float dust = saturate(1-length(frac(cell)-.5)*5) * step(.93,speck);
                return weight * source.w * (.14 + wisps*.26 + dust*2.7);
            }

            // Project onto one plane so the mist never traces the depth or
            // silhouette of an unseen object behind a wall.
            half3 ShadowMist(float2 uv, out float eddy, out float density)
            {
                float3 nearPos = ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 ray = nearPos - _WorldSpaceCameraPos;
                float2 p = nearPos.xy + ray.xy * ((-2.74 - nearPos.z) / ray.z);
                // Keep the fine grain and edge sampling fixed to the stone.
                // Two drifting layers shear past each other at different heights.
                float4 rock = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p*.39);
                eddy = rock.a;
                float travel = _Time.y * _MistSpeed;
                float2 wind = float2(.96,.28) * travel;
                float2 q = p - wind;
                float curl = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral,
                    (p + wind.yx*.51)*.11, 3).a - .5;
                q += float2(.38, .56)*curl;
                float billow = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral,
                    q*float2(.138,.19), 2).a;
                float wisp = SAMPLE_TEXTURE2D_LOD(_Mineral, sampler_Mineral,
                    (p - wind*.46 + float2(.32*billow,.15*curl))*float2(.21,.41), 2).a;
                density = smoothstep(.16,.84,billow*.57 + wisp*.30 + curl*.21 + .065);
                float marbling = .48 + rock.r*.39 + rock.a*.18 + .52*density;
                // The blue falloff is independent of every room and light source.
                // Use the physical camera up axis even on flipped render targets.
                uv.y = .5 + .5 * dot(ray, UNITY_MATRIX_V[1].xyz) * abs(UNITY_MATRIX_P[1][1])
                    / max(.0001, -dot(ray, UNITY_MATRIX_V[2].xyz));
                float2 offset = (uv - float2(.28, 1.04)) * float2(1.85, 1);
                float sky = exp2(-dot(offset,offset)*7.4);
                return (half3(.015,.015,.017) + half3(.117,.182,.264) * sky) * marbling;
            }

            // Measure how much of a small patch actually received light. Samples
            // only control opacity. Never pull a neighbour's colour into the fog.
            float Clearing(float2 uv, float eddy, float depthWS)
            {
                float2 radius = abs(float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]))
                    * lerp(.12,.22,eddy) / max(depthWS,.1);
                float sum = 0;
                [unroll] for (int j = 0; j < 16; ++j)
                {
                    float angle = j*2.39996;
                    float2 offset = float2(cos(angle),sin(angle)) * ((j+.5)/16);
                    half3 sampleRGB = SampleSceneColor(uv + offset * radius);
                    sum += smoothstep(.0008,.009,Max3(sampleRGB.r,sampleRGB.g,sampleRGB.b));
                }
                return smoothstep(.40, .96, sum / 16);
            }

            half4 Air(float4 position : SV_Position) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(position);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float eddy, density;
                half3 mist = ShadowMist(uv, eddy, density);
                if (Linear01Depth(depth, _ZBufferParams) > .9999) return half4(mist,1);
                half3 scene = SampleSceneColor(uv);
                half level = Max3(scene.r, scene.g, scene.b);
                half visibility = smoothstep(.003,.042,level);
                // Keep the interior darker than the haze surrounding the walls.
                float3 world = ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                // Hide the sharp bottom edge of the exterior face in the same
                // mist that surrounds the play area. Preserve the bevel above.
                float exterior = (1 - smoothstep(.05,.20,abs(world.y - _SouthEdge)))
                    * (1 - smoothstep(.15,2.45,-world.z));
                half4 veil = half4(mist,1);
                half4 shadow = half4(half3(.004,.0036,.0036) + mist * .16, .08);
                if (level <= .0003) return veil;
                float clearing = Clearing(uv, eddy, LinearEyeDepth(depth, _ZBufferParams));
                // Fade inwards from the sight boundary. Isolated highlights and
                // distant fragments dissolve together with the surrounding stone.
                float clear = smoothstep(.0003,.009,level) * clearing;
                // Moving wisps may cover a little more of an already visible lip.
                // They never increase visibility or move the sight boundary.
                float lip = smoothstep(2.31,2.77,-world.z);
                clear *= 1 - density * (.36*(1-clearing) + .18*lip);
                float3 delta = world - _CryptFocus.xyz;
                // Keep the dark-adapted traveller readable even if the whole
                // surrounding floor falls below the fog threshold.
                float close = (1 - smoothstep(.34,.61,length(delta.xy))) * smoothstep(.09,.29,-world.z);
                clear = max(clear, close * smoothstep(.009,.015,level));
                if (clear <= 0) return veil;
                float3 eye = GetWorldSpaceNormalizeViewDir(world);
                float eyeDistance = dot(delta,eye);
                float blur = smoothstep(2.24,4.55,eyeDistance);
                float2 px = (blur * 4.7 + 1.1) / _ScaledScreenParams.xy;
                half3 soft = 0;
                if (blur > 0)
                {
                    [unroll] for (int j=0; j<9; j++)
                    {
                        float angle = j*2.39996;
                        soft += SampleSceneColor(uv+float2(cos(angle),sin(angle))*px*sqrt((j+.5)/9));
                    }
                    soft *= 1.0/9;
                }
                float shafts = 0;
                [unroll] for (int k=0; k<3; k++) shafts += Shaft(world,eye,_Shafts[k]);
                shafts *= smoothstep(.014,.092,Max3(scene.r,scene.g,scene.b));
                float fog = smoothstep(1.7,6.3,-eyeDistance);
                float haze = .026 + .19*fog;
                half3 light = half3(.44,.8,.91)*shafts + half3(.11,.155,.16)*haze;
                float focus = smoothstep(.5,2.4,length(delta.xy));
                light *= lerp(.35,1,focus);
                float3 lamp = world - _CryptLantern.xyz;
                lamp.z += .10;
                float inFront = dot(lamp,eye);
                lamp -= eye * inFront;
                float r2 = dot(lamp,lamp);
                // Keep the warm bloom around the fire without washing out the
                // silhouette just below the wick. Nearer stone blocks it entirely.
                float halo = (exp2(-r2*74) + .16*exp2(-r2*12)) * (1-smoothstep(.04,.16,inFront));
                float carrier = (1 - smoothstep(.18,.42,length(delta.xy))) * smoothstep(.15,.55,-world.z);
                light += half3(1,.381,.078) * halo * _CryptLantern.w * .435
                    * (1 - .86*carrier) * (1 - .78*smoothstep(.72,1.3,level));
                half4 air = half4(light + soft*blur*(1-haze), blur+(1-blur)*haze);
                return lerp(veil, lerp(shadow, air, visibility), clear * (1 - exterior));
            }
            ENDHLSL
        }
    }
}
