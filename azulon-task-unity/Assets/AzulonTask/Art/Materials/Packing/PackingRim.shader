// Additive fresnel glow drawn over an item when the pointer is on it. Drawn on a copy of the item's meshes.
Shader "AzulonTask/Packing/Rim"
{
    Properties
    {
        _Color ("Rim", Color) = (1, 0.85, 0.35, 1)
        _Fill ("Fill", Range(0, 1)) = 0.3
        _RimPower ("Rim Power", Range(0.5, 8)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Rim"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fill;
                half _RimPower;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(position.positionWS);
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half rim = pow(1.0h - saturate(dot(normalize(input.normalWS), normalize(input.viewWS))), _RimPower);
                return half4(_Color.rgb * (_Fill + rim) * _Color.a, 0);
            }
            ENDHLSL
        }
    }
}
