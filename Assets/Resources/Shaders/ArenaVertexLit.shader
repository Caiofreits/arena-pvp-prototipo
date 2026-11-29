// Shader único do cenário: cor por vértice (sem texturas) e brilho opcional.
// rgb do vértice = cor do material; alfa do vértice = quanto aquela parte brilha (0 = nada).
// O brilho pulsa devagar (brasas, cristais), com fase pela posição para não pulsar tudo junto.
// Barato para celular: Lambert, sem sombras, sem luz extra por pixel, um único material para o mapa inteiro.
Shader "Arena/VertexLit"
{
    Properties
    {
        _Color ("Tom", Color) = (1, 1, 1, 1)
        _EmissionBoost ("Força do brilho", Float) = 2
        _PulseSpeed ("Velocidade do pulso", Float) = 1.5
        _PulseAmount ("Intensidade do pulso", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 150

        CGPROGRAM
        #pragma surface surf Lambert noforwardadd nolightmap nodynlightmap nodirlightmap nometa nolppv noshadowmask

        fixed4 _Color;
        half _EmissionBoost;
        half _PulseSpeed;
        half _PulseAmount;

        struct Input
        {
            float4 color : COLOR;
            float3 worldPos;
        };

        void surf (Input IN, inout SurfaceOutput o)
        {
            o.Albedo = IN.color.rgb * _Color.rgb;
            half wave = sin(_Time.y * _PulseSpeed + IN.worldPos.x * 0.7 + IN.worldPos.z * 0.45);
            half pulse = 1.0 - _PulseAmount * (0.5 - 0.5 * wave); // entre 1 - A e 1: nunca negativo
            o.Emission = IN.color.rgb * IN.color.a * _EmissionBoost * pulse;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
