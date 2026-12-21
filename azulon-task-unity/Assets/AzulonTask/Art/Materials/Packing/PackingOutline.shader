// Screen-space outline around an item: the back faces of a copy of its meshes, pushed out along their normals by a
// fixed number of pixels. Marks items the player can pick up; thicker and brighter on hover.
Shader "AzulonTask/Packing/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.62, 0.18, 1)
        _Width ("Width (pixels at 1080p)", Range(0, 12)) = 3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                float4 clip = TransformObjectToHClip(input.positionOS.xyz);
                float3 normalCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(input.normalOS));
                float2 offset = normalize(normalCS.xy + 1e-5);
                offset.x *= _ScreenParams.y / _ScreenParams.x;
                // Pixels at 1080p: scale with the screen so the line looks the same at any resolution.
                clip.xy += offset * (_Width * 2.0 / 1080.0) * clip.w;
                output.positionCS = clip;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}
