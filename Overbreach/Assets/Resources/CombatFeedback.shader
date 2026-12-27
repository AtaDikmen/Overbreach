Shader "Overbreach/CombatFeedback"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Shape ("0 strip, 1 disk, 2 sector, 3 trail, 4 sentry, 5 grove, 6 brambles, 7 meteor", Float) = 0
        _Radius ("Radius", Float) = 1
        _HalfAngle ("Half angle", Float) = 0.44
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Shape, _Radius, _HalfAngle;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 local : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
            };
            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.local = position.xz;
                o.uv = uv;
                o.color = color;
                return o;
            }
            half4 SentryField(float2 p)
            {
                float r = length(p);
                float aa = max(.001, fwidth(r) * .65);
                float rim = 1 - smoothstep(.004, .005 + aa, abs(r - .991));
                float glow = 1 - smoothstep(0, .055, abs(r - .991));

                // Four amber brackets and four small diagonal ticks, fixed to the ground.
                float2 q = abs(p);
                float axis = min(q.x, q.y);
                float diagonal = abs(q.x - q.y) * .7071;
                float bracket = max(abs(r - .964) - .006, axis - .075);
                float notch = max(abs(r - .951) - .018, axis - .007);
                float amber = 1 - smoothstep(-aa, aa, min(bracket, notch));
                float tick = 1 - smoothstep(-aa, aa, max(abs(r - .966) - .012, diagonal - .005));

                // The brighter placement preview has a small centre mark under the future base.
                float preview = smoothstep(.7, .9, _Tint.a);
                float centre = 1 - smoothstep(-aa, aa, max(axis - .004, abs(r - .038) - .019));
                float alpha = max(max(rim, tick), max(amber, centre * preview));
                alpha = max(alpha, .14 * glow + .045 * preview) * (1 - smoothstep(.998, 1, r));
                return half4(lerp(_Tint.rgb, half3(1.5, .48, .055), amber), alpha * _Tint.a);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Shape > 6.5)
                {
                    float2 offset = i.local * 2;
                    float dist = length(offset);
                    clip(1 - dist);
                    float aa = max(.004, fwidth(dist));
                    float outer = 1 - smoothstep(.009, .011 + aa, abs(dist - .98));
                    float inner = 1 - smoothstep(.012, .016 + aa, abs(dist - .92 * _Radius));
                    float crosshair = (1 - smoothstep(.01, .02, min(abs(offset.x), abs(offset.y)))) *
                        (1 - smoothstep(.09, .16, dist));
                    float danger = 1 - smoothstep(0, .42, _Radius);
                    half3 amber = lerp(half3(1.6, .36, .025), half3(2, .05, .01), danger);
                    return half4(amber + inner * half3(.35,.42,.12),
                        max(max(outer*.56, inner*.74), crosshair + .018 + danger*.055));
                }
                if (_Shape > 5.5)
                {
                    float2 p = i.local * 2;
                    float r = length(p);
                    float aa = max(.002, fwidth(r));
                    float tooth = abs(frac(atan2(p.y, p.x + .00001) * 1.90986 + .5) - .5);
                    float thorn = 1 - smoothstep(0, aa, abs(r - .962) + tooth * .28 - .025);
                    float rim = 1 - smoothstep(.006, .007 + aa, abs(r - .989));
                    float wave = (1 - smoothstep(.005, .085, abs(r - _Radius))) * (1 - smoothstep(.84, 1, _Radius));
                    float mask = max(max(thorn, rim), .032 + .24 * wave) * (1 - smoothstep(.995, 1, r));
                    return half4(lerp(_Tint.rgb, half3(1.5, .29, .08), thorn), mask * _Tint.a);
                }
                if (_Shape > 4.5)
                {
                    float distanceToEdge = 1 - length(i.local) * 2;
                    clip(distanceToEdge);
                    float rim = 1 - smoothstep(.006, .012 + fwidth(distanceToEdge), distanceToEdge);
                    float glow = 1 - smoothstep(0, .105, distanceToEdge);
                    float breath = .5 + .5 * sin(_Time.y * 3.14159);
                    return half4(_Tint.rgb * (1 + rim), _Tint.a * (.06 + .76 * rim + (.18 + .12 * breath) * glow));
                }
                if (_Shape > 3.5)
                    return SentryField(i.local * 2);
                if (_Shape > 2.5)
                    return i.color * _Tint * half4(1, 1, 1, saturate(1 - abs(2 * i.uv.y - 1)));

                float2 p = i.local;
                float r = length(p) * 2;
                float edge = 1 - r;
                if (_Shape < 0.5)
                {
                    r = p.y + 0.5;
                    edge = min(1 - abs(p.x) * 2, (1 - r) * 8);
                }
                else if (_Shape > 1.5)
                {
                    r = length(p) / max(_Radius, 0.01);
                    edge = min(1 - r, (p.y * sin(_HalfAngle) - abs(p.x) * cos(_HalfAngle)) / _Radius);
                }
                float border = 1 - smoothstep(0.012, 0.022 + fwidth(edge), edge);
                float pulse = 1 - smoothstep(0, 0.075, abs(r - frac(_Time.y * 0.85)));
                return half4(_Tint.rgb * (1 + border * 0.45), _Tint.a * (0.17 + 0.65 * border + 0.26 * pulse));
            }
            ENDHLSL
        }
    }
}
