Shader "Overbreach/RiftPrism"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                half4 color : COLOR;
            };
            Varyings Vert(float3 pos : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(pos);
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                return half4(i.color.rgb * (1 + i.color.a * (1.2 + .4 * sin(_Time.y * 4))), 1);
            }
            ENDHLSL
        }
    }
}
