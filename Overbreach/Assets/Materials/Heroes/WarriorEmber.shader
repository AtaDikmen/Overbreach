Shader "Overbreach/Warrior Ember"
{
    Properties
    {
        [Toggle] _Slam ("Ground spikes", Float) = 0
        _Age ("Seconds since impact", Float) = 0.28
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_Slam]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Age, _Slam;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
            };
            Varyings Vert(float4 position : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 p = position.xyz;
                if (_Slam > 0.5)
                {
                    // Each row erupts from the ground, then sinks in the same order.
                    float t = _Age - uv.x;
                    float lift = smoothstep(0, 0.105, t) * (1 - smoothstep(0.36, 0.72, t));
                    p.y = lerp(-0.12, p.y, lift);
                    color.a *= saturate(lift * 5);
                    color.rgb += half3(0.65, 0.16, 0.01) * (1 - smoothstep(0.04, 0.18, t));
                }
                else
                {
                    float flicker = sin(uv.x * 23 - _Time.y * 34);
                    color.rgb *= 1 + flicker * 0.18 * uv.y;
                }
                o.pos = TransformObjectToHClip(p);
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                clip(i.color.a - 0.01);
                return i.color;
            }
            ENDHLSL
        }
    }
}
