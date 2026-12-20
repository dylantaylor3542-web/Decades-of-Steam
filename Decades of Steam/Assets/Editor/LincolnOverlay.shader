Shader "Hidden/DecadesOfSteam/LincolnOverlay"
{
    Properties { [HideInInspector] _DepthTest ("Depth test", Float) = 4 }
    SubShader
    {
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_DepthTest]
            Cull Off
            Offset -2, -2
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Map;
            float4 _Align;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(appdata_base input)
            {
                V o;
                o.pos = UnityObjectToClipPos(input.vertex);
                float2 p = input.texcoord.xy - 0.5 - _Align.xy;
                float s = sin(_Align.z), c = cos(_Align.z);
                o.uv = float2(c*p.x-s*p.y,s*p.x+c*p.y)+0.5;
                return o;
            }
            fixed4 frag(V i) : SV_Target
            {
                clip(min(i.uv,1-i.uv));
                return fixed4(tex2D(_Map,i.uv).rgb,_Align.w);
            }
            ENDCG
        }
    }
}
