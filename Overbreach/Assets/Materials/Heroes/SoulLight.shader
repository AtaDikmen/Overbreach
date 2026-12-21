Shader "Overbreach/SoulLight"
{
    Properties
    {
        _Opacity ("Opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Opacity;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 color : COLOR;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, half4 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half edge = 1 - saturate(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world)));
                half pulse = .5 + .5 * sin(i.world.y * 15 - _Time.y * 6);
                half3 tint = lerp(half3(.025,.82,.32), half3(.54,1.8,1.32), edge * edge + pulse * .15);
                if (_Opacity < 1) return half4(tint, _Opacity + edge * .4);
                return half4(tint * i.color.rgb, i.color.a);
            }
            ENDHLSL
        }
    }
}
