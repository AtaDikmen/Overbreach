Shader "Overbreach/Sunset Mote"
{
    Properties { _Solid ("Solid", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Solid;
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv * 2 - 1;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Solid > 0.5)
                    return half4(i.color.rgb * i.color.a * 2.2, i.color.a);
                half2 p = abs(i.uv);
                half halo = saturate(1 - dot(p,p));
                half core = 1 - smoothstep(.28, .40, p.x + p.y);
                return half4(i.color.rgb * (1.1 + 2.6 * core) * i.color.a * (core + .32 * halo * halo), 0);
            }
            ENDHLSL
        }
    }
}
