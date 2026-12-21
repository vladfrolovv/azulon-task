// Unlit soft shapes: glowing grid lines (UV.y across the line) and round blobs (shadow marker, dust).
// Colour comes from the material and the vertex colour.
Shader "AzulonTask/Packing/Soft"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        [KeywordEnum(Line, Blob, Fill)] _Shape ("Shape", Float) = 0
        _Softness ("Softness", Range(0.01, 1)) = 0.5
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Soft"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SHAPE_LINE _SHAPE_BLOB _SHAPE_FILL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Softness;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half shape = 1;
                #if defined(_SHAPE_LINE)
                    // Bright core across the line, soft falloff to its edges.
                    half across = abs(input.uv.y * 2 - 1);
                    shape = 1 - smoothstep(1 - _Softness, 1, across);
                #elif defined(_SHAPE_BLOB)
                    half radius = length(input.uv * 2 - 1);
                    shape = 1 - smoothstep(1 - _Softness, 1, radius);
                #endif
                half4 color = _Color * input.color;
                color.a *= shape;
                return color;
            }
            ENDHLSL
        }
    }
}
