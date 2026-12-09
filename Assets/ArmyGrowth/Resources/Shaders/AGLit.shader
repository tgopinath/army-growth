// Flat-shaded, vertex-lit, GPU-instanced shader with distance fog.
// Lighting/fog come from global uniforms set by Materials.cs, so there are no
// keyword variants to strip and the cost is one cheap vertex pass.
Shader "ArmyGrowth/Lit"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float4 _AGLightDir, _AGLightColor, _AGSkyAmbient, _AGGroundAmbient, _AGFogColor, _AGFogRange;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; fixed3 col : COLOR0; };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(worldPos);
                float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                float4 c = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                float ndl = saturate(dot(n, normalize(_AGLightDir.xyz)));
                float3 hemi = lerp(_AGGroundAmbient.rgb, _AGSkyAmbient.rgb, n.y * 0.5 + 0.5);
                float3 viewDir = normalize(_WorldSpaceCameraPos - worldPos);
                float rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0) * 0.22;
                float3 lit = c.rgb * (hemi + _AGLightColor.rgb * ndl) + rim;
                float fog = saturate((distance(worldPos, _WorldSpaceCameraPos) - _AGFogRange.x) / (_AGFogRange.y - _AGFogRange.x));
                o.col = lerp(lit, _AGFogColor.rgb, fog);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return fixed4(i.col, 1); }
            ENDCG
        }
    }
    FallBack Off
}
