Shader "Universal Render Pipeline/Ocean Water"
{
    Properties
    {
        _BaseColor ("Water Color (Aqua)", Color) = (0.25, 0.72, 0.88, 0.92)
        _CausticColor ("Caustic Color (Hot Pink)", Color) = (1, 0.2, 0.55, 1)
        _CausticScale ("Caustic Scale", Range(0.3, 3)) = 1.2
        _CausticSpeed ("Caustic Speed", Range(0, 2)) = 0.5
        _CausticStrength ("Caustic Strength", Range(0, 1)) = 0.45
        _CausticContrast ("Caustic Contrast", Range(0.5, 4)) = 2.2
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "OceanWaterUnlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _BaseColor;
            float4 _CausticColor;
            float _CausticScale;
            float _CausticSpeed;
            float _CausticStrength;
            float _CausticContrast;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 w = input.positionWS;
                float t = _Time.y * _CausticSpeed;
                float2 uv = w.xz * _CausticScale;
                // Layered procedural caustics for a more distinctive, graphic look
                float c  = sin(uv.x + t) * sin(uv.y + t * 0.7);
                c += sin(uv.x * 1.4 + t * 0.4) * sin(uv.y * 0.9 - t * 0.35);
                c += 0.5 * sin(uv.x * 2.1 + uv.y * 0.7 + t * 0.6) * sin(uv.y * 1.2 + t * 0.2);
                c = (c + 2.5) * 0.2; // remap to 0..1
                c = saturate(pow(c, _CausticContrast)); // sharper highlights (Nagel-style)
                float3 caustic = c * _CausticStrength * _CausticColor.rgb;
                half4 col = _BaseColor;
                col.rgb += caustic;
                return col;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
