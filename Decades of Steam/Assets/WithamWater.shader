Shader "DecadesOfSteam/WithamWater"
{
    Properties
    {
        _Deep ("Channel", Color) = (0.16,0.30,0.30,1)
        _Bank ("Shallows", Color) = (0.35,0.39,0.27,1)
        _Sky ("Sky tint", Color) = (0.60,0.74,0.83,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Bank, _Sky;
            CBUFFER_END
            struct Input { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float2 uv : TEXCOORD1; };
            Output Vert(Input v)
            {
                Output o;
                o.world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float2 p = i.world.xz;
                float t = _Time.y;
                float3 eye = normalize(_WorldSpaceCameraPos.xyz-i.world);
                float a = sin(dot(p,float2(2.1,4.2))-t*1.4+sin(p.x*.91+p.y));
                float b = sin(dot(p,float2(4.4,-7.7))-t*2.3+a);
                float c = sin(dot(p,float2(9.6,16.2))-t*3.6+b);
                float fade = 1-smoothstep(.05,.5,length(fwidth(p)));
                float3 n = normalize(float3(.025*a+.036*b,1,.058*a+.035*c)*float3(fade,1,fade));
                float f = pow(1-saturate(dot(n,eye)),3);
                float edge = min(i.uv.x,1-i.uv.x)*i.uv.y;
                half3 water = lerp(_Bank.rgb,_Deep.rgb,smoothstep(1,6,edge));
                half3 colour = lerp(water,_Sky.rgb,.08+.8*f);
                return half4(colour,1);
            }
            ENDHLSL
        }
    }
}
