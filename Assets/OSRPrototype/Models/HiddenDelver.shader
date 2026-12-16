Shader "OSR/Hidden Delver"
{
    Properties
    {
        _Color("Tint", Color) = (1, .77, .44, .9)
        _Width("Outline width in pixels", Float) = 2.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // The first draw fills the hidden body once and clears bit zero.
            // Only the expanded silhouette outside that union survives the second draw.
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Equal Pass Zero }
            ZWrite Off ZTest Greater Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Project
            #pragma fragment Tint
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END

            float4 Project(float3 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                // Ignore contact between the soles and uneven flagstones.
                float3 view = TransformWorldToView(TransformObjectToWorld(position));
                view.z += .05;
                float4 clipPos = mul(UNITY_MATRIX_P, float4(view, 1));
                float2 direction = TransformWorldToViewDir(TransformObjectToWorldNormal(normal)).xy;
                direction.y *= _ProjectionParams.x;
                clipPos.xy += direction * (2 * _Width * clipPos.w) / _ScaledScreenParams.xy;
                return clipPos;
            }

            half4 Tint() : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
