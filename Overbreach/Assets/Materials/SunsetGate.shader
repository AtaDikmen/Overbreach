Shader "Overbreach/Sunset Gate"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+100" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.position = TransformObjectToHClip(i.vertex.xyz);
                o.p = i.uv * 2 - 1;
                return o;
            }

            float hash(float x) { return frac(sin(x * 317.13) * 413.73); }
            float ridge(float x)
            {
                float k = floor(x);
                return lerp(hash(k),hash(k + 1),frac(x));
            }
            float band(float d, float w) { return 1 - smoothstep(w,w+.005,abs(d)); }
            float turret(float2 p, float x, float top, float width)
            {
                float dx = abs(p.x - x);
                float y = p.y - top;
                float wall = max(dx - width, y);
                float roof = max(dx + y*.58 - width*1.42, -y);
                return min(min(wall,roof),max(dx-.003, y-width*3.2));
            }
            float3 landscape(float2 p, float t)
            {
                float sun = length(p - float2(.165,.202));
                float3 sky = lerp(float3(1,.42,.095),float3(.21,.064,.145),smoothstep(.0,.68,p.y));
                sky += float3(1,.56,.16) * exp(-sun*5);
                sky += float3(1,.95,.64) * (1 - smoothstep(.19,.197,sun));
                float2 wind = p + float2(t*.009,0);
                float cloud = sin(44*wind.y + sin(7*wind.x) + .6*sin(21*wind.x));
                sky += .08 * float3(1,.67,.37)*smoothstep(.82,1,cloud)*smoothstep(.09,.38,p.y);
                float hill = abs(p.x)*.32 + ridge(p.x*8+19)*.145 + .025*ridge(44*p.x);
                if(p.y < hill-.16) sky = float3(.66,.198,.109) + .19*sky;
                if(p.y < hill*.66-.22 + .08*ridge(p.x*17)) sky = float3(.32,.083,.087);
                // Keep and outer towers above the bridge.
                float keep = turret(p,-.064,.159,.056);
                keep = min(keep,turret(p,.036,.09,.037));
                keep = min(keep,turret(p,-.16,.045,.032));
                keep = min(keep,turret(p,.15,-.006,.039));
                keep = min(keep,turret(p,-.24,-.054,.038));
                float wall = max(abs(p.x+.04)-.19,p.y+.068+.026*step(.5,frac(p.x*30)));
                if(min(keep,wall)<0 && p.y>-.195)
                {
                    sky = float3(.075,.026,.06) + float3(.16,.04,.015) * saturate(p.y+.36);
                    float2 pane = abs(frac(p*float2(22,15))-.5);
                    if(p.y<.12 && pane.x<.106 && pane.y<.17 && hash(floor(p.x*22)+floor(p.y*15)*31)>.54)
                        sky = float3(1,.42,.065);
                }
                float2 flag = p - float2(-.065,.34);
                if(flag.x>0 && flag.x<.115 && abs(flag.y+.022+.009*sin(flag.x*48-t*2)) < .023-.13*flag.x)
                    sky = float3(.37,.025,.009);
                float cliffs = -.17 - .13*abs(p.x) + .027*ridge(35*p.x);
                if(p.y<cliffs) sky = float3(.038,.016,.046);
                if(p.y<-.16 && abs(p.x)<.04-(p.y+.16)*.39)
                    sky = float3(.29,.088,.052) * (.69+.31*step(.1,frac(sqrt(abs(p.y+.16))*19)));
                if(max(length(float2(p.x,p.y+.137))-.031, -.137-p.y)<0 || (abs(p.x)<.031 && p.y<-.137 && p.y>-.17))
                    sky=float3(1,.59,.15);
                float bank = abs(p.x)*.66-.51 + .068*ridge(19*p.x+6);
                if(p.y<bank && abs(p.x)>.14) sky = float3(.016,.012,.035);
                return sky;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float r=length(i.p);
                clip(.999-r);
                float t=_Time.y;
                float a=atan2(i.p.y,i.p.x+.00001);
                float3 gold=float3(1,.48,.095);
                float3 light=float3(1,.81,.38);
                float3 cyan=float3(.06,.76,.88);
                float3 color=0;
                float alpha=1-smoothstep(.704,.717,r);
                if(r<.72) color=landscape(i.p,t)*alpha;
                float pulse=1+.14*sin(t*1.8+a*3);
                color+=gold*exp(-abs(r-.71)*23)*.86*pulse;
                color+=light*band(r-.71,.006)*1.65;
                color+=gold*(band(r-.745,.002)+band(r-.814,.002))*.92;
                float dial=a+t*.061;
                float ticks=abs(frac(dial*96/6.2831853+.5)-.5);
                float major=abs(frac(dial*12/6.2831853+.5)-.5);
                color+=light*band(ticks,.038)*band(r-.78,major<.04?.028:.012);
                float mark=abs(frac((a-t*.051)*8/6.2831853+.5)-.5);
                float jewel=mark*.69+abs(r-.846);
                color+=gold*(band(jewel-.049,.004)+.18*exp(-jewel*16));
                color+=cyan*(1-smoothstep(.016,.023,jewel))*1.7;
                color+=cyan*.31*band(r-.849,.001)*smoothstep(.08,.11,mark);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
