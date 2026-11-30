// Céu de fundo: cúpula com cor por vértice (gradiente), sem luz e sem névoa.
// Passo sem LightMode: funciona igual no URP (SRPDefaultUnlit) e no Built-in.
Shader "Arena/Sky"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+500" }
        ZWrite Off
        Cull Front

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(i.color.rgb, 1);
            }
            ENDCG
        }
    }
}
