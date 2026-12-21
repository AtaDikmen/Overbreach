Shader "Overbreach/AssassinVeil"
{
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
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.normal = TransformObjectToWorldNormal(normal);
                o.clip = TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half rim = pow(1 - saturate(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world))), 2);
                half shimmer = pow(saturate(sin(i.world.y * 11 - _Time.y * 5)), 8);
                return half4(lerp(half3(0.13,0.12,0.38), half3(0.32,0.91,1), rim),
                             0.15 + rim * 0.57 + shimmer * 0.08);
            }
            ENDHLSL
        }
    }
}
