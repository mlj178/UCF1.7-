Shader "RF035/TempLit"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _MainTex ("Main Tex", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Color ("Color", Color) = (1,1,1,1)
        _Cull ("Cull", Float) = 2
        _Smoothness ("Smoothness", Float) = 0.05
        _Metallic ("Metallic", Float) = 0
        _EmissionMap ("Emission Map", 2D) = "black" {}
        _DetailAlbedoMap ("Detail Albedo", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _Surface ("Surface", Float) = 0
        _Blend ("Blend", Float) = 0
        _SrcBlend ("Src Blend", Float) = 1
        _DstBlend ("Dst Blend", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Cutoff", Float) = 0.5
        _Glossiness ("Glossiness", Float) = 0.05
        _WorkflowMode ("Workflow", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _BaseMap;
        fixed4 _BaseColor;
        fixed4 _EmissionColor;
        half _Smoothness;
        half _Metallic;
        struct Input { float2 uv_BaseMap; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_BaseMap, IN.uv_BaseMap) * _BaseColor;
            o.Albedo = c.rgb;
            o.Alpha = c.a;
            o.Metallic = _Metallic;
            o.Smoothness = _Smoothness;
            o.Emission = tex2D(_EmissionMap, IN.uv_BaseMap).rgb * _EmissionColor.rgb;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
