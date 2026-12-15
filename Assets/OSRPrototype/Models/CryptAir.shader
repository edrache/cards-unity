Shader "OSR/Catacomb air"
{
    Properties { _Mineral ("Dust", 2D) = "gray" {} }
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
            float4 _CryptFocus;
            float4 _CryptLantern;
            float4 _Shafts[3];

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
                // Measure across the shaft in the current view. A fixed world
                // diagonal collapses the particle grid at two orbit angles.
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

            half4 Air(float4 position : SV_Position) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(position);
                // Never let haze, dust or foreground blur redraw an unlit surface.
                half3 scene = SampleSceneColor(uv);
                half visibility = smoothstep(.001, .035, Max3(scene.r, scene.g, scene.b));
                if (visibility <= 0) return 0;
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                if (Linear01Depth(depth, _ZBufferParams) > .9999) return 0;
                float3 world = ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 eye = UNITY_MATRIX_V[2].xyz;
                float3 delta = world - _CryptFocus.xyz;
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
                float fog = smoothstep(1.7,6.3,-eyeDistance);
                float haze = .026 + .19*fog;
                half3 light = half3(.44,.8,.91)*shafts + half3(.11,.155,.16)*haze;
                float focus = smoothstep(.5,2.4,length(delta.xy));
                light *= lerp(.35,1,focus);
                float3 lamp = mul((float3x3)UNITY_MATRIX_V,world-_CryptLantern.xyz);
                float halo = exp2(-dot(lamp.xy,lamp.xy)*56) * (1-smoothstep(.04,.16,lamp.z));
                light += half3(1,.41,.075) * halo * _CryptLantern.w * .24;
                return half4(light + soft*blur*(1-haze), blur+(1-blur)*haze) * visibility;
            }
            ENDHLSL
        }
    }
}
