// Draws every object in one flat colour that stands for its number.
Shader "Hidden/PointAndTell/ObjectId"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual
            Blend Off

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _PointId, _PointTexST;
            sampler2D _PointTex;
            float _PointCutoff, _PointVertexAlpha;

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float alpha : TEXCOORD1; };

            Varyings Vert(Input v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv*_PointTexST.xy + _PointTexST.zw;
                o.alpha = lerp(1,v.color.a,_PointVertexAlpha);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                if (_PointCutoff > 0) clip(tex2D(_PointTex,i.uv).a*i.alpha - _PointCutoff);
                return _PointId;
            }
            ENDCG
        }
    }
}
