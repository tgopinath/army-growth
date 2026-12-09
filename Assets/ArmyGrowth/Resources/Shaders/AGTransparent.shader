// Alpha-blended, unlit: gate glass, blob shadows, attack telegraphs.
Shader "ArmyGrowth/Transparent"
{
    Properties { _Color ("Color", Color) = (1,1,1,0.5) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float4 _AGFogColor, _AGFogRange;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; fixed4 col : COLOR0; };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(worldPos);
                float4 c = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                float fog = saturate((distance(worldPos, _WorldSpaceCameraPos) - _AGFogRange.x) / (_AGFogRange.y - _AGFogRange.x));
                o.col = fixed4(lerp(c.rgb, _AGFogColor.rgb, fog), c.a);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target { return i.col; }
            ENDCG
        }
    }
    FallBack Off
}
