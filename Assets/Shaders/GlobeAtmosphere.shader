Shader "Universal Render Pipeline/Globe Atmosphere"
{
    // A glow shell sitting just outside the globe. Additive and fresnel-weighted, so it is invisible
    // where the surface faces you and brightest at the limb, where a real atmosphere is deepest because
    // you are looking along it rather than through it. The sun term then keeps the far side dark, so the
    // globe reads as lit from somewhere rather than uniformly haloed.
    Properties
    {
        _RimColor ("Rim Color", Color) = (0.4, 0.8, 1, 1)
        _SunColor ("Sun Color", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1.2
        _RimPower ("Rim Tightness", Range(0.5, 8)) = 3
        _EdgeFade ("Outer Edge Fade", Range(0.05, 3)) = 0.6
        _SunWrap ("Sun Wrap", Range(0, 1)) = 0.35
        _SunSharpness ("Sun Sharpness", Range(0.5, 4)) = 1.5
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
        // Additive: the shell only ever brightens, so the globe and the sky both show through it and
        // there is no sorting decision to get wrong.
        Blend One One
        ZWrite Off
        // Depth still tests, so the half of the shell behind the globe is correctly hidden by it.
        ZTest LEqual
        Cull Back

        Pass
        {
            Name "GlobeAtmosphere"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _RimColor;
            float4 _SunColor;
            float _Intensity;
            float _RimPower;
            float _EdgeFade;
            float _SunWrap;
            float _SunSharpness;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Derived from the sphere's own centre rather than the mesh normal: this shell may be
                // given the spherified-cube globe mesh, and a normal that is even slightly off makes the
                // fresnel band wobble around the limb.
                float3 centreWS = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float3 N = normalize(input.positionWS - centreWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);

                // 0 facing the camera, 1 at the shell's own silhouette.
                float f = saturate(1.0 - saturate(dot(N, V)));

                // A band, not a ramp. f^power alone peaks exactly at the silhouette and then stops dead,
                // which draws a hard ring around the globe and looks like a decal. Multiplying by
                // (1-f)^fade drives it back to zero at the outer edge, so the glow rises out of the
                // surface and dissolves into the sky the way depth of atmosphere actually falls off.
                float rim = pow(f, _RimPower) * pow(saturate(1.0 - f), _EdgeFade);

                // Renormalise by the band's analytic peak, so _Intensity keeps meaning the same thing
                // whatever the two exponents are set to.
                // saturate on the base: both exponents are positive Range properties so this is always in
                // (0,1), but the compiler cannot know that and warns about pow of a possibly-negative
                // base. Clamping states the invariant instead of leaving a warning to be scrolled past.
                float peakAt = saturate(_RimPower / max(_RimPower + _EdgeFade, 1e-4));
                float peak = pow(peakAt, _RimPower) * pow(saturate(1.0 - peakAt), _EdgeFade);
                rim /= max(peak, 1e-4);

                // Wrapped lambert: 0 wrap gives a hard terminator, 1 lights the whole shell evenly.
                Light mainLight = GetMainLight();
                float ndotl = dot(N, normalize(mainLight.direction));
                float sun = saturate((ndotl + _SunWrap) / (1.0 + _SunWrap));
                sun = pow(sun, _SunSharpness);

                float3 tint = _RimColor.rgb * lerp(1.0, _SunColor.rgb, 0.5);
                float3 col = tint * rim * sun * _Intensity;

                // Additive, so alpha is unused by the blend - kept at the computed weight anyway so the
                // material reads sensibly if anyone switches the blend mode.
                return half4(col, rim * sun);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
