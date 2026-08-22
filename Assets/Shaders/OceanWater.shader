Shader "Universal Render Pipeline/Ocean Water"
{
    Properties
    {
        _BaseColor ("Water Color (Aqua)", Color) = (0.25, 0.72, 0.88, 0.58)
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
                float3 positionOS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // One plane wave across the globe. The phase depends only on the angle between the
            // surface direction and the wave axis, so a single wave is a set of evenly spaced
            // rings -- constant wavelength everywhere along its axis, with no seam.
            float GlobeWave(float3 dir, float3 axis, float freq, float phase)
            {
                return sin(dot(dir, axis) * freq + phase);
            }

            // Six axes spread evenly over the sphere (icosahedron vertices, one per antipodal
            // pair). Summing ring patterns along evenly spread axes cancels out any preferred
            // direction, so the result has the same density and character at every point on the
            // globe -- no stretched band, no pinched poles, no mirrored hemispheres.
            float GlobeCaustics(float3 dir, float freq, float t)
            {
                const float3 a0 = float3( 0.0000,  0.5257,  0.8507);
                const float3 a1 = float3( 0.0000, -0.5257,  0.8507);
                const float3 a2 = float3( 0.5257,  0.8507,  0.0000);
                const float3 a3 = float3(-0.5257,  0.8507,  0.0000);
                const float3 a4 = float3( 0.8507,  0.0000,  0.5257);
                const float3 a5 = float3(-0.8507,  0.0000,  0.5257);

                // Incommensurate drift rates keep the waves from ever locking into a static
                // standing pattern.
                float c = GlobeWave(dir, a0, freq, t * 1.00)
                        + GlobeWave(dir, a1, freq, t * -0.83)
                        + GlobeWave(dir, a2, freq, t * 0.67)
                        + GlobeWave(dir, a3, freq, t * -1.13)
                        + GlobeWave(dir, a4, freq, t * 0.91)
                        + GlobeWave(dir, a5, freq, t * -0.72);

                // Second octave at a non-integer multiple, so the two layers never repeat together.
                float f2 = freq * 2.13;
                c += 0.5 * (GlobeWave(dir, a0, f2, t * -1.31)
                          + GlobeWave(dir, a2, f2, t * 1.17)
                          + GlobeWave(dir, a4, f2, t * -0.94));

                return c / 6.0;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionOS = input.positionOS.xyz;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Object space, so the pattern is anchored to the globe: it stays put if the globe
                // moves or spins, and it is independent of the sphere's radius.
                float3 dir = normalize(input.positionOS);

                float t = _Time.y * _CausticSpeed;
                // Angular frequency. dot(dir, axis) sweeps -1..1..-1 over a full great circle, so
                // this is tuned to hold roughly the ripple density the flat version had.
                float freq = _CausticScale * 16.0;

                float c = GlobeCaustics(dir, freq, t);
                c = saturate(c * 0.9 + 0.5);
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
