// An expanding ring of foam on the water, drawn on a small quad laid flat on the globe.
//
// The ring maths is ported from the Eldvmo ripple pack's Custom/RingRipple_Lite - a ring whose radius
// grows with age and whose brightness falls off with both distance and age. What could not be reused is
// everything around it: that shader is built-in-pipeline, opaque, stencil-tested, and expects ripple
// centres delivered as UVs from a physics raycast against a flat water plane. This project is URP, has
// no colliders anywhere by design, and its water is a sphere.
//
// So the centre is simply the middle of the quad, one ripple per quad, and the age comes from _StartTime
// rather than an array of ten. That trades their ten-ripples-per-plane cap for as many as the pool holds,
// and means a ripple needs no per-frame update once it has been placed.
Shader "Frenzy World/Ripple Wake"
{
    Properties
    {
        _Color("Colour", Color) = (1,1,1,1)
        _StartTime("Start Time", Float) = -1000
        _LifeTime("Life Time", Float) = 4.3
        _RingWidth("Ring Width", Range(0.01, 1)) = 0.13
        _Strength("Strength", Range(0, 4)) = 1
        _Trailing("Trailing Ring", Range(0, 1)) = 0.8
        _Softness("Edge Softness", Range(0, 1)) = 0.15
        _MinRadius("Min Radius", Range(0, 0.9)) = 0.04
        // Preview aid: at -1 the ripple animates from _StartTime as it does in game; at 0..1 it holds at
        // that age, so the material can be judged in the inspector and staged for a screenshot.
        _AgeOverride("Age Override (-1 = live)", Float) = -1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "RippleWake"
            Tags { "LightMode" = "UniversalForward" }

            // Additive-over-alpha: foam brightens the water rather than replacing it, and never writes
            // depth - these quads hover a few centimetres above the surface and must not occlude anything.
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _StartTime;
                float _LifeTime;
                float _RingWidth;
                float _Strength;
                float _Trailing;
                float _Softness;
                float _MinRadius;
                float _AgeOverride;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            // One ring: a band of foam at the current radius.
            //
            // Deliberately a band with shoulders rather than a falloff. The obvious form - ramp linearly
            // from the centre line and square it - has no edge anywhere, so a dozen overlapping rings sum
            // into a wash instead of reading as distinct ripples. Narrowing such a ramp only thins the
            // gradient; it never produces an edge.
            //
            // fwidth(d) is how much d changes across one pixel, so the shoulder is kept at least a pixel
            // wide however near or far the camera is: crisp at any distance, but never aliased into a
            // crawling stair-step. _Softness widens it from there when a softer wake is wanted.
            float Ring(float d, float radius)
            {
                float dist = abs(d - radius);
                float aa = max(fwidth(d), 1e-5) * 1.5;
                float shoulder = aa + _Softness * _RingWidth;
                return 1.0 - smoothstep(max(0.0, _RingWidth - shoulder), _RingWidth + shoulder, dist);
            }

            half4 frag(Varyings o) : SV_TARGET
            {
                float age = _AgeOverride >= 0.0
                    ? _AgeOverride
                    : (_Time.y - _StartTime) / max(0.01, _LifeTime);
                if (age < 0.0 || age > 1.0) discard;

                // Distance from the quad's centre, 1 at the edge of the inscribed circle.
                float d = length(o.uv - 0.5) * 2.0;

                // The ring starts already open rather than at zero radius. A band of finite width centred
                // on radius zero is a filled disc, not a ring, so every freshly shed ripple would spend its
                // first moments as a solid blob - and with one shed every tenth of a second those blobs
                // pile into an opaque cone right behind the fish. That cone was the fuzz.
                float radius = lerp(_MinRadius, 1.0, age);
                float trailRadius = lerp(_MinRadius, 1.0, saturate(age - _Trailing * 0.5));

                // The leading ring reaches the quad edge exactly as the ripple expires; a second, weaker
                // ring follows it in, which is what makes the trail read as a wake rather than a bubble.
                float wave = Ring(d, radius) + _Trailing * Ring(d, trailRadius);

                // Fade with age, and again towards the quad's edge so the square never shows.
                float fade = 1.0 - age;
                // Tighter than it was: fading over the outer third smeared the ring just as it grew
                // large enough to be worth seeing.
                float edge = saturate((1.0 - d) * 5.0);

                float alpha = saturate(wave * fade * edge * _Strength) * _Color.a;
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
