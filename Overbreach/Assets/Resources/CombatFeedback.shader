Shader "Overbreach/CombatFeedback"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Shape ("0 strip, 1 disk, 2 sector, 3 trail", Float) = 0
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
            half4 Frag(Varyings i) : SV_Target
            {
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
