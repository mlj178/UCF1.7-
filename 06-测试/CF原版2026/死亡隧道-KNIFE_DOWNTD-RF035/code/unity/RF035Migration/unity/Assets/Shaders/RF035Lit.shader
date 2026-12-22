Shader "RF035/TempLit"
{
 Properties { _BaseMap("Base",2D)="white"{} _LightMap("Original LightAnim Atlas",2D)="white"{} _BaseColor("Base Color",Color)=(1,1,1,1) _Cull("Cull",Float)=2 _SrcBlend("Src",Float)=1 _DstBlend("Dst",Float)=0 _ZWrite("ZWrite",Float)=1 }
 SubShader {
  Tags { "Queue"="Geometry" "RenderType"="Opaque" }
  Cull [_Cull] ZWrite [_ZWrite] Blend [_SrcBlend] [_DstBlend]
  Pass { CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _BaseMap; sampler2D _LightMap; fixed4 _BaseColor;
   struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float2 uv2:TEXCOORD1; fixed4 color:COLOR; };
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 lm:TEXCOORD1; fixed4 color:COLOR; };
   v2f vert(appdata v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.lm=v.uv2; o.color=v.color; return o; }
   fixed4 frag(v2f i):SV_Target {
    fixed4 tex=tex2D(_BaseMap,i.uv); fixed4 lm=tex2D(_LightMap,i.lm);
    fixed3 lighting = lm.a < 0.5 ? i.color.rgb : lm.rgb;
    fixed4 c; c.rgb=saturate(tex.rgb*lighting*_BaseColor.rgb*2.0); c.a=tex.a*i.color.a*_BaseColor.a; return c;
   }
   ENDCG }
 }
}
