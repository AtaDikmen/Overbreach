Shader "Overbreach/DragonBreath"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Output Vert(float3 p:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR)
            {
                Output o;
                o.pos = TransformObjectToHClip(p);
                o.uv = uv * 2 - 1;
                o.color = color;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p = i.uv;
                float t = _Time.y * 7;
                float ripple = sin(p.x * 9 + t + sin(p.y * 8)) * cos(p.y * 11 - t);
                float heat = saturate(1 - length(p) + 0.17 * ripple);
                half3 fire = lerp(half3(1.3,0.045,0.003), half3(2.1,0.48,0.015), smoothstep(0,0.54,heat));
                fire = lerp(fire, half3(2.5,1.85,0.54), smoothstep(0.55,1,heat + i.color.g * 0.32));
                return half4(fire, smoothstep(0.08,0.84,heat) * i.color.a * 0.64);
            }
            ENDHLSL
        }
    }
}
