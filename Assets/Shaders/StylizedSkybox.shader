Shader "Skybox/Stylized Cosmic"
{
    Properties
    {
        _TintTop ("Top (Zenith) Color", Color) = (0.08, 0.05, 0.18, 1)
        _TintMid ("Mid Sky Color", Color) = (0.35, 0.15, 0.45, 1)
        _TintHorizon ("Horizon Color", Color) = (0.7, 0.25, 0.6, 1)
        _StarDensity ("Star Density", Range(0.1, 1.5)) = 0.5
        _StarBrightness ("Star Brightness", Range(0.3, 2.5)) = 1.4
        _StarSize ("Star Size", Range(1, 8)) = 4
        _GradientSharpness ("Gradient Sharpness", Range(0.5, 3)) = 1.5
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        LOD 100
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _TintTop;
            float4 _TintMid;
            float4 _TintHorizon;
            float _StarDensity;
            float _StarBrightness;
            float _StarSize;
            float _GradientSharpness;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.viewDir = normalize(mul((float3x3)UNITY_MATRIX_M, input.positionOS.xyz));
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            // Hash for procedural stars (repeatable from direction)
            float hash(float3 p)
            {
                p = frac(p * float3(443.897, 397.293, 491.187));
                p += dot(p, p.yzx + p.zxy);
                return frac((p.x + p.y) * p.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 dir = normalize(input.viewDir);
                float up = saturate(dir.y);

                // Gradient: top = deep blue/purple, mid = purple, horizon = pink
                float g = pow(up, _GradientSharpness);
                float g2 = pow(saturate(up * 1.2 - 0.1), _GradientSharpness * 0.8);
                half3 sky = lerp(_TintHorizon.rgb, _TintMid.rgb, g2);
                sky = lerp(sky, _TintTop.rgb, g);

                // Stars in spherical (theta, phi) — normalized [0,1] so full sphere has consistent cells
                float theta = acos(saturate(dir.y));
                float phi = atan2(dir.z, dir.x);
                float phiNorm = frac(phi * 0.159154943 + 0.5);
                float thetaNorm = theta * 0.318309887;
                float star = 0;
                half3 starColor = half3(0, 0, 0);
                float density = _StarDensity * 100;
                float sizeMul = _StarSize * 0.04;
                for (int layer = 0; layer < 4; layer++)
                {
                    float scale = density * (1.0 + layer * 0.6);
                    float2 st = float2(phiNorm * scale, thetaNorm * scale);
                    float2 cell2 = floor(st);
                    float2 uv2 = frac(st) - 0.5;
                    float3 cell = float3(cell2.x, cell2.y, (float)layer);
                    float h = hash(cell);
                    if (h > 0.82)
                    {
                        float size = sizeMul * (0.6 + 0.9 * frac(h * 17.3));
                        float armLen = size;
                        float armWidth = armLen * 0.38;
                        float soft = armLen * 0.04;
                        float taperH = 1 - abs(uv2.x) / armLen;
                        float halfWH = armWidth * max(0, taperH);
                        float inArmH = (1 - smoothstep(halfWH - soft, halfWH + soft, abs(uv2.y))) * (1 - smoothstep(armLen, armLen + soft, abs(uv2.x)));
                        float taperV = 1 - abs(uv2.y) / armLen;
                        float halfWV = armWidth * max(0, taperV);
                        float inArmV = (1 - smoothstep(halfWV - soft, halfWV + soft, abs(uv2.x))) * (1 - smoothstep(armLen, armLen + soft, abs(uv2.y)));
                        float spark = max(inArmH, inArmV);
                        float brightness = (0.85 + 0.15 * frac(h * 31.7)) * _StarBrightness;
                        star += spark * brightness;

                        float colorPick = frac(h * 7.1 + cell.x * 0.1);
                        if (colorPick < 0.4)
                            starColor += spark * brightness * half3(1, 0.95, 1);
                        else if (colorPick < 0.65)
                            starColor += spark * brightness * half3(1, 0.6, 0.85);
                        else if (colorPick < 0.85)
                            starColor += spark * brightness * half3(0.7, 0.75, 1);
                        else
                            starColor += spark * brightness * half3(0.85, 0.6, 1);
                    }
                }

                star = saturate(star * 1.15);
                if (star > 0.01)
                    starColor /= star;
                else
                    starColor = half3(1, 0.9, 1);

                half3 col = sky + star * starColor;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
