Shader "RF035/DomeLit"
{
 Properties { _BaseMap("Base",2D)="white"{} _EmissionMap("Emission",2D)="black"{} [HDR] _EmissionColor("Emission Color",Color)=(0,0,0,1) _Cull("Cull",Float)=0 _Smoothness("Smoothness",Float)=0 _Metallic("Metallic",Float)=0 }
 SubShader { Tags { "Queue"="Geometry" "RenderType"="Opaque" } Cull Off
  Pass { CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _EmissionMap; float4 _EmissionMap_ST; fixed4 _EmissionColor;
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
   v2f vert(appdata_base v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=TRANSFORM_TEX(v.texcoord,_EmissionMap); return o; }
   fixed4 frag(v2f i):SV_Target { return tex2D(_EmissionMap,i.uv)*_EmissionColor; }
   ENDCG }
 }
}
