// Soft glowing dot, visible through grass and thin cover.
Shader "SquadTactics/Hologram"
{
    Properties { _Color ("Color", Color) = (0.2, 0.9, 1, 1) }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            ZTest Always
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float edge = 1 - saturate(dot(normalize(i.normal), normalize(i.view)));
                float pulse = 0.85 + 0.15 * sin(_Time.y * 5);
                return fixed4(_Color.rgb, (0.35 + 0.65 * edge) * pulse);
            }
            ENDCG
        }
    }
}
