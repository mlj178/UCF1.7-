Shader "RF035/OriginalWater"
{
    Properties
    {
        _EnvMap ("Original GOST_EN Reflection", 2D) = "gray" {}
        _Alpha ("Original Alpha", Range(0,1)) = 0.95
        _BaseReflection ("Original BaseReflection", Range(0,1)) = 0.095
        _VolumeIOR ("Original VolumeIOR", Float) = 4.0
        _Fresnel ("Original Fresnel", Float) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _EnvMap; float4 _EnvMap_ST;
            float _Alpha, _BaseReflection, _VolumeIOR, _Fresnel;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 worldPos : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz; o.pos = UnityObjectToClipPos(v.vertex); return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.worldPos.xz; float t = _Time.y;
                // Two original-grid ripple directions; 10 x 30 source grid density sets relative frequencies.
                float dx = 0.055*cos(p.x*2.1 + p.y*0.7 + t*1.15) + 0.032*cos(p.x*4.3 - p.y*1.9 + t*1.8);
                float dz = 0.050*cos(p.y*2.6 - p.x*0.6 - t*1.05) + 0.030*cos(p.y*5.1 + p.x*1.7 - t*1.7);
                float3 n = normalize(float3(dx, 1.0, dz));
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 r = reflect(-v, n); r.y = abs(r.y) + 0.04; r = normalize(r);
                float2 uv = float2(atan2(r.x, r.z) * 0.15915494 + 0.5, asin(clamp(r.y,-1.0,1.0)) * 0.31830989 + 0.5);
                fixed3 env = tex2D(_EnvMap, uv).rgb;
                float ndv = saturate(dot(n, v));
                float fres = pow(1.0 - ndv, 4.0) * _Fresnel;
                float refl = saturate(_BaseReflection + (1.0 - _BaseReflection) * fres);
                fixed3 deep = fixed3(0.035, 0.055, 0.060);
                fixed3 col = lerp(deep, env * 1.15, refl);
                return fixed4(col, _Alpha);
            }
            ENDCG
        }
    }
}
