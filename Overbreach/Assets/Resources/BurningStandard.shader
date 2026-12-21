Shader "Overbreach/BurningStandard"
{
    Properties
    {
        _Cloth("Team",Color)=(0.9,0.1,0.02,1)
        _Drop("Drop",Float)=0
        _Fade("Fade",Float)=1
    }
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
            CBUFFER_START(UnityPerMaterial)
                float4 _Cloth;
                float _Drop, _Fade;
            CBUFFER_END
            struct Output { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; };
            Output Vert(float3 p:POSITION,float3 uv:TEXCOORD0)
            {
                if(uv.z > 1.5) p.y += _Drop;
                if(uv.z > 2.5)
                {
                    p.z += uv.x * (0.35*sin(uv.x*7-_Time.y*5)+0.14*cos(uv.x*12+uv.y*3-_Time.y*7));
                    p.y += 0.13*uv.x*sin(uv.x*6-_Time.y*4);
                }
                Output o;
                o.pos=TransformObjectToHClip(p);
                o.uv=uv;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(73.54,12.73)))*13758.54); }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 Frag(Output i):SV_Target
            {
                float2 uv=i.uv.xy;
                float2 p=uv*2-1;
                float t=_Time.y;
                float3 gold=float3(1.6,0.8,0.16);
                if(i.uv.z<0.5)
                {
                    float r=length(p);
                    clip(1-r);
                    float fire=noise(p*9+t*0.7)*0.65+noise(p*21-t)*0.35;
                    float edge=smoothstep(0.955,0.98,r);
                    float heat=smoothstep(0.4,0.84,fire+0.15*sin(25*r-6*t));
                    return half4(lerp(float3(0.29,0.025,0),gold,heat+edge), (0.47+0.3*heat+0.22*edge)*_Fade);
                }
                if(i.uv.z<1.5)
                {
                    float2 q=float2(uv.x*52,uv.y*2-t*3);
                    float height=noise(q)*0.7+noise(q*2.7)*0.3-uv.y;
                    float intensity=smoothstep(0.01,0.5,height);
                    return half4(1.8,0.14+intensity*0.65,0.03,intensity*0.94*_Fade);
                }
                if(i.uv.z<2.5) return half4(lerp(float3(0.19,0.06,0.015),gold,step(0.91,uv.y)),_Fade);
                clip(1-uv.x-0.22*(1-abs(p.y)));
                float diamond=abs(p.x+0.18)*1.32+abs(p.y);
                float emblem=step(abs(diamond-0.55),0.085)+step(diamond,0.25);
                float trim=step(0.91,abs(p.y));
                return half4(lerp(_Cloth.rgb*(0.8+0.2*cos(uv.x*11-5*t)),gold,saturate(emblem+trim)),_Fade);
            }
            ENDHLSL
        }
    }
}
