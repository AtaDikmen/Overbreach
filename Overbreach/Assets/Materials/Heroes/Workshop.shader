Shader "Overbreach/Workshop"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                half4 color : COLOR;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(pos);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                Light sun = GetMainLight();
                half diffuse = saturate(dot(normalize(i.normal), sun.direction));
                half3 lighting = .42 + .78 * sun.color * diffuse;
                return half4(i.color.rgb * lerp(lighting, 2.4, i.color.a), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
