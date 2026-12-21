Shader "Overbreach/DrakePlate"
{
    Properties { _Heat("Rage stage", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Heat;
            CBUFFER_END
            struct Output { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float kind:TEXCOORD1; };
            Output Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0)
            {
                Output o;
                o.pos = TransformObjectToHClip(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.kind = uv.x;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                Light sun = GetMainLight();
                float light = abs(dot(normalize(i.normal), sun.direction));
                half3 base = i.kind < 0.5 ? half3(.046,.033,.057) : half3(.56,.138,.035);
                if(i.kind > 1.5) base = half3(.24,.012,.004);
                if(i.kind > 2.5) base = half3(.008,.005,.003);
                if(i.kind > 1.5 && _Heat >= (i.kind > 2.5 ? 2 : 1))
                    return half4(half3(3.4,.49,.026) * (.88+.12*sin(_Time.y*5)),1);
                return half4(base * (.42 + light * sun.color),1);
            }
            ENDHLSL
        }
    }
}
